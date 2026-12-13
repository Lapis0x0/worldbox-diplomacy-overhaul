using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DiplomacyOverhaul
{
    public static class Orders
    {
        static readonly Dictionary<long, long> _forced = new Dictionary<long, long>();

        public static bool IsForced(Army pArmy) => pArmy != null && _forced.ContainsKey(pArmy.id);

        // 原版仅在存在进攻目标时触发跟随队长；驻扎/扎营需额外放行，防止士兵脱队
        public static void Init()
        {
            DecisionAsset follow = AssetManager.decisions_library.get("warrior_army_follow_leader");
            if (follow != null) follow.action_check_launch = FollowLeader;
        }

        static bool FollowLeader(Actor pActor)
        {
            if (!pActor.hasCity() || !pActor.isArmyGroupWarrior() || !pActor.army.hasCaptain()) return false;
            if (!pActor.current_tile.isSameIsland(pActor.army.getCaptain().current_tile)) return false;
            return pActor.city.hasAttackZoneOrder() || HasStation(pActor.army);
        }

        public static void CheckForced(Army pArmy)
        {
            if (pArmy == null || !_forced.TryGetValue(pArmy.id, out long targetId)) return;
            City target = AttackTarget(pArmy);
            if (target == null || target.id != targetId) _forced.Remove(pArmy.id);
        }

        public static City AttackTarget(Army pArmy) =>
            Guard.Is(pArmy) ? Guard.Target(pArmy) : pArmy?.getCity()?.target_attack_city;

        public static bool HasAttack(Army pArmy) => AttackTarget(pArmy) != null;

        static void SetAttack(Army pArmy, City pTarget, TileZone pZone)
        {
            if (Guard.Is(pArmy))
            {
                Guard.SetTarget(pArmy, pTarget, pZone);
                return;
            }
            City city = pArmy.getCity();
            if (city == null) return;
            city.target_attack_city = pTarget;
            city.target_attack_zone = pZone;
        }

        static TileZone AttackZone(Army pArmy) =>
            Guard.Is(pArmy) ? Guard.Zone(pArmy) : pArmy?.getCity()?.target_attack_zone;

        public static string EnsureWar(Kingdom pAttacker, Kingdom pTarget)
        {
            if (pAttacker == null || pTarget == null || pAttacker == pTarget) return "vd_tip_invalid";
            if (pAttacker.isEnemy(pTarget)) return null;
            if (Vassals.IsVassal(pAttacker) && !Vassals.SameBloc(pAttacker, pTarget)) return "vd_tip_vassal_no_war";
            if (World.world.diplomacy.startWar(pAttacker, pTarget, WarTypeLibrary.normal) == null) return "vd_tip_war_failed";
            return null;
        }

        public static bool HasUnits(Army pArmy) => pArmy != null && !pArmy.isRekt() && pArmy.countUnits() > 0;

        public static List<Army> ArmiesOf(Kingdom pKingdom)
        {
            var list = new List<Army>();
            foreach (Army army in World.world.armies)
            {
                if (HasUnits(army) && KingdomOf(army) == pKingdom) list.Add(army);
            }
            return list;
        }

        // 原版 Army.getKingdom 在城市消亡后仍返回已清空 asset/data 的旧王国，须经 isRekt 过滤
        public static Kingdom KingdomOf(Army pArmy)
        {
            Kingdom k = pArmy?.getKingdom();
            return k.isRekt() ? null : k;
        }

        public static bool Friendly(Kingdom a, Kingdom b)
        {
            if (a.isRekt() || b.isRekt()) return false;
            if (a == b) return true;
            if (a.isEnemy(b)) return false;
            return Camp.Same(a, b);
        }

        const string KeyGarrison = "vd_garrison";

        public static City GetGarrison(Army pArmy)
        {
            if (pArmy?.data == null) return null;
            Migrate(pArmy, KeyGarrison);
            pArmy.data.get(KeyGarrison, out long id, -1L);
            if (id < 0) return null;
            City target = World.world.cities.get(id);
            if (target != null && !target.isRekt() && Friendly(target.kingdom, KingdomOf(pArmy))) return target;
            pArmy.data.removeLong(KeyGarrison);
            return null;
        }

        const string KeyHold = "vd_hold";
        const int HoldRadius = 4;

        public static WorldTile GetHold(Army pArmy)
        {
            if (pArmy?.data == null) return null;
            Migrate(pArmy, KeyHold);
            pArmy.data.get(KeyHold, out long id, -1L);
            if (id < 0) return null;
            WorldTile[] tiles = World.world.tiles_list;
            if (id < tiles.Length && CanHold(tiles[id])) return tiles[id];
            pArmy.data.removeLong(KeyHold);
            return null;
        }

        // 迁移旧存档：原存在城市数据上的驻扎/扎营键转存至军队数据
        static void Migrate(Army pArmy, string pKey)
        {
            City city = pArmy.getCity();
            if (city?.data == null) return;
            city.data.get(pKey, out long id, -1L);
            if (id < 0) return;
            city.data.removeLong(pKey);
            pArmy.data.set(pKey, id);
        }

        public static bool CanHold(WorldTile pTile) => pTile != null && !pTile.Type.liquid && !pTile.Type.block;

        static bool NearHold(WorldTile pTile, WorldTile pHold) =>
            System.Math.Abs(pTile.x - pHold.x) <= HoldRadius && System.Math.Abs(pTile.y - pHold.y) <= HoldRadius;

        static void SetStation(Army pArmy, City pGarrison, WorldTile pHold)
        {
            if (pGarrison == null) pArmy.data.removeLong(KeyGarrison);
            else pArmy.data.set(KeyGarrison, pGarrison.id);
            if (pHold == null) pArmy.data.removeLong(KeyHold);
            else pArmy.data.set(KeyHold, (long)pHold.tile_id);
        }

        public static bool HasStation(Army pArmy) => GetGarrison(pArmy) != null || GetHold(pArmy) != null;

        internal static void ClearStation(Army pArmy) => SetStation(pArmy, null, null);

        internal static void ClearAll()
        {
            _forced.Clear();
            _rally.Clear();
            foreach (Army army in World.world.armies)
            {
                if (army?.data == null) continue;
                ClearStation(army);
                army.data.removeInt(Guard.KeyTask);
            }
        }

        static WorldTile StationTile(Army pArmy, WorldTile pFrom)
        {
            City garrison = GetGarrison(pArmy);
            if (garrison != null)
            {
                WorldTile enemy = Siege.NearestIntruder(pFrom, garrison, KingdomOf(pArmy));
                if (enemy != null) return enemy;
                WorldTile center = garrison.getTile();
                if (center != null) return Around(center);
                return garrison.zones.Count > 0 ? garrison.zones.GetRandom().tiles.GetRandom() : null;
            }
            WorldTile hold = GetHold(pArmy);
            return hold != null ? Around(hold) : null;
        }

        static WorldTile Around(WorldTile pCenter)
        {
            WorldTile tile = World.world.GetTile(pCenter.x + Randy.randomInt(-HoldRadius, HoldRadius + 1),
                pCenter.y + Randy.randomInt(-HoldRadius, HoldRadius + 1));
            return tile != null && tile.isSameIsland(pCenter) ? tile : pCenter;
        }

        // 未登船过海前交还原版，避免队长远离岸边接载点
        public static bool TakeStationTile(Actor pActor, out WorldTile pTile)
        {
            pTile = null;
            if (!pActor.isArmyGroupLeader()) return false;
            WorldTile tile = StationTile(pActor.army, pActor.current_tile);
            if (tile == null || !pActor.current_tile.isSameIsland(tile)) return false;
            pTile = tile;
            return true;
        }

        // 原版队长会随机穿插闲逛/社交导致长途行军停滞，未到达驻地前强制维持移动任务
        public static void PushToStation(Army pArmy)
        {
            Actor captain = pArmy?.getCaptain();
            if (captain == null || captain.isRekt() || captain.is_inside_boat || captain.isFighting()) return;
            City garrison = GetGarrison(pArmy);
            WorldTile dest = garrison != null ? garrison.getTile() : GetHold(pArmy);
            if (dest != null && !captain.current_tile.isSameIsland(dest))
            {
                Transport.Board(pArmy, dest);
                return;
            }
            if (garrison != null)
            {
                if (Siege.NearestIntruder(captain.current_tile, garrison, KingdomOf(pArmy)) != null)
                {
                    captain.setTask("warrior_army_leader_move_random", true, false, true);
                    return;
                }
                if (captain.current_tile.zone.city == garrison) return;
            }
            WorldTile hold = GetHold(pArmy);
            if (hold != null && NearHold(captain.current_tile, hold)) return;
            if (captain.ai?.task?.id == "warrior_army_leader_move_random") return;
            captain.setTask("warrior_army_leader_move_random", true, false, true);
        }

        public static bool AtStation(Army pArmy)
        {
            Actor captain = pArmy?.getCaptain();
            if (captain == null || captain.isRekt()) return false;
            City garrison = GetGarrison(pArmy);
            if (garrison != null) return captain.current_tile.zone.city == garrison;
            WorldTile hold = GetHold(pArmy);
            return hold != null && NearHold(captain.current_tile, hold);
        }

        public static bool IsStationedAt(Army pArmy, WorldTile pTile)
        {
            City garrison = GetGarrison(pArmy);
            if (garrison != null) return pTile.zone.city == garrison;
            WorldTile hold = GetHold(pArmy);
            return hold != null && TargetCity(pTile) == null && NearHold(pTile, hold);
        }

        public static bool Release(Army pArmy, WorldTile pTile)
        {
            if (!IsStationedAt(pArmy, pTile)) return false;
            SetStation(pArmy, null, null);
            Guard.OnPlayerRelease(pArmy);
            return true;
        }

        public static bool IsCommanded(Army pArmy)
        {
            if (!HasUnits(pArmy)) return false;
            if (IsForced(pArmy)) return true;
            pArmy.data.get(Guard.KeyTask, out int task, Guard.TaskNone);
            return task == Guard.TaskPlayer && HasStation(pArmy);
        }

        public static WorldTile Destination(Army pArmy)
        {
            if (IsForced(pArmy)) return AttackTarget(pArmy)?.getTile();
            return GetGarrison(pArmy)?.getTile() ?? GetHold(pArmy);
        }

        public static bool ReleaseCommand(Army pArmy)
        {
            if (!IsCommanded(pArmy)) return false;
            if (IsForced(pArmy))
            {
                SetAttack(pArmy, null, null);
                _forced.Remove(pArmy.id);
            }
            SetStation(pArmy, null, null);
            Guard.OnPlayerRelease(pArmy);
            return true;
        }

        public static List<Army> CommandedOf(Kingdom pKingdom)
        {
            var list = new List<Army>();
            foreach (Army army in ArmiesOf(pKingdom))
                if (IsCommanded(army)) list.Add(army);
            return list;
        }

        static readonly Dictionary<Actor, WorldTile> _rally = new Dictionary<Actor, WorldTile>();

        public static bool TakeRallyTile(Actor pActor, out WorldTile pTile)
        {
            if (!_rally.TryGetValue(pActor, out pTile)) return false;
            _rally.Remove(pActor);
            return true;
        }

        public static string Recall(Army pArmy, City pDest)
        {
            if (!HasUnits(pArmy)) return "vd_tip_no_army";
            if (pDest == null || !Friendly(KingdomOf(pArmy), pDest.kingdom)) return "vd_tip_invalid";
            MoveArmy(pArmy, pDest);
            return null;
        }

        public static int RecallKingdom(Kingdom pKingdom, City pDest)
        {
            List<Army> armies = ArmiesOf(pKingdom);
            foreach (Army army in armies)
            {
                MoveArmy(army, pDest);
                Guard.OnPlayerOrder(army);
            }
            return armies.Count;
        }

        public static string Hold(Army pArmy, WorldTile pTile)
        {
            if (!CanHold(pTile)) return "vd_tip_cannot_hold";
            if (!HasUnits(pArmy)) return "vd_tip_no_army";
            MoveArmy(pArmy, null, pTile);
            return null;
        }

        internal static void MoveArmy(Army pArmy, City pDest, WorldTile pHold = null)
        {
            SetAttack(pArmy, null, null);
            _forced.Remove(pArmy.id);
            SetStation(pArmy, pDest, pHold);

            Actor captain = pArmy.getCaptain();
            WorldTile from = (captain ?? pArmy.units[0]).current_tile;
            WorldTile tile = pHold ?? StationTile(pArmy, from);
            if (tile == null) return;
            if (from.isSameIsland(tile))
            {
                if (captain == null) return;
                _rally[captain] = tile;
                captain.setTask("warrior_army_leader_move_random", true, false, true);
                RallySoldiers(pArmy, captain);
            }
            else
            {
                Transport.Dispatch(pArmy, tile);
            }
        }

        public static City TargetCity(WorldTile pTile)
        {
            City city = pTile?.zone?.city;
            return city != null && !city.isRekt() && city.kingdom != null && !city.kingdom.isNeutral() ? city : null;
        }

        // 立即打断非战斗任务令士兵跟随队长，避免原版等待当前任务结束导致队伍脱节
        static void RallySoldiers(Army pArmy, Actor pCaptain)
        {
            foreach (Actor unit in pArmy.units)
            {
                if (unit == pCaptain || unit.isRekt() || unit.is_inside_boat || unit.isFighting()) continue;
                if (!unit.current_tile.isSameIsland(pCaptain.current_tile)) continue;
                if (unit.ai?.task?.id == "warrior_army_follow_leader") continue;
                unit.setTask("warrior_army_follow_leader", true, false, true);
            }
        }

        public static string CommandArmy(Army pArmy, WorldTile pTile)
        {
            if (!HasUnits(pArmy) || KingdomOf(pArmy) == null) return "vd_tip_no_army";
            City target = TargetCity(pTile);
            string error = target == null ? Hold(pArmy, pTile)
                : Friendly(target.kingdom, KingdomOf(pArmy)) ? Recall(pArmy, target) : Attack(pArmy, target);
            if (error == null) Guard.OnPlayerOrder(pArmy);
            return error;
        }

        public static string Attack(Army pArmy, City pTarget)
        {
            if (!HasUnits(pArmy)) return "vd_tip_no_army";
            if (pTarget == null || pTarget == pArmy.getCity()) return "vd_tip_invalid";
            string error = EnsureWar(KingdomOf(pArmy), pTarget.kingdom);
            if (error != null) return error;
            Order(pArmy, pTarget);
            _forced[pArmy.id] = pTarget.id;
            return null;
        }

        public static int AttackWithKingdom(Kingdom pKingdom, City pTarget, out string pError)
        {
            pError = EnsureWar(pKingdom, pTarget?.kingdom);
            if (pError != null) return 0;
            List<Army> armies = ArmiesOf(pKingdom);
            foreach (Army army in armies)
            {
                Order(army, pTarget);
                _forced[army.id] = pTarget.id;
                Guard.OnPlayerOrder(army);
            }
            if (armies.Count == 0) pError = "vd_tip_no_army";
            return armies.Count;
        }

        internal static void Order(Army pArmy, City pTarget)
        {
            SetStation(pArmy, null, null);
            // 原版在目标城市无建筑时会误设落点为己方城市，此处直接从目标区块选取
            TileZone zone = pTarget.buildings.Count > 0
                ? pTarget.buildings.GetRandom().current_tile.zone
                : pTarget.zones.GetRandom();
            SetAttack(pArmy, pTarget, zone);

            Actor captain = pArmy.getCaptain();
            WorldTile from = (captain ?? pArmy.units[0]).current_tile;
            WorldTile to = zone.centerTile;
            if (from.isSameIsland(to))
            {
                if (captain == null) return;
                captain.setTask("warrior_army_leader_move_to_attack_target", true, false, true);
                RallySoldiers(pArmy, captain);
            }
            else
            {
                Transport.Dispatch(pArmy, to);
            }
        }

        public static void KeepStation(Army pArmy)
        {
            PushToStation(pArmy);
            SetAttack(pArmy, null, null);
        }
    }

    [HarmonyPatch(typeof(ai.behaviours.BehFindRandomTile), nameof(ai.behaviours.BehFindRandomTile.execute))]
    static class Patch_RallyTile
    {
        static bool Prefix(Actor pActor, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                if (!Orders.TakeRallyTile(pActor, out WorldTile tile) && !Orders.TakeStationTile(pActor, out tile)) return true;
                pActor.beh_tile_target = tile;
                __result = ai.behaviours.BehResult.Continue;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "军队找路", e); return true; }
        }
    }

    // 放宽原版补员限制：队长位于本国任意同岛城市即可编入新兵
    [HarmonyPatch(typeof(ai.behaviours.BehCheckCityActorArmyGroup), nameof(ai.behaviours.BehCheckCityActorArmyGroup.execute))]
    static class Patch_JoinArmyInKingdom
    {
        static void Postfix(Actor pActor, ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (!Military.On || __result != ai.behaviours.BehResult.Continue || pActor.hasArmy() || !pActor.city.hasArmy() || Guard.IsMember(pActor)) return;
                Army army = pActor.city.army;
                Actor captain = army.getCaptain();
                if (captain == null || captain.isRekt() || captain.isInsideSomething()) return;
                if (captain.current_tile.zone_city?.kingdom != pActor.kingdom) return;
                if (!captain.current_tile.isSameIsland(pActor.current_tile)) return;
                pActor.setArmy(army);
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "跨城补员", e); }
        }
    }

    // 阻止驻扎/扎营中的战士跳过高优先级决策，避免沿用原版随机闲逛导致散队
    [HarmonyPatch(typeof(Actor), nameof(Actor.isAbleToSkipPriorityLevels))]
    static class Patch_StationDiscipline
    {
        static void Postfix(Actor __instance, ref bool __result)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (Military.On && __result && __instance.isWarrior() && __instance.hasArmy() && Orders.HasStation(__instance.army)) __result = false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "驻扎纪律", e); }
        }
    }

    // 玩家命令军队与禁军跳过原版 70% 兵力出兵门槛；保守地方军仅按 LocalAI 调度出兵
    [HarmonyPatch(typeof(City), nameof(City.isOkToSendArmy))]
    static class Patch_OkToSendArmy
    {
        static bool Prefix(City __instance, ref bool __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                if (Guard.Acting != null || (__instance.hasArmy() && Orders.IsForced(__instance.army)))
                {
                    __result = true;
                    return false;
                }
                if (!__instance.hasArmy() || !LocalAI.Conservative(__instance.kingdom)) return true;
                __result = LocalAI.Sends(__instance);
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "出兵门槛", e); return true; }
        }
    }

    [HarmonyPatch(typeof(ai.behaviours.CityBehCheckAttackZone), nameof(ai.behaviours.CityBehCheckAttackZone.execute))]
    static class Patch_CheckAttackZone
    {
        static bool Prefix(City pCity, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On || !pCity.hasArmy() || !Orders.HasStation(pCity.army)) return true;
                Orders.KeepStation(pCity.army);
                __result = ai.behaviours.BehResult.Continue;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "驻扎选目标", e); return true; }
        }

        static void Postfix(City pCity)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (Military.On && pCity.hasArmy()) Orders.CheckForced(pCity.army);
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "进攻命令解除", e); }
        }
    }
}
