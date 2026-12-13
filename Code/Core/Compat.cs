using System;
using System.Collections.Generic;
using HarmonyLib;
using Debug = UnityEngine.Debug;

namespace DiplomacyOverhaul
{
    // 原版反序列化外交关系时按 ID 重建王国引用，缺失时留空但保留条目，后续好感计算将抛空引用；读取时补全
    [HarmonyPatch(typeof(DiplomacyManager), nameof(DiplomacyManager.getRelation))]
    static class Patch_RelationRefs
    {
        static void Postfix(Kingdom pK1, Kingdom pK2, DiplomacyRelation __result)
        {
            try
            {
                if (__result == null || (__result.kingdom1 != null && __result.kingdom2 != null)) return;
                Kingdom a = pK1.id == __result.data.kingdom1_id ? pK1 : pK2;
                __result.kingdom1 = a;
                __result.kingdom2 = a == pK1 ? pK2 : pK1;
            }
            catch (Exception e) { Isolation.Report("补全关系的王国引用", e); }
        }
    }

    // 隔离单项好感异常：原版单项抛异常会中断整次计算并向上传播，此处单项记 0 并按 ID 去重日志
    [HarmonyPatch(typeof(KingdomOpinion), nameof(KingdomOpinion.calculate))]
    static class Patch_OpinionCalculate
    {
        static readonly HashSet<string> _reported = new HashSet<string>();

        static bool Prefix(KingdomOpinion __instance, Kingdom pMain, Kingdom pTarget)
        {
            __instance.total = 0;
            __instance.results.Clear();
            foreach (OpinionAsset asset in AssetManager.opinion_library.list)
            {
                int value;
                try
                {
                    value = asset.calc(pMain, pTarget);
                }
                catch (Exception e)
                {
                    if (_reported.Add(asset.id))
                        Debug.LogError($"[外交大修] 好感项 {asset.id} 出错，已按 0 计算（{pMain?.data?.name} → {pTarget?.data?.name}）：{e}");
                    continue;
                }
                __instance.total += value;
                if (value != 0) __instance.results.Add(asset, value);
            }
            return false;
        }
    }

    // 原版销毁王国会清空 asset；若飞行中弹道仍引用已销毁王国，索敌读取 asset 将每帧抛空引用并阻断后续模拟与渲染。
    // 异常回退至射手当前王国，否则判为未命中
    [HarmonyPatch(typeof(Projectile), "checkHitOnNearbyUnits")]
    static class Patch_ProjectileKingdom
    {
        static bool Prefix(Projectile __instance, ref AttackDataResult __result)
        {
            try
            {
                Kingdom k = __instance.kingdom;
                if (k == null || k.asset != null || __instance.isTargetReached()) return true;
                BaseSimObject shooter = __instance.by_who;
                Kingdom now = shooter != null && !shooter.isRekt() ? shooter.kingdom : null;
                ProjectileGuard.Warn($"弹道 {__instance.asset?.id} 记下的国家已销毁，射手 {(shooter as Actor)?.asset?.id ?? shooter?.GetType().Name}"
                    + $"{(now == null ? "已不在" : now.asset == null ? "的国家也已销毁，按没射中处理" : " 的国家还在，改用它")}");
                if (now != null && now.asset != null)
                {
                    __instance.kingdom = now;
                    return true;
                }
                __result = AttackDataResult.Miss;
                return false;
            }
            catch (Exception e)
            {
                Isolation.Report("弹道的国家检查", e);
                return true;
            }
        }
    }

    public static class ProjectileGuard
    {
        static readonly HashSet<string> _reported = new HashSet<string>();

        // 诊断：记录王国移除时仍有飞行中弹道的调用栈
        public static void OnKingdomRemoved(Kingdom pKingdom)
        {
            int flying = 0;
            foreach (Projectile p in World.world.projectiles.list)
                if (p.kingdom == pKingdom && !p.isTargetReached() && !p.isFinished()) flying++;
            if (flying == 0) return;
            Warn($"王国 {pKingdom.data?.name} 被移除时还有 {flying} 支箭在飞，移除自：{Environment.StackTrace}");
        }

        public static void Warn(string pMessage)
        {
            if (_reported.Add(pMessage)) Debug.LogWarning("[外交大修] " + pMessage);
        }
    }

    // 建国中途异常可能残留无 asset 的空王国；原版移除前写灭亡日志读取颜色会抛空引用，阻断移除并每帧复现。无 asset 时跳过日志
    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logKingdomDestroyed))]
    static class Patch_BrokenKingdomLog
    {
        static bool Prefix(Kingdom pKingdom)
        {
            try
            {
                if (pKingdom == null || pKingdom.asset != null) return true;
                ProjectileGuard.Warn($"王国 {pKingdom.data?.name} 没有王国类型，跳过灭亡日志照常移除");
                return false;
            }
            catch (Exception e)
            {
                Isolation.Report("残缺王国的灭亡日志", e);
                return true;
            }
        }
    }
}
