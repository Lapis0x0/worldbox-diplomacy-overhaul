using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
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
        // 异常可能来自并行线程，通知延后至主线程帧首发送；同一来源每局只通知一次
        static readonly HashSet<string> _tipped = new HashSet<string>();
        static readonly Queue<Verdict> _pendingTips = new Queue<Verdict>();

        public static void ActorFailed(Actor pActor, string pStep, Exception pError)
        {
            Contain($"单位 {pActor?.asset?.id} 的 {pStep}", pError);
            if (pActor == null || !pActor.isAlive()) return;
            _failures.TryGetValue(pActor.data.id, out int n);
            _failures[pActor.data.id] = ++n;
            try
            {
                if (n >= 2) pActor.removeFromArmy();
                pActor.cancelAllBeh();
            }
            catch (Exception e) { Contain($"单位 {pActor.asset?.id} 出错后的恢复", e); }
        }

        // 本模组自身逻辑抛出的异常：堆栈未指向其他模组时归本模组
        public static void Report(string pWhere, Exception pError, string pSubject = null) => Record(pWhere, pError, pSubject, true);

        // 从原版循环拦下的异常：没有证据时不归给任何一方
        public static void Contain(string pWhere, Exception pError, string pSubject = null) => Record(pWhere, pError, pSubject, false);

        // 首次与达到持续阈值时记录堆栈。只有本模组的异常记 Error：原版收到首条 Error 会自动弹出控制台
        static void Record(string pWhere, Exception pError, string pSubject, bool pOwnCode)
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
            Verdict verdict = Culprit.Of(pError, pOwnCode);
            if (persistent && verdict.Blame != Blame.Unknown)
            {
                lock (_spots)
                {
                    if (_tipped.Add(verdict.Blame + "|" + verdict.Name)) _pendingTips.Enqueue(verdict);
                }
            }
            bool own = verdict.Blame == Blame.Self;
            string head = (own ? "[外交大修] " : "[异常隔离] ") + pWhere + (pSubject == null ? "" : $"（{pSubject}）");
            Action<object> log = own ? (Action<object>)Debug.LogError : Debug.LogWarning;
            if (first) log($"{head} 出错，{verdict.Detail}，已跳过本次执行：{pError}");
            if (persistent) log($"{head} 持续出错，{verdict.Detail}，{PersistWindowSeconds} 秒内 {count} 次：{pError}");
        }

        public static void Tick()
        {
            if (_pendingTips.Count == 0) return;
            lock (_spots)
            {
                try
                {
                    while (_pendingTips.Count > 0)
                    {
                        Verdict v = _pendingTips.Dequeue();
                        if (v.Blame == Blame.Self) WorldLogs.Notice(WorldLogs.Isolation);
                        else WorldLogs.Notice(v.Blame == Blame.Mod ? WorldLogs.IsolationMod : WorldLogs.IsolationSpecies, v.Name);
                    }
                }
                catch (Exception e) { Debug.LogError($"[外交大修] 异常提示出错：{e}"); }
            }
        }

        public static void Reset()
        {
            lock (_spots)
            {
                _spots.Clear();
                _tipped.Clear();
                _pendingTips.Clear();
            }
            _failures.Clear();
        }
    }

    enum Blame
    {
        Unknown,
        Self,
        Mod,
        Species
    }

    struct Verdict
    {
        public Blame Blame;
        public string Name;
        public string Detail;
    }

    // 异常归因：依次依据堆栈中的模组、捕获位置、损坏的单位数据；均无证据时为 Unknown
    static class Culprit
    {
        public static Verdict Of(Exception pError, bool pOwnCode)
        {
            try
            {
                while (pError is AggregateException agg && agg.InnerException != null) pError = agg.InnerException;
                StackFrame[] frames = new StackTrace(pError, false).GetFrames() ?? new StackFrame[0];
                // 末帧是捕获异常的方法：本模组接管的原版循环中即为本模组代码，不构成证据
                for (int i = 0; i < frames.Length - 1; i++)
                {
                    // 打过补丁的方法为动态方法，无所属类型；其中的补丁各有独立栈帧，跳过不影响判断。
                    // 不用 Harmony.GetMethodFromStackframe：HarmonyX 2.9 对未打补丁的方法抛空引用
                    Assembly asm = frames[i].GetMethod()?.DeclaringType?.Assembly;
                    if (asm == null) continue;
                    if (asm == typeof(Culprit).Assembly) return Self;
                    string mod = ModOf(asm);
                    if (mod != null) return new Verdict { Blame = Blame.Mod, Name = mod, Detail = $"出错的代码在模组 {mod} 里" };
                }
                if (pOwnCode) return Self;
                // 遍历单位仅限主线程
                if (ThreadHelper.isMainThread() && Orphan(out bool undefined) is Actor orphan)
                {
                    string id = orphan.asset?.id;
                    return undefined
                        ? new Verdict { Blame = Blame.Species, Name = id, Detail = $"疑似由单位 {id} 引起（野生王国 {orphan.asset.kingdom_id_wild} 未登记，单位没有所属国家）" }
                        : new Verdict { Detail = $"来源未确定（单位 {id} 没有所属国家）" };
                }
            }
            catch (Exception e) { return pOwnCode ? Self : new Verdict { Detail = $"来源未确定（归因失败：{e.GetType().Name}）" }; }
            return new Verdict { Detail = "来源未确定" };
        }

        static Verdict Self => new Verdict { Blame = Blame.Self, Detail = "出错的代码在外交大修里" };

        // 没有所属国家的存活单位会使原版每帧的单位分类抛空引用，整个模拟停摆。
        // 物种的野生王国未登记时（pUndefined），该物种生成的单位必然如此，优先返回
        public static Actor Orphan(out bool pUndefined)
        {
            pUndefined = false;
            Actor found = null;
            foreach (Actor a in World.world.units)
            {
                if (a == null || !a.isAlive() || a.kingdom != null) continue;
                if (a.asset != null && World.world.kingdoms_wild.get(a.asset.kingdom_id_wild) == null)
                {
                    pUndefined = true;
                    return a;
                }
                if (found == null) found = a;
            }
            return found;
        }

        // NML 源码模组的程序集名为 UID，预编译模组按入口类型所在程序集识别
        static string ModOf(Assembly pAsm)
        {
            string asmName = pAsm.GetName().Name;
            foreach (NeoModLoader.api.IMod mod in NeoModLoader.WorldBoxMod.LoadedMods)
            {
                NeoModLoader.api.ModDeclare decl = mod?.GetDeclaration();
                if (decl == null || (decl.UID != asmName && mod.GetType().Assembly != pAsm)) continue;
                return string.IsNullOrEmpty(decl.Name) ? asmName : decl.Name;
            }
            return null;
        }
    }

    // 接管 BatchActors 批处理循环，逐单位隔离异常，避免波及同批单位
    [HarmonyPatch(typeof(BatchActors), nameof(BatchActors.b4_checkTaskVerifier))]
    static class Patch_IsolateVerifier
    {
        static bool Prefix(BatchActors __instance)
        {
            if (!__instance.check(__instance._cur_container) || World.world.isPaused()) return false;
            Actor[] array = __instance._array;
            int count = __instance._count;
            float elapsed = __instance._elapsed;
            for (int i = 0; i < count; i++)
            {
                try { array[i].b4_checkTaskVerifier(elapsed); }
                catch (Exception e) { Isolation.ActorFailed(array[i], "b4_checkTaskVerifier", e); }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(BatchActors), nameof(BatchActors.b6_0_updateDecision))]
    static class Patch_IsolateDecision
    {
        static bool Prefix(BatchActors __instance)
        {
            if (!__instance.check(__instance._cur_container) || World.world.isPaused()) return false;
            Actor[] array = __instance._array;
            int count = __instance._count;
            float elapsed = __instance._elapsed;
            for (int i = 0; i < count; i++)
            {
                try { array[i].b6_0_updateDecision(elapsed); }
                catch (Exception e) { Isolation.ActorFailed(array[i], "b6_0_updateDecision", e); }
            }
            __instance._cur_container.Clear();
            return false;
        }
    }

    [HarmonyPatch(typeof(BatchActors), nameof(BatchActors.b6_updateAI))]
    static class Patch_IsolateActorAI
    {
        static bool Prefix(BatchActors __instance)
        {
            if (!__instance.check(__instance._cur_container) || World.world.isPaused()) return false;
            Actor[] array = __instance._array;
            int count = __instance._count;
            float elapsed = __instance._elapsed;
            for (int i = 0; i < count; i++)
            {
                try { array[i].b6_updateAI(elapsed); }
                catch (Exception e) { Isolation.ActorFailed(array[i], "b6_updateAI", e); }
            }
            return false;
        }
    }

    // Mono 泛型共享使 Batch<Actor> 补丁对所有引用类型 Batch<T> 生效
    [HarmonyPatch(typeof(Batch<Actor>), "runUpdater")]
    static class Patch_IsolateJob
    {
        static Exception Finalizer(Exception __exception, object pObj)
        {
            if (__exception != null) Isolation.Contain($"批处理任务 {Traverse.Create(pObj).Field("id").GetValue<string>()}", __exception);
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
            if (__exception != null) Isolation.Contain($"原版 {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}", __exception);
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
            Isolation.Contain($"原版 {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}", __exception, Describe(__instance));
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
            catch (Exception e) { Isolation.Contain($"原版 {__originalMethod.DeclaringType?.Name} 出错后的恢复", e); }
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
                    Isolation.Contain($"弹道 {p.asset?.id}", e);
                    p.setState(ProjectileState.ToRemove);
                }
            }
            return false;
        }
    }
}
