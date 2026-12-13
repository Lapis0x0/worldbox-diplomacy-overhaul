using HarmonyLib;

namespace DiplomacyOverhaul.Perf
{
    static class WildBuildings
    {
        public static bool Forcing;

        public static void Ensure()
        {
            Forcing = true;
            try { World.world.kingdoms_wild.beginChecksBuildings(); }
            finally { Forcing = false; }
        }
    }

    [SafeBy("只读两个静态开关")]
    [HarmonyPatch(typeof(WildKingdomsManager), nameof(WildKingdomsManager.beginChecksBuildings))]
    static class WildBuildings_Skip
    {
        // 跳过时保留 _dirty_buildings 为 true，延迟至消费方调用前重建
        static bool Prefix() => !Opt.wild_buildings_lazy || WildBuildings.Forcing;
    }

    [HarmonyPatch(typeof(WorldBehaviourActions), nameof(WorldBehaviourActions.updateRuinRatSpawn))]
    static class WildBuildings_RuinRats
    {
        static void Prefix()
        {
            if (!Opt.wild_buildings_lazy) return;
            try { WildBuildings.Ensure(); }
            catch (System.Exception e) { Perf.Fail(nameof(Opt.wild_buildings_lazy), e); }
        }
    }

    [HarmonyPatch(typeof(WorldBehaviourActionCreepDecay), "checkBiome")]
    static class WildBuildings_CreepDecay
    {
        static void Prefix()
        {
            if (!Opt.wild_buildings_lazy) return;
            try { WildBuildings.Ensure(); }
            catch (System.Exception e) { Perf.Fail(nameof(Opt.wild_buildings_lazy), e); }
        }
    }

    [HarmonyPatch(typeof(WorldAgeLibrary), "extremeEnvironmentAction")]
    static class WildBuildings_ExtremeEnvironment
    {
        static void Prefix()
        {
            if (!Opt.wild_buildings_lazy) return;
            try { WildBuildings.Ensure(); }
            catch (System.Exception e) { Perf.Fail(nameof(Opt.wild_buildings_lazy), e); }
        }
    }
}
