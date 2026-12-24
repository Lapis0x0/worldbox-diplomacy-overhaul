using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 修正原版攻城卡死：原版只要存在守方单位进度即封顶 5%，且队长进城后随机游荡
    public static class Siege
    {
        static int OverwhelmRatio => Tune.Overwhelm.Int;

        // 与原版占领计数口径一致：可占城单位与完工箭塔均计入守方
        public static WorldTile NearestDefender(Actor pActor, City pCity)
        {
            Kingdom defender = pCity.kingdom;
            if (defender == null) return null;
            WorldTile best = null;
            float bestDist = float.MaxValue;
            Nearest(defender, pCity, pActor.current_tile, ref best, ref bestDist);
            NearestTower(pCity, pActor.current_tile, ref best, ref bestDist);
            return best;
        }

        public static WorldTile NearestIntruder(WorldTile pFrom, City pCity, Kingdom pGuard)
        {
            Kingdom owner = pCity.kingdom;
            if (owner.isRekt() || pGuard.isRekt()) return null;
            WorldTile best = null;
            float bestDist = float.MaxValue;
            foreach (Kingdom k in Foes(owner))
                if (!k.isRekt() && pGuard.isEnemy(k)) Nearest(k, pCity, pFrom, ref best, ref bestDist);
            return best;
        }

        // 每秒全部驻军于同帧查询，按城主国缓存一帧，避免每支军队遍历全部国家
        static readonly Dictionary<Kingdom, List<Kingdom>> _foes = WorldCache.Map<Kingdom, List<Kingdom>>();
        static int _foesFrame = -1;

        static List<Kingdom> Foes(Kingdom pKingdom)
        {
            if (_foesFrame != Time.frameCount)
            {
                _foes.Clear();
                _foesFrame = Time.frameCount;
            }
            if (_foes.TryGetValue(pKingdom, out List<Kingdom> foes)) return foes;
            _foes[pKingdom] = foes = new List<Kingdom>();
            // 已灭亡王国可能滞留列表中且 asset 已清空，须先过滤 isRekt 防止判敌友空引用
            foreach (Kingdom k in World.world.kingdoms)
                if (k != pKingdom && !k.isRekt() && pKingdom.isEnemy(k)) foes.Add(k);
            return foes;
        }

        static void Nearest(Kingdom pKingdom, City pCity, WorldTile pFrom, ref WorldTile pBest, ref float pBestDist)
        {
            foreach (Actor unit in pKingdom.units)
            {
                if (!unit.isAlive() || unit.isInsideSomething() || !unit.profession_asset.can_capture) continue;
                WorldTile tile = unit.current_tile;
                if (tile.zone_city != pCity || !tile.isSameIsland(pFrom)) continue;
                float d = Toolbox.SquaredDist(pFrom.x, pFrom.y, tile.x, tile.y);
                if (d < pBestDist)
                {
                    pBestDist = d;
                    pBest = tile;
                }
            }
        }

        static void NearestTower(City pCity, WorldTile pFrom, ref WorldTile pBest, ref float pBestDist)
        {
            List<Building> towers = pCity.getBuildingListOfType(Buildings.Tower);
            if (towers == null) return;
            foreach (Building tower in towers)
            {
                if (!tower.isUsable() || tower.isUnderConstruction()) continue;
                WorldTile tile = tower.current_tile;
                if (!tile.isSameIsland(pFrom)) continue;
                float d = Toolbox.SquaredDist(pFrom.x, pFrom.y, tile.x, tile.y);
                if (d < pBestDist)
                {
                    pBestDist = d;
                    pBest = tile;
                }
            }
        }

        // 城心与队长不同岛时改取同岛的任一城区
        internal static WorldTile InnerTile(Actor pActor, City pCity)
        {
            WorldTile center = pCity.getTile();
            if (center != null && center.isSameIsland(pActor.current_tile)) return center;
            foreach (TileZone zone in pCity.zones)
            {
                WorldTile tile = zone.tiles.GetRandom();
                if (tile.isSameIsland(pActor.current_tile)) return tile;
            }
            return null;
        }

        public static void Overwhelm(City pCity, float pTicksBefore, float pElapsed)
        {
            Kingdom owner = pCity.kingdom;
            if (owner == null || pCity.countWarriors() == 0) return;
            if (!pCity._capturing_units.TryGetValue(owner, out int defenders) || defenders <= 0) return;

            Kingdom attacker = null;
            int attackers = 0;
            foreach (var kv in pCity._capturing_units)
            {
                if (kv.Key == owner || kv.Key.isRekt() || !kv.Key.isEnemy(owner) || kv.Value <= attackers) continue;
                attacker = kv.Key;
                attackers = kv.Value;
            }
            if (attacker == null || attackers < defenders * OverwhelmRatio) return;
            if (pCity._capture_ticks > pTicksBefore) return;
            if (pCity.being_captured_by != null && pCity.being_captured_by.isAlive() && pCity.being_captured_by != attacker) return;

            pCity.being_captured_by = attacker;
            pCity._capture_ticks = pTicksBefore + 1f + pElapsed;
            if (pCity._capture_ticks >= 100f) pCity.finishCapture(attacker);
        }
    }

    [HarmonyPatch(typeof(ai.behaviours.BehCityActorCheckAttack), nameof(ai.behaviours.BehCityActorCheckAttack.execute))]
    static class Patch_SiegeHunt
    {
        static bool Prefix(Actor pActor, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                __result = ai.behaviours.BehResult.Stop;
                TileZone zone = Orders.AttackZone(pActor);
                City target = zone?.city;
                if (target == null || !zone.centerTile.isSameIsland(pActor.current_tile)) return false;
                WorldTile tile = pActor.current_tile.zone.city != target ? zone.tiles.GetRandom()
                    : Siege.NearestDefender(pActor, target) ?? Siege.InnerTile(pActor, target);
                if (tile == null) return false;
                pActor.beh_tile_target = tile;
                __result = ai.behaviours.BehResult.Continue;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "攻城行军", e); return true; }
        }
    }

    [HarmonyPatch(typeof(City), "updateCapture")]
    static class Patch_SiegeOverwhelm
    {
        // 原版每 0.1s 结算一次；入口处计时器 <= 0 表明本帧将执行结算
        static void Prefix(City __instance, out float __state)
        {
            __state = -1f;
            if (!Safety.On(Sys.Military)) return;
            try
            {
                __state = __instance._timer_capture <= 0f ? __instance._capture_ticks : -1f;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "破城", e); }
        }

        static void Postfix(City __instance, float pElapsed, float __state)
        {
            if (__state < 0f || !Safety.On(Sys.Military)) return;
            try
            {
                if (!Military.On || __instance.isRekt()) return;
                Siege.Overwhelm(__instance, __state, pElapsed);
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "破城", e); }
        }
    }
}
