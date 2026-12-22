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

        // pFoes 按城主国缓存敌国列表，供批量调用避免重复遍历全部国家
        public static WorldTile NearestIntruder(WorldTile pFrom, City pCity, Kingdom pGuard, Dictionary<Kingdom, List<Kingdom>> pFoes = null)
        {
            Kingdom owner = pCity.kingdom;
            if (owner.isRekt() || pGuard.isRekt()) return null;
            WorldTile best = null;
            float bestDist = float.MaxValue;
            // 已灭亡王国可能滞留列表中且 asset 已清空，须先过滤 isRekt 防止判敌友空引用
            if (pFoes == null)
            {
                foreach (Kingdom k in World.world.kingdoms)
                    if (IsFoe(owner, k) && pGuard.isEnemy(k)) Nearest(k, pCity, pFrom, ref best, ref bestDist);
                return best;
            }
            if (!pFoes.TryGetValue(owner, out List<Kingdom> foes))
            {
                pFoes[owner] = foes = new List<Kingdom>();
                foreach (Kingdom k in World.world.kingdoms)
                    if (IsFoe(owner, k)) foes.Add(k);
            }
            foreach (Kingdom k in foes)
                if (pGuard.isEnemy(k)) Nearest(k, pCity, pFrom, ref best, ref bestDist);
            return best;
        }

        static bool IsFoe(Kingdom pOwner, Kingdom pOther) => pOther != pOwner && !pOther.isRekt() && pOwner.isEnemy(pOther);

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
        static void Postfix(Actor pActor, ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (!Military.On || __result != ai.behaviours.BehResult.Continue) return;
                City target = pActor.city?.target_attack_zone?.city;
                if (target == null || pActor.current_tile.zone.city != target) return;
                WorldTile tile = Siege.NearestDefender(pActor, target);
                if (tile == null)
                {
                    WorldTile center = target.getTile();
                    if (center != null && center.isSameIsland(pActor.current_tile)) tile = center;
                }
                if (tile != null) pActor.beh_tile_target = tile;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "破城清剿", e); }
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
