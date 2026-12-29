using System;
using HarmonyLib;
using UnityPools;

namespace DiplomacyOverhaul
{
    [SafeBy("只弹提示")]
    [HarmonyPatch(typeof(MapBox), "Update")]
    static class Hook_FrameStart
    {
        static void Prefix()
        {
            Safety.Tick();
            Isolation.Tick();
        }
    }

    [SafeBy("只重置标记")]
    [HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    static class Hook_ClearWorld
    {
        static void Postfix()
        {
            Safety.Reset();
            Isolation.Reset();
            WorldCache.Clear();
        }
    }

    [HarmonyPatch(typeof(Kingdom), nameof(Kingdom.setKing))]
    static class Hook_SetKing
    {
        static void Postfix(Kingdom __instance, Actor pActor, bool pFromLoad)
        {
            if (Safety.On(Sys.Government))
            {
                try { Lineage.MarkOffice(pActor); }
                catch (Exception e) { Safety.Fail(Sys.Government, "国王任职标记", e); }
            }
            if (!pFromLoad && Safety.On(Sys.Situation))
            {
                try { Regency.OnAccession(__instance, pActor); }
                catch (Exception e) { Safety.Fail(Sys.Situation, "新君登基", e); }
            }
        }
    }

    [HarmonyPatch(typeof(City), nameof(City.joinAnotherKingdom))]
    static class Hook_CityChanged
    {
        static bool Prefix(City __instance, ref Kingdom pNewSetKingdom, bool pCaptured, out (Kingdom from, bool capital, bool last) __state)
        {
            // 先记录原属国与首都状态，后续分封可能修改 pNewSetKingdom
            __state = (__instance.kingdom, pCaptured && __instance.isCapitalCity(), false);
            if (Safety.On(Sys.Military))
            {
                try { __state.last = !Guard.Evacuate(__instance) && !pCaptured; }
                catch (Exception e) { Safety.Fail(Sys.Military, "城市换国家·禁军", e); }
            }
            if (!pCaptured || !Safety.On(Sys.Vassal)) return true;
            try { return !Feudal.TryConquest(__instance, ref pNewSetKingdom); }
            catch (Exception e) { Safety.Fail(Sys.Vassal, "城市换国家·分封", e); return __instance.kingdom == __state.from; }
        }

        static void Postfix(City __instance, (Kingdom from, bool capital, bool last) __state)
        {
            if (Safety.On(Sys.Cycle))
            {
                try { Cycle.OnCityChanged(__state.from, __instance.kingdom, __state.capital); }
                catch (Exception e) { Safety.Fail(Sys.Cycle, "城市换国家·周期", e); }
            }
            if (Safety.On(Sys.Reform))
            {
                try { Reforms.OnCityChanged(__instance, __state.from, __instance.kingdom); }
                catch (Exception e) { Safety.Fail(Sys.Reform, "城市换国家·改革", e); }
            }
            if (__state.last && Safety.On(Sys.Military))
            {
                try { Guard.HandOver(__state.from, __instance.kingdom); }
                catch (Exception e) { Safety.Fail(Sys.Military, "国家并入·禁军", e); }
            }
        }
    }

    // 城市自立：起事、分封与原版分裂均经此方法
    [HarmonyPatch(typeof(City), nameof(City.makeOwnKingdom))]
    static class Hook_CityFounds
    {
        static void Prefix(City __instance, Actor pActor, out (Kingdom from, bool last) __state)
        {
            __state = (__instance.kingdom, false);
            if (!Safety.On(Sys.Military)) return;
            try { __state.last = !Guard.Evacuate(__instance, pActor); }
            catch (Exception e) { Safety.Fail(Sys.Military, "城市自立·禁军", e); }
        }

        static void Postfix(City __instance, Kingdom __result, bool pRebellion, bool pFellApart, (Kingdom from, bool last) __state)
        {
            // 非起事、非分裂的自立为分封，此时附庸关系尚未建立，按和平移交处理
            if ((pRebellion || pFellApart) && Safety.On(Sys.Reform))
            {
                try { Reforms.OnCityChanged(__instance, __state.from, __result); }
                catch (Exception e) { Safety.Fail(Sys.Reform, "城市自立·改革", e); }
            }
            if (!__state.last || !Safety.On(Sys.Military)) return;
            try { Guard.HandOver(__state.from, __result); }
            catch (Exception e) { Safety.Fail(Sys.Military, "整国自立·禁军", e); }
        }
    }

    [HarmonyPatch(typeof(KingdomManager), nameof(KingdomManager.removeObject))]
    static class Hook_KingdomRemoved
    {
        static void Prefix(Kingdom pKingdom)
        {
            // 附庸系统熔断时仍需清理引用，防止其他系统访问已移除的宗主
            try { Vassals.OnKingdomRemoved(pKingdom); }
            catch (Exception e) { Safety.Fail(Sys.Vassal, "王国移除·释放附庸", e); }
            // 军事系统熔断时仍需清理引用，防止编队归入复用同一实例的新国
            try { Guard.OnKingdomRemoved(pKingdom); }
            catch (Exception e) { Safety.Fail(Sys.Military, "王国移除·禁军", e); }
            try { ProjectileGuard.OnKingdomRemoved(pKingdom); }
            catch (Exception e) { Isolation.Report("王国移除·弹道检查", e); }
        }
    }

    [HarmonyPatch(typeof(War), nameof(War.joinAttackers))]
    static class Hook_JoinAttackers
    {
        static void Postfix(War __instance, Kingdom pKingdom)
        {
            if (Safety.On(Sys.Peace))
            {
                try { PeaceTalks.RecordJoin(__instance, pKingdom); }
                catch (Exception e) { Safety.Fail(Sys.Peace, "加入攻方·和谈", e); }
            }
            if (Safety.On(Sys.Vassal))
            {
                try { VassalWars.OnJoinAttackers(__instance, pKingdom); }
                catch (Exception e) { Safety.Fail(Sys.Vassal, "附庸随宗主进攻", e); }
            }
        }
    }

    [HarmonyPatch(typeof(War), nameof(War.joinDefenders))]
    static class Hook_JoinDefenders
    {
        static void Postfix(War __instance, Kingdom pKingdom)
        {
            if (Safety.On(Sys.Peace))
            {
                try { PeaceTalks.RecordJoin(__instance, pKingdom); }
                catch (Exception e) { Safety.Fail(Sys.Peace, "加入守方·和谈", e); }
            }
            if (Safety.On(Sys.Vassal))
            {
                try { VassalWars.OnJoinDefenders(__instance, pKingdom); }
                catch (Exception e) { Safety.Fail(Sys.Vassal, "宗主附庸一起防守", e); }
            }
        }
    }

    [HarmonyPatch(typeof(WarManager), nameof(WarManager.endWar))]
    static class Hook_EndWar
    {
        // 需在原版结算胜负前执行，避免独立战争结局已改写附庸关系
        static void Prefix(War pWar, WarWinner pWinner)
        {
            bool skip;
            try { skip = pWar == null || !pWar.isAlive() || pWar.hasEnded() || pWar.isTotalWar(); }
            catch (Exception e) { Isolation.Report("结束战争·判断", e); return; }
            if (skip) return;
            if (Safety.On(Sys.Cycle))
            {
                try { Cycle.OnWarEnded(pWar, pWinner); }
                catch (Exception e) { Safety.Fail(Sys.Cycle, "结束战争·周期", e); }
            }
            if (Safety.On(Sys.Vassal))
            {
                try { Integration.OnWarEnded(pWar, pWinner); }
                catch (Exception e) { Safety.Fail(Sys.Vassal, "结束战争·并入", e); }
            }
        }

        static void Postfix(War pWar, WarWinner pWinner)
        {
            if (!Safety.On(Sys.Vassal)) return;
            try { Independence.OnWarEnded(pWar, pWinner); }
            catch (Exception e) { Safety.Fail(Sys.Vassal, "结束战争·独立", e); }
        }
    }

    [HarmonyPatch(typeof(TooltipLibrary), "showKingdomTrait")]
    static class Hook_KingdomTraitTooltip
    {
        static void Postfix(Tooltip pTooltip, TooltipData pData)
        {
            if (Safety.On(Sys.Cycle))
            {
                try { MandateTooltip.Show(pTooltip, pData); }
                catch (Exception e) { Safety.Fail(Sys.Cycle, "特质提示·天命", e); }
            }
            if (Safety.On(Sys.Vassal))
            {
                try { IntegrationTooltip.Show(pTooltip, pData); }
                catch (Exception e) { Safety.Fail(Sys.Vassal, "特质提示·并入", e); }
            }
        }
    }

    // fillPlotsToTry 会对普通密谋与宗教仪式分别调用一次
    [HarmonyPatch(typeof(BehTryNewPlot), "fillRandomPlots")]
    static class Hook_PlotPool
    {
        static void Postfix(Actor pActor, ListPool<PlotAsset> pPotPlots)
        {
            if (Safety.On(Sys.Peace))
            {
                try { PeaceTalks.RemoveVanillaStopWar(pPotPlots); }
                catch (Exception e) { Safety.Fail(Sys.Peace, "密谋池·去掉原版停战", e); }
            }
            if (Safety.On(Sys.Vassal))
            {
                try { Vassals.RemoveAlliancePlots(pActor, pPotPlots); }
                catch (Exception e) { Safety.Fail(Sys.Vassal, "密谋池·附庸", e); }
            }
            Motives.Filter(pActor, pPotPlots);
        }
    }
}
