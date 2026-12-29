using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 拓荒法令：本国可在沙漠、沼泽、冻土建城、扩张与营建，不论亚种有无对应的适应特质
    public static partial class Reforms
    {
        static readonly HashSet<string> SettleTags = new HashSet<string> { "can_build_in_biome_desert", "can_build_in_biome_swamp", "can_build_in_biome_permafrost" };

        public static bool OpensHarshLand(Kingdom pKingdom) => Grants(pKingdom, Fx.HarshLand);

        // 原版不允许时再按改革判定；pOwner 为发起判定的单位或城市
        internal static bool CanSettle(TileZone pZone, Subspecies pSubspecies, object pOwner)
        {
            if (pZone.checkCanSettleInThisBiomes(pSubspecies)) return true;
            if (!Safety.On(Sys.Reform)) return false;
            try
            {
                Kingdom k = pOwner is City city ? city.kingdom : (pOwner as Actor)?.kingdom;
                return OpensHarshLand(k) && Habitable(pZone, pSubspecies);
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Reform, "群落建城", e);
                return false;
            }
        }

        internal static bool CanBuild(Subspecies pSubspecies, string pTag, City pCity)
        {
            if (pSubspecies.hasMetaTag(pTag)) return true;
            if (!Safety.On(Sys.Reform)) return false;
            try { return SettleTags.Contains(pTag) && OpensHarshLand(pCity?.kingdom); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Reform, "群落营建", e);
                return false;
            }
        }

        // 与原版 checkCanSettleInThisBiomes 同一算法，放开的群落计入可居住地块
        static bool Habitable(TileZone pZone, Subspecies pSubspecies)
        {
            int fit = 0, unfit = 0, soil = 0;
            foreach (KeyValuePair<TileTypeBase, HashSet<WorldTile>> kv in pZone._tile_types)
            {
                TileTypeBase type = kv.Key;
                if (!type.biome_build_check) continue;
                int n = kv.Value.Count;
                if (type.soil) { soil += n; continue; }
                string tag = type.is_biome ? type.only_allowed_to_build_with_tag : null;
                if (string.IsNullOrEmpty(tag) || SettleTags.Contains(tag) || pSubspecies.hasMetaTag(tag)) fit += n;
                else unfit += n;
            }
            return soil - fit - unfit > unfit || unfit <= fit;
        }
    }

    // 原版的居住判定只传入亚种，调用处补传单位或城市以取得所属国家
    [HarmonyPatch]
    static class Patch_SettleBiome
    {
        static readonly Dictionary<MethodBase, OpCode> Owners = new Dictionary<MethodBase, OpCode>
        {
            { AccessTools.Method(typeof(TileZone), nameof(TileZone.isGoodForNewCity), new[] { typeof(Actor) }), OpCodes.Ldarg_1 },
            { AccessTools.Method(typeof(TileZone), nameof(TileZone.canBeClaimedByCity)), OpCodes.Ldarg_1 },
            { AccessTools.Method(typeof(City), nameof(City.isZoneToClaimStillGood)), OpCodes.Ldarg_0 },
            { AccessTools.Method(typeof(BehKingCheckNewCityFoundation), "findZoneForCityOnFarIsland"), OpCodes.Ldarg_1 },
            { AccessTools.Method(typeof(CityZoneGrowth), "startWaveFromTile"), OpCodes.Ldarg_3 }
        };

        static IEnumerable<MethodBase> TargetMethods() => Owners.Keys;

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> pCode, MethodBase __originalMethod) =>
            Replace(pCode, "checkCanSettleInThisBiomes", Owners[__originalMethod], nameof(Reforms.CanSettle), 1, __originalMethod);

        internal static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> pCode, string pCall, OpCode pOwner, string pWith, int pExpected, MethodBase pMethod)
        {
            MethodInfo with = AccessTools.Method(typeof(Reforms), pWith);
            int replaced = 0;
            foreach (CodeInstruction ins in pCode)
            {
                if (ins.operand is MethodInfo m && m.Name == pCall)
                {
                    replaced++;
                    yield return new CodeInstruction(pOwner).WithLabels(ins.labels).WithBlocks(ins.blocks);
                    yield return new CodeInstruction(OpCodes.Call, with);
                }
                else yield return ins;
            }
            if (replaced != pExpected) Debug.LogError($"[外交大修] {pMethod.DeclaringType?.Name}.{pMethod.Name} 里找到 {replaced} 处 {pCall}，预期 {pExpected} 处");
        }
    }

    [HarmonyPatch(typeof(BuildingManager), nameof(BuildingManager.canBuildFrom))]
    static class Patch_BuildBiome
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> pCode, MethodBase __originalMethod) =>
            Patch_SettleBiome.Replace(pCode, "hasMetaTag", OpCodes.Ldarg_3, nameof(Reforms.CanBuild), 2, __originalMethod);
    }
}
