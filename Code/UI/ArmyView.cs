using System;
using HarmonyLib;
using NeoModLoader.General;

namespace DiplomacyOverhaul
{
    static class ArmyOrderText
    {
        internal const string Key = "vd_army_order";
        const string DutyKey = "vd_army_duty";

        internal static string Of(Army pArmy, out string pColor, out string pKey)
        {
            pColor = "#80FF8C";
            pKey = Key;
            if (!Orders.IsCommanded(pArmy))
            {
                pColor = "#C8D2E6";
                pKey = DutyKey;
                return GuardAI.Duty(pArmy);
            }
            if (Orders.IsForced(pArmy))
            {
                pColor = "#FF7366";
                return LM.Get("vd_army_order_attack").Replace("$city$", Orders.Target(pArmy)?.name);
            }
            City garrison = Orders.GetGarrison(pArmy);
            if (garrison != null) return LM.Get("vd_army_order_garrison").Replace("$city$", garrison.name);
            return LM.Get("vd_army_order_hold");
        }
    }

    [HarmonyPatch(typeof(TooltipLibrary), "showArmy")]
    static class Patch_ArmyTooltip
    {
        internal static Army Current;

        [SafeBy("只读一个字段存起来")]
        static void Prefix(TooltipData pData)
        {
            Current = pData?.army;
        }

        static void Postfix(Tooltip pTooltip)
        {
            if (!Safety.On(Sys.Interface))
            {
                Current = null;
                return;
            }
            try
            {
                if (Current != null) Patch_ArmyTooltipLine.Add(pTooltip);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "军队提示框", e); }
            Current = null;
        }
    }

    [HarmonyPatch(typeof(Tooltip), nameof(Tooltip.addLineText))]
    static class Patch_ArmyTooltipLine
    {
        static void Postfix(Tooltip __instance, string pID)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                if (pID == "captain" && Patch_ArmyTooltip.Current != null) Add(__instance);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "军队提示框命令行", e); }
        }

        internal static void Add(Tooltip pTooltip)
        {
            Army army = Patch_ArmyTooltip.Current;
            Patch_ArmyTooltip.Current = null;
            string text = ArmyOrderText.Of(army, out string color, out string key);
            if (text != null) pTooltip.addLineText(key, text, color);
        }
    }

    [HarmonyPatch(typeof(ArmyWindow), nameof(ArmyWindow.showStatsRows))]
    static class Patch_ArmyWindowOrder
    {
        // 精锐程度由低至高：灰、白、绿、蓝、金
        static readonly string[] QualityColors = { "#A8A89C", "#F3F3F3", "#8FE07A", "#5FC8FF", "#FFD84A" };

        static void Postfix(ArmyWindow __instance)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                string text = ArmyOrderText.Of(SelectedMetas.selected_army, out string color, out string key);
                if (text != null) __instance.showStatRow(key, text, color, MetaType.None, -1L, true, "iconArmy");
                Army army = SelectedMetas.selected_army;
                if (army == null) return;
                int quality = Training.Quality(army);
                __instance.showStatRow("vd_army_quality", LM.Get("vd_army_quality_" + quality), QualityColors[quality], MetaType.None, -1L, true, "iconLevels");
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "军队窗口命令行", e); }
        }
    }
}
