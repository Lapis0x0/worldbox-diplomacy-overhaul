using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    [SafeBy("只读写计时器字段")]
    [HarmonyPatch(typeof(ZoneCalculator), "redrawZones")]
    static class Throttle_Borders
    {
        const float Interval = 0.1f;

        static void Postfix(ZoneCalculator __instance)
        {
            if (Opt.visual_throttle && __instance._redraw_timer == 0.01f) __instance._redraw_timer = Interval;
        }
    }

    [SafeBy("只读写计时器字段")]
    [HarmonyPatch(typeof(MapStats), nameof(MapStats.updateStatsForPanel))]
    static class Throttle_Panel
    {
        static void Postfix(MapStats __instance)
        {
            if (Opt.visual_throttle && __instance._timer_stats == 0.1f) __instance._timer_stats = 0.5f;
        }
    }

    [HarmonyPatch(typeof(QuantumSpriteLibrary), "drawFamilySpeciesIcons")]
    static class Throttle_FamilyIcons
    {
        const float Interval = 0.2f;

        static readonly List<(Sprite sprite, Vector3 pos)> _icons = new List<(Sprite, Vector3)>();
        static float _next;

        static bool Prefix(QuantumSpriteAsset pAsset)
        {
            if (!Opt.visual_throttle) return true;
            try { return Run(pAsset); }
            catch (System.Exception e) { Perf.Fail(nameof(Opt.visual_throttle), e); return true; }
        }

        static bool Run(QuantumSpriteAsset pAsset)
        {
            if (!PlayerConfig.optionBoolEnabled("map_species_families"))
            {
                _next = 0f;
                return false;
            }
            float now = Time.unscaledTime;
            if (now >= _next)
            {
                _next = now + Interval;
                _icons.Clear();
                foreach (Family family in World.world.families)
                {
                    if (!family.isAlive() || family.units.Count == 0) continue;
                    Actor actor = family.units[0];
                    if (actor.isRekt() || !actor.current_zone.visible) continue;
                    _icons.Add((family.getActorAsset().getSpriteIcon(), actor.current_tile.zone.centerTile.posV3));
                }
            }
            foreach (var (sprite, pos) in _icons)
                QuantumSpriteLibrary.drawQuantumSprite(pAsset, pos).setSprite(sprite);
            return false;
        }
    }
}
