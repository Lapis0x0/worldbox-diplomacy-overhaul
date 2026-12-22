using System.Text.RegularExpressions;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    public static class SettingsWindow
    {
        const string WindowId = "vd_settings_window";
        public const float W = 560f, H = 390f;
        const float Top = 24f;
        const float NavX = 10f, NavW = 112f;
        const float BodyX = 128f, BodyW = 422f;
        const float FootH = 18f, FootY = H - 10f - FootH;
        const float SwitchW = 28f, StepW = 11f, InputW = 32f, KnobW = StepW * 2f + InputW, ResetW = 13f;
        const float HeadH = 19f, TallH = 22f, ShortH = 17f, BlockGap = 6f, PadX = 6f, PadY = 3f, ColGap = 12f;

        static ScrollWindow _window;
        static RectTransform _root;
        static string _page;
        static float _scrollY;
        static RectTransform _content;

        public static void Init()
        {
            if (ScrollWindow._all_windows.TryGetValue(WindowId, out ScrollWindow old) && old != null)
            {
                if (old.gameObject.activeSelf) ScrollWindow.hideAllEvent(false);
                WindowHistory.list.RemoveAll(h => h.window == old || h.window == null);
                Object.Destroy(old.gameObject);
            }
            ScrollWindow._all_windows.Remove(WindowId);
            if (AssetManager.window_library.dict.TryGetValue(WindowId, out WindowAsset asset))
            {
                AssetManager.window_library.dict.Remove(WindowId);
                AssetManager.window_library.list.Remove(asset);
            }
            _window = null;
            _root = null;
            _content = null;
        }

        public static void Open(string pPage = null)
        {
            if (pPage != null) _page = pPage;
            if (_window == null) Create();
            ScrollWindow.showWindow(WindowId);
            _scrollY = 0f;
            Build();
        }

        static void Create()
        {
            _window = UiKit.CreateEmptyWindow(WindowId, "vd_settings");
            Transform background = _window.transform.Find("Background");
            background.Find("Scroll View")?.gameObject.SetActive(false);
            background.GetComponent<RectTransform>().sizeDelta = new Vector2(W, H);
            background.GetComponent<Image>().type = Image.Type.Sliced;
            Transform close = _window.transform.Find("CloseBackground");
            if (close != null) close.localPosition = new Vector3(W / 2f - 18f, H / 2f + 4f);
            _window.titleText.transform.localPosition = new Vector3(0f, H / 2f - Top / 2f - 2f);

            var go = new GameObject(WindowId + "_root", typeof(RectTransform));
            _root = go.GetComponent<RectTransform>();
            _root.SetParent(background, false);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.pivot = new Vector2(0.5f, 0.5f);
            _root.sizeDelta = new Vector2(W, H);
            _root.anchoredPosition = Vector2.zero;
            go.AddComponent<Rebuilder>();
        }

        static Panel.Page Current()
        {
            Panel.Page first = null;
            foreach (Panel.Section s in Panel.Sections)
                foreach (Panel.Page p in s.pages)
                {
                    first ??= p;
                    if (p.id == _page) return p;
                }
            _page = first.id;
            return first;
        }

        static void Build()
        {
            if (_content != null) _scrollY = _content.anchoredPosition.y;
            for (int i = _root.childCount - 1; i >= 0; i--)
            {
                GameObject child = _root.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
            _content = null;
            Panel.Page page = Current();
            BuildNav(page);
            BuildBody(page);
            BuildFooter(page);
        }

        static void BuildNav(Panel.Page pCurrent)
        {
            RectTransform nav = Sliced(_root, Slot, NavX, Top, NavW, FootY - Top - 4f);
            float y = 4f;
            foreach (Panel.Section s in Panel.Sections)
            {
                Icon(nav, s.icon, 6f, y + 2f, 10f);
                Text(nav, LM.Get(s.name), 20f, y, NavW - 24f, 14f, 6, Muted, TextAnchor.MiddleLeft);
                y += 15f;
                foreach (Panel.Page p in s.pages)
                {
                    Panel.Page page = p;
                    bool sel = p == pCurrent;
                    RectTransform b = Button(nav, 4f, y, NavW - 8f, 16f, sel ? "ui/special/buttonSelected" : null, () =>
                    {
                        _page = page.id;
                        _scrollY = 0f;
                        _content = null;
                        Build();
                    });
                    Text(b, LM.Get(p.id), 14f, 0f, NavW - 30f, 16f, 7, sel ? HeaderGold : Ink, TextAnchor.MiddleLeft);
                    int changed = Changed(p);
                    if (changed > 0)
                        Text(b, changed.ToString(), 0f, 0f, NavW - 14f, 16f, 6, HeaderGold, TextAnchor.MiddleRight);
                    y += 17f;
                }
                y += 4f;
            }
        }

        static void BuildBody(Panel.Page pPage)
        {
            RectTransform body = Sliced(_root, Slot, BodyX, Top, BodyW, FootY - Top - 4f);
            float bodyH = FootY - Top - 4f;
            Icon(body, pPage.icon, 8f, 5f, 14f);
            Text(body, LM.Get(pPage.id), 26f, 3f, 200f, 18f, 9, HeaderGold, TextAnchor.MiddleLeft);
            bool masterOn = pPage.master == null || pPage.master.On;
            if (pPage.master != null) Switch(body, BodyW - 10f - PadX - SwitchW, 5f, pPage.master);
            Rect(body, 6f, 24f, BodyW - 12f, 1f, Hex("#2c2f29"));

            float viewY = 28f, viewH = bodyH - viewY - 4f, innerW = BodyW - 16f;
            RectTransform content = Scroll(body, "settings_scroll", 6f, viewY, innerW, viewH, Height(pPage, innerW));
            _content = content;
            content.anchoredPosition = new Vector2(0f, Mathf.Clamp(_scrollY, 0f, Mathf.Max(0f, content.sizeDelta.y - viewH)));

            float y = 0f;
            foreach (Panel.Block block in pPage.blocks) y += BuildBlock(content, block, y, innerW, masterOn) + BlockGap;
        }

        static float Height(Panel.Page pPage, float pW)
        {
            float h = 0f;
            foreach (Panel.Block block in pPage.blocks) h += BlockHeight(block, pW) + BlockGap;
            return h;
        }

        // 名称放不下时减少列数，至少保留两列
        static int Columns(Panel.Block pBlock, float pW)
        {
            for (int n = pBlock.columns; n > 2; n--)
            {
                bool fits = true;
                foreach (Panel.Item item in pBlock.items)
                    if (Measure(LM.Get(item.name), 7) > ColumnW(n, pW) - ControlW(item)) fits = false;
                if (fits) return n;
            }
            return 2;
        }

        static float ColumnW(int pColumns, float pW) => (pW - 2f * PadX - (pColumns - 1) * ColGap) / pColumns;

        static float ControlW(Panel.Item pItem) =>
            (pItem.toggle != null ? SwitchW : 0f) + (pItem.knob != null ? KnobW : 0f) + (pItem.toggle != null && pItem.knob != null ? 5f : 0f);

        static string Description(string pKey) => LocalizedTextManager.stringExists(pKey + " Description") ? LM.Get(pKey + " Description") : null;

        static float RowHeight(Panel.Block pBlock)
        {
            foreach (Panel.Item item in pBlock.items) if (Description(item.name) != null) return TallH;
            return ShortH;
        }

        static float BlockHeight(Panel.Block pBlock, float pW)
        {
            int cols = Columns(pBlock, pW);
            float h = (pBlock.items.Length + cols - 1) / cols * RowHeight(pBlock);
            return pBlock.name == null ? h : HeadH + h + 2f * PadY;
        }

        static float BuildBlock(Transform pParent, Panel.Block pBlock, float pY, float pW, bool pMasterOn)
        {
            float h = BlockHeight(pBlock, pW), top = 0f;
            RectTransform box = Box(pParent, 0f, pY, pW, h, "block_" + (pBlock.name ?? "grid"));
            bool on = pMasterOn && (pBlock.toggle == null || pBlock.toggle.On);
            if (pBlock.name != null)
            {
                Rect(box, 0f, 0f, pW, h, Hex("#2c2f29"));
                Rect(box, 1f, 1f, pW - 2f, h - 2f, Hex("#383b33"));
                RectTransform head = Rect(box, 1f, 1f, pW - 2f, HeadH - 1f, Hex("#4a4e43"));
                string name = LM.Get(pBlock.name);
                Text(head, name, PadX - 1f, 0f, pW, HeadH - 1f, 8, pMasterOn ? Color.white : Muted, TextAnchor.MiddleLeft);
                float x = PadX + 5f + Measure(name, 8);
                string info = Description(pBlock.name);
                if (info != null) Info(head, pBlock.name, info, x, 0f, pW - x - SwitchW - PadX - 6f, HeadH - 1f);
                if (pBlock.toggle != null) Switch(head, pW - 1f - PadX - SwitchW, (HeadH - 14f) / 2f - 0.5f, pBlock.toggle);
                top = HeadH + PadY;
            }
            RectTransform items = Box(box, PadX, top, pW - 2f * PadX, h - top, "items");
            // 灰显但仍可预设
            if (!on) items.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
            int cols = Columns(pBlock, pW);
            float colW = ColumnW(cols, pW), rowH = RowHeight(pBlock);
            for (int i = 0; i < pBlock.items.Length; i++)
                BuildItem(items, pBlock.items[i], (i % cols) * (colW + ColGap), i / cols * rowH, colW, rowH);
            return h;
        }

        static void BuildItem(Transform pParent, Panel.Item pItem, float pX, float pY, float pW, float pH)
        {
            float nameW = pW - ControlW(pItem) - 4f - (pItem.knob != null && pItem.knob.Dirty ? ResetW : 0f);
            string info = Description(pItem.name);
            float textY = pY + (pH - (info != null ? 20f : 11f)) / 2f;
            Text(pParent, Fit(LM.Get(pItem.name), 7, nameW), pX, textY, nameW, 11f, 7, Ink, TextAnchor.MiddleLeft);
            if (info != null) Info(pParent, pItem.name, info, pX, textY + 11f, nameW, 9f);
            float right = pX + pW;
            if (pItem.toggle != null)
            {
                Switch(pParent, right - SwitchW, pY + (pH - 14f) / 2f, pItem.toggle);
                right -= SwitchW + 5f;
            }
            if (pItem.knob != null) KnobCell(pParent, pItem.knob, right - KnobW, pY + (pH - 13f) / 2f);
        }

        // 说明放不下时截断，悬停显示全文
        static void Info(Transform pParent, string pName, string pText, float pX, float pY, float pW, float pH)
        {
            string shown = Fit(pText, 5, pW);
            Text(pParent, shown, pX, pY, pW, pH, 5, Muted, TextAnchor.MiddleLeft);
            if (shown == pText) return;
            RectTransform hover = Rect(pParent, pX, pY, pW, pH, new Color(0f, 0f, 0f, 0f));
            ParliamentWindow.HoverTipOn(hover, () =>
                Tooltip.show(hover.gameObject, "tip", new TooltipData { tip_name = pName, tip_description = pName + " Description" }));
        }

        static void Switch(Transform pParent, float pX, float pY, Toggle pToggle)
        {
            bool on = pToggle.On;
            RectTransform sw = Button(pParent, pX, pY, SwitchW, 14f, on ? "ui/special/special_buttonRed" : "ui/special/special_buttonGray", () =>
            {
                Tune.Set(pToggle, !pToggle.On);
                Build();
            });
            sw.name = "sw_" + pToggle.id;
            Text(sw, LM.Get(on ? "vd_settings_on" : "vd_settings_off"), 0f, 0f, SwitchW, 14f, 7, Color.white, TextAnchor.MiddleCenter);
        }

        static void KnobCell(Transform pParent, Knob pKnob, float pX, float pY)
        {
            Knob k = pKnob;
            if (k.Dirty)
            {
                RectTransform reset = Button(pParent, pX - ResetW, pY, ResetW - 1f, 13f, null, () =>
                {
                    Tune.Set(k, k.def);
                    Build();
                });
                reset.name = "reset_" + k.id;
                Icon(reset, "ui/Icons/iconArrowBack", 0f, 0.5f, 12f);
            }
            Step(pParent, pX, pY + 1f, "-", () => Tune.Set(k, k.Value - k.step)).name = "dec_" + k.id;
            Input(pParent, pX + StepW, pY, k);
            Step(pParent, pX + StepW + InputW, pY + 1f, "+", () => Tune.Set(k, k.Value + k.step)).name = "inc_" + k.id;
        }

        // onEndEdit 回调期间不可直接销毁当前 InputField，标记延迟至 LateUpdate 重建。
        static void Input(Transform pParent, float pX, float pY, Knob pKnob)
        {
            RectTransform box = Sliced(pParent, Slot, pX, pY, InputW, 13f);
            box.name = "input_" + pKnob.id;
            // UiKit 底图默认关闭 raycastTarget，输入框底图须显式开启以接收点击。
            Image img = box.GetComponent<Image>();
            img.raycastTarget = true;
            string shown = Number(pKnob, pKnob.Value) + (pKnob.unit != "" ? LM.Get(pKnob.unit) : "");
            int size = 7;
            while (size > 5 && Measure(shown, size) > InputW - 4f) size--;
            RectTransform text = Text(box, shown, 0f, 0f, InputW, 13f, size, pKnob.Dirty ? HeaderGold : Ink, TextAnchor.MiddleCenter);
            UnityEngine.UI.Text label = text.GetComponent<UnityEngine.UI.Text>();
            label.supportRichText = false;
            InputField field = box.gameObject.AddComponent<InputField>();
            field.textComponent = label;
            field.targetGraphic = img;
            ColorBlock colors = field.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.2f, 1f);
            colors.selectedColor = new Color(1.4f, 1.3f, 0.9f);
            colors.pressedColor = new Color(1.4f, 1.3f, 0.9f);
            colors.colorMultiplier = 1.4f;
            field.colors = colors;
            field.customCaretColor = true;
            field.caretColor = HeaderGold;
            field.caretWidth = 1;
            field.selectionColor = new Color(HeaderGold.r, HeaderGold.g, HeaderGold.b, 0.45f);
            field.text = shown;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = 16;
            Knob k = pKnob;
            field.onEndEdit.AddListener(s =>
            {
                // 输入框内带单位，仅取其中的数字
                Match m = Regex.Match(s.Replace("−", "-").Replace(',', '.'), @"[-+]?\d+(\.\d+)?");
                if (m.Success && float.TryParse(m.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f))
                    Tune.Set(k, f);
                _rebuild = true;
            });
        }

        static bool _rebuild;

        class Rebuilder : MonoBehaviour
        {
            void LateUpdate()
            {
                if (!_rebuild) return;
                _rebuild = false;
                Build();
            }
        }

        static RectTransform Step(Transform pParent, float pX, float pY, string pText, System.Action pClick)
        {
            RectTransform b = Button(pParent, pX, pY, 11f, 11f, "ui/special/special_buttonGray", () =>
            {
                pClick();
                Build();
            });
            Text(b, pText, 0f, -1f, 11f, 11f, 8, Color.white, TextAnchor.MiddleCenter);
            return b;
        }

        static string Number(Knob pKnob, float pValue)
        {
            string s = Mathf.Abs(pValue).ToString("F" + Digits(pKnob.step), System.Globalization.CultureInfo.InvariantCulture);
            if (s.Contains(".")) s = s.TrimEnd('0').TrimEnd('.');
            if (pValue < 0f && s.Trim('0', '.') != "") return "-" + s;
            return pKnob.sign && pValue > 0f ? "+" + s : s;
        }

        static int Digits(float pStep)
        {
            int d = 0;
            while (d < 3 && Mathf.Abs(pStep * Mathf.Pow(10f, d) - Mathf.Round(pStep * Mathf.Pow(10f, d))) > 0.001f) d++;
            return d;
        }

        static int Changed(Panel.Page pPage)
        {
            int n = pPage.master != null && pPage.master.Dirty ? 1 : 0;
            foreach (Panel.Block block in pPage.blocks)
            {
                if (block.toggle != null && block.toggle.Dirty) n++;
                foreach (Panel.Item item in block.items)
                {
                    if (item.toggle != null && item.toggle.Dirty) n++;
                    if (item.knob != null && item.knob.Dirty) n++;
                }
            }
            return n;
        }

        static void ResetPage(Panel.Page pPage)
        {
            if (pPage.master != null) Tune.Set(pPage.master, pPage.master.def);
            foreach (Panel.Block block in pPage.blocks)
            {
                if (block.toggle != null) Tune.Set(block.toggle, block.toggle.def);
                foreach (Panel.Item item in block.items)
                {
                    if (item.toggle != null) Tune.Set(item.toggle, item.toggle.def);
                    if (item.knob != null) Tune.Set(item.knob, item.knob.def);
                }
            }
        }

        static void BuildFooter(Panel.Page pPage)
        {
            int total = 0;
            foreach (Panel.Section s in Panel.Sections)
                foreach (Panel.Page p in s.pages) total += Changed(p);
            if (total > 0)
                Text(_root, LM.Get("vd_settings_changed_total").Replace("$n$", total.ToString()), NavX + 4f, FootY, 200f, FootH, 7, Muted, TextAnchor.MiddleLeft);

            const float bw = 78f;
            RectTransform all = Button(_root, W - 10f - bw, FootY, bw, FootH - 2f, "ui/special/special_buttonGray", () =>
            {
                foreach (Panel.Section s in Panel.Sections)
                    foreach (Panel.Page p in s.pages) ResetPage(p);
                Build();
            });
            all.name = "reset_all";
            Text(all, LM.Get("vd_settings_reset_all"), 0f, 0f, bw, FootH - 2f, 7, Color.white, TextAnchor.MiddleCenter);
            RectTransform page = Button(_root, W - 16f - 2f * bw, FootY, bw, FootH - 2f, "ui/special/special_buttonGray", () =>
            {
                ResetPage(pPage);
                Build();
            });
            page.name = "reset_page";
            Text(page, LM.Get("vd_settings_reset_page"), 0f, 0f, bw, FootH - 2f, 7, Color.white, TextAnchor.MiddleCenter);
        }
    }
}
