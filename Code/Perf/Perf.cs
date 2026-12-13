using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    // Code/Perf/ 顶层文件会独立打包至 packages/performance-overhaul/，此处仅可依赖 PerfHost
    public static class Perf
    {
        static bool _enabled;
        static readonly HashSet<string> _failed = new HashSet<string>();

        public static void Start()
        {
            Apply(PerfHost.Enabled);
        }

        public static void Refresh() => Apply(PerfHost.Enabled);

        internal static void Tick()
        {
            bool on = PerfHost.Enabled;
            if (on != _enabled) Apply(on);
        }

        static void Apply(bool pOn)
        {
            // 关闭期间增量索引未同步，重新启用时需全量重建
            if (pOn && !_enabled)
            {
                CityBuildings.ForceAll();
                SimZones.Invalidate();
                Favorites.SetDirty();
            }
            _enabled = pOn;
            foreach (FieldInfo field in Opt.All())
            {
                if (field.Name == nameof(Opt.verify)) continue;
                bool failed;
                lock (_failed) failed = _failed.Contains(field.Name);
                field.SetValue(null, pOn && !failed && PerfHost.Allowed(field.Name));
            }
        }

        // 可能在并行工作线程调用，需加锁保护 _failed
        public static void Fail(string pOpt, Exception pError)
        {
            lock (_failed)
            {
                if (!_failed.Add(pOpt)) return;
            }
            Opt.Set(pOpt, false);
            Debug.LogError($"[{PerfHost.Name}] 性能优化 {pOpt} 出错，已关闭这一项，改用原版逻辑：{pError}");
        }
    }

    [SafeBy("只读设置开关")]
    [HarmonyPatch(typeof(MapBox), "Update")]
    static class Perf_Tick
    {
        static void Prefix() => Perf.Tick();
    }
}
