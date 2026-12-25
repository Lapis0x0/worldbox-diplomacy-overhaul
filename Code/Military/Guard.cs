using System;
using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 禁军归国家所有：编队不绑定城市（存档城号为空），所属国存于 army._kingdom 并随存档保留。
    // 原版要求士兵挂靠城市，禁军的户籍城仅提供兵源与补给，不决定归属
    public static class Guard
    {
        const string FlagGuard = "vd_guard";
        const string KeyArrears = "vd_guard_arrears";
        const string KeyDisarray = "vd_guard_disarray";
        public static int GroupCap => Tune.GroupCap.Int;

        public static float RateOf(int pOption) => Tune.GuardRates[pOption].Share;

        public static float Rate(Kingdom pKingdom) => RateOf(Policies.Value(pKingdom, Policies.Army));

        public static bool Is(Army pArmy) => pArmy?.data != null && pArmy.data.hasFlag(FlagGuard);

        public static bool IsMember(Actor pActor) => Is(pActor?.army);

        // 该城编入禁军的基础比例：首都 100%（封建征召 50%），其余按兵制（普遍动员 100%）
        public static float CityRate(City pCity) => Reforms.GuardRate(pCity, pCity.isCapitalCity() ? 1f : Rate(pCity.kingdom));

        // 改革兵额修正已计入 getMaxWarriors（Reforms.ArmyMaxFactor），此处按两部分修正后的占比拆分
        public static int Quota(City pCity)
        {
            float r = CityRate(pCity);
            float g = r * Reforms.GuardQuotaFactor(pCity), l = (1f - r) * Reforms.LocalQuotaFactor(pCity);
            return g + l <= 0f ? 0 : Mathf.RoundToInt(pCity.getMaxWarriors() * g / (g + l));
        }

        static List<Actor> Warriors(City pCity) =>
            pCity._professions_dict.TryGetValue(UnitProfession.Warrior, out List<Actor> list) ? list : null;

        public static int CountMembers(City pCity)
        {
            List<Actor> list = Warriors(pCity);
            if (list == null) return 0;
            int n = 0;
            foreach (Actor a in list)
                if (IsMember(a)) n++;
            return n;
        }

        public static int CountLocal(City pCity) => pCity.countWarriors() - CountMembers(pCity);

        public static int Arrears(Kingdom pKingdom) => Treasury.Arrears(pKingdom.data, KeyArrears);

        public static bool Unpaid(Kingdom pKingdom) => Arrears(pKingdom) > 0;

        public static float Disarray(Kingdom pKingdom) => Treasury.Disarray(pKingdom?.data, KeyDisarray);

        public static float Penalty(Kingdom pKingdom) => Treasury.PenaltyOf(Disarray(pKingdom));

        internal static void Repay(Kingdom pKingdom, int pAmount)
        {
            if (pAmount > 0) SetArrears(pKingdom, Arrears(pKingdom) - pAmount);
        }

        internal static void SetArrears(Kingdom pKingdom, int pArrears)
        {
            bool wasUnpaid = Unpaid(pKingdom);
            int arrears = Mathf.Max(0, pArrears);
            float cost = Mathf.Max(1f, KingdomMembers(pKingdom) * Treasury.PayPerWarrior);
            if (arrears > 0)
            {
                pKingdom.data.set(KeyArrears, arrears);
                pKingdom.data.set(KeyDisarray, arrears / (arrears + cost));
            }
            else
            {
                pKingdom.data.removeInt(KeyArrears);
                pKingdom.data.removeFloat(KeyDisarray);
            }
            Ledger.GuardPayChanged(pKingdom, wasUnpaid, Unpaid(pKingdom));
            foreach (Actor a in Members(pKingdom)) a.setStatsDirty();
        }

        // 全国名册：遍历该国全部禁军编队
        internal static List<Actor> Members(Kingdom pKingdom)
        {
            var list = new List<Actor>();
            foreach (Army army in World.world.armies)
            {
                if (!Is(army) || Orders.KingdomOf(army) != pKingdom) continue;
                foreach (Actor a in army.units)
                    if (a.isAlive() && a.army == army && a.isWarrior()) list.Add(a);
            }
            return list;
        }

        // 征兵热点路径读取：各国人数一次遍历军队得出，与总名额均缓存 60 帧
        const int CountFrames = 60;
        static readonly Dictionary<long, int> _members = WorldCache.Map<long, int>();
        static readonly Dictionary<long, (int frame, int quota)> _quotas = WorldCache.Map<long, (int, int)>();
        static int _countedAt = -1;

        static Guard() => WorldCache.OnClear(() => _countedAt = -1);

        internal static int KingdomMembers(Kingdom pKingdom)
        {
            int frame = Time.frameCount;
            if (_countedAt < 0 || frame - _countedAt >= CountFrames)
            {
                _countedAt = frame;
                _members.Clear();
                foreach (Army army in World.world.armies)
                {
                    Kingdom k = Is(army) ? Orders.KingdomOf(army) : null;
                    if (k == null) continue;
                    _members.TryGetValue(k.id, out int n);
                    _members[k.id] = n + army.countUnits();
                }
            }
            return _members.TryGetValue(pKingdom.id, out int count) ? count : 0;
        }

        const float SpendYears = 10f, RefillYears = 3f;
        const int CutMinYears = 3;
        const float CutSlack = 1.1f, CutShare = 0.5f;

        // 供养规模为 年饷 = 常年收入 + (存款 − 年饷 × 储备年数) ÷ 年数 的解：富余分 SpendYears 年花用，
        // 不足分 RefillYears 年补足，两段在年饷等于常年收入处相接。尚无收入记录时只按存款
        internal static int Affordable(Kingdom pKingdom)
        {
            float gold = Treasury.Get(pKingdom), pay = Treasury.PayPerWarrior, reserve = Treasury.ReserveYears;
            float income = Ledger.AverageNet(pKingdom), years = gold < income * reserve ? RefillYears : SpendYears;
            float budget = Ledger.IncomeYears(pKingdom) == 0 ? gold / reserve : (income * years + gold) / (years + reserve);
            return Mathf.FloorToInt(Mathf.Min(budget * Discipline(pKingdom) / pay, 1e6f));
        }

        // 和平时期裁撤超出供养规模的禁军；战时不裁
        static int Excess(Kingdom pKingdom, int pMembers)
        {
            if (Ledger.IncomeYears(pKingdom) < CutMinYears || World.world.wars.hasWars(pKingdom)) return 0;
            int afford = Affordable(pKingdom);
            return pMembers <= afford * CutSlack ? 0 : Mathf.CeilToInt((pMembers - afford) * CutShare);
        }

        internal static int TotalQuota(Kingdom pKingdom)
        {
            int frame = Time.frameCount;
            if (_quotas.TryGetValue(pKingdom.id, out var c) && frame - c.frame < CountFrames) return c.quota;
            int n = 0;
            foreach (City city in pKingdom.getCities()) n += Quota(city);
            _quotas[pKingdom.id] = (frame, n);
            return n;
        }

        const float LaxPerMandate = 0.02f;

        public static float Discipline(Kingdom pKingdom)
        {
            CyclePhase phase = Cycle.Get(pKingdom);
            if (phase != CyclePhase.Decline && phase != CyclePhase.Collapse) return 1f;
            return 1f + Mathf.Max(0f, 50f - Cycle.Mandate(pKingdom)) * LaxPerMandate;
        }

        internal static bool WantsMember(City pCity)
        {
            Kingdom k = pCity.kingdom;
            if (k == null || Unpaid(k) || CountMembers(pCity) >= Quota(pCity)) return false;
            int members = KingdomMembers(k);
            return members < TotalQuota(k) && Affordable(k) >= members + 1;
        }

        static bool WantsLocal(City pCity)
        {
            if (Treasury.Unpaid(pCity)) return false;
            int local = CountLocal(pCity);
            if (local >= pCity.getMaxWarriors() - Quota(pCity)) return false;
            return pCity.getResourcesAmount("gold") >= (local + 1) * Treasury.PayPerWarrior;
        }

        internal static bool LocalOverLimit(City pCity) => CountLocal(pCity) > pCity.getMaxWarriors() - Quota(pCity);

        public static bool CanRecruit(City pCity) => WantsMember(pCity) || WantsLocal(pCity);

        internal static void OnMadeWarrior(City pCity, Actor pActor)
        {
            if (!WantsMember(pCity)) return;
            int members = KingdomMembers(pCity.kingdom);
            Enlist(pActor);
            _members[pCity.kingdom.id] = members + 1;
        }

        // 有老部队可补即不建新队：依次补入同大陆休整中、国内、境外的未满员编队，同级取最近。
        // 编制当场计入，士兵自行前往队长处
        internal static void Enlist(Actor pActor)
        {
            Kingdom kingdom = pActor.kingdom;
            Army best = null;
            int bestRank = int.MaxValue;
            float bestDist = float.MaxValue;
            foreach (Army army in World.world.armies)
            {
                if (!Is(army) || Orders.KingdomOf(army) != kingdom) continue;
                int count = army.countUnits();
                if (count == 0 || count >= GroupCap || !GuardAI.TakesRecruits(army)) continue;
                Actor captain = army.getCaptain();
                if (captain == null || captain.isRekt() || captain.is_inside_boat) continue;
                if (!captain.current_tile.isSameIsland(pActor.current_tile)) continue;
                int rank = GuardAI.Resting(army) ? 0 : captain.current_tile.zone_city?.kingdom == kingdom ? 1 : 2;
                float d = Toolbox.SquaredDistVec2Float(captain.current_position, pActor.current_position);
                if (rank > bestRank || (rank == bestRank && d >= bestDist)) continue;
                best = army;
                bestRank = rank;
                bestDist = d;
            }
            if (best != null) Join(pActor, best);
            else NewGroup(pActor);
        }

        static void NewGroup(Actor pActor)
        {
            Army army = World.world.armies.newObject();
            army.createArmy(pActor, pActor.city);
            army.clearCity();
            army.data.addFlag(FlagGuard);
            Join(pActor, army);
            Name(army);
        }

        internal static void Name(Army pArmy)
        {
            Kingdom kingdom = Orders.KingdomOf(pArmy);
            if (kingdom == null) return;
            string template = LM.Get("vd_guard_army").Replace("$kingdom$", kingdom.name);
            string prefix = template.Substring(0, template.IndexOf("$num$"));
            if (pArmy.name != null && pArmy.name.StartsWith(prefix)) return;
            var used = new HashSet<string>();
            foreach (Army other in World.world.armies)
                if (other != pArmy && Is(other) && Orders.KingdomOf(other) == kingdom) used.Add(other.name);
            for (int n = 1; ; n++)
            {
                string name = template.Replace("$num$", n.ToRoman());
                if (used.Contains(name)) continue;
                pArmy.setName(name);
                return;
            }
        }

        internal static void Merge(Army pFrom, Army pInto)
        {
            foreach (Actor a in new List<Actor>(pFrom.units))
                if (a.army == pFrom) Move(a, pInto);
        }

        static void Move(Actor pActor, Army pInto)
        {
            Remove(pActor);
            Join(pActor, pInto);
        }

        // 原版 setArmy 只置脏，军队名单待下次整理才重建；入队与离队时同步名单，使同帧内的 countUnits 正确
        static void Join(Actor pActor, Army pInto)
        {
            pActor.setArmy(pInto);
            pInto.units.Add(pActor);
        }

        internal static void Remove(Actor pActor)
        {
            pActor.army?.units.Remove(pActor);
            pActor.removeFromArmy();
        }

        internal const string KeyTask = "vd_army_task";
        internal const int TaskNone = 0, TaskPlayer = 5;

        public static void OnPlayerOrder(Army pArmy) => pArmy?.data?.set(KeyTask, TaskPlayer);

        public static void OnPlayerRelease(Army pArmy) => pArmy?.data?.set(KeyTask, TaskNone);

        internal static void Tick()
        {
            foreach (Army army in new List<Army>(World.world.armies))
            {
                if (!Is(army) || army.isRekt()) continue;
                Kingdom kingdom = Orders.KingdomOf(army);
                if (kingdom == null || !kingdom.isAlive())
                {
                    Dissolve(army);
                    continue;
                }
                if (army.countUnits() == 0) continue;
                Orders.Apply(army);
            }
        }

        internal static void Rebalance()
        {
            if (!Military.On) return;
            Reconcile();
            _countedAt = -1;
            _quotas.Clear();
            var surplus = new List<Actor>();
            var lacking = new List<(City city, int need)>();
            foreach (Kingdom kingdom in World.world.kingdoms)
            {
                if (!kingdom.isAlive() || !kingdom.isCiv()) continue;
                surplus.Clear();
                lacking.Clear();
                int room = Unpaid(kingdom) ? 0 : Mathf.Min(Affordable(kingdom), TotalQuota(kingdom)) - KingdomMembers(kingdom);
                foreach (City city in kingdom.getCities())
                {
                    List<Actor> warriors = Warriors(city);
                    // 读档初期城市兵额尚未计算（为 0），跳过本轮调配
                    int max = city.getMaxWarriors();
                    if (warriors == null || max == 0) continue;
                    int quota = Quota(city), members = CountMembers(city), extra = members - quota;
                    if (extra < 0) lacking.Add((city, -extra));
                    if (extra <= 0) continue;
                    int released = Release(warriors, Mathf.Min(extra, max - quota - CountLocal(city)), kingdom);
                    room += released;
                    extra -= released;
                    foreach (Actor a in warriors)
                    {
                        if (extra <= 0) break;
                        if (!IsMember(a)) continue;
                        surplus.Add(a);
                        extra--;
                    }
                }
                // 名额未满的城市先接收他城超编者的户籍，再自本城地方兵抽调
                int next = 0;
                foreach (var (city, need) in lacking)
                {
                    int left = need;
                    for (; left > 0 && next < surplus.Count; left--) surplus[next++].joinCity(city);
                    if (left > 0 && room > 0) room -= Draft(Warriors(city), Mathf.Min(left, room));
                }
            }
        }

        // 士兵个人改换国籍（如随配偶迁居）后不得留在原国编队
        static void Reconcile()
        {
            foreach (Army army in World.world.armies)
            {
                if (!Is(army)) continue;
                Kingdom kingdom = Orders.KingdomOf(army);
                if (kingdom == null) continue;
                for (int i = army.units.Count - 1; i >= 0; i--)
                {
                    Actor a = army.units[i];
                    if (a.isAlive() && a.army == army && (a.kingdom != kingdom || !a.isWarrior())) Leave(a);
                }
            }
        }

        static bool AtHome(Actor pActor) =>
            !pActor.isInsideSomething() && !pActor.isFighting() && pActor.current_tile?.zone_city?.kingdom == pActor.kingdom;

        static int Release(List<Actor> pWarriors, int pCount, Kingdom pKingdom)
        {
            int done = 0;
            foreach (Actor a in pWarriors)
            {
                if (done >= pCount) break;
                if (!IsMember(a) || a.is_army_captain || a.kingdom != pKingdom || !AtHome(a)) continue;
                Leave(a);
                done++;
            }
            return done;
        }

        static int Draft(List<Actor> pWarriors, int pCount)
        {
            int done = 0;
            foreach (Actor a in pWarriors)
            {
                if (done >= pCount) break;
                if (IsMember(a) || a.is_army_captain || !a.isAlive() || !AtHome(a)) continue;
                if (a.hasArmy()) Leave(a);
                Enlist(a);
                done++;
            }
            return done;
        }

        // 整国并入期间逐城转移，禁军随国并入而不逐城迁移户籍
        static Kingdom _merging;

        internal static void MergeKingdom(Kingdom pFrom, Kingdom pTo, Action pTransfer)
        {
            _merging = pFrom;
            try { pTransfer(); }
            finally { _merging = null; }
            if (Military.On && Safety.On(Sys.Military)) HandOver(pFrom, pTo);
        }

        // 城市易主或毁灭前将当地禁军的户籍迁往本国其他城市，使其不随城转移；本国已无其他城市时返回 false。
        // 原版随后按 city.units 与士兵名单批量改换国籍或解除武装，两份名单须同步移除
        internal static bool Evacuate(City pCity, Actor pExcept = null)
        {
            Kingdom kingdom = pCity.kingdom;
            if (!Military.On || !kingdom.IsRealm() || kingdom == _merging) return true;
            City refuge = Refuge(kingdom, pCity);
            if (refuge == null) return false;
            bool moved = false;
            foreach (Actor a in new List<Actor>(pCity.units))
            {
                if (a == pExcept || !a.isAlive() || a.city != pCity || !a.isWarrior() || !IsMember(a)) continue;
                a.joinCity(refuge);
                moved = true;
            }
            if (!moved) return true;
            pCity.units.RemoveAll(a => a.city != pCity);
            Warriors(pCity)?.RemoveAll(a => a.city != pCity);
            return true;
        }

        static City Refuge(Kingdom pKingdom, City pLost)
        {
            City capital = pKingdom.capital;
            if (capital != null && capital != pLost && !capital.isRekt() && capital.kingdom == pKingdom) return capital;
            City best = null;
            foreach (City city in pKingdom.getCities())
                if (city != pLost && !city.isRekt() && city.kingdom == pKingdom && (best == null || city.buildings.Count > best.buildings.Count)) best = city;
            return best;
        }

        // 原国失去最后一座城且未被攻占：禁军整编转入新国
        internal static void HandOver(Kingdom pFrom, Kingdom pTo)
        {
            if (pTo.isRekt() || !pTo.isCiv() || pFrom == pTo) return;
            foreach (Army army in new List<Army>(World.world.armies))
            {
                if (!Is(army) || army._kingdom != pFrom) continue;
                Orders.Clear(army);
                army.data.removeInt(KeyTask);
                army._kingdom = pTo;
                army.updateColor(pTo.getColor());
                Name(army);
            }
        }

        // 最后一座城被攻占，国家随之灭亡
        internal static void DisbandIn(City pCity)
        {
            foreach (Actor a in new List<Actor>(pCity.units))
                if (a.isAlive() && a.city == pCity && IsMember(a)) a.stopBeingWarrior();
        }

        // 原版复用已销毁的王国实例，编队须在移除时解散，否则会归入后来的国家
        internal static void OnKingdomRemoved(Kingdom pKingdom)
        {
            foreach (Army army in new List<Army>(World.world.armies))
                if (Is(army) && army._kingdom == pKingdom) Dissolve(army);
        }

        static void Dissolve(Army pArmy)
        {
            pArmy.disband();
            pArmy._kingdom = null;
        }

        // 离队须立即取消行为任务，防止队长进攻任务继续访问已置空的 army 引发空引用
        static void Leave(Actor pActor)
        {
            Remove(pActor);
            pActor.cancelAllBeh();
        }

        // 关闭军队大修后读入仍含禁军的存档
        internal static void DisbandLeftover()
        {
            foreach (Army army in World.world.armies)
                if (Is(army) && army.countUnits() > 0)
                {
                    DisbandAll();
                    return;
                }
        }

        internal static void DisbandAll()
        {
            foreach (Army army in new List<Army>(World.world.armies))
            {
                if (!Is(army)) continue;
                // 原版 disband 按军队名单逐人退役，此前不得先行离队
                foreach (Actor a in army.units) a.cancelAllBeh();
                army.disband();
            }
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive()) continue;
                k.data.removeInt(KeyArrears);
                k.data.removeFloat(KeyDisarray);
            }
            _countedAt = -1;
        }

        internal static void Pay(Kingdom pKingdom)
        {
            List<Actor> members = Members(pKingdom);
            int cost = Mathf.RoundToInt(members.Count * Treasury.PayPerWarrior);
            int due = Treasury.Due(pKingdom.data, KeyArrears, cost);
            int paid = Treasury.Take(pKingdom, due);
            Ledger.Record(pKingdom, Ledger.Flow.Guard, paid);
            bool wasUnpaid = Unpaid(pKingdom);
            int disband = Treasury.Settle(pKingdom.data, KeyArrears, KeyDisarray, cost, due, paid, members.Count, out bool changed);
            int cut = Excess(pKingdom, members.Count);
            int left = 0;
            foreach (Actor a in members)
            {
                if (!a.isAlive()) continue;
                if (!a.is_army_captain && (left < disband || (left < cut && AtHome(a))))
                {
                    a.stopBeingWarrior();
                    left++;
                }
                else if (changed) a.setStatsDirty();
            }
            Treasury.WriteOff(pKingdom.data, KeyArrears, KeyDisarray, left, members.Count);
            Ledger.GuardPayChanged(pKingdom, wasUnpaid, Unpaid(pKingdom));
            Mutiny.TryUnpaid(pKingdom);
        }

        internal static void Discharge(Kingdom pKingdom, List<Actor> pUnits)
        {
            int guards = 0, guardCount = Members(pKingdom).Count;
            var locals = new Dictionary<City, int>();
            foreach (Actor a in pUnits)
            {
                if (a == null || !a.isAlive() || !a.isWarrior()) continue;
                if (IsMember(a)) guards++;
                else if (a.city != null && a.city.kingdom == pKingdom) locals[a.city] = locals.TryGetValue(a.city, out int n) ? n + 1 : 1;
            }
            var counts = new Dictionary<City, int>();
            foreach (City city in locals.Keys) counts[city] = CountLocal(city);
            foreach (Actor a in pUnits)
            {
                if (a == null || !a.isAlive() || !a.isWarrior()) continue;
                a.stopBeingWarrior();
            }
            bool wasUnpaid = Unpaid(pKingdom);
            Treasury.WriteOff(pKingdom.data, KeyArrears, KeyDisarray, guards, guardCount);
            Ledger.GuardPayChanged(pKingdom, wasUnpaid, Unpaid(pKingdom));
            foreach (var p in locals) Treasury.WriteOff(p.Key, p.Value, counts[p.Key]);
        }
    }

    [HarmonyPatch(typeof(ai.behaviours.CityBehCheckArmy), nameof(ai.behaviours.CityBehCheckArmy.execute))]
    static class Patch_LocalArmy
    {
        static bool Prefix(City pCity, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                __result = ai.behaviours.BehResult.Continue;
                pCity.checkArmyExistence();
                if (pCity.hasArmy()) return false;
                var locals = new List<Actor>();
                if (pCity._professions_dict.TryGetValue(UnitProfession.Warrior, out List<Actor> warriors))
                    foreach (Actor a in warriors)
                        if (!Guard.IsMember(a)) locals.Add(a);
                if (locals.Count > 0) World.world.armies.newArmy(locals.GetRandom(), pCity);
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "地方军队长", e); return true; }
        }
    }

    // 原版征兵要求城市金币 > 10；禁军由国库发饷，名额未满时绕过该项限制
    [HarmonyPatch(typeof(City), nameof(City.setCitizenJob))]
    static class Patch_GuardRecruit
    {
        static bool Prefix(City __instance, Actor pActor)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On || __instance.getResourcesAmount("gold") > 10 || __instance.isGettingCaptured() || __instance._timer_warrior > 0f) return true;
                if (!pActor.isProfession(UnitProfession.Unit) || !__instance.hasEnoughFoodForArmy() || !Guard.WantsMember(__instance)) return true;
                return !__instance.tryToMakeWarrior(pActor);
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "禁军征兵", e); return true; }
        }
    }

    // 原版按全城士兵数裁汰超额者。禁军去留由国库决定；户籍迁入的禁军不得挤占本城地方兵的名额
    [HarmonyPatch(typeof(City), nameof(City.checkIfWarriorStillOk))]
    static class Patch_WarriorLimit
    {
        static bool Prefix(City __instance, Actor pActor, ref bool __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On || (!Guard.IsMember(pActor) && Guard.LocalOverLimit(__instance))) return true;
                __result = true;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "士兵超额", e); return true; }
        }
    }

    // 攻占时原版先解除全城士兵武装再转移城市
    [HarmonyPatch(typeof(City), "removeSoldiers")]
    static class Patch_CapturedGuards
    {
        static void Prefix(City __instance)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (!Guard.Evacuate(__instance)) Guard.DisbandIn(__instance);
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "城市失守·禁军", e); }
        }
    }

    [HarmonyPatch(typeof(City), nameof(City.destroyCity))]
    static class Patch_DestroyedGuards
    {
        static void Prefix(City __instance)
        {
            if (!Safety.On(Sys.Military)) return;
            try { Guard.Evacuate(__instance); }
            catch (Exception e) { Safety.Fail(Sys.Military, "城市毁灭·禁军", e); }
        }
    }

    // CityBehCheckDestruction 焚城时先调用本方法，再令全城居民解甲离城
    [HarmonyPatch(typeof(Kingdom), nameof(Kingdom.decreaseHappinessFromRazedCity))]
    static class Patch_RazedGuards
    {
        static void Prefix(City pCity)
        {
            if (!Safety.On(Sys.Military)) return;
            try { Guard.Evacuate(pCity); }
            catch (Exception e) { Safety.Fail(Sys.Military, "焚城·禁军", e); }
        }
    }

    [HarmonyPatch(typeof(City), nameof(City.makeWarrior))]
    static class Patch_MakeWarrior
    {
        static void Postfix(City __instance, Actor pActor)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (Military.On) Guard.OnMadeWarrior(__instance, pActor);
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "新兵分编", e); }
        }
    }

    [HarmonyPatch(typeof(Army), "generateName")]
    static class Patch_GuardName
    {
        static bool Prefix(Army __instance)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Guard.Is(__instance) || __instance.data.custom_name) return true;
                Guard.Name(__instance);
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "禁军改名", e); return true; }
        }
    }

    // 原版 Army.save 在无城时读取 _kingdom；王国灭亡后该引用已失效，须先置空防止存档报错
    [HarmonyPatch(typeof(Army), nameof(Army.save))]
    static class Patch_GuardSave
    {
        static void Prefix(Army __instance)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (__instance._city == null && __instance._kingdom != null && __instance._kingdom.isRekt()) __instance._kingdom = null;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "禁军存档", e); }
        }
    }

    [HarmonyPatch(typeof(ArmyManager), nameof(ArmyManager.update))]
    static class Patch_GuardTick
    {
        static double _last = -1;

        static void Postfix()
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (!Clock.Due(ref _last, 1.0)) return;
                if (Military.On) Guard.Tick();
                else Guard.DisbandLeftover();
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "禁军调度", e); }
        }
    }
}
