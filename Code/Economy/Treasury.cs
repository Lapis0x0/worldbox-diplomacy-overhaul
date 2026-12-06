using System;
using System.Collections.Generic;
using ai.behaviours;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 国库：城主上缴的钱进国库，国王只分一份；附庸的进账按附庸贡赋交一份给宗主；国王发起密谋花国库的钱。
    // 城市养自己的地方兵：仓库够全体地方兵一年的饷才征兵；每年从本城仓库扣军饷，发不出的记作积欠，
    // 积欠越久军心越涣散：逃兵越多，留下的士兵伤害越低（见 Settle）。
    // 禁军由国库养，见 Guard；城市仓库余下的金子归城市，用来盖房、给地方军置办军械（见 Armory）
    public static class Treasury
    {
        const string Key = "vd_treasury";
        const string KeyArrears = "vd_arrears";            // city.data：本城欠地方兵的饷
        const string KeyDisarray = "vd_disarray";          // city.data：本城地方兵的涣散程度

        public static float KingShare => Tune.KingShare.Share;           // 上缴里归国王的份（设置项）
        public static float PayPerWarrior => Tune.PayPerWarrior.Value;   // 每个兵每年的军饷（设置项）
        // 设置里关掉「欠饷惩罚」时两项都是 0：不逃散、不减伤、不因欠饷闹兵变，积欠照记
        internal static float DesertShare => Tune.Arrears.On ? 0.5f : 0f;  // 每年逃散的比例 = 涣散程度 × 这个数；欠饷时闹兵变的概率也是（见 Mutiny.TryUnpaid）
        static float PenaltyMax => Tune.Arrears.On ? 0.25f : 0f;           // 伤害减益 = 涣散程度 × 这个数

        // 储备：军械和营建都只花储备以外的钱。基础是禁军名额两年的饷，禁军还没满额时就是国库 × 纪律系数（钱先留给扩军，
        // 和征兵的门槛是同一条线，见 Guard.Affordable），不少于按城数留的底；打仗时加倍，挨着比自己强得多的邻国时多留一半
        public static float ReserveYears => Tune.ReserveYears.Value;     // 留够几年的饷（设置项）
        const int ReservePerCity = 10;
        const float WarReserve = 2f, ThreatReserve = 1.5f;
        const float ThreatRatio = 1.5f;   // 邻国实力超过本国几倍算威胁

        public static int Reserve(Kingdom pKingdom) =>
            Reserve(pKingdom, !World.world.wars.hasWars(pKingdom) && GuardAI.StrongestNeighbor(pKingdom, out float power) != null && Threatened(pKingdom, power));

        // 已经知道受不受威胁时用这个，免得再找一遍最强邻国
        public static int Reserve(Kingdom pKingdom, bool pThreatened)
        {
            float full = Guard.TotalQuota(pKingdom) * PayPerWarrior * ReserveYears;
            float reserve = Mathf.Max(Mathf.Min(full, Get(pKingdom) * Guard.Discipline(pKingdom)), ReservePerCity * pKingdom.countCities());
            if (World.world.wars.hasWars(pKingdom)) reserve *= WarReserve;
            else if (pThreatened) reserve *= ThreatReserve;
            return Mathf.CeilToInt(reserve);
        }

        public static bool Threatened(Kingdom pKingdom, float pNeighborPower) => pNeighborPower > Vassals.Power(pKingdom) * ThreatRatio;

        public static int Get(Kingdom pKingdom)
        {
            pKingdom.data.get(Key, out int v, 0);
            return v;
        }

        public static void Add(Kingdom pKingdom, int pAmount)
        {
            if (pAmount == 0 || pKingdom == null) return;
            pKingdom.data.set(Key, Mathf.Max(0, Get(pKingdom) + pAmount));
        }

        // 国库的进账（城主上缴）：附庸按宗主的附庸贡赋交一份给宗主。
        // 每笔进账很小，交的份额按概率取整，长期看比例是准的
        public static void Income(Kingdom pKingdom, int pAmount)
        {
            if (pAmount <= 0 || pKingdom == null) return;
            Kingdom lord = Vassals.GetOverlord(pKingdom);
            if (lord != null)
            {
                float exact = pAmount * Policies.VassalTaxRate(lord);
                int share = Mathf.FloorToInt(exact);
                if (Randy.randomChance(exact - share)) share++;
                Add(lord, share);
                Ledger.Record(lord, Ledger.Flow.Tribute, share);
                Ledger.Record(pKingdom, Ledger.Flow.Overlord, share);
                pAmount -= share;
            }
            Add(pKingdom, pAmount);
        }

        // 议会里一股势力觉得最划算的附庸贡赋：每多收一档是一份好处，多大看这一股占主导的人的心性；
        // 风险看附庸按这一档还剩多少好感：低于「铁杆」线的部分，乘上它的实力占宗主实力的比例，各附庸加起来。
        // 好处减风险最大的一档最划算。附庸好感高、实力弱时放心多收；附庸强、或者宗主衰落让好感下滑时，议会不敢加
        const float TributeGain = 0.1f;
        const float TributeRiskWeight = 1f;
        const int LoyalOpinion = 50;
        static OpinionAsset _taxOpinion;

        // 风险只看宗主和档位，和哪一股势力在算无关。算一遍要把每个附庸的好感重算一次，
        // 而议会算忠诚、表决时每股势力都要问一遍，所以每帧每个宗主只算一次
        static readonly Dictionary<long, (int frame, float[] risk)> _tributeRisk = new Dictionary<long, (int, float[])>();

        public static int TributeBest(Kingdom pLord, Actor pVoice)
        {
            int count = Policies.Get(Policies.VassalTax).count;
            int frame = Time.frameCount;
            if (!_tributeRisk.TryGetValue(pLord.id, out var cached) || cached.frame != frame)
            {
                cached = (frame, TributeRisk(pLord, count));
                _tributeRisk[pLord.id] = cached;
            }
            float gain = TributeGainOf(pVoice), best = float.MinValue;
            int bestOption = 0;
            for (int o = 0; o < count; o++)
            {
                float value = gain * o - cached.risk[o];
                if (value > best) { best = value; bestOption = o; }
            }
            return bestOption;
        }

        // 多在意这份钱照 Parliament.Care（贪婪的加倍，知足的减半）；
        // 邪恶的不在乎附庸死活，诚实、温和、和平主义的觉得盘剥附庸不地道
        static float TributeGainOf(Actor pVoice)
        {
            float gain = TributeGain * Parliament.Care(pVoice);
            if (pVoice == null || !pVoice.isAlive()) return gain;
            if (pVoice.hasTrait("evil") || pVoice.hasTrait("psychopath")) gain += 0.05f;
            foreach (string t in new[] { "honest", "peaceful", "pacifist" })
                if (pVoice.hasTrait(t)) gain -= 0.1f;
            return gain;
        }

        // 各档的风险。附庸对宗主除贡赋以外的好感和档位无关，每个附庸只取一次
        static float[] TributeRisk(Kingdom pLord, int pCount)
        {
            var resentful = new float[pCount];
            foreach (Kingdom v in Vassals.GetVassals(pLord))
            {
                KingdomOpinion opinion = World.world.diplomacy.getOpinion(v, pLord);
                int others = opinion.total - (opinion.results.TryGetValue(_taxOpinion, out int tax) ? tax : 0);
                int power = Vassals.Power(v);
                for (int o = 0; o < pCount; o++)
                {
                    int shortfall = LoyalOpinion - (others + Policies.VassalTaxOpinionOf(o));
                    if (shortfall > 0) resentful[o] += shortfall / 100f * power;
                }
            }
            int lord = Vassals.Power(pLord);
            for (int o = 0; o < pCount; o++) resentful[o] = TributeRiskWeight * resentful[o] / lord;
            return resentful;
        }

        public static void Init()
        {
            _taxOpinion = Core.Upsert(AssetManager.opinion_library, new OpinionAsset
            {
                id = "opinion_vd_vassal_tax",
                translation_key = "opinion_vd_vassal_tax",
                calc = Safety.Opinion(Sys.Economy, "贡赋好感", (pMain, pTarget) => Vassals.GetOverlord(pMain) == pTarget ? Policies.VassalTaxOpinion(pTarget) : 0)
            });
        }

        // 取走最多 pAmount，返回实际取走的
        public static int Take(Kingdom pKingdom, int pAmount)
        {
            int taken = Mathf.Min(Get(pKingdom), Mathf.Max(0, pAmount));
            Add(pKingdom, -taken);
            return taken;
        }

        public static bool Unpaid(City pCity) => Arrears(pCity.data, KeyArrears) > 0;

        public static float Penalty(City pCity) => Disarray(pCity.data, KeyDisarray) * PenaltyMax;

        internal static int Arrears(BaseSystemData pData, string pKey)
        {
            pData.get(pKey, out int v, 0);
            return v;
        }

        internal static float Disarray(BaseSystemData pData, string pKey)
        {
            if (pData == null) return 0f;
            pData.get(pKey, out float v, 0f);
            return v;
        }

        internal static float PenaltyOf(float pDisarray) => pDisarray * PenaltyMax;

        // 士兵因欠饷减掉的伤害：禁军看国家，地方兵看本城
        public static float Penalty(Actor pActor)
        {
            if (!Military.On || !pActor.isWarrior() || pActor.city == null) return 0f;
            return Guard.IsMember(pActor) ? Guard.Penalty(pActor.kingdom) : Penalty(pActor.city);
        }

        // 这一年应发的饷：今年的饷加上积欠
        internal static int Due(BaseSystemData pData, string pKeyArrears, int pCost) => pCost + Arrears(pData, pKeyArrears);

        // 结算一年的军饷（pDue 见 Due，pPaid 是实际发出的）：发不出的记作积欠。积欠够发几年的饷记作 r，
        // 涣散程度 = r ÷ (1 + r) = 积欠 ÷ (积欠 + 年饷)：逃散这个比例 × DesertShare 的士兵（按概率取整），
        // 真正走掉的人那份积欠由调用方勾销（WriteOff），涣散程度不变；留下的士兵伤害减涣散程度 × PenaltyMax。补发清了涣散程度回到 0。
        // 返回要逃散的人数，pChanged 表示涣散程度变了（士兵要重算属性）
        internal static int Settle(BaseSystemData pData, string pKeyArrears, string pKeyDisarray, int pCost, int pDue, int pPaid, int pCount, out bool pChanged)
        {
            int arrears = pCount > 0 ? Mathf.Max(0, pDue - pPaid) : 0;
            float disarray = arrears > 0 ? arrears / (float)(arrears + Mathf.Max(1, pCost)) : 0f;
            pChanged = !Mathf.Approximately(Disarray(pData, pKeyDisarray), disarray);
            int desert = 0;
            if (arrears > 0)
            {
                float exact = pCount * disarray * DesertShare;
                desert = Mathf.FloorToInt(exact);
                if (Randy.randomChance(exact - desert)) desert++;
            }
            if (arrears > 0)
            {
                pData.set(pKeyArrears, arrears);
                pData.set(pKeyDisarray, disarray);
            }
            else
            {
                pData.removeInt(pKeyArrears);
                pData.removeFloat(pKeyDisarray);
            }
            return desert;
        }

        // 有人离队（逃散、兵变哗散）：积欠按离开的人数占 pCount 的比例勾销，留下的人只等自己那份饷；涣散程度到下一次发饷再按留下的人重算
        internal static void WriteOff(BaseSystemData pData, string pKeyArrears, string pKeyDisarray, int pLeft, int pCount)
        {
            int arrears = Arrears(pData, pKeyArrears);
            if (arrears <= 0 || pLeft <= 0 || pCount <= 0) return;
            arrears = Mathf.RoundToInt(arrears * Mathf.Max(0, pCount - pLeft) / (float)pCount);
            if (arrears > 0) pData.set(pKeyArrears, arrears);
            else
            {
                pData.removeInt(pKeyArrears);
                pData.removeFloat(pKeyDisarray);
            }
        }

        internal static void WriteOff(City pCity, int pLeft, int pCount) => WriteOff(pCity.data, KeyArrears, KeyDisarray, pLeft, pCount);

        // 关掉军队大修：各城地方兵的积欠清掉
        internal static void ClearArrears()
        {
            foreach (City city in World.world.cities)
            {
                if (city?.data == null) continue;
                city.data.removeInt(KeyArrears);
                city.data.removeFloat(KeyDisarray);
            }
        }

        // 每年：各城给地方兵发饷，国库给禁军发饷；关掉军队大修时照原版不发饷
        public static void UpdateAll()
        {
            if (!Military.On) return;
            foreach (Kingdom k in Clock.Settling())
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                foreach (City city in new List<City>(k.getCities())) Pay(city);
                Guard.Pay(k);
            }
        }

        // 地方兵的饷：禁军的兵户籍也在城里，饷由国库发（见 Guard.Pay）
        static void Pay(City pCity)
        {
            int warriors = Guard.CountLocal(pCity);
            int cost = Mathf.RoundToInt(warriors * PayPerWarrior);
            int due = Due(pCity.data, KeyArrears, cost);
            int paid = Mathf.Min(due, pCity.getResourcesAmount("gold"));
            if (paid > 0) pCity.takeResource("gold", paid);
            int disband = Settle(pCity.data, KeyArrears, KeyDisarray, cost, due, paid, warriors, out bool changed);
            int left = 0;
            foreach (Actor a in new List<Actor>(pCity.getUnits()))
            {
                if (!a.isAlive() || !a.isWarrior() || Guard.IsMember(a)) continue;
                if (left < disband && !a.is_army_captain)
                {
                    a.stopBeingWarrior();
                    left++;
                }
                else if (changed) a.setStatsDirty();
            }
            WriteOff(pCity, left, warriors);
        }

        // 上缴里分一份给统治者：君主国的君主和军事共和国的护国公分，普通共和国、商人共和国的执政不分，全进国库
        public static bool RulerTakesShare(Kingdom pKingdom) => !Government.IsRepublic(pKingdom) || Government.IsMilitary(pKingdom);

        // 国王发起密谋时，钱的检查和花费换成国库
        internal static Actor PlotPayer;

        // 城主把手上的税交上来：按税收体制上缴，行政效率低时有一部分在路上没了（按概率取整），
        // 到账的统治者分一份（王位空着、普通共和国时全进国库），其余进国库；城主留下的一半进城市仓库，一半归自己
        internal static void PayTribute(Actor pActor, Actor pKing, float pTaxRate)
        {
            if (pActor.loot <= 0) return;
            int loot = pActor.loot;
            int tribute = (int)(loot * pTaxRate);
            int rest = loot - tribute;
            int toCity = (int)(rest * 0.5f);
            pActor.city.addResourcesToRandomStockpile("gold", toCity);
            pActor.addMoney(rest - toCity);
            float exact = tribute * Efficiency.Loss(pActor.kingdom);
            int lost = (int)exact;
            if (Randy.randomChance(exact - lost)) lost++;
            int arrived = tribute - lost;
            int toKing = pKing != null && RulerTakesShare(pActor.kingdom) ? (int)(arrived * KingShare) : 0;
            if (toKing > 0) pKing.addLoot(toKing);
            // 钱分完马上清掉城主身上的战利品，后面记账出错也不会再交一遍
            pActor.paidTax(pTaxRate, "fx_money_paid_tribute");
            Ledger.RecordTax(pActor.city, tribute);
            Ledger.Record(pActor.kingdom, Ledger.Flow.Lost, lost);
            Ledger.Record(pActor.kingdom, Ledger.Flow.King, toKing);
            Income(pActor.kingdom, arrived - toKing);
        }

        // 每年发饷之前，各城城主把这一年攒下的税交上来。原版城主要碰上交税的决定、当时又正好在自己城里才交，
        // 往往几年才交一次，国库的进账忽多忽少；平时碰上了照样交
        public static void CollectAll()
        {
            foreach (Kingdom k in Clock.Settling())
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                Actor king = k.hasKing() ? k.king : null;
                foreach (City city in new List<City>(k.getCities()))
                {
                    Actor leader = city.leader;
                    if (leader == null || !leader.isAlive() || leader.isKing() || leader.loot <= 0) continue;
                    PayTribute(leader, king, k.getTaxRateTribute());
                }
            }
        }
    }

    // 城主上缴：原版全部进国王腰包，现在国王分一份，其余进国库。城主留下的部分照原版
    [HarmonyPatch(typeof(BehActorGiveTax), "payTributeToKing")]
    static class Patch_PayTribute
    {
        static bool Prefix(Actor pActor, Actor pKing, float pTaxRate)
        {
            if (!Safety.On(Sys.Economy)) return true;
            try { Treasury.PayTribute(pActor, pKing, pTaxRate); }
            // 钱可能已经分出去了，不再交给原版，免得交两遍
            catch (Exception e) { Safety.Fail(Sys.Economy, "上缴税款", e); }
            return false;
        }
    }

    // 征兵：禁军和地方军都没有发得出饷的空额时不征
    [HarmonyPatch(typeof(City), "tryToMakeWarrior")]
    static class Patch_TryToMakeWarrior
    {
        static bool Prefix(City __instance, ref bool __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On || Guard.CanRecruit(__instance)) return true;
                __result = false;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "征兵", e); return true; }
        }
    }

    // 国王发起密谋：够不够钱、花钱都看国库
    [HarmonyPatch(typeof(PlotAsset), nameof(PlotAsset.checkIsPossible))]
    [SafeBy("只给一个静态字段赋值")]
    static class Patch_PlotCheck
    {
        static void Prefix(Actor pActor) => Treasury.PlotPayer = pActor;
        static void Postfix() => Treasury.PlotPayer = null;
    }

    [HarmonyPatch(typeof(PlotManager), nameof(PlotManager.newPlot))]
    [SafeBy("只给一个静态字段赋值")]
    static class Patch_NewPlot
    {
        static void Prefix(Actor pAuthor) => Treasury.PlotPayer = pAuthor;
        static void Postfix() => Treasury.PlotPayer = null;
    }

    [HarmonyPatch(typeof(Actor), nameof(Actor.hasEnoughMoney))]
    static class Patch_HasEnoughMoney
    {
        static bool Prefix(Actor __instance, int pCost, ref bool __result)
        {
            if (!Safety.On(Sys.Economy)) return true;
            try
            {
                if (Treasury.PlotPayer != __instance || !__instance.isKing()) return true;
                __result = Treasury.Get(__instance.kingdom) >= pCost;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Economy, "国库查余额", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Actor), nameof(Actor.spendMoney))]
    static class Patch_SpendMoney
    {
        static bool Prefix(Actor __instance, int pCost)
        {
            if (!Safety.On(Sys.Economy)) return true;
            int taken;
            try
            {
                if (Treasury.PlotPayer != __instance || !__instance.isKing()) return true;
                taken = Treasury.Take(__instance.kingdom, pCost);
            }
            catch (Exception e) { Safety.Fail(Sys.Economy, "国库付钱", e); return true; }
            // 钱已经从国库扣了，记账出错也不再交给原版，免得国王再付一遍
            try
            {
                Ledger.Record(__instance.kingdom, Ledger.Flow.Plots, taken);
                Ledger.Log(__instance.kingdom, "vd_ledger_plot", "", -taken);
            }
            catch (Exception e) { Safety.Fail(Sys.Economy, "国库记账", e); }
            return false;
        }
    }
}
