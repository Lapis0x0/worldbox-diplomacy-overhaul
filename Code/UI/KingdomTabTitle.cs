using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    // 多页签窗口的标题行：国名与政制名称同排，居于外框上沿横带。挂在外框上，不随换页淡入
    static class KingdomTabTitle
    {
        // 行中线距外框顶边的距离与原版窗口标题一致（320 高的窗口标题位于 146.4）
        const float MidY = 13.6f, RowH = 16f;
        const int FontSize = 10;
        // 外框上沿横带两侧的斜角与关闭按钮所占宽度
        const float Reserved = 130f;
        const string Dot = " · ";
        static readonly Color RegimeText = Hex("#f5d08a");

        static RectTransform _row;
        static string _key;

        public static void Reset() => _key = null;

        public static void Sync(Transform pBackground, Kingdom pKingdom, float pW)
        {
            if (pKingdom == null || !pKingdom.isAlive()) return;
            RegimeNames.Rule rule = RegimeNames.Of(pKingdom);
            bool republic = Government.IsRepublic(pKingdom);
            List<string> reasons = rule != null ? RegimeNames.Reasons(pKingdom, rule) : null;
            string key = pKingdom.id + "|" + pKingdom.data.name + "|" + pW + "|" + rule?.id + republic + (reasons != null ? string.Join(",", reasons) : "");
            if (_row != null && key == _key) return;
            _key = key;
            if (_row != null) Object.DestroyImmediate(_row.gameObject);

            string regimeKey = rule != null ? RegimeNames.Key(rule, republic) : null;
            string regime = regimeKey != null ? LM.Get(regimeKey) : "";
            float dotW = regimeKey != null ? Measure(Dot, FontSize) : 0f, regimeW = Measure(regime, FontSize);
            string name = Fit(pKingdom.data.name, FontSize, pW - Reserved - dotW - regimeW);
            float nameW = Measure(name, FontSize), w = nameW + dotW + regimeW;

            _row = Box(pBackground, 0f, 0f, w, RowH, "vd_title");
            _row.anchorMin = _row.anchorMax = new Vector2(0.5f, 1f);
            _row.pivot = new Vector2(0.5f, 0.5f);
            _row.anchoredPosition = new Vector2(0f, -MidY);
            Text(_row, name, 0f, 0f, nameW, RowH, FontSize, HeaderGold, TextAnchor.MiddleLeft);
            if (regimeKey == null) return;
            Text(_row, Dot, nameW, 0f, dotW, RowH, FontSize, RegimeText, TextAnchor.MiddleLeft);
            RectTransform hover = Rect(_row, nameW + dotW, 0f, regimeW, RowH, new Color(0f, 0f, 0f, 0f));
            Text(hover, regime, 0f, 0f, regimeW, RowH, FontSize, RegimeText, TextAnchor.MiddleLeft);
            string info = "vd_regime_default_info";
            if (reasons.Count > 0)
            {
                info = "vd_regime_info_" + pKingdom.id;
                LM.AddToCurrentLocale(info, string.Join(LM.Get("vd_parliament_separator"), reasons));
            }
            UiTip.Hover(hover, () => UiTip.Show(hover.gameObject, regimeKey, info));
        }
    }
}
