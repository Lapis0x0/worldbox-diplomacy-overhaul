using System;
using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 王国在界面上的样子：王国窗口、悬停提示、地图名牌上的称号，地图上附庸的边界颜色。领袖的称呼见 RulerTitles
    // 王国窗口和悬停提示是原版两处不同的代码，改称号两处都要改

    // 王国窗口：标题下方的"王国"换成政体名（附庸接上宗主名），概览里显示宗主。宗主的附庸那一行见 VassalsView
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
            // 副标题里宗主名、周期阶段带颜色标签，原版这行没开富文本
            UnityEngine.UI.Text text = title.GetComponent<UnityEngine.UI.Text>();
            if (text != null) text.supportRichText = true;
            title.setKeyAndUpdate(Government.TitleKey(pKingdom));
        }

        // 「查看王国的国王」按钮的提示按政体换成领袖的称呼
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

    // 选中王国时底部的信息栏：金币格原版是全国所有人身上的钱之和，换成国库
    [HarmonyPatch(typeof(SelectedKingdom), "showStatsGeneral")]
    static class Patch_SelectedKingdomTreasury
    {
        static void Postfix(SelectedKingdom __instance, Kingdom pKingdom)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                foreach (StatsIconContainer c in __instance.stats_icons)
                {
                    StatsIcon icon = c.getIconViaId("i_money");
                    if (icon == null) continue;
                    c.setIconValue("i_money", Treasury.Get(pKingdom));
                    if (icon.TryGetComponent(out TipButton tip))
                    {
                        tip.textOnClick = "vd_treasury";
                        tip.textOnClickDescription = "vd_treasury_info";
                    }
                }
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "选中王国国库", e); }
        }
    }

    // 王国窗口：「领袖财富」后面接一行行政效率（悬停看来源和影响）、一行国库，国家置办军械时接一行禁军的制式，禁军欠饷时再接一行。原版接着显示上缴比例，在它前面插进去。
    // 城市窗口：上缴比例前面，国家营建过的建筑一行，有地方兵时加一行地方军的制式，地方兵欠饷时再加一行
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

    // 欠饷减掉的伤害，如「-15%」
    static class UnpaidText
    {
        internal const string Color = "#FF8F7A";

        internal static string Of(float pPenalty) => "-" + Mathf.RoundToInt(pPenalty * 100f) + "%";
    }

    // 城市提示：地方兵欠饷时，最后加一行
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

    // 地图：附庸国的边界线使用宗主国的颜色；行省连填充也用宗主国的颜色，看上去是宗主版图的一部分，
    // 和宗主之间仍留一条边界线。只换颜色、保留原来的透明度（清空填充的模式下填充仍是透明的）。
    // 在原版处理淡出和选中高亮之前换，淡出照常；排在其他模组前面，接管边界绘制的模组（如平滑边界）
    // 在这一步记下的也是换过的颜色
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

    // 鼠标悬停在疆域上的王国提示：副标题"王国"换成政体名，附庸再接上宗主名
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

    // 王国、城市提示：「国王」一行按政体换成领袖的称呼（见 RulerTitles）。
    // 王国提示：「领袖财富」后面接一行行政效率、一行国库，插在原版的城市数一行前面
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

    // 地图上的国家名牌：showTextKingdom 里用 kingdom.name 拼名牌文字，这里换成带政体的显示名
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
