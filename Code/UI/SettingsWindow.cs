using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 模组设置窗口：左栏按分区列出各页，右栏是这一页的总开关、子开关和可折叠的数值组（Panel 定义）。
    // 数值用加减按钮按步长调，改过的显示成金色，后面的「默认」按钮点了恢复这一项
    public static class SettingsWindow
    {
        const string WindowId = "vd_settings_window";
        public const float W = 560f, H = 390f;
        const float Top = 24f;
        const float NavX = 10f, NavW = 112f;
        const float BodyX = 128f, BodyW = 422f;
        const float FootH = 18f, FootY = H - 10f - FootH;
        const float SwitchH = 22f, GroupH = 17f, RowPad = 3f, LineH = 15f;
        const float NameW = 132f, ResetW = 46f;

        static ScrollWindow _window;
        static RectTransform _root;
        static string _page;
        // 数值组默认收起，这里记点开了哪些
        static readonly HashSet<string> _opened = new HashSet<string>();
        static float _scrollY;
        static RectTransform _content;

        // 热重载：旧版本建的窗口引用着旧代码，拆掉，用到时重建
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
            // 设置窗口没有上方的 Tab，标题放进顶部留白的正中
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

        // 点一下整个重建，保留右栏的滚动位置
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

        // ---------- 左栏 ----------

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

        // ---------- 右栏 ----------

        static void BuildBody(Panel.Page pPage)
        {
            RectTransform body = Sliced(_root, Slot, BodyX, Top, BodyW, FootY - Top - 4f);
            float bodyH = FootY - Top - 4f;
            Icon(body, pPage.icon, 8f, 5f, 14f);
            Text(body, LM.Get(pPage.id), 26f, 3f, 200f, 18f, 9, HeaderGold, TextAnchor.MiddleLeft);
            bool masterOn = pPage.master == null || pPage.master.On;
            if (pPage.master != null)
            {
                Toggle master = pPage.master;
                string label = LM.Get(master.id);
                Text(body, label, 0f, 4f, BodyW - 50f, 16f, 6, Muted, TextAnchor.MiddleRight);
                Switch(body, BodyW - 44f, 5f, master);
            }
            Rect(body, 6f, 24f, BodyW - 12f, 1f, Hex("#2c2f29"));

            float viewY = 28f, viewH = bodyH - viewY - 4f, innerW = BodyW - 16f;
            RectTransform content = Scroll(body, "settings_scroll", 6f, viewY, innerW, viewH, Height(pPage, innerW));
            _content = content;
            content.anchoredPosition = new Vector2(0f, Mathf.Clamp(_scrollY, 0f, Mathf.Max(0f, content.sizeDelta.y - viewH)));

            float y = 0f;
            Toggle[] switches = pPage.switches;
            float colW = (innerW - 8f) / 2f;
            for (int i = 0; i < switches.Length; i++)
            {
                float x = (i % 2) * (colW + 8f);
                SwitchRow(content, x, y + (i / 2) * SwitchH, colW, switches[i], masterOn);
            }
            y += (switches.Length + 1) / 2 * SwitchH + (switches.Length > 0 ? 4f : 0f);

            foreach (Panel.Group g in pPage.groups) y = BuildGroup(content, pPage, g, y, innerW, masterOn);
        }

        static float Height(Panel.Page pPage, float pW)
        {
            float h = (pPage.switches.Length + 1) / 2 * SwitchH + (pPage.switches.Length > 0 ? 4f : 0f);
            foreach (Panel.Group g in pPage.groups)
            {
                h += GroupH + 2f;
                if (!_opened.Contains(GroupKey(pPage, g))) continue;
                foreach (Panel.Row r in g.rows) h += RowHeight(r, pW);
                h += 4f;
            }
            return h + 4f;
        }

        static void SwitchRow(Transform pParent, float pX, float pY, float pW, Toggle pToggle, bool pMasterOn)
        {
            Color name = pMasterOn ? Ink : Muted;
            Text(pParent, LM.Get(pToggle.id), pX + 2f, pY + 1f, pW - 44f, 10f, 7, name, TextAnchor.MiddleLeft);
            Text(pParent, Fit(LM.Get(pToggle.id + " Description"), 5, pW - 44f), pX + 2f, pY + 11f, pW - 44f, 9f, 5, Muted, TextAnchor.MiddleLeft);
            Switch(pParent, pX + pW - 34f, pY + 4f, pToggle);
        }

        static void Switch(Transform pParent, float pX, float pY, Toggle pToggle)
        {
            bool on = pToggle.On;
            RectTransform sw = Button(pParent, pX, pY, 32f, 14f, on ? "ui/special/special_buttonRed" : "ui/special/special_buttonGray", () =>
            {
                Tune.Set(pToggle, !pToggle.On);
                Build();
            });
            sw.name = "sw_" + pToggle.id;
            Text(sw, LM.Get(on ? "vd_settings_on" : "vd_settings_off"), 0f, 0f, 32f, 14f, 7, Color.white, TextAnchor.MiddleCenter);
        }

        static string GroupKey(Panel.Page pPage, Panel.Group pGroup) => pPage.id + "/" + pGroup.name;

        static float BuildGroup(Transform pParent, Panel.Page pPage, Panel.Group pGroup, float pY, float pW, bool pMasterOn)
        {
            string key = GroupKey(pPage, pGroup);
            bool open = _opened.Contains(key);
            int changed = 0;
            foreach (Panel.Row r in pGroup.rows) if (Dirty(r)) changed++;
            RectTransform head = Button(pParent, 0f, pY, pW, GroupH, null, () =>
            {
                if (!_opened.Remove(key)) _opened.Add(key);
                Build();
            });
            head.name = "group_" + pGroup.name;
            Icon(head, open ? "ui/Icons/vd_fold_open" : "ui/Icons/vd_fold_closed", 4f, 5f, 9f).GetComponent<Image>().color = HeaderGold;
            Text(head, LM.Get(pGroup.name), 16f, 0f, pW - 80f, GroupH, 8, pMasterOn ? Ink : Muted, TextAnchor.MiddleLeft);
            string count = LM.Get("vd_settings_count").Replace("$n$", pGroup.rows.Length.ToString());
            if (changed > 0) count += " · " + LM.Get("vd_settings_changed").Replace("$n$", changed.ToString());
            Text(head, count, 0f, 0f, pW - 4f, GroupH, 6, changed > 0 ? HeaderGold : Muted, TextAnchor.MiddleRight);
            Rect(pParent, 0f, pY + GroupH, pW, 1f, Hex("#2c2f29"));
            float y = pY + GroupH + 2f;
            if (!open) return y;
            foreach (Panel.Row r in pGroup.rows)
            {
                float h = RowHeight(r, pW);
                NumberRow(pParent, r, 10f, y, pW - 10f, h);
                Rect(pParent, 10f, y + h - 1f, pW - 10f, 1f, Hex("#34372f"));
                y += h;
            }
            return y + 4f;
        }

        // ---------- 数值行 ----------

        const float InputW = 30f;

        // 没有单位的也留出一格，各行的数值上下对齐
        static float UnitW(Knob pKnob) => Mathf.Max(10f, pKnob.unit != "" ? Measure(LM.Get(pKnob.unit), 6) + 2f : 0f);

        // 同一行的各格等宽：标签取最宽的一个、右对齐，单位也取最宽的；换行后按列对齐
        static float LabelW(Panel.Row pRow)
        {
            if (pRow.labels == null) return 0f;
            float w = 0f;
            foreach (string l in pRow.labels) w = Mathf.Max(w, Measure(LM.Get(l), 5) + 3f);
            return w;
        }

        static float RowUnitW(Panel.Row pRow)
        {
            float w = 0f;
            foreach (Knob k in pRow.knobs) w = Mathf.Max(w, UnitW(k));
            return w;
        }

        static float CellW(Panel.Row pRow) => LabelW(pRow) + 13f + InputW + RowUnitW(pRow) + 13f;

        // 一行放得下几列
        static int Columns(Panel.Row pRow, float pW)
        {
            float avail = pW - 10f - NameW - ResetW;
            return Mathf.Clamp(Mathf.FloorToInt((avail + 6f) / (CellW(pRow) + 6f)), 1, pRow.knobs.Length);
        }

        static int LineCount(Panel.Row pRow, float pW)
        {
            int cols = Columns(pRow, pW);
            return (pRow.knobs.Length + cols - 1) / cols;
        }

        static float RowHeight(Panel.Row pRow, float pW) =>
            Mathf.Max(pRow.desc ? 22f : 17f, LineCount(pRow, pW) * LineH + 2f) + RowPad;

        static void NumberRow(Transform pParent, Panel.Row pRow, float pX, float pY, float pW, float pH)
        {
            float textH = pRow.desc ? 22f : 17f;
            float ty = pY + (pH - RowPad - textH) / 2f;
            Text(pParent, LM.Get(pRow.name), pX, ty + (pRow.desc ? 1f : 3f), NameW, 10f, 7, Ink, TextAnchor.MiddleLeft);
            if (pRow.desc)
                Text(pParent, Fit(LM.Get(pRow.name + " Description"), 5, NameW + 60f), pX, ty + 12f, NameW + 60f, 9f, 5, Muted, TextAnchor.MiddleLeft);

            int cols = Columns(pRow, pW), lines = LineCount(pRow, pW);
            float cw = CellW(pRow) + 6f;
            float left = pX + pW - ResetW - cols * cw;
            float top = pY + (pH - RowPad - lines * LineH) / 2f;
            for (int i = 0; i < pRow.knobs.Length; i++)
                Cell(pParent, pRow, i, left + (i % cols) * cw, top + (i / cols) * LineH);

            if (Dirty(pRow))
            {
                Panel.Row row = pRow;
                RectTransform reset = Button(pParent, pX + pW - ResetW + 4f, pY + (pH - RowPad - 13f) / 2f, ResetW - 6f, 13f, "ui/special/special_buttonGray", () =>
                {
                    foreach (Knob k in row.knobs) Tune.Set(k, k.def);
                    Build();
                });
                reset.name = "reset_" + pRow.name;
                Text(reset, LM.Get("vd_settings_default"), 0f, 0f, ResetW - 6f, 13f, 6, Color.white, TextAnchor.MiddleCenter);
            }
        }

        static void Cell(Transform pParent, Panel.Row pRow, int pIndex, float pX, float pY)
        {
            Knob k = pRow.knobs[pIndex];
            float x = pX;
            float lw = LabelW(pRow);
            if (pRow.labels != null) Text(pParent, LM.Get(pRow.labels[pIndex]), x, pY, lw - 3f, 13f, 5, Muted, TextAnchor.MiddleRight);
            x += lw;
            Step(pParent, x, pY + 1f, "-", () => Tune.Set(k, k.Value - k.step)).name = "dec_" + k.id;
            x += 13f;
            Input(pParent, x, pY, k);
            x += InputW;
            float uw = RowUnitW(pRow);
            if (k.unit != "") Text(pParent, LM.Get(k.unit), x + 1f, pY, uw, 13f, 6, Muted, TextAnchor.MiddleLeft);
            Step(pParent, x + uw, pY + 1f, "+", () => Tune.Set(k, k.Value + k.step)).name = "inc_" + k.id;
        }

        // 数值可以直接输入：回车或点开后按范围和步长取整生效。输入框自己的回调里不能把它拆掉，下一帧再重建
        static void Input(Transform pParent, float pX, float pY, Knob pKnob)
        {
            RectTransform box = Sliced(pParent, Slot, pX, pY, InputW, 13f);
            box.name = "input_" + pKnob.id;
            // 通用底图和文字都不接射线，输入框的底图要接，不然点击会穿透
            Image img = box.GetComponent<Image>();
            img.raycastTarget = true;
            RectTransform text = Text(box, Number(pKnob, pKnob.Value), 0f, 0f, InputW, 13f, 7, pKnob.Dirty ? HeaderGold : Ink, TextAnchor.MiddleCenter);
            UnityEngine.UI.Text label = text.GetComponent<UnityEngine.UI.Text>();
            label.supportRichText = false;
            InputField field = box.gameObject.AddComponent<InputField>();
            field.textComponent = label;
            field.targetGraphic = img;
            // 悬停、编辑时底图变亮，光标和选区用金色，看得出正在改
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
            field.text = Number(pKnob, pKnob.Value);
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = 8;
            Knob k = pKnob;
            field.onEndEdit.AddListener(s =>
            {
                string v = s.Replace("−", "-").Replace("%", "").Trim();
                if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f))
                    Tune.Set(k, f);
                _rebuild = true;
            });
        }

        static bool _rebuild;

        // 挂在窗口上，输入结束后的下一帧重建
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

        // 输入框里的数：不带单位，负号用半角好直接改
        static string Number(Knob pKnob, float pValue)
        {
            string s = Mathf.Abs(pValue).ToString("F" + Digits(pKnob.step), System.Globalization.CultureInfo.InvariantCulture);
            if (pValue < 0f && s.Trim('0', '.') != "") return "-" + s;
            return pKnob.sign && pValue > 0f ? "+" + s : s;
        }

        static int Digits(float pStep)
        {
            int d = 0;
            while (d < 3 && Mathf.Abs(pStep * Mathf.Pow(10f, d) - Mathf.Round(pStep * Mathf.Pow(10f, d))) > 0.001f) d++;
            return d;
        }

        // ---------- 底栏与统计 ----------

        static bool Dirty(Panel.Row pRow)
        {
            foreach (Knob k in pRow.knobs) if (k.Dirty) return true;
            return false;
        }

        static int Changed(Panel.Page pPage)
        {
            int n = 0;
            if (pPage.master != null && pPage.master.Dirty) n++;
            foreach (Toggle t in pPage.switches) if (t.Dirty) n++;
            foreach (Panel.Group g in pPage.groups)
                foreach (Panel.Row r in g.rows)
                    if (Dirty(r)) n++;
            return n;
        }

        static void ResetPage(Panel.Page pPage)
        {
            if (pPage.master != null) Tune.Set(pPage.master, pPage.master.def);
            foreach (Toggle t in pPage.switches) Tune.Set(t, t.def);
            foreach (Panel.Group g in pPage.groups)
                foreach (Panel.Row r in g.rows)
                    foreach (Knob k in r.knobs) Tune.Set(k, k.def);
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
