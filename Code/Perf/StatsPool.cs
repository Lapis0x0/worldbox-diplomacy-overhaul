using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DiplomacyOverhaul.Perf
{
    // BaseStatsContainer 仅由所属 BaseStats 独占引用；属性重算并发执行，对象池按线程隔离
    static class StatsPool
    {
        const int MaxPerThread = 2048;

        [ThreadStatic] static Stack<BaseStatsContainer> _pool;

        public static BaseStatsContainer Rent()
        {
            if (Opt.stats_container_pool)
            {
                Stack<BaseStatsContainer> pool = _pool;
                if (pool != null && pool.Count > 0) return pool.Pop();
            }
            return new BaseStatsContainer();
        }

        public static void VerifyNoAlias()
        {
            var seen = new HashSet<BaseStatsContainer>();
            int dup = 0, total = 0;
            string example = null;
            foreach (Actor actor in World.world.units.getSimpleList())
            {
                if (actor.stats == null) continue;
                foreach (BaseStatsContainer c in actor.stats.getList())
                {
                    total++;
                    if (seen.Add(c)) continue;
                    dup++;
                    example ??= $"{c.id} shared by {actor.name}";
                }
            }
            if (_pool != null)
                foreach (BaseStatsContainer c in _pool)
                    if (seen.Contains(c)) { dup++; example ??= $"{c.id} in pool while in use"; }
            Verifier.Report("stats_container_pool", dup, total, example);
        }

        public static void Return(List<BaseStatsContainer> pList)
        {
            Stack<BaseStatsContainer> pool = _pool ??= new Stack<BaseStatsContainer>(256);
            for (int i = 0; i < pList.Count && pool.Count < MaxPerThread; i++) pool.Push(pList[i]);
        }
    }

    [HarmonyPatch(typeof(BaseStats), nameof(BaseStats.clear))]
    static class StatsPool_Clear
    {
        static void Prefix(BaseStats __instance)
        {
            if (!Opt.stats_container_pool || __instance._stats_list.Count == 0) return;
            try { StatsPool.Return(__instance._stats_list); }
            catch (System.Exception e) { Perf.Fail(nameof(Opt.stats_container_pool), e); }
        }
    }

    [HarmonyPatch(typeof(BaseStats), "set")]
    static class StatsPool_Set
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> pCode)
        {
            ConstructorInfo ctor = AccessTools.Constructor(typeof(BaseStatsContainer));
            MethodInfo rent = AccessTools.Method(typeof(StatsPool), nameof(StatsPool.Rent));
            int replaced = 0;
            foreach (CodeInstruction ins in pCode)
            {
                if (ins.opcode == OpCodes.Newobj && ins.operand as ConstructorInfo == ctor)
                {
                    replaced++;
                    yield return new CodeInstruction(OpCodes.Call, rent).WithLabels(ins.labels).WithBlocks(ins.blocks);
                }
                else yield return ins;
            }
            if (replaced != 1) UnityEngine.Debug.LogError($"[{PerfHost.Name}] BaseStats.set 里找到 {replaced} 处 new BaseStatsContainer，预期 1 处");
        }
    }
}
