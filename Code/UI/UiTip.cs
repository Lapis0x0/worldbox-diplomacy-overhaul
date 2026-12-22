using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DiplomacyOverhaul
{
    public static class UiTip
    {
        static TooltipData _data;
        static List<(string key, string value, string color)> _lines;

        // 原版 "tip" 提示框只有标题与说明，附加行由 showTip 补丁按数据实例写入；pName 与各行的 key 均为语言键
        public static void Show(GameObject pTarget, string pName, string pDescription = null,
            List<(string key, string value, string color)> pLines = null)
        {
            _data = new TooltipData { tip_name = pName, tip_description = pDescription };
            _lines = pLines;
            Tooltip.show(pTarget, "tip", _data);
        }

        // 使用自定义 HoverPointer 而非 EventTrigger，避免拦截拖拽与滚轮事件导致滚动列表失效；透明悬停区须开启 raycastTarget。
        public static void Hover(RectTransform pTarget, Action pShow)
        {
            Graphic graphic = pTarget.GetComponent<Graphic>();
            if (graphic != null) graphic.raycastTarget = true;
            pTarget.gameObject.AddComponent<HoverPointer>().show = pShow;
        }

        [HarmonyPatch(typeof(TooltipLibrary), "showTip")]
        static class Patch_ExtraLines
        {
            static void Postfix(Tooltip pTooltip, TooltipData pData)
            {
                if (pData != _data || _lines == null || _lines.Count == 0 || !Safety.On(Sys.Interface)) return;
                try
                {
                    foreach (var (key, value, color) in _lines) pTooltip.addLineText(key, value, color);
                    pTooltip.showStatValues();
                }
                catch (Exception e) { Safety.Fail(Sys.Interface, "提示框附加行", e); }
            }
        }
    }

    // 仅处理指针进出而不拦截拖拽与滚轮事件，保持外层 ScrollRect 正常滚动。
    public class HoverPointer : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public Action show;

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => show?.Invoke();

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => Tooltip.hideTooltip();
    }
}
