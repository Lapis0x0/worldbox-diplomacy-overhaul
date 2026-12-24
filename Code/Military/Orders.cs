using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DiplomacyOverhaul
{
    public static class Orders
    {
        // 进攻目标以军队数据为唯一存储，禁军与地方军共用；原版各处改经 AttackZone 读取，不再使用 city.target_attack_*。
        // 键名沿用仅禁军使用时期的名称，以兼容旧存档
        const string KeyTarget = "vd_guard_target";
        static readonly Dictionary<long, (long city, TileZone zone)> _zones = WorldCache.Map<long, (long, TileZone)>();

        static bool PlayerOwned(Army pArmy)
        {
            pArmy.data.get(Guard.KeyTask, out int task, Guard.TaskNone);
            return task == Guard.TaskPlayer;
        }

        // 玩家下达的进攻指令
        public static bool IsForced(Army pArmy) => pArmy?.data != null && PlayerOwned(pArmy) && Target(pArmy) != null;

        public static void Init()
        {
            Launch("warrior_army_follow_leader", FollowLeader);
            Launch("warrior_army_leader_move_to_attack_target", a => a.hasCity() && a.isArmyGroupLeader() && AttackZone(a) != null);
            Launch("warrior_army_captain_idle_walking_city", IdleAtHome);
            Launch("warrior_army_captain_waiting", IdleAtHome);
        }

        static void Launch(string pDecision, DecisionAction pCheck)
        {
            DecisionAsset asset = AssetManager.decisions_library.get(pDecision);
            if (asset != null) asset.action_check_launch = pCheck;
        }

        static bool Live => Military.On && Safety.On(Sys.Military);

        // 士兵、队长与船只读取进攻落点的唯一入口；军队大修关闭或熔断时回落至原版的城市目标
        internal static TileZone AttackZone(Actor pActor)
        {
            if (!Live) return pActor.city?.target_attack_zone;
            if (pActor.army?.data == null) return null;
            Target(pActor.army, out TileZone zone);
            return zone;
        }

        // 两项决策均令队长返回户籍城边界，有驻扎或扎营指令时不得触发
        static bool IdleAtHome(Actor pActor) =>
            pActor.hasCity() && pActor.isArmyGroupLeader() && AttackZone(pActor) == null && !HasStation(pActor.army);

        // 原版仅在存在进攻目标时触发跟随队长；驻扎/扎营需额外放行，防止士兵脱队
        static bool FollowLeader(Actor pActor)
        {
            if (!pActor.hasCity() || !pActor.isArmyGroupWarrior() || !pActor.army.hasCaptain()) return false;
            if (!pActor.current_tile.isSameIsland(pActor.army.getCaptain().current_tile)) return false;
            return AttackZone(pActor) != null || HasStation(pActor.army);
        }

        public static City Target(Army pArmy)
        {
            pArmy.data.get(KeyTarget, out long id, -1L);
            City city = id < 0 ? null : World.world.cities.get(id);
            return city.isRekt() ? null : city;
        }

        // 落点区块不持久化，读档后或区块易主时重选
        internal static City Target(Army pArmy, out TileZone pZone)
        {
            pZone = null;
            City city = Target(pArmy);
            if (city == null) return null;
            if (_zones.TryGetValue(pArmy.id, out var t) && t.city == city.id && t.zone?.city == city) pZone = t.zone;
            else _zones[pArmy.id] = (city.id, pZone = PickZone(city));
            return city;
        }

        // 原版在目标城市无建筑时会误设落点为己方城市，此处直接从目标区块选取
        static TileZone PickZone(City pCity) =>
            pCity.buildings.Count > 0 ? pCity.buildings.GetRandom().current_tile.zone
            : pCity.zones.Count > 0 ? pCity.zones.GetRandom() : null;

        internal static void SetTarget(Army pArmy, City pTarget)
        {
            _zones.Remove(pArmy.id);
            if (pTarget == null) pArmy.data.removeLong(KeyTarget);
            else pArmy.data.set(KeyTarget, pTarget.id);
        }

        // 撤销已失效的进攻指令，玩家指令全部结束后交还自动控制
        internal static void Validate(Army pArmy)
        {
            City target = Target(pArmy);
            Kingdom kingdom = KingdomOf(pArmy);
            if (target != null && (kingdom == null || target.kingdom.isRekt() || !target.kingdom.isEnemy(kingdom))) SetTarget(pArmy, null);
            if (PlayerOwned(pArmy) && Target(pArmy) == null && !HasStation(pArmy)) Guard.OnPlayerRelease(pArmy);
        }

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

        // 原版 Army.getKingdom 在城市消亡后仍返回已清空 asset/data 的旧王国，须经 isRekt 过滤。
        // 原版以队长国籍为军队归属；禁军归国家所有，不随队长改变
        public static Kingdom KingdomOf(Army pArmy)
        {
            Kingdom k = Guard.Is(pArmy) ? pArmy._kingdom : pArmy?.getKingdom();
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

        internal static void Clear(Army pArmy)
        {
            SetTarget(pArmy, null);
            SetStation(pArmy, null, null);
        }

        internal static void ClearAll()
        {
            _rally.Clear();
            foreach (Army army in World.world.armies)
            {
                if (army?.data == null) continue;
                Clear(army);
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
            return HasUnits(pArmy) && PlayerOwned(pArmy) && (Target(pArmy) != null || HasStation(pArmy));
        }

        public static WorldTile Destination(Army pArmy) =>
            Target(pArmy)?.getTile() ?? GetGarrison(pArmy)?.getTile() ?? GetHold(pArmy);

        public static bool ReleaseCommand(Army pArmy)
        {
            if (!IsCommanded(pArmy)) return false;
            Clear(pArmy);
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

        static readonly Dictionary<Actor, WorldTile> _rally = WorldCache.Map<Actor, WorldTile>();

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
            SetTarget(pArmy, null);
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
                Guard.OnPlayerOrder(army);
            }
            if (armies.Count == 0) pError = "vd_tip_no_army";
            return armies.Count;
        }

        internal static void Order(Army pArmy, City pTarget)
        {
            SetStation(pArmy, null, null);
            SetTarget(pArmy, pTarget);
            Target(pArmy, out TileZone zone);
            if (zone == null) return;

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

        // 执行军队现有指令；无指令时返回 false
        internal static bool Apply(Army pArmy)
        {
            Validate(pArmy);
            if (HasStation(pArmy))
            {
                KeepStation(pArmy);
                return true;
            }
            return Target(pArmy) != null;
        }

        static void KeepStation(Army pArmy)
        {
            PushToStation(pArmy);
            SetTarget(pArmy, null);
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
                if (!Military.On || __result != ai.behaviours.BehResult.Continue || pActor.hasArmy() || !pActor.city.hasArmy()) return;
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

    // 原版仅约束所属城有进攻目标的士兵；改为依据所在军队的进攻、驻扎或扎营指令，防止随机闲逛导致散队
    [HarmonyPatch(typeof(Actor), nameof(Actor.isAbleToSkipPriorityLevels))]
    static class Patch_StationDiscipline
    {
        static void Postfix(Actor __instance, ref bool __result)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (Military.On && __result && __instance.isWarrior() && __instance.hasArmy()
                    && (Orders.Target(__instance.army) != null || Orders.HasStation(__instance.army))) __result = false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "驻扎纪律", e); }
        }
    }

    // 城市不再替军队选取目标：已有指令的地方军继续执行，无指令时由效忠对象决定
    [HarmonyPatch(typeof(ai.behaviours.CityBehCheckAttackZone), nameof(ai.behaviours.CityBehCheckAttackZone.execute))]
    static class Patch_CheckAttackZone
    {
        static bool Prefix(City pCity, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                pCity.target_attack_city = null;
                pCity.target_attack_zone = null;
                if (pCity.hasArmy()) LocalAI.Decide(pCity, pCity.army);
                __result = ai.behaviours.BehResult.Continue;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "军队指令", e); return true; }
        }
    }

    [HarmonyPatch(typeof(ai.behaviours.BehVerifierAttackZone), nameof(ai.behaviours.BehVerifierAttackZone.execute))]
    static class Patch_VerifyAttack
    {
        static bool Prefix(Actor pActor, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                Kingdom enemy = Orders.AttackZone(pActor)?.city?.kingdom;
                __result = !enemy.isRekt() && pActor.kingdom.isEnemy(enemy) ? ai.behaviours.BehResult.Continue : ai.behaviours.BehResult.Stop;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "进攻校验", e); return true; }
        }
    }
}
