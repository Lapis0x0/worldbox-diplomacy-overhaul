using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DiplomacyOverhaul
{
    public enum Sys
    {
        Vassal,
        Peace,
        Government,
        Cycle,
        Parliament,
        Military,
        Economy,
        Interface,
        Situation,
        Reform
    }

    // 系统级熔断：单系统在窗口内失败达阈值后本局停用并回退原版逻辑，读档或新建世界后恢复
    public static class Safety
    {
        const int TripCount = 5;
        const double TripWindowSeconds = 30;

        static readonly int Count = Enum.GetValues(typeof(Sys)).Length;
        static readonly bool[] _off = new bool[Count];
        static readonly Queue<double>[] _recent = Enumerable.Range(0, Count).Select(_ => new Queue<double>()).ToArray();
        // 熔断可能触发于并行属性重算线程，通知延后至主线程帧首发送
        static readonly Queue<Sys> _pendingTips = new Queue<Sys>();
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static readonly object _lock = new object();

        public static bool On(Sys pSys) => !_off[(int)pSys];

        public static void Fail(Sys pSys, string pWhere, Exception pError)
        {
            Isolation.Report($"{Name(pSys)} · {pWhere}", pError);
            lock (_lock)
            {
                if (_off[(int)pSys]) return;
                double now = _clock.Elapsed.TotalSeconds;
                Queue<double> recent = _recent[(int)pSys];
                recent.Enqueue(now);
                while (recent.Count > 0 && now - recent.Peek() > TripWindowSeconds) recent.Dequeue();
                if (recent.Count < TripCount) return;
                _off[(int)pSys] = true;
                _pendingTips.Enqueue(pSys);
            }
            Debug.LogError($"[外交大修] {Name(pSys)} {TripWindowSeconds} 秒内出错 {TripCount} 次，本局已停用，改走原版逻辑");
        }

        public static void Tick()
        {
            lock (_lock)
            {
                try
                {
                    while (_pendingTips.Count > 0) WorldLogs.Notice(WorldLogs.SafetyOff, Name(_pendingTips.Dequeue()));
                }
                catch (Exception e) { Debug.LogError($"[外交大修] 熔断的提示出错：{e}"); }
            }
        }

        public static void Reset()
        {
            lock (_lock)
            {
                Array.Clear(_off, 0, Count);
                foreach (Queue<double> q in _recent) q.Clear();
                _pendingTips.Clear();
            }
        }

        public static string Name(Sys pSys) => LM.Get(NameKey(pSys));

        static string NameKey(Sys pSys)
        {
            switch (pSys)
            {
                case Sys.Vassal: return "vd_group_vassal";
                case Sys.Peace: return "vd_group_peace";
                case Sys.Government: return "vd_group_government";
                case Sys.Cycle: return "vd_group_cycle";
                case Sys.Parliament: return "vd_group_parliament";
                case Sys.Military: return "vd_group_military";
                case Sys.Economy: return "vd_sys_economy";
                case Sys.Situation: return "vd_sys_situation";
                case Sys.Reform: return "vd_sys_reform";
                default: return "vd_sys_interface";
            }
        }

        // 审计所有 Prefix/Postfix 是否包含异常捕获或 [SafeBy] 标记（foreach/using 生成的 finally 不计）
        public static void Audit(Harmony pHarmony)
        {
            var bad = new List<string>();
            foreach (MethodBase original in pHarmony.GetPatchedMethods())
            {
                Patches info = Harmony.GetPatchInfo(original);
                foreach (Patch p in info.Prefixes.Concat(info.Postfixes))
                {
                    if (p.owner != pHarmony.Id || Guarded(p.PatchMethod)) continue;
                    bad.Add($"{p.PatchMethod.DeclaringType?.Name}.{p.PatchMethod.Name} → {original.DeclaringType?.Name}.{original.Name}");
                }
            }
            bad.Sort(StringComparer.Ordinal);
            foreach (string line in bad) Perf.Dev.Log("@unguarded " + line);
            Perf.Dev.Log($"@audit {bad.Count} 个补丁没有兜住异常");
        }

        public static LoyaltyDelegateCalc Loyalty(Sys pSys, string pWhere, LoyaltyDelegateCalc pCalc, LoyaltyDelegateCalc pVanilla = null) =>
            new GuardedLoyalty { Sys = pSys, Where = pWhere, Calc = pCalc, Vanilla = VanillaOf(pVanilla) }.Run;

        public static OpinionDelegateCalc Opinion(Sys pSys, string pWhere, OpinionDelegateCalc pCalc, OpinionDelegateCalc pVanilla = null) =>
            new GuardedOpinion { Sys = pSys, Where = pWhere, Calc = pCalc, Vanilla = VanillaOf(pVanilla) }.Run;

        // 热重载时剥离上一版包装委托，还原原版委托引用
        internal static T VanillaOf<T>(T pCalc) where T : Delegate
        {
            object target = pCalc?.Target;
            string type = target?.GetType().Name;
            return type == nameof(GuardedLoyalty) || type == nameof(GuardedOpinion)
                ? Traverse.Create(target).Field(nameof(GuardedLoyalty.Vanilla)).GetValue<T>()
                : pCalc;
        }

        sealed class GuardedLoyalty
        {
            public Sys Sys;
            public string Where;
            public LoyaltyDelegateCalc Calc, Vanilla;

            public int Run(City pCity)
            {
                if (On(Sys))
                {
                    try { return Calc(pCity); }
                    catch (Exception e) { Fail(Sys, Where, e); }
                }
                return Vanilla?.Invoke(pCity) ?? 0;
            }
        }

        sealed class GuardedOpinion
        {
            public Sys Sys;
            public string Where;
            public OpinionDelegateCalc Calc, Vanilla;

            public int Run(Kingdom pMain, Kingdom pTarget)
            {
                if (On(Sys))
                {
                    try { return Calc(pMain, pTarget); }
                    catch (Exception e) { Fail(Sys, Where, e); }
                }
                return Vanilla?.Invoke(pMain, pTarget) ?? 0;
            }
        }

        static bool Guarded(MethodInfo pMethod) =>
            pMethod.IsDefined(typeof(SafeByAttribute)) || (pMethod.DeclaringType?.IsDefined(typeof(SafeByAttribute)) ?? false)
            || (pMethod.GetMethodBody()?.ExceptionHandlingClauses.Any(c => c.Flags == ExceptionHandlingClauseOptions.Clause) ?? false);
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class SafeByAttribute : Attribute
    {
        public SafeByAttribute(string pReason) { }
    }
}
