using System;
using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 禁军编队不绑定城市（存档城号为空），读档后不会回挂至原版城市军队
    public static class Guard
    {
        const string FlagGuard = "vd_guard";
        const string FlagMember = "vd_guard_member";
        const string KeyTarget = "vd_guard_target";
        const string KeyArrears = "vd_guard_arrears";
        const string KeyDisarray = "vd_guard_disarray";
        public static int GroupCap => Tune.GroupCap.Int;

        public static float RateOf(int pOption) => Tune.GuardRates[pOption].Share;

        public static float Rate(Kingdom pKingdom) => RateOf(Policies.Value(pKingdom, Policies.Army));

        public static bool Is(Army pArmy) => pArmy?.data != null && pArmy.data.hasFlag(FlagGuard);

        public static bool IsMember(Actor pActor) => pActor?.data != null && pActor.data.hasFlag(FlagMember);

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
            foreach (City city in pKingdom.getCities())
            {
                List<Actor> warriors = Warriors(city);
                if (warriors == null) continue;
                foreach (Actor a in warriors)
                    if (IsMember(a)) a.setStatsDirty();
            }
        }

        // 按 60 帧缓存全国禁军总数，避免征兵热点路径频繁遍历全城
        static readonly Dictionary<long, (int frame, int count)> _members = WorldCache.Map<long, (int, int)>();

        internal static int KingdomMembers(Kingdom pKingdom)
        {
            int frame = Time.frameCount;
            if (_members.TryGetValue(pKingdom.id, out var c) && frame - c.frame < 60 && frame >= c.frame) return c.count;
            int n = 0;
            foreach (City city in pKingdom.getCities()) n += CountMembers(city);
            _members[pKingdom.id] = (frame, n);
            return n;
        }

        internal static int Affordable(Kingdom pKingdom) =>
            Mathf.FloorToInt(Treasury.Get(pKingdom) * Discipline(pKingdom) / (Treasury.PayPerWarrior * Treasury.ReserveYears));

        internal static int TotalQuota(Kingdom pKingdom)
        {
            int n = 0;
            foreach (City city in pKingdom.getCities()) n += Quota(city);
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
            return Affordable(k) >= KingdomMembers(k) + 1;
        }

        static bool WantsLocal(City pCity)
        {
            if (Treasury.Unpaid(pCity)) return false;
            int local = CountLocal(pCity);
            if (local >= pCity.getMaxWarriors() - Quota(pCity)) return false;
            return pCity.getResourcesAmount("gold") >= (local + 1) * Treasury.PayPerWarrior;
        }

        public static bool CanRecruit(City pCity) => WantsMember(pCity) || WantsLocal(pCity);

        internal static void OnMadeWarrior(City pCity, Actor pActor)
        {
            if (WantsMember(pCity))
            {
                pActor.data.addFlag(FlagMember);
                _members.Remove(pCity.kingdom.id);
            }
            else pActor.data.removeFlag(FlagMember);
        }

        // 仅持久化目标城市 ID，落点区块于读档后按需重选
        static readonly Dictionary<long, (long city, TileZone zone)> _targets = WorldCache.Map<long, (long, TileZone)>();

        static TileZone PickZone(City pCity) =>
            pCity.buildings.Count > 0 ? pCity.buildings.GetRandom().current_tile.zone
            : pCity.zones.Count > 0 ? pCity.zones.GetRandom() : null;

        public static City Target(Army pArmy)
        {
            pArmy.data.get(KeyTarget, out long id, -1L);
            City city = id < 0 ? null : World.world.cities.get(id);
            return city.isRekt() ? null : city;
        }

        static City Target(Army pArmy, out TileZone pZone)
        {
            pZone = null;
            City city = Target(pArmy);
            if (city == null) return null;
            if (_targets.TryGetValue(pArmy.id, out var t) && t.city == city.id && t.zone != null) pZone = t.zone;
            else
            {
                pZone = PickZone(city);
                _targets[pArmy.id] = (city.id, pZone);
            }
            return city;
        }

        public static TileZone Zone(Army pArmy)
        {
            Target(pArmy, out TileZone zone);
            return zone;
        }

        public static void SetTarget(Army pArmy, City pCity, TileZone pZone)
        {
            if (pCity == null)
            {
                pArmy.data.removeLong(KeyTarget);
                _targets.Remove(pArmy.id);
                return;
            }
            pArmy.data.set(KeyTarget, pCity.id);
            _targets[pArmy.id] = (pCity.id, pZone);
        }

        // 原版军队 AI 读取户籍城进攻目标；禁军士兵执行 AI 期间临时替换户籍城目标并立即还原
        public struct Swap
        {
            public City city;
            public City target;
            public TileZone zone;
        }

        internal static Actor Acting;

        public static Swap Enter(Actor pActor)
        {
            Army army = pActor.army;
            if (army == null || !Is(army)) return default;
            City city = pActor.city;
            if (city == null) return default;
            var swap = new Swap { city = city, target = city.target_attack_city, zone = city.target_attack_zone };
            // 原版以 target_attack_zone 判空并据此读取目标城市，两字段须保持同步
            City target = Target(army, out TileZone zone);
            city.target_attack_city = zone == null ? null : target;
            city.target_attack_zone = zone;
            Acting = pActor;
            return swap;
        }

        public static void Exit(Swap pSwap)
        {
            if (pSwap.city == null) return;
            pSwap.city.target_attack_city = pSwap.target;
            pSwap.city.target_attack_zone = pSwap.zone;
            Acting = null;
        }

        internal static void Enlist(Actor pActor)
        {
            Kingdom kingdom = pActor.kingdom;
            Army best = null;
            float bestDist = float.MaxValue;
            foreach (Army army in World.world.armies)
            {
                if (!Is(army) || Orders.KingdomOf(army) != kingdom || army.countUnits() == 0 || army.countUnits() >= GroupCap) continue;
                Actor captain = army.getCaptain();
                if (captain == null || captain.isRekt() || captain.isInsideSomething()) continue;
                if (!captain.current_tile.isSameIsland(pActor.current_tile)) continue;
                if (captain.current_tile.zone_city?.kingdom != kingdom) continue;
                float d = Toolbox.SquaredDistVec2Float(captain.current_position, pActor.current_position);
                if (d >= bestDist) continue;
                best = army;
                bestDist = d;
            }
            if (best != null) pActor.setArmy(best);
            else NewGroup(pActor);
        }

        static void NewGroup(Actor pActor)
        {
            Army army = World.world.armies.newObject();
            army.createArmy(pActor, pActor.city);
            army.clearCity();
            army.data.addFlag(FlagGuard);
            pActor.setArmy(army);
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

        internal static void Transfer(Army pFrom, Army pInto, int pCount)
        {
            Actor captain = pFrom.getCaptain();
            foreach (Actor a in new List<Actor>(pFrom.units))
            {
                if (pCount <= 0) break;
                if (a == captain || a.isRekt() || a.army != pFrom) continue;
                Move(a, pInto);
                pCount--;
            }
        }

        // 原版 setArmy 只置脏，军队名单待下次整理才重建；调动时同步名单，使同一调用内的 countUnits 正确
        static void Move(Actor pActor, Army pInto)
        {
            Remove(pActor);
            pActor.setArmy(pInto);
            pInto.units.Add(pActor);
        }

        static void Remove(Actor pActor)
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
            var foes = new Dictionary<Kingdom, List<Kingdom>>();
            foreach (Army army in new List<Army>(World.world.armies))
            {
                if (!Is(army) || army.isRekt()) continue;
                Kingdom kingdom = Orders.KingdomOf(army);
                if (kingdom == null || !kingdom.isAlive())
                {
                    army.disband();
                    army._kingdom = null;
                    continue;
                }
                if (army.countUnits() == 0) continue;
                if (Orders.HasStation(army)) Orders.KeepStation(army, foes);
                else
                {
                    City target = Target(army);
                    if (target != null && (target.kingdom == null || !target.kingdom.isAlive() || !target.kingdom.isEnemy(kingdom))) SetTarget(army, null, null);
                }
                Orders.CheckForced(army);
                army.data.get(KeyTask, out int task, TaskNone);
                if (task == TaskPlayer && !Orders.IsForced(army) && !Orders.HasStation(army)) army.data.set(KeyTask, TaskNone);
            }
        }

        internal static void Rebalance()
        {
            if (!Military.On) return;
            foreach (Kingdom kingdom in World.world.kingdoms)
            {
                if (!kingdom.isAlive() || !kingdom.isCiv()) continue;
                int room = Unpaid(kingdom) ? 0 : Affordable(kingdom) - KingdomMembers(kingdom);
                foreach (City city in kingdom.getCities())
                {
                    List<Actor> warriors = Warriors(city);
                    // 读档初期城市兵额尚未计算（为 0），跳过本轮调配
                    if (warriors == null || warriors.Count == 0 || city.getMaxWarriors() == 0) continue;
                    int diff = CountMembers(city) - Quota(city);
                    if (diff > 0) room += Release(warriors, diff, kingdom);
                    else if (diff < 0 && room > 0) room -= Draft(warriors, Mathf.Min(-diff, room), kingdom);
                }
            }
        }

        static bool AtHome(Actor pActor, Kingdom pKingdom) =>
            !pActor.isInsideSomething() && !pActor.isFighting() && pActor.current_tile?.zone_city?.kingdom == pKingdom;

        static int Release(List<Actor> pWarriors, int pCount, Kingdom pKingdom)
        {
            int done = 0;
            foreach (Actor a in new List<Actor>(pWarriors))
            {
                if (done >= pCount) break;
                if (!IsMember(a) || a.is_army_captain) continue;
                if (a.hasArmy() && !AtHome(a, pKingdom)) continue;
                a.data.removeFlag(FlagMember);
                if (Is(a.army)) Leave(a);
                done++;
            }
            return done;
        }

        static int Draft(List<Actor> pWarriors, int pCount, Kingdom pKingdom)
        {
            int done = 0;
            foreach (Actor a in new List<Actor>(pWarriors))
            {
                if (done >= pCount) break;
                if (IsMember(a) || a.is_army_captain || !AtHome(a, pKingdom)) continue;
                a.data.addFlag(FlagMember);
                if (a.hasArmy()) Leave(a);
                done++;
            }
            return done;
        }

        internal static void OnCityChanged(City pCity, bool pCaptured)
        {
            List<Actor> warriors = Warriors(pCity);
            if (warriors == null) return;
            foreach (Actor a in new List<Actor>(warriors))
            {
                if (!IsMember(a)) continue;
                a.data.removeFlag(FlagMember);
                if (pCaptured) a.stopBeingWarrior();
                else if (Is(a.army)) Leave(a);
            }
        }

        // 离队须立即取消行为任务，防止队长进攻任务继续访问已置空的 army 引发空引用
        static void Leave(Actor pActor)
        {
            Remove(pActor);
            pActor.cancelAllBeh();
        }

        internal static void DisbandAll()
        {
            foreach (Army army in new List<Army>(World.world.armies))
            {
                if (!Is(army)) continue;
                foreach (Actor a in new List<Actor>(army.units)) Leave(a);
                army.disband();
            }
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive()) continue;
                k.data.removeInt(KeyArrears);
                k.data.removeFloat(KeyDisarray);
                foreach (City city in k.getCities())
                {
                    List<Actor> warriors = Warriors(city);
                    if (warriors == null) continue;
                    foreach (Actor a in warriors) a.data.removeFlag(FlagMember);
                }
            }
            _targets.Clear();
            _members.Clear();
            Acting = null;
        }

        internal static void Pay(Kingdom pKingdom)
        {
            var members = new List<Actor>();
            foreach (City city in pKingdom.getCities())
            {
                List<Actor> warriors = Warriors(city);
                if (warriors == null) continue;
                foreach (Actor a in warriors)
                    if (IsMember(a)) members.Add(a);
            }
            int cost = Mathf.RoundToInt(members.Count * Treasury.PayPerWarrior);
            int due = Treasury.Due(pKingdom.data, KeyArrears, cost);
            int paid = Treasury.Take(pKingdom, due);
            Ledger.Record(pKingdom, Ledger.Flow.Guard, paid);
            bool wasUnpaid = Unpaid(pKingdom);
            int disband = Treasury.Settle(pKingdom.data, KeyArrears, KeyDisarray, cost, due, paid, members.Count, out bool changed);
            int left = 0;
            foreach (Actor a in members)
            {
                if (!a.isAlive()) continue;
                if (left < disband && !a.is_army_captain)
                {
                    a.data.removeFlag(FlagMember);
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
            int guards = 0, guardCount = 0;
            var locals = new Dictionary<City, int>();
            foreach (City city in pKingdom.getCities()) guardCount += CountMembers(city);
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
                a.data.removeFlag(FlagMember);
                a.stopBeingWarrior();
            }
            bool wasUnpaid = Unpaid(pKingdom);
            Treasury.WriteOff(pKingdom.data, KeyArrears, KeyDisarray, guards, guardCount);
            Ledger.GuardPayChanged(pKingdom, wasUnpaid, Unpaid(pKingdom));
            foreach (var p in locals) Treasury.WriteOff(p.Key, p.Value, counts[p.Key]);
        }
    }

    // 挂钩 BatchActors 批处理循环以降低每帧调用开销，并逐单位隔离异常避免波及同批单位
    [HarmonyPatch(typeof(BatchActors), nameof(BatchActors.b4_checkTaskVerifier))]
    static class Patch_GuardVerifier
    {
        static bool Prefix(BatchActors __instance)
        {
            if (!__instance.check(__instance._cur_container) || World.world.isPaused()) return false;
            Actor[] array = __instance._array;
            int count = __instance._count;
            float elapsed = __instance._elapsed;
            for (int i = 0; i < count; i++)
            {
                Actor a = array[i];
                try
                {
                    // 已完成更新或跳过行为的单位在原版方法内无操作，无需替换户籍城目标
                    if (a.army == null || a._update_done || a._beh_skip || !Guard.Is(a.army))
                    {
                        a.b4_checkTaskVerifier(elapsed);
                        continue;
                    }
                    Guard.Swap swap = Guard.Enter(a);
                    try { a.b4_checkTaskVerifier(elapsed); }
                    finally { Guard.Exit(swap); }
                }
                catch (System.Exception e) { Isolation.ActorFailed(a, "b4_checkTaskVerifier", e); }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(BatchActors), nameof(BatchActors.b6_0_updateDecision))]
    static class Patch_GuardDecision
    {
        static bool Prefix(BatchActors __instance)
        {
            if (!__instance.check(__instance._cur_container) || World.world.isPaused()) return false;
            Actor[] array = __instance._array;
            int count = __instance._count;
            float elapsed = __instance._elapsed;
            for (int i = 0; i < count; i++)
            {
                Actor a = array[i];
                try
                {
                    // 已完成更新或跳过行为的单位在原版方法内无操作，无需替换户籍城目标
                    if (a.army == null || a._update_done || a._beh_skip || !Guard.Is(a.army))
                    {
                        a.b6_0_updateDecision(elapsed);
                        continue;
                    }
                    Guard.Swap swap = Guard.Enter(a);
                    try { a.b6_0_updateDecision(elapsed); }
                    finally { Guard.Exit(swap); }
                }
                catch (System.Exception e) { Isolation.ActorFailed(a, "b6_0_updateDecision", e); }
            }
            __instance._cur_container.Clear();
            return false;
        }
    }

    [HarmonyPatch(typeof(BatchActors), nameof(BatchActors.b6_updateAI))]
    static class Patch_GuardAI
    {
        static bool Prefix(BatchActors __instance)
        {
            if (!__instance.check(__instance._cur_container) || World.world.isPaused()) return false;
            Actor[] array = __instance._array;
            int count = __instance._count;
            float elapsed = __instance._elapsed;
            for (int i = 0; i < count; i++)
            {
                Actor a = array[i];
                try
                {
                    // 已完成更新或跳过行为的单位在原版方法内无操作，无需替换户籍城目标
                    if (a.army == null || a._update_done || a._beh_skip || !Guard.Is(a.army))
                    {
                        a.b6_updateAI(elapsed);
                        continue;
                    }
                    Guard.Swap swap = Guard.Enter(a);
                    try { a.b6_updateAI(elapsed); }
                    finally { Guard.Exit(swap); }
                }
                catch (System.Exception e) { Isolation.ActorFailed(a, "b6_updateAI", e); }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(ai.behaviours.BehCheckCityActorArmyGroup), nameof(ai.behaviours.BehCheckCityActorArmyGroup.execute))]
    static class Patch_GuardJoin
    {
        static bool Prefix(Actor pActor, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                if (!Guard.IsMember(pActor))
                {
                    if (Guard.Is(pActor.army)) pActor.removeFromArmy();
                    return true;
                }
                if (!pActor.isKingdomCiv()) return true;
                __result = ai.behaviours.BehResult.Continue;
                Army army = pActor.army;
                if (Guard.Is(army) && Orders.KingdomOf(army) == pActor.kingdom) return false;
                if (army != null) pActor.removeFromArmy();
                Guard.Enlist(pActor);
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "禁军补员", e); return true; }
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
                if (Military.On && Clock.Due(ref _last, 1.0)) Guard.Tick();
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "禁军调度", e); }
        }
    }
}
