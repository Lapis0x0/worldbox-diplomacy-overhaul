using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 国库：王国窗口里的一个页签，和原版的村镇、名人等页签一样在窗口里直接切换内容，不另开窗口。
    // 页签按钮照村镇页签复制，切到它时显示原版的顶部信息、照村镇复制的标题条和这里的内容：
    // 存金和去年的结余，去年钱的流向图（左边来源汇进国库，国王的份和收不上来的税停在中间柱的上下两头，
    // 国库的份流向右边各项开支和结余），账簿。内容放在原版的滚动区里，账簿长了跟着整页滚动
    public static class TreasuryWindow
    {
        const string KingdomWindowId = "kingdom";
        const string TabName = "vd_treasury_window", TitleName = "vd_treasury_title", BodyName = "vd_treasury_body";
        public const string IconPath = "ui/Icons/iconMoney";
        // 放在名人页签前面，占掉家族下面的那个空位，页签栏保持原来的长度
        const string Before = "Interesting People", Spacer = "space (1)";
        const float Inner = 210f;
        const float SumY = 0f, SumH = 24f;
        const float FlowY = SumY + SumH + 4f, FlowH = 150f;
        const float LogY = FlowY + FlowH + 6f, RowH = 13f;
        // 流向图里：左边短条的右边、中间柱的左右（柱宽 16，「国库」写在柱子里）、右边短条的左边（相对流向图）
        const float LX = 52f, NL = Inner / 2f - 8f, NR = Inner / 2f + 8f, RX = Inner - 52f, BarW = 3f;
        const float FlowTotal = 64f, FlowPad = 6f;
        const float BandAlpha = 0.5f;

        static readonly Color KingColor = Hex("#f5d08a");
        static readonly Color LostColor = Hex("#8a8578");
        static readonly Color InColumn = Hex("#fff6dc");
        static readonly Color TreasuryColor = Hex("#e8a634");
        static readonly Color In = Hex("#5fb8f0"), Out = Hex("#ff7a4a");

        static Kingdom _kingdom;
        static RectTransform _body;
        static string _key;

        // 热重载：旧版本加进王国窗口的页签、标题条和内容引用着旧代码，拆掉，王国窗口下次刷新时重建
        public static void Init()
        {
            _body = null;
            _key = null;
            KingdomWindow window = Window();
            if (window == null) return;
            // 国库原来是单独的窗口，热重载时把旧版本的窗口和页签栏按钮也拆掉
            foreach (UnityEngine.UI.Button b in window.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                if (b != null && b.name == TabName + "_button") Object.DestroyImmediate(b.gameObject);
            if (ScrollWindow._all_windows.TryGetValue(TabName, out ScrollWindow legacy) && legacy != null)
            {
                if (legacy.gameObject.activeSelf) ScrollWindow.hideAllEvent(false);
                WindowHistory.list.RemoveAll(h => h.window == legacy || h.window == null);
                Object.Destroy(legacy.gameObject);
                ScrollWindow._all_windows.Remove(TabName);
            }
            WindowMetaTabButtonsContainer container = window.tabs;
            Transform tabs = window.transform.Find("Background/Tabs");
            Transform old = tabs?.Find(TabName);
            if (old != null)
            {
                WindowMetaTab tab = old.GetComponent<WindowMetaTab>();
                if (tab != null && container != null)
                {
                    EditTabs(container, l => l.Remove(tab));
                    if (container.isActiveTab(tab)) container.showTab("Info");
                }
                Object.DestroyImmediate(old.gameObject);
                tabs.Find(Spacer)?.gameObject.SetActive(true);
            }
            Transform content = Content(window);
            foreach (string name in new[] { TitleName, BodyName })
            {
                Transform t = content?.Find(name);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            if (window.gameObject.activeInHierarchy) Ensure(window);
        }

        static KingdomWindow Window() =>
            ScrollWindow._all_windows.TryGetValue(KingdomWindowId, out ScrollWindow w) && w != null ? w.GetComponent<KingdomWindow>() : null;

        static Transform Content(KingdomWindow pWindow) => pWindow.transform.Find("Background/Scroll View/Viewport/Content");

        static List<WindowMetaTab> TabsOf(WindowMetaTabButtonsContainer pContainer) =>
            AccessTools.Field(typeof(WindowMetaTabButtonsContainer), "_tabs").GetValue(pContainer) as List<WindowMetaTab>;

        // 换一份新列表再加减：原版切页签时可能正在遍历旧列表（切页签会刷新王国窗口、走到 Ensure）
        static void EditTabs(WindowMetaTabButtonsContainer pContainer, System.Action<List<WindowMetaTab>> pEdit)
        {
            List<WindowMetaTab> old = TabsOf(pContainer);
            if (old == null) return;
            var copy = new List<WindowMetaTab>(old);
            pEdit(copy);
            AccessTools.Field(typeof(WindowMetaTabButtonsContainer), "_tabs").SetValue(pContainer, copy);
        }

        // 王国窗口每次刷新概览时调用：缺什么补什么
        public static void Ensure(KingdomWindow pWindow)
        {
            Transform tabs = pWindow.transform.Find("Background/Tabs");
            Transform content = Content(pWindow);
            WindowMetaTabButtonsContainer container = pWindow.tabs;
            if (tabs == null || content == null || container == null || tabs.Find(TabName) != null) return;
            Transform template = tabs.Find("Villages");
            Transform titleTemplate = content.Find("tab_title_container_villages");
            Transform header = pWindow.transform.Find("Background/Scroll View/Viewport/Header/header_top");
            if (template == null || titleTemplate == null) return;

            // 标题条：照村镇的复制，换字和两端的图标
            GameObject title = Object.Instantiate(titleTemplate.gameObject, content);
            title.name = TitleName;
            title.SetActive(false);
            title.transform.Find("title_tab")?.GetComponent<LocalizedText>()?.setKeyAndUpdate("vd_treasury");
            foreach (string side in new[] { "icon_left", "icon_right" })
            {
                Image icon = title.transform.Find(side)?.GetComponent<Image>();
                if (icon != null) icon.sprite = SpriteTextureLoader.getSprite(IconPath);
            }

            // 内容：自己按坐标画，高度随账簿条数变，交给滚动区的竖排布局
            var go = new GameObject(BodyName, typeof(RectTransform));
            _body = go.GetComponent<RectTransform>();
            _body.SetParent(content, false);
            _body.sizeDelta = new Vector2(Inner, LogY);
            go.AddComponent<LayoutElement>();
            go.AddComponent<TreasuryTicker>();
            go.SetActive(false);
            _key = null;

            // 页签按钮：照村镇的复制，保留原版页签组件，切换内容换成上面两块
            GameObject button = Object.Instantiate(template.gameObject, tabs);
            button.name = TabName;
            foreach (Component c in button.GetComponents<Component>())
            {
                if (c is DragOrderElement || c is UnityEngine.EventSystems.EventTrigger) Object.DestroyImmediate(c);
            }
            Transform anchor = tabs.Find(Before);
            if (anchor != null) button.transform.SetSiblingIndex(anchor.GetSiblingIndex());
            tabs.Find(Spacer)?.gameObject.SetActive(false);
            Image iconImage = button.transform.Find("Icon")?.GetComponent<Image>();
            if (iconImage != null) iconImage.sprite = SpriteTextureLoader.getSprite(IconPath);
            TipButton tip = button.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = TabName;
                tip.textOnClickDescription = TabName + "_description";
                tip.text_description_2 = "";
            }
            WindowMetaTab tab = button.GetComponent<WindowMetaTab>();
            tab.tab_elements = new List<Transform> { title.transform, _body };
            if (header != null) tab.tab_elements.Insert(0, header);
            tab.tab_action = new WindowMetaTabEvent();
            tab.tab_action.AddListener(t =>
            {
                _key = null;
                container.showTab(t);
                Refresh();
            });
            AccessTools.Field(typeof(WindowMetaTab), "container").SetValue(tab, container);
            EditTabs(container, l => { if (!l.Contains(tab)) l.Add(tab); });
            AccessTools.Method(typeof(WindowMetaTabButtonsContainer), "refillTabsWithContent")?.Invoke(container, null);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)tabs);
        }

        // 开发命令用：打开王国窗口并切到国库页签
        public static void Open(Kingdom pKingdom)
        {
            if (pKingdom == null || !pKingdom.isAlive()) return;
            SelectedMetas.selected_kingdom = pKingdom;
            ScrollWindow.showWindow(KingdomWindowId);
            KingdomWindow window = Window();
            if (window == null) return;
            Ensure(window);
            window.tabs.showTab(TabName);
        }

        // 存金、去年的账、账簿变了才重建（切到这个页签时和之后每半秒查一次）
        internal static void Refresh()
        {
            Kingdom k = SelectedMetas.selected_kingdom;
            if (_body == null || !_body.gameObject.activeInHierarchy || k == null || !k.isAlive()) return;
            _kingdom = k;
            var sb = new System.Text.StringBuilder();
            sb.Append(k.id).Append('|').Append(Treasury.Get(k)).Append('|').Append(Ledger.HasLastYear(k)).Append('|').Append(Government.IsRepublic(k));
            foreach (Ledger.Flow f in System.Enum.GetValues(typeof(Ledger.Flow))) sb.Append(',').Append(Ledger.LastYear(k, f));
            foreach (City c in k.getCities()) sb.Append(';').Append(c.id).Append(':').Append(Ledger.LastYear(c));
            k.data.get("vd_ledger_log", out string log, "");
            sb.Append('|').Append(log);
            string key = sb.ToString();
            if (key == _key) return;
            _key = key;
            for (int i = _body.childCount - 1; i >= 0; i--)
            {
                GameObject child = _body.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
            Build();
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)_body.parent);
        }

        // 流向图的一股
        struct Stream
        {
            public string name;
            public int amount;
            public Color color;
            public bool plus;   // 右边的结余记成进账
        }

        static void Build()
        {
            Account a = Account.Of(_kingdom);

            RectTransform sum = Sliced(_body, "ui/special/windowInnerSlicedRound", 0f, SumY, Inner, SumH);
            Text(sum, LM.Get("vd_treasury_balance"), 8f, 0f, 60f, SumH, 7, Muted, TextAnchor.MiddleLeft);
            Text(sum, Treasury.Get(_kingdom).ToString(), 8f + Measure(LM.Get("vd_treasury_balance"), 7) + 5f, 0f, 60f, SumH, 11, Gold, TextAnchor.MiddleLeft);
            if (a != null)
            {
                string net = Signed(a.Surplus);
                Text(sum, net, Inner - 8f - 50f, 0f, 50f, SumH, 9, a.Surplus >= 0 ? In : Out, TextAnchor.MiddleRight);
                Text(sum, LM.Get("vd_treasury_last_year"), Inner - 8f - Measure(net, 9) - 4f - 40f, 0f, 40f, SumH, 7, Muted, TextAnchor.MiddleRight);
            }

            RectTransform flow = Sliced(_body, "ui/special/windowInnerSlicedRound", 0f, FlowY, Inner, FlowH);
            if (a == null || a.InTotal == 0)
                Text(flow, LM.Get(a == null ? "vd_treasury_no_record" : "vd_treasury_idle"), 0f, 0f, Inner, FlowH, 7, Muted, TextAnchor.MiddleCenter);
            else Flow(flow, a);

            Header(_body, 0f, LogY, Inner, LM.Get("vd_ledger"), "ui/Icons/iconBooks");
            Ledgerbook();
        }

        static void Flow(RectTransform pParent, Account pAccount)
        {
            float scale = FlowTotal / pAccount.InTotal;
            float nodeH = pAccount.InTotal * scale, ny = (FlowH - nodeH) / 2f;
            float kingH = pAccount.King * scale, lostH = pAccount.Lost * scale;

            RectTransform canvas = Box(pParent, 0f, 0f, Inner, FlowH, "sankey");
            var graphic = canvas.gameObject.AddComponent<SankeyGraphic>();
            graphic.raycastTarget = false;
            var bands = new List<SankeyGraphic.Band>();

            Side(pParent, bands, pAccount.Incoming, scale, ny, false);
            Side(pParent, bands, pAccount.Outgoing, scale, ny + kingH, true);
            graphic.SetBands(bands);

            // 中间柱：从上到下是领袖（国王、执政等）的份、国库、收不上来的税。领袖的称呼写在柱子上方，「损耗」写在下方，
            // 都不写金额；「国库」写在国库那一段的正中，写不下时转 90° 竖着写。段与段之间一道暗线
            float colW = NR - NL, treH = nodeH - kingH - lostH, treY = ny + kingH;
            if (kingH > 0.5f)
            {
                Rect(pParent, NL, ny, colW, kingH, KingColor);
                Text(pParent, Government.RulerTitle(_kingdom), NL - 30f, ny - 10f, colW + 60f, 9f, 6, KingColor, TextAnchor.MiddleCenter);
            }
            Rect(pParent, NL, treY, colW, treH, TreasuryColor);
            if (kingH > 0.5f) Rect(pParent, NL, treY, colW, 1f, Edge);
            if (lostH > 0.5f)
            {
                Rect(pParent, NL, treY + treH, colW, lostH, LostColor);
                Rect(pParent, NL, treY + treH, colW, 1f, Edge);
                Text(pParent, LM.Get("vd_treasury_lost"), NL - 30f, ny + nodeH + 1f, colW + 60f, 9f, 6, Color.Lerp(LostColor, Color.white, 0.35f), TextAnchor.MiddleCenter);
            }
            string name = LM.Get("vd_treasury");
            float cy = treY + treH / 2f;
            if (Measure(name, 6) <= colW - 2f)
                Text(pParent, name, NL, cy - 4.5f, colW, 9f, 6, InColumn, TextAnchor.MiddleCenter);
            else if (treH >= Measure(name, 6) + 2f)
            {
                RectTransform t = Text(pParent, name, NL, treY, treH, colW, 6, InColumn, TextAnchor.MiddleCenter);
                t.pivot = new Vector2(0.5f, 0.5f);
                t.anchoredPosition = new Vector2(NL + colW / 2f, -cy);
                t.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }

        // 一侧的各股：两头的短条在整个高度上均匀排开，带子从各处弯到中间条上，在中间条上紧挨着
        static void Side(RectTransform pParent, List<SankeyGraphic.Band> pBands, List<Stream> pList, float pScale, float pNodeY, bool pOut)
        {
            float slot = (FlowH - 2f * FlowPad) / Mathf.Max(1, pList.Count);
            float y = pNodeY;
            for (int i = 0; i < pList.Count; i++)
            {
                Stream s = pList[i];
                float h = Mathf.Max(1f, s.amount * pScale);
                float c = FlowPad + slot * i + slot / 2f, ly = c - h / 2f;
                var band = new Color(s.color.r, s.color.g, s.color.b, BandAlpha);
                if (pOut) pBands.Add(new SankeyGraphic.Band { x0 = NR, y0 = y, x1 = RX, y1 = ly, h = h, color = band });
                else pBands.Add(new SankeyGraphic.Band { x0 = LX, y0 = ly, x1 = NL, y1 = y, h = h, color = band });
                Rect(pParent, pOut ? RX : LX - BarW, ly, BarW, h, s.color);
                Color label = Color.Lerp(s.color, Color.white, 0.35f);
                string value = pOut && !s.plus ? "−" + s.amount : "+" + s.amount;
                float lx = pOut ? RX + BarW + 3f : 2f, lw = LX - BarW - 5f;
                TextAnchor align = pOut ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                Text(pParent, Fit(s.name, 6, lw), lx, c - 9f, lw, 9f, 6, label, align);
                Text(pParent, value, lx, c, lw, 9f, 6, Ink, align);
                y += h;
            }
        }

        static void Ledgerbook()
        {
            List<Ledger.Entry> entries = Ledger.Entries(_kingdom);
            float ry = LogY + 24f;
            if (entries.Count == 0)
            {
                Text(_body, LM.Get("vd_ledger_empty"), 0f, ry, Inner, RowH, 7, Muted, TextAnchor.MiddleCenter);
                ry += RowH;
            }
            foreach (Ledger.Entry e in entries)
            {
                string name = LocalizedTextManager.stringExists(e.name) ? LM.Get(e.name) : e.name;
                string text = LM.Get(e.key).Replace("$name$", name);
                string year = LM.Get("vd_ledger_year").Replace("$year$", e.year.ToString());
                float amountW = e.amount != 0 ? 26f : 0f;
                Text(_body, year, 4f, ry, 34f, RowH, 6, Muted, TextAnchor.MiddleLeft);
                Text(_body, Fit(text, 6, Inner - 44f - amountW), 40f, ry, Inner - 44f - amountW, RowH, 6, Ink, TextAnchor.MiddleLeft);
                if (e.amount != 0) Text(_body, Signed(e.amount), Inner - 4f - amountW, ry, amountW, RowH, 6, e.amount > 0 ? In : Out, TextAnchor.MiddleRight);
                Rect(_body, 2f, ry + RowH - 1f, Inner - 4f, 1f, Line);
                ry += RowH;
            }
            float h = ry + 4f;
            _body.sizeDelta = new Vector2(Inner, h);
            LayoutElement le = _body.GetComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = Inner;
            le.preferredHeight = le.minHeight = h;
        }

        static string Signed(int pValue) => pValue >= 0 ? "+" + pValue : "−" + (-pValue);

        // 去年的账整理成流向图的两侧：左边进国库的各股，右边国库花出去的各股；收支不平时补一股结余或动用存金
        class Account
        {
            public readonly List<Stream> Incoming = new List<Stream>();
            public readonly List<Stream> Outgoing = new List<Stream>();
            public int King, Lost, InTotal, Surplus;

            static readonly Color CityMain = Hex("#e8a634"), CityRest = Hex("#c98a2a");
            static readonly Color Tribute = Hex("#3b8fd0"), Reparations = Hex("#4fa44a"), Drawdown = Hex("#8a8f7d");
            static readonly Color Guard = Hex("#c4452a"), Arms = Hex("#a33a22"), Plots = Hex("#8a4fc4"), Works = Hex("#3fae9a");
            static readonly Color Overlord = Hex("#5a7fb0"), ReparationsPaid = Hex("#7a8f3a"), Saved = Hex("#ffb52e");
            const int CitiesShown = 3;

            public static Account Of(Kingdom pKingdom)
            {
                if (!Ledger.HasLastYear(pKingdom)) return null;
                var a = new Account();
                int tax = Ledger.LastYear(pKingdom, Ledger.Flow.Tax);
                // 上缴最多的几座城单独列，其余合成一股；只差一座时也单独列
                var cities = pKingdom.getCities().Where(c => Ledger.LastYear(c) > 0).OrderByDescending(Ledger.LastYear).ToList();
                int shown = cities.Count <= CitiesShown + 1 ? cities.Count : CitiesShown;
                int listed = 0;
                for (int i = 0; i < shown; i++)
                {
                    int v = Mathf.Min(Ledger.LastYear(cities[i]), tax - listed);
                    if (v <= 0) break;
                    a.Add(a.Incoming, cities[i].name, v, CityMain);
                    listed += v;
                }
                if (tax - listed > 0)
                    a.Add(a.Incoming, LM.Get(listed > 0 ? "vd_treasury_other_cities" : "vd_treasury_cities").Replace("$count$", (cities.Count - shown).ToString()), tax - listed, CityRest);
                a.Add(a.Incoming, LM.Get("vd_treasury_tribute"), Ledger.LastYear(pKingdom, Ledger.Flow.Tribute), Tribute);
                a.Add(a.Incoming, LM.Get("vd_treasury_reparations"), Ledger.LastYear(pKingdom, Ledger.Flow.Reparations), Reparations);

                a.Lost = Mathf.Min(Ledger.LastYear(pKingdom, Ledger.Flow.Lost), tax);
                a.King = Mathf.Min(Ledger.LastYear(pKingdom, Ledger.Flow.King), tax - a.Lost);
                a.Add(a.Outgoing, LM.Get("vd_treasury_guard"), Ledger.LastYear(pKingdom, Ledger.Flow.Guard), Guard);
                a.Add(a.Outgoing, LM.Get("vd_treasury_arms"), Ledger.LastYear(pKingdom, Ledger.Flow.Arms), Arms);
                a.Add(a.Outgoing, LM.Get("vd_treasury_works"), Ledger.LastYear(pKingdom, Ledger.Flow.Works), Works);
                a.Add(a.Outgoing, LM.Get("vd_treasury_plots"), Ledger.LastYear(pKingdom, Ledger.Flow.Plots), Plots);
                a.Add(a.Outgoing, LM.Get("vd_treasury_overlord"), Ledger.LastYear(pKingdom, Ledger.Flow.Overlord), Overlord);
                a.Add(a.Outgoing, LM.Get("vd_treasury_reparations_paid"), Ledger.LastYear(pKingdom, Ledger.Flow.ReparationsPaid), ReparationsPaid);

                int income = a.Incoming.Sum(s => s.amount), spent = a.Outgoing.Sum(s => s.amount);
                a.Surplus = income - a.Lost - a.King - spent;
                if (a.Surplus > 0) a.Outgoing.Add(new Stream { name = LM.Get("vd_treasury_saved"), amount = a.Surplus, color = Saved, plus = true });
                else if (a.Surplus < 0) a.Add(a.Incoming, LM.Get("vd_treasury_drawdown"), -a.Surplus, Drawdown);
                a.InTotal = a.Incoming.Sum(s => s.amount);
                return a;
            }

            void Add(List<Stream> pList, string pName, int pAmount, Color pColor)
            {
                if (pAmount > 0) pList.Add(new Stream { name = pName, amount = pAmount, color = pColor });
            }
        }
    }

    // 国库页签显示着时每半秒查一次内容有没有变化
    public class TreasuryTicker : MonoBehaviour
    {
        float _timer;

        // 切进来时马上查一次
        void OnEnable() => _timer = 0f;

        void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = 0.5f;
            if (!Safety.On(Sys.Interface)) return;
            try { TreasuryWindow.Refresh(); }
            catch (System.Exception e) { Safety.Fail(Sys.Interface, "国库页签刷新", e); }
        }
    }
}
