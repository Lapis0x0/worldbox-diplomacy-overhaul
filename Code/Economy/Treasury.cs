using System;
using System.Collections.Generic;
using ai.behaviours;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Treasury
    {
        const string Key = "vd_treasury";
        const string KeyArrears = "vd_arrears";
        const string KeyDisarray = "vd_disarray";

        public static float KingShare => Tune.KingShare.Share;
        public static float PayPerWarrior => Tune.PayPerWarrior.Value;
        internal static float DesertShare => Tune.Arrears.On ? 0.5f : 0f;
        static float PenaltyMax => Tune.Arrears.On ? 0.25f : 0f;

        public static float ReserveYears => Tune.ReserveYears.Value;
        const int ReservePerCity = 10;
        const float WarReserve = 2f, ThreatReserve = 1.5f;
        const float ThreatRatio = 1.5f;

        public static int Reserve(Kingdom pKingdom) =>
            Reserve(pKingdom, !World.world.wars.hasWars(pKingdom) && GuardAI.StrongestNeighbor(pKingdom, out float power) != null && Threatened(pKingdom, power));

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

        // 贡赋小数部分按概率取整，保证小额单笔进账的长期期望准确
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

        const float TributeGain = 0.1f;
        const float TributeRiskWeight = 1f;
        const int LoyalOpinion = 50;
        static OpinionAsset _taxOpinion;

        // 按帧缓存各宗主的贡赋风险，避免议会同帧内多次为不同氏族重复计算全部附庸好感
        static readonly Dictionary<long, (int frame, float[] risk)> _tributeRisk = WorldCache.Map<long, (int, float[])>();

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

        static float TributeGainOf(Actor pVoice)
        {
            float gain = TributeGain * Parliament.Care(pVoice);
            if (pVoice == null || !pVoice.isAlive()) return gain;
            if (pVoice.hasTrait("evil") || pVoice.hasTrait("psychopath")) gain += 0.05f;
            foreach (string t in new[] { "honest", "peaceful", "pacifist" })
                if (pVoice.hasTrait(t)) gain -= 0.1f;
            return gain;
        }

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

        public static float Penalty(Actor pActor)
        {
            if (!Military.On || !pActor.isWarrior() || pActor.city == null) return 0f;
            return Guard.IsMember(pActor) ? Guard.Penalty(pActor.kingdom) : Penalty(pActor.city);
        }

        internal static int Due(BaseSystemData pData, string pKeyArrears, int pCost) => pCost + Arrears(pData, pKeyArrears);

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

        internal static void ClearArrears()
        {
            foreach (City city in World.world.cities)
            {
                if (city?.data == null) continue;
                city.data.removeInt(KeyArrears);
                city.data.removeFloat(KeyDisarray);
            }
        }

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

        public static bool RulerTakesShare(Kingdom pKingdom) => !Government.IsRepublic(pKingdom) || Government.IsMilitary(pKingdom);

        internal static Actor PlotPayer;

        internal static void PayTribute(Actor pActor, Actor pKing, float pTaxRate)
        {
            if (pActor.loot <= 0) return;
            City city = pActor.city;
            int loot = Mathf.RoundToInt(pActor.loot * Reforms.CityIncomeFactor(city));
            pTaxRate = Mathf.Clamp01(pTaxRate + Reforms.TributeShift(city));
            int tribute = (int)(loot * pTaxRate);
            int rest = loot - tribute;
            int toCity = (int)(rest * 0.5f);
            pActor.city.addResourcesToRandomStockpile("gold", toCity);
            pActor.addMoney(rest - toCity);
            float exact = tribute * Efficiency.Loss(pActor.kingdom) * Reforms.LossFactor(pActor.kingdom);
            int lost = (int)exact;
            if (Randy.randomChance(exact - lost)) lost++;
            int arrived = tribute - lost;
            int toKing = pKing != null && RulerTakesShare(pActor.kingdom) ? (int)(arrived * KingShare) : 0;
            if (toKing > 0) pKing.addLoot(toKing);
            // 分配完成后立即清空城主身上金币，防止后续记账异常导致重复上缴
            pActor.paidTax(pTaxRate, "fx_money_paid_tribute");
            // 国库收入加成计入上缴，使账簿收支平衡
            int bonus = Mathf.RoundToInt((arrived - toKing) * (Reforms.TreasuryFactor(pActor.kingdom) - 1f));
            Ledger.RecordTax(pActor.city, tribute + bonus);
            Ledger.Record(pActor.kingdom, Ledger.Flow.Lost, lost);
            Ledger.Record(pActor.kingdom, Ledger.Flow.King, toKing);
            Income(pActor.kingdom, arrived - toKing + bonus);
        }

        // 原版城主仅在随机决策且身处本城时才上缴，导致财政波动剧烈；每年发饷前强制归集一次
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

    [HarmonyPatch(typeof(BehActorGiveTax), "payTributeToKing")]
    static class Patch_PayTribute
    {
        static bool Prefix(Actor pActor, Actor pKing, float pTaxRate)
        {
            if (!Safety.On(Sys.Economy)) return true;
            try { Treasury.PayTribute(pActor, pKing, pTaxRate); }
            // 税款可能已完成分配，异常时不回退原版以防重复扣除
            catch (Exception e) { Safety.Fail(Sys.Economy, "上缴税款", e); }
            return false;
        }
    }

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
            // 国库已完成扣款，记账异常时不回退原版以防重复扣费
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
