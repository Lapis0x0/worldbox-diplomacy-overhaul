using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using NeoModLoader.General;
using Debug = UnityEngine.Debug;

namespace DiplomacyOverhaul
{
    // 原版每帧模拟循环缺少异常隔离，单个对象持续抛异常会阻断同帧后续更新与渲染。
    // 此处按任务与对象粒度隔离异常；重复失败的单位取消当前行为并移出军队
    public static class Isolation
    {
        const int PersistCount = 10;
        const double PersistWindowSeconds = 60;

        class Spot
        {
            public double windowStart;
            public int count;
            public bool persistent;
        }

        // 按位置与异常类型去重，避免持续异常时频繁采集堆栈
        static readonly Dictionary<string, Spot> _spots = new Dictionary<string, Spot>();
        static readonly Dictionary<long, int> _failures = new Dictionary<long, int>();
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static bool _tipped;
        static bool _pendingTip;

        public static void ActorFailed(Actor pActor, string pStep, Exception pError)
        {
            Report($"单位 {pActor?.asset?.id} 的 {pStep}", pError);
            if (pActor == null || !pActor.isAlive()) return;
            _failures.TryGetValue(pActor.data.id, out int n);
            _failures[pActor.data.id] = ++n;
            try
            {
                if (n >= 2) pActor.removeFromArmy();
                pActor.cancelAllBeh();
            }
            catch (Exception e) { Report($"单位 {pActor.asset?.id} 出错后的恢复", e); }
        }

        // 首次与达到持续阈值时记录堆栈；归因到原版或其他模组的异常降级为 Warning 且不弹窗，避免触发原版控制台误报本模组
        public static void Report(string pWhere, Exception pError, string pSubject = null)
        {
            string key = pWhere + "|" + pError.GetType().Name;
            double now = _clock.Elapsed.TotalSeconds;
            bool first = false, persistent = false;
            int count;
            lock (_spots)
            {
                if (!_spots.TryGetValue(key, out Spot spot))
                {
                    spot = new Spot { windowStart = now };
                    _spots[key] = spot;
                    first = true;
                }
                if (now - spot.windowStart > PersistWindowSeconds)
                {
                    spot.windowStart = now;
                    spot.count = 0;
                }
                count = ++spot.count;
                if (!spot.persistent && spot.count >= PersistCount)
                    spot.persistent = persistent = true;
            }
            if (!first && !persistent) return;
            string mod = Culprit.Of(pError, out bool vanilla);
            bool others = mod != null || vanilla;
            if (persistent && !others)
            {
                lock (_spots)
                {
                    if (!_tipped) _tipped = _pendingTip = true;
                }
            }
            string subject = pSubject == null ? "" : $"（{pSubject}）";
            string from = mod != null ? $"出错的代码在模组 {mod} 里，" : vanilla ? "出错的代码在原版里，" : "";
            Action<object> log = others ? (Action<object>)Debug.LogWarning : Debug.LogError;
            if (first) log($"[外交大修] {pWhere}{subject} 出错，{from}已跳过，其余照常更新：{pError}");
            if (persistent) log($"[外交大修] {pWhere}{subject} 持续出错，{from}{PersistWindowSeconds} 秒内 {count} 次：{pError}");
        }

        public static void Tick()
        {
            lock (_spots)
            {
                if (!_pendingTip) return;
                _pendingTip = false;
            }
            try { WorldLogs.Notice(WorldLogs.Isolation); }
            catch (Exception e) { Debug.LogError($"[外交大修] 异常保护的提示出错：{e}"); }
        }

        public static void Reset()
        {
            lock (_spots)
            {
                _spots.Clear();
                _tipped = _pendingTip = false;
            }
            _failures.Clear();
        }
    }

    // 跳过运行时与框架栈帧，将异常归因到首个非本模组/NML 栈帧；AggregateException 解包至内部异常
    static class Culprit
    {
        static readonly Dictionary<Assembly, string> _names = new Dictionary<Assembly, string>();

        public static string Of(Exception pError, out bool pVanilla)
        {
            pVanilla = false;
            try
            {
                while (pError is AggregateException agg && agg.InnerException != null) pError = agg.InnerException;
                StackFrame[] frames = new StackTrace(pError, false).GetFrames();
                if (frames == null) return null;
                foreach (StackFrame frame in frames)
                {
                    // Harmony 补丁方法在栈中为动态方法，需还原为原始方法以识别归属程序集
                    MethodBase method = Harmony.GetMethodFromStackframe(frame);
                    Type type = method?.DeclaringType;
                    if (type == null) return null;
                    Assembly asm = type.Assembly;
                    string name = asm.GetName().Name;
                    if (IsRuntime(name)) continue;
                    if (name.StartsWith("Assembly-CSharp"))
                    {
                        pVanilla = true;
                        return null;
                    }
                    if (asm == typeof(Culprit).Assembly || name == "NeoModLoader") return null;
                    return NameOf(asm, type);
                }
            }
            catch { }
            return null;
        }

        static bool IsRuntime(string pName)
        {
            return pName == "mscorlib" || pName == "netstandard" || pName == "System" || pName.StartsWith("System.")
                || pName.StartsWith("Mono.") || pName == "UnityEngine" || pName.StartsWith("UnityEngine.")
                || pName == "0Harmony" || pName.StartsWith("MonoMod");
        }

        // 依次按 NML 源码程序集名（UID）、入口程序集与命名空间识别来源模组
        static string NameOf(Assembly pAsm, Type pType)
        {
            lock (_names)
            {
                if (_names.TryGetValue(pAsm, out string cached)) return cached;
                string asmName = pAsm.GetName().Name;
                string name = null;
                foreach (NeoModLoader.api.IMod mod in NeoModLoader.WorldBoxMod.LoadedMods)
                {
                    NeoModLoader.api.ModDeclare decl = mod?.GetDeclaration();
                    if (decl == null) continue;
                    if (decl.UID == asmName || mod.GetType().Assembly == pAsm)
                    {
                        name = decl.Name;
                        break;
                    }
                }
                if (string.IsNullOrEmpty(name)) name = pType.Namespace ?? asmName;
                _names[pAsm] = name;
                return name;
            }
        }
    }

    // Mono 泛型共享使 Batch<Actor> 补丁对所有引用类型 Batch<T> 生效
    [HarmonyPatch(typeof(Batch<Actor>), "runUpdater")]
    static class Patch_IsolateJob
    {
        static Exception Finalizer(Exception __exception, object pObj)
        {
            if (__exception != null) Isolation.Report($"批处理任务 {Traverse.Create(pObj).Field("id").GetValue<string>()}", __exception);
            return null;
        }
    }

    // 隔离原版帧级子系统更新，避免单环节异常中断后续模拟、输入与渲染
    [HarmonyPatch]
    static class Patch_IsolateFrame
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "updateSimulation", "updateCities", "updateActors", "updateBuildings", "updateWorldBehaviours", "updateMapLayers", "renderStuff" })
                yield return AccessTools.Method(typeof(MapBox), name);
            foreach (Type manager in new[] { typeof(ArmyManager), typeof(KingdomManager), typeof(DiplomacyManager), typeof(SubspeciesManager), typeof(PlotManager),
                         typeof(ClanManager), typeof(AllianceManager), typeof(WarManager), typeof(StatusManager) })
                yield return AccessTools.Method(manager, "update", new[] { typeof(float) });
            yield return AccessTools.Method(typeof(NameplateManager), "update");
            yield return AccessTools.Method(typeof(PlayerControl), "updateControls");
        }

        static Exception Finalizer(Exception __exception, MethodBase __originalMethod)
        {
            if (__exception != null) Isolation.Report($"原版 {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}", __exception);
            return null;
        }
    }

    // 隔离逐对象更新并重置易卡死状态：王国结束当前 AI 任务并冷却（防止原版 AI 停滞），密谋取消，状态结束
    [HarmonyPatch]
    static class Patch_IsolateObjects
    {
        const float KingdomRest = 5f;

        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(City), nameof(City.update));
            yield return AccessTools.Method(typeof(War), nameof(War.update));
            yield return AccessTools.Method(typeof(Kingdom), nameof(Kingdom.updateCiv));
            yield return AccessTools.Method(typeof(Alliance), nameof(Alliance.update));
            yield return AccessTools.Method(typeof(Clan), nameof(Clan.checkMembersForNewChief));
            yield return AccessTools.Method(typeof(Army), nameof(Army.checkCaptainExistence));
            yield return AccessTools.Method(typeof(Plot), nameof(Plot.updateProgress));
            yield return AccessTools.Method(typeof(Plot), nameof(Plot.updateAnimations));
            yield return AccessTools.Method(typeof(Status), nameof(Status.update));
            yield return AccessTools.Method(typeof(Status), nameof(Status.updateAnimationFrame));
        }

        static Exception Finalizer(Exception __exception, object __instance, MethodBase __originalMethod)
        {
            if (__exception == null) return null;
            Isolation.Report($"原版 {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}", __exception, Describe(__instance));
            try
            {
                switch (__instance)
                {
                    case Kingdom k:
                        k.ai?.setTaskBehFinished();
                        k.timer_action = KingdomRest;
                        break;
                    case Plot p:
                        World.world.plots.cancelPlot(p);
                        break;
                    case Status st:
                        st.finish();
                        break;
                }
            }
            catch (Exception e) { Isolation.Report($"原版 {__originalMethod.DeclaringType?.Name} 出错后的恢复", e); }
            return null;
        }

        static string Describe(object pObject)
        {
            switch (pObject)
            {
                case Kingdom k: return k.data?.name;
                case City c: return c.data?.name;
                case Plot p: return p.getAsset()?.id;
                case Status st: return st.asset?.id;
                default: return null;
            }
        }
    }

    // 隔离逐弹道更新：原版单支弹道异常会中断后续弹道的王国登记与更新，导致王国被提前移除；异常弹道直接标记移除
    [HarmonyPatch(typeof(ProjectileManager), "updateProjectiles")]
    static class Patch_IsolateProjectiles
    {
        static bool Prefix(ProjectileManager __instance, float pElapsed)
        {
            Dictionary<Kingdom, bool> kingdoms = __instance._kingdoms;
            kingdoms.Clear();
            List<Projectile> list = __instance.list;
            for (int i = 0; i < list.Count; i++)
            {
                Projectile p = list[i];
                try
                {
                    if (!p.isTargetReached()) kingdoms[p.kingdom] = true;
                    p.update(pElapsed);
                }
                catch (Exception e)
                {
                    Isolation.Report($"弹道 {p.asset?.id}", e);
                    p.setState(ProjectileState.ToRemove);
                }
            }
            return false;
        }
    }
}
