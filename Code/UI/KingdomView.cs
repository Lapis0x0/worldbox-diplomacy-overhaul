using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    [HarmonyPatch(typeof(KingdomWindow), "showStatsRows")]
    static class Patch_KingdomWindow
    {
        static readonly Dictionary<KingdomWindow, LocalizedText> _titles = new Dictionary<KingdomWindow, LocalizedText>();

        static LocalizedText FindTitle(KingdomWindow pWindow)
        {
            if (_titles.TryGetValue(pWindow, out LocalizedText cached) && cached != null) return cached;
            foreach (LocalizedText t in pWindow.GetComponentsInChildren<LocalizedText>(true))
            {
                if (t.key == Government.VanillaTitleKey || t.key.StartsWith(Government.CustomTitlePrefix) || t.key.StartsWith("kingdom_trait_vd_gov_"))
                {
                    _titles[pWindow] = t;
                    return t;
                }
            }
            return null;
        }

        static void UpdateTitle(KingdomWindow pWindow, Kingdom pKingdom)
        {
            LocalizedText title = FindTitle(pWindow);
            if (title == null) return;
            // 副标题中的宗主名与周期阶段含颜色标签，原版文本组件默认未开启富文本。
            UnityEngine.UI.Text text = title.GetComponent<UnityEngine.UI.Text>();
            if (text != null) text.supportRichText = true;
            title.setKeyAndUpdate(Government.TitleKey(pKingdom));
        }

        static readonly Dictionary<KingdomWindow, TipButton> _rulerButtons = new Dictionary<KingdomWindow, TipButton>();

        static void UpdateRulerButton(KingdomWindow pWindow, Kingdom pKingdom)
        {
            if (!_rulerButtons.TryGetValue(pWindow, out TipButton button) || button == null)
            {
                foreach (TipButton b in pWindow.GetComponentsInChildren<TipButton>(true))
                {
                    if (b.textOnClick == "button_button_king" || (b.textOnClick?.StartsWith("vd_title_button_") ?? false))
                    {
                        button = b;
                        break;
                    }
                }
                _rulerButtons[pWindow] = button;
            }
            if (button == null) return;
            button.textOnClick = Government.TitledKey(pKingdom, "vd_title_button");
            button.textOnClickDescription = Government.TitledKey(pKingdom, "vd_title_button_info");
        }

        static void Postfix(KingdomWindow __instance)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                Kingdom k = SelectedMetas.selected_kingdom;
                if (k == null) return;
                UpdateTitle(__instance, k);
                UpdateRulerButton(__instance, k);
                KingdomTabWindow.EnsureButtons(__instance);
                TreasuryWindow.Ensure(__instance);

                Kingdom lord = Vassals.GetOverlord(k);
                if (lord != null)
                {
                    __instance.showStatRow("vd_row_overlord", lord.data.name, MetaType.Kingdom, lord.getID(), "iconKingdom");
                }

                VassalsView.Show(__instance, k);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "王国窗口", e); }
        }
    }

    [HarmonyPatch(typeof(SelectedKingdom), "showStatsGeneral")]
    static class Patch_SelectedKingdomTreasury
    {
        // 金币格每次刷新只能写入一次：数值变化会触发 0.45 秒的滚动动画，
        // 若先由原版写入居民金币总和、再改写为国库，画面会从前者滚动到后者。
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> pCode)
        {
            MethodInfo shown = AccessTools.Method(typeof(Patch_SelectedKingdomTreasury), nameof(ShownMoney));
            int replaced = 0;
            foreach (CodeInstruction ins in pCode)
            {
                if (ins.operand is MethodInfo m && m.Name == "countTotalMoney")
                {
                    replaced++;
                    yield return new CodeInstruction(OpCodes.Call, shown).WithLabels(ins.labels).WithBlocks(ins.blocks);
                }
                else yield return ins;
            }
            if (replaced != 1) Debug.LogError($"[外交大修] SelectedKingdom.showStatsGeneral 里找到 {replaced} 处 countTotalMoney，预期 1 处");
        }

        static int ShownMoney(Kingdom pKingdom)
        {
            if (Safety.On(Sys.Interface))
            {
                try { return Treasury.Get(pKingdom); }
                catch (Exception e) { Safety.Fail(Sys.Interface, "选中王国国库", e); }
            }
            return pKingdom.countTotalMoney();
        }

        static void Postfix(SelectedKingdom __instance)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                foreach (StatsIconContainer c in __instance.stats_icons)
                {
                    StatsIcon icon = c.getIconViaId("i_money");
                    if (icon == null) continue;
                    if (icon.TryGetComponent(out TipButton tip))
                    {
                        tip.textOnClick = "vd_treasury";
                        tip.textOnClickDescription = "vd_treasury_info";
                    }
                }
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "选中王国国库提示", e); }
        }
    }

    [HarmonyPatch(typeof(StatsWindow), "showStatRow", typeof(string), typeof(object), typeof(string), typeof(MetaType), typeof(long), typeof(bool), typeof(string), typeof(string), typeof(TooltipDataGetter), typeof(bool))]
    static class Patch_KingdomTreasuryRow
    {
        static void Prefix(StatsWindow __instance, string pId)
        {
            if (pId != "tribute") return;
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                if (__instance is KingdomWindow)
                {
                    Kingdom k = SelectedMetas.selected_kingdom;
                    if (k == null) return;
                    float eff = Efficiency.Value(k);
                    __instance.showStatRow("vd_eff", Efficiency.Text(k), Efficiency.TierColor(eff), MetaType.None, -1L, false, "iconStewardship",
                        Efficiency.TipId, () => new TooltipData { kingdom = k });
                    __instance.showStatRow("vd_treasury", Treasury.Get(k), "#FFD84A", MetaType.None, -1L, false, "iconMoney");
                    if (!Military.On) return;
                    if (Policies.Value(k, Policies.Arms) > 0) __instance.showStatRow("vd_arms_standard", LM.Get(Armory.TierKey(k)), null, MetaType.None, -1L, false, "iconReforge");
                    float penalty = Guard.Penalty(k);
                    if (penalty > 0f) __instance.showStatRow("vd_guard_unpaid", UnpaidText.Of(penalty), UnpaidText.Color, MetaType.None, -1L, true, "iconArmy");
                }
                else if (__instance is CityWindow)
                {
                    City c = SelectedMetas.selected_city;
                    if (c == null) return;
                    string works = Buildings.On ? Works.GrantedText(c) : null;
                    if (works != null) __instance.showStatRow("vd_works_row", works, null, MetaType.None, -1L, false, "iconMoney");
                    if (!Military.On) return;
                    if (Guard.CountLocal(c) > 0) __instance.showStatRow("vd_arms_local_standard", LM.Get(Armory.TierKey(c)), null, MetaType.None, -1L, false, "iconReforge");
                    float penalty = Treasury.Penalty(c);
                    if (penalty > 0f) __instance.showStatRow("vd_unpaid", UnpaidText.Of(penalty), UnpaidText.Color, MetaType.None, -1L, true, "iconArmy");
                }
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "王国、城市窗口国库行", e); }
        }
    }

    static class UnpaidText
    {
        internal const string Color = "#FF8F7A";

        internal static string Of(float pPenalty) => "-" + Mathf.RoundToInt(pPenalty * 100f) + "%";
    }

    [HarmonyPatch(typeof(TooltipLibrary), "showCity", typeof(string), typeof(Tooltip), typeof(TooltipData))]
    static class Patch_CityTooltipUnpaid
    {
        internal static City Current;

        [SafeBy("只读一个字段存起来")]
        static void Prefix(TooltipData pData)
        {
            Current = pData?.city;
        }

        static void Postfix(Tooltip pTooltip, TooltipData pData)
        {
            Current = null;
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                City c = pData?.city;
                if (c == null) return;
                float penalty = Treasury.Penalty(c);
                if (penalty > 0f) pTooltip.addLineText("vd_unpaid", UnpaidText.Of(penalty), UnpaidText.Color);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "城市提示框欠饷", e); }
        }
    }

    // 在原版淡出/选中处理前替换附庸边界与行省填充色（保留原 alpha），优先级排在边界接管补丁之前以确保其读取替换色。
    [HarmonyPatch(typeof(ZoneCalculator), "checkFadeAndSelectionColors")]
    static class Patch_ZoneBorder
    {
        [HarmonyPriority(Priority.First + 1)]
        static void Prefix(TileZone pZone, ref Color32 pColorBorderInside, ref Color32 pColorBorderOut)
        {
            if (!Safety.On(Sys.Vassal)) return;
            try
            {
                if (World.world.getCachedMapMetaAsset()?.map_mode != MetaType.Kingdom) return;
                Kingdom k = pZone?.city?.kingdom;
                if (k == null) return;
                Kingdom lord = Vassals.GetOverlord(k);
                if (lord == null) return;
                ColorAsset color = lord.getColor();
                pColorBorderOut = WithAlpha(color.getColorMainSecond32(), pColorBorderOut.a);
                if (Integration.IsProvince(k)) pColorBorderInside = WithAlpha(color.getColorBorderInsideAlpha32(), pColorBorderInside.a);
            }
            catch (Exception e) { Safety.Fail(Sys.Vassal, "附庸边界颜色", e); }
        }

        static Color32 WithAlpha(Color32 pColor, byte pAlpha)
        {
            pColor.a = pAlpha;
            return pColor;
        }
    }

    [HarmonyPatch(typeof(TooltipLibrary), "showKingdom")]
    static class Patch_KingdomTooltip
    {
        internal static Kingdom Current;

        [SafeBy("只读一个字段存起来")]
        static void Prefix(TooltipData pData)
        {
            Current = pData?.kingdom;
        }

        static void Postfix(Tooltip pTooltip, TooltipData pData)
        {
            Current = null;
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                Kingdom k = pData?.kingdom;
                if (k == null) return;
                AllianceView.BlocStats(pTooltip, k);
                if (Government.Current(k) == null && !Vassals.IsVassal(k) && Cycle.Get(k) == CyclePhase.None) return;
                pTooltip.setTitle(Government.DisplayName(k), Government.TitleKey(k), k.getColor().color_text);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "王国提示框", e); }
        }
    }

    [HarmonyPatch(typeof(Tooltip), nameof(Tooltip.addLineText))]
    static class Patch_KingdomTooltipTreasury
    {
        static void Prefix(Tooltip __instance, ref string pID)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                Kingdom k = Patch_KingdomTooltip.Current;
                if (pID == "village_statistics_king")
                {
                    pID = RulerTitles.Key(k ?? Patch_CityTooltipUnpaid.Current?.kingdom, pID);
                    return;
                }
                if (k == null || pID != "villages") return;
                __instance.addLineText("vd_eff", Efficiency.Text(k), Efficiency.TierColor(Efficiency.Value(k)));
                __instance.addLineIntText("vd_treasury", Treasury.Get(k), "#FFD84A");
                if (!Military.On) return;
                if (Policies.Value(k, Policies.Arms) > 0) __instance.addLineText("vd_arms_standard", LM.Get(Armory.TierKey(k)));
                float penalty = Guard.Penalty(k);
                if (penalty > 0f) __instance.addLineText("vd_guard_unpaid", UnpaidText.Of(penalty), UnpaidText.Color);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "王国提示框国库行", e); }
        }
    }

    [HarmonyPatch(typeof(NameplateText), nameof(NameplateText.showTextKingdom))]
    static class Patch_KingdomNameplate
    {
        internal static Kingdom Current;

        [SafeBy("只读一个字段存起来")]
        static void Prefix(Kingdom pMetaObject)
        {
            Current = pMetaObject;
        }

        [SafeBy("只清一个字段")]
        static void Postfix()
        {
            Current = null;
        }
    }

    [HarmonyPatch(typeof(NameplateText), "getStringForNameplate")]
    static class Patch_KingdomNameplateText
    {
        static void Prefix(ref string pName)
        {
            if (Patch_KingdomNameplate.Current == null || !Safety.On(Sys.Interface)) return;
            try
            {
                pName = Government.DisplayName(Patch_KingdomNameplate.Current);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "王国名牌", e); }
        }
    }
}
