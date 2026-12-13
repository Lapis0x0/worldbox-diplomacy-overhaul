using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 氏族窗口的「政治」页签：在立场坐标图上拖动本族，改写神意偏移，并按落点加入、退出或结成集团。
    public static class ClanPoliticsTab
    {
        const string ClanWindowId = "clan";
        const string TabName = "vd_clan_politics", BodyName = "vd_clan_politics_body";
        const string Template = "Villages", After = "Kingdoms";
        const float Inner = 210f;
        const float TabsH = 13f, SlotY = TabsH + 3f, SlotH = 138f, HintY = SlotY + SlotH + 3f, HintH = 13f;
        const float Map = 130f, Center = Map / 2f, Radius = 56f;
        const float SideX = Map + 10f, SideW = Inner - SideX - 6f, RowH = 8f;
        // 集团底色外扩半径；落点进入此范围即视为进入集团
        const float HullPad = 6f;
        const float PairDist = 8f, GrabDist = 10f, PickDist = 6f;
        const float BlocAlpha = 0.3f, BlocLit = 0.55f, EdgeAlpha = 0.8f;
        const float ButtonW = 36f;

        static readonly Color GodColor = Hex("#ffd27a");
        static readonly Color Plus = Hex("#9fe07a"), Minus = Hex("#ff8a6a");
        static readonly Color Idle = Hex("#8a8578");

        static RectTransform _body, _live, _side;
        static Text _hint;
        static string _key;
        static long _kingdomId = -1;

        static Kingdom _kingdom;
        static List<ParliamentClan> _clans;
        static ParliamentClan _self;
        static Parliament.StanceParts _parts;
        static List<Bloc> _blocs;
        static Bloc _own;
        static readonly List<(Bloc bloc, List<Vector2> all, List<Vector2> others, BlocShape fill, BlocShape edge, Text label)> _shapes = new List<(Bloc, List<Vector2>, List<Vector2>, BlocShape, BlocShape, Text)>();

        internal static bool Dragging;
        static Vector2 _target;
        // 未保存的拖动落点（截断前立场）；_pendingOwner 记录所属氏族与国家，切换后作废
        static Vector2? _pending;
        static string _pendingOwner;
        static Text _saveText, _revertText;

        public static void Init()
        {
            _body = null;
            _key = null;
            Dragging = false;
            ClanWindow window = Window();
            if (window == null) return;
            Transform tabs = window.transform.Find("Background/Tabs");
            Transform old = tabs?.Find(TabName);
            WindowMetaTabButtonsContainer container = window.tabs;
            if (old != null)
            {
                WindowMetaTab tab = old.GetComponent<WindowMetaTab>();
                if (tab != null && container != null)
                {
                    EditTabs(container, l => l.Remove(tab));
                    if (container.isActiveTab(tab)) container.showTab("Info");
                }
                Object.DestroyImmediate(old.gameObject);
            }
            Transform content = Content(window);
            Transform body = content?.Find(BodyName);
            if (body != null) Object.DestroyImmediate(body.gameObject);
            Ensure(window);
        }

        static ClanWindow Window() =>
            ScrollWindow._all_windows.TryGetValue(ClanWindowId, out ScrollWindow w) && w != null ? w.GetComponent<ClanWindow>() : null;

        static Transform Content(ClanWindow pWindow) => pWindow.transform.Find("Background/Scroll View/Viewport/Content");

        static List<WindowMetaTab> TabsOf(WindowMetaTabButtonsContainer pContainer) =>
            AccessTools.Field(typeof(WindowMetaTabButtonsContainer), "_tabs").GetValue(pContainer) as List<WindowMetaTab>;

        // 替换新列表：原版切换页签时可能正遍历 _tabs。
        static void EditTabs(WindowMetaTabButtonsContainer pContainer, System.Action<List<WindowMetaTab>> pEdit)
        {
            List<WindowMetaTab> old = TabsOf(pContainer);
            if (old == null) return;
            var copy = new List<WindowMetaTab>(old);
            pEdit(copy);
            AccessTools.Field(typeof(WindowMetaTabButtonsContainer), "_tabs").SetValue(pContainer, copy);
        }

        public static void Ensure(ClanWindow pWindow)
        {
            Transform tabs = pWindow.transform.Find("Background/Tabs");
            Transform content = Content(pWindow);
            WindowMetaTabButtonsContainer container = pWindow.tabs;
            if (tabs == null || content == null || container == null) return;
            Transform existing = tabs.Find(TabName);
            if (existing != null)
            {
                if (existing.gameObject.activeSelf != Settings.ParliamentEnabled)
                {
                    existing.gameObject.SetActive(Settings.ParliamentEnabled);
                    if (!Settings.ParliamentEnabled && container.isActiveTab(existing.GetComponent<WindowMetaTab>())) container.showTab("Info");
                    AccessTools.Method(typeof(WindowMetaTabButtonsContainer), "refillTabsWithContent")?.Invoke(container, null);
                }
                return;
            }
            Transform template = tabs.Find(Template);
            Transform header = pWindow.transform.Find("Background/Scroll View/Viewport/Header/header_top");
            if (template == null) return;

            var go = new GameObject(BodyName, typeof(RectTransform));
            _body = go.GetComponent<RectTransform>();
            _body.SetParent(content, false);
            _body.sizeDelta = new Vector2(Inner, HintY + HintH);
            go.AddComponent<LayoutElement>();
            go.AddComponent<ClanPoliticsTicker>();
            go.SetActive(false);
            _key = null;

            GameObject button = Object.Instantiate(template.gameObject, tabs);
            button.name = TabName;
            foreach (Component c in button.GetComponents<Component>())
                if (c is DragOrderElement || c is EventTrigger) Object.DestroyImmediate(c);
            Transform anchor = tabs.Find(After);
            if (anchor != null) button.transform.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
            Image iconImage = button.transform.Find("Icon")?.GetComponent<Image>();
            if (iconImage != null) iconImage.sprite = SpriteTextureLoader.getSprite(ParliamentWindow.IconPath);
            TipButton tip = button.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = TabName;
                tip.textOnClickDescription = TabName + "_description";
                tip.text_description_2 = "";
            }
            WindowMetaTab tab = button.GetComponent<WindowMetaTab>();
            tab.tab_elements = new List<Transform> { _body };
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
            button.SetActive(Settings.ParliamentEnabled);
            AccessTools.Method(typeof(WindowMetaTabButtonsContainer), "refillTabsWithContent")?.Invoke(container, null);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)tabs);
        }

        struct Seat
        {
            public Kingdom kingdom;
            public int seats;
        }

        static readonly List<(City city, Clan clan, bool cadet)> _holdings = new List<(City, Clan, bool)>();

        // 页签只需各国议席数，用 Holdings 统计；完整议会仅为当前所选国家重建
        static List<Seat> Seats(Clan pClan)
        {
            var list = new List<Seat>();
            if (!ParliamentClan.Live(pClan) || !Settings.ParliamentEnabled) return list;
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive() || !k.isCiv() || !ClanRelationsView.Holds(k, pClan)) continue;
                _holdings.Clear();
                Parliament.Holdings(k, _holdings);
                int seats = 0;
                foreach (var (city, clan, _) in _holdings)
                    if (clan == pClan) seats += Parliament.CitySeats(city);
                if (seats > 0) list.Add(new Seat { kingdom = k, seats = seats });
            }
            _holdings.Clear();
            list.Sort((a, b) => b.seats.CompareTo(a.seats));
            return list;
        }

        internal static void Refresh()
        {
            if (Dragging || _body == null || !_body.gameObject.activeInHierarchy) return;
            Clan clan = SelectedMetas.selected_clan;
            List<Seat> seats = Seats(clan);
            int at = seats.FindIndex(s => s.kingdom.id == _kingdomId);
            if (at < 0 && seats.Count > 0)
            {
                at = 0;
                _kingdomId = seats[0].kingdom.id;
            }
            List<ParliamentClan> clans = null;
            ParliamentClan self = null;
            if (at >= 0)
            {
                clans = Parliament.Clans(seats[at].kingdom);
                self = clans.Find(c => c.clan == clan && !c.cadet) ?? clans.Find(c => c.clan == clan);
                if (self == null) at = -1;
            }
            var sb = new System.Text.StringBuilder();
            sb.Append(clan?.id).Append('|').Append(_kingdomId);
            foreach (Seat s in seats) sb.Append(';').Append(s.kingdom.id).Append(':').Append(s.seats);
            if (at >= 0)
            {
                sb.Append('|').Append(Blocs.Raw(seats[at].kingdom));
                foreach (ParliamentClan pc in clans)
                    sb.Append(';').Append(pc.Key).Append(':').Append(pc.seats).Append(':').Append(pc.x.ToString("F2")).Append(':').Append(pc.y.ToString("F2"));
            }
            string owner = clan?.id + "|" + _kingdomId;
            if (_pendingOwner != owner) _pending = null;
            string key = sb.ToString();
            if (key == _key) return;
            _key = key;
            Build(seats, at, clans, self);
        }

        static void Clear(RectTransform pParent)
        {
            for (int i = pParent.childCount - 1; i >= 0; i--)
            {
                GameObject child = pParent.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
        }

        static float PX(float pX) => Center - pX * Radius;
        static float PY(float pY) => Center - pY * Radius;
        static Vector2 ToMap(float pX, float pY) => new Vector2(PX(pX), PY(pY));
        static Vector2 ToStance(Vector2 pMap) =>
            new Vector2(Mathf.Clamp((Center - pMap.x) / Radius, -1f, 1f), Mathf.Clamp((Center - pMap.y) / Radius, -1f, 1f));

        static float DotSize(ParliamentClan pClan) => 3f + Mathf.Sqrt(pClan.seats) * 0.45f;

        static void Build(List<Seat> pSeats, int pAt, List<ParliamentClan> pClans, ParliamentClan pSelf)
        {
            Clear(_body);
            _shapes.Clear();
            _live = _side = null;
            _hint = null;
            if (pAt < 0)
            {
                _kingdom = null;
                Text(_body, LM.Get("vd_clan_pol_empty"), 0f, SlotY, Inner, 40f, 7, Muted, TextAnchor.MiddleCenter);
                return;
            }
            _kingdom = pSeats[pAt].kingdom;
            _clans = pClans;
            _self = pSelf;
            _parts = Parliament.Breakdown(_kingdom, _clans, _self);
            _blocs = Blocs.Of(_kingdom, _clans);
            _own = Blocs.Find(_blocs, _self);

            float tabW = Mathf.Min(105f, Inner / pSeats.Count);
            for (int i = 0; i < pSeats.Count; i++)
            {
                Seat s = pSeats[i];
                long id = s.kingdom.id;
                RectTransform tab = Button(_body, i * tabW, 0f, tabW - 2f, TabsH, i == pAt ? "ui/special/special_buttonRed" : "ui/special/special_buttonGray", () =>
                {
                    _kingdomId = id;
                    _key = null;
                    Refresh();
                });
                string seats = LM.Get("vd_election_city_seats").Replace("$n$", s.seats.ToString());
                string name = Fit(s.kingdom.data.name, 6, tabW - 8f - Measure(seats, 6) - 3f);
                Text(tab, name + " <color=" + Tag(Gold) + ">" + seats + "</color>", 0f, 0f, tabW - 2f, TabsH, 6, Color.white, TextAnchor.MiddleCenter);
            }

            RectTransform slot = Sliced(_body, Slot, 0f, SlotY, Inner, SlotH);
            RectTransform map = Box(slot, 4f, 4f, Map, Map, "compass");
            Axes(map);
            foreach (Bloc b in _blocs) Hull(map, b);
            foreach (ParliamentClan pc in _clans)
            {
                if (pc == _self) continue;
                float size = DotSize(pc);
                Vector2 p = ToMap(pc.x, pc.y);
                Swatch(map, p.x - size / 2f, p.y - size / 2f, size, ParliamentWindow.FactionColor(pc.faction), 1f);
                if (pc.ruling) Icon(map, RulerTitles.CrownIcon(_kingdom), p.x - 5f, p.y - size / 2f - 10f, 10f);
            }
            _live = Box(map, 0f, 0f, Map, Map, "live");
            Image hit = map.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            if (_self.branch != null) map.gameObject.AddComponent<ClanCompassDrag>();

            _side = Box(slot, SideX, 4f, SideW, SlotH - 8f, "side");
            _hint = Text(_body, "", 2f, HintY, Inner - 44f, HintH, 6, Muted, TextAnchor.MiddleLeft).GetComponent<Text>();
            _hint.rectTransform.sizeDelta = new Vector2(Inner - 2f * ButtonW - 8f, HintH);
            RectTransform revert = Button(_body, Inner - 2f * ButtonW - 3f, HintY, ButtonW, HintH, "ui/special/special_buttonGray", Revert);
            revert.name = "vd_clan_pol_reset";
            _revertText = Text(revert, LM.Get("vd_clan_pol_reset"), 0f, 0f, ButtonW, HintH, 6, Idle, TextAnchor.MiddleCenter).GetComponent<Text>();
            RectTransform save = Button(_body, Inner - ButtonW, HintY, ButtonW, HintH, "ui/special/special_buttonGray", Save);
            save.name = "vd_clan_pol_save";
            _saveText = Text(save, LM.Get("vd_clan_pol_save"), 0f, 0f, ButtonW, HintH, 6, Idle, TextAnchor.MiddleCenter).GetComponent<Text>();
            Live(_pending ?? new Vector2(_self.x, _self.y), false);
        }

        static void Axes(RectTransform pMap)
        {
            Rect(pMap, Center - 0.5f, 6f, 1f, Map - 12f, Line);
            Rect(pMap, 6f, Center - 0.5f, Map - 12f, 1f, Line);
            Text(pMap, LM.Get("vd_parliament_central"), 0f, -2f, Map, 8f, 5, Muted, TextAnchor.MiddleCenter);
            Text(pMap, LM.Get("vd_parliament_local"), 0f, Map - 6f, Map, 8f, 5, Muted, TextAnchor.MiddleCenter);
            Text(pMap, LM.Get("vd_parliament_radical"), 0f, Center + 1f, 30f, 8f, 5, Muted, TextAnchor.MiddleLeft);
            Text(pMap, LM.Get("vd_parliament_conservative"), Map - 30f, Center + 1f, 30f, 8f, 5, Muted, TextAnchor.MiddleRight);
            Corner(pMap, Faction.Reformist, 4f, 4f, TextAnchor.MiddleLeft);
            Corner(pMap, Faction.Royalist, Map - 44f, 4f, TextAnchor.MiddleRight);
            Corner(pMap, Faction.Republican, 4f, Map - 12f, TextAnchor.MiddleLeft);
            Corner(pMap, Faction.Aristocrats, Map - 44f, Map - 12f, TextAnchor.MiddleRight);
        }

        static void Corner(RectTransform pMap, Faction pFaction, float pX, float pY, TextAnchor pAlign)
        {
            Color c = ParliamentWindow.FactionColor(pFaction);
            Text(pMap, LM.Get(ParliamentWindow.FactionKey(pFaction, _kingdom)), pX, pY, 40f, 8f, 5, new Color(c.r, c.g, c.b, 0.6f), pAlign);
        }

        static BlocShape Shape(RectTransform pParent, Color pColor, float pAlpha)
        {
            RectTransform rt = Box(pParent, 0f, 0f, Map, Map, "bloc");
            BlocShape shape = rt.gameObject.AddComponent<BlocShape>();
            shape.color = new Color(pColor.r, pColor.g, pColor.b, pAlpha);
            shape.raycastTarget = false;
            return shape;
        }

        // 判定只看其他成员围成的范围：拖动中的本族不计入
        static void Hull(RectTransform pMap, Bloc pBloc)
        {
            var all = new List<Vector2>();
            var others = new List<Vector2>();
            foreach (ParliamentClan m in pBloc.members)
            {
                Vector2 p = ToMap(m.x, m.y);
                all.Add(p);
                if (m != _self) others.Add(p);
            }
            Color color = ParliamentWindow.BlocColor(pBloc);
            BlocShape fill = Shape(pMap, color, BlocAlpha);
            fill.Hull(all, HullPad);
            BlocShape edge = Shape(pMap, color, EdgeAlpha);
            edge.stroke = 1f;
            edge.Hull(all, HullPad);
            float top = Map, cx = 0f;
            foreach (Vector2 p in all)
            {
                top = Mathf.Min(top, p.y);
                cx += p.x;
            }
            cx /= all.Count;
            Text label = Text(pMap, Blocs.Name(pBloc), cx - 40f, Mathf.Max(0f, top - HullPad - 9f), 80f, 8f, 5, color, TextAnchor.MiddleCenter).GetComponent<Text>();
            _shapes.Add((pBloc, all, BlocShape.ConvexHull(others), fill, edge, label));
        }

        static bool Inside(List<Vector2> pHull, Vector2 pPoint)
        {
            int n = pHull.Count;
            if (n == 0) return false;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = pHull[i], b = pHull[(i + 1) % n], ab = b - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(pPoint - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector2.Distance(pPoint, a + ab * t));
            }
            if (best <= HullPad) return true;
            if (n < 3) return false;
            int pos = 0, neg = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = pHull[i], b = pHull[(i + 1) % n];
                float c = (b.x - a.x) * (pPoint.y - a.y) - (b.y - a.y) * (pPoint.x - a.x);
                if (c > 0f) pos++;
                else if (c < 0f) neg++;
            }
            return pos == 0 || neg == 0;
        }

        enum Act { None, Join, Leave, Found, Locked, Full }

        struct Outcome
        {
            public Act act;
            public Bloc bloc;
            public ParliamentClan partner;
        }

        // 落点优先落入集团范围；不在任何集团内时，紧挨一家未入集团的氏族即与其结成新集团，否则退出原集团
        static Outcome Judge(Vector2 pMap)
        {
            var o = new Outcome();
            if (!Tune.Blocs.On || _self.branch == null) return o;
            foreach (var s in _shapes)
                if (Inside(s.others, pMap)) { o.bloc = s.bloc; break; }
            if (o.bloc == null)
            {
                float best = PairDist;
                foreach (ParliamentClan pc in _clans)
                {
                    if (pc == _self || pc.branch == null || Blocs.Find(_blocs, pc) != null) continue;
                    float d = Vector2.Distance(ToMap(pc.x, pc.y), pMap);
                    if (d <= best)
                    {
                        best = d;
                        o.partner = pc;
                    }
                }
            }
            bool ownLocked = _own != null && Strife.Locked(_kingdom, _own);
            if (o.bloc != null)
            {
                if (o.bloc == _own) return o;
                o.act = ownLocked || Strife.Locked(_kingdom, o.bloc) ? Act.Locked : Act.Join;
            }
            else if (o.partner != null)
            {
                int left = 0;
                foreach (Bloc b in _blocs)
                    if (b != _own || b.members.Count > 2) left++;
                o.act = ownLocked ? Act.Locked : left >= Blocs.MaxBlocs ? Act.Full : Act.Found;
            }
            else if (_own != null) o.act = ownLocked ? Act.Locked : Act.Leave;
            return o;
        }

        static string FoundName(ParliamentClan pPartner)
        {
            ParliamentClan leader = pPartner.seats > _self.seats ? pPartner : _self;
            return LM.Get("vd_bloc_name").Replace("$city$", Blocs.Home(leader)?.data.name ?? leader.clan.name);
        }

        // pPos 为截断前的目标立场，显示位置经政见特质约束；拖动中或有未保存落点时为预览状态
        static void Live(Vector2 pPos, bool pDragging)
        {
            if (_live == null) return;
            Clear(_live);
            bool preview = pDragging || _pending != null;
            float x = pPos.x, y = pPos.y;
            Politics.Apply(_self.clan, ref x, ref y);
            Faction faction = Parliament.FactionOf(x, y);
            Vector2 me = ToMap(x, y);
            Outcome o = preview ? Judge(me) : default;

            // 预览时本族所在集团只按其他成员绘制，与入团判定一致
            foreach (var s in _shapes)
            {
                if (s.bloc != _own) continue;
                s.fill.Hull(preview ? s.others : s.all, HullPad);
                s.edge.Hull(preview ? s.others : s.all, HullPad);
            }

            foreach (var s in _shapes)
            {
                bool lit = o.act == Act.Join && s.bloc == o.bloc;
                Color c = s.fill.color;
                s.fill.color = new Color(c.r, c.g, c.b, lit ? BlocLit : BlocAlpha);
                s.label.color = lit ? Color.white : ParliamentWindow.BlocColor(s.bloc);
            }
            if (o.act == Act.Found)
            {
                Vector2 a = ToMap(o.partner.x, o.partner.y);
                float px = (o.partner.x * o.partner.seats + x * _self.seats) / (o.partner.seats + _self.seats);
                float py = (o.partner.y * o.partner.seats + y * _self.seats) / (o.partner.seats + _self.seats);
                BlocShape link = Shape(_live, ParliamentWindow.FactionColor(Parliament.FactionOf(px, py)), BlocLit);
                link.Hull(new List<Vector2> { a, me }, HullPad);
            }

            Vector2 saved = ToMap(_self.x, _self.y);
            if (preview && Vector2.Distance(saved, me) > 1f)
            {
                BlocShape line = Shape(_live, GodColor, 0.7f);
                line.Hull(new List<Vector2> { saved, me }, 0.5f);
                Swatch(_live, saved.x - 3f, saved.y - 3f, 6f, GodColor, 0.45f);
            }
            float size = DotSize(_self);
            RectTransform dot = Swatch(_live, me.x - size / 2f, me.y - size / 2f, size, ParliamentWindow.FactionColor(faction), 1f);
            Frame(dot, -2.5f);
            if (_self.ruling) Icon(_live, RulerTitles.CrownIcon(_kingdom), me.x - 5f, me.y - size / 2f - 12f, 10f);

            Side(x, y, faction, preview ? o : default);
            Hint(o, pDragging);
            bool dirty = _pending != null;
            if (_saveText != null) _saveText.color = dirty ? Color.white : Idle;
            if (_revertText != null) _revertText.color = dirty || _parts.godX != 0f || _parts.godY != 0f ? Color.white : Idle;
        }

        static void Hint(Outcome pOutcome, bool pDragging)
        {
            if (_hint == null) return;
            string text = LM.Get("vd_clan_pol_hint");
            Color color = Muted;
            switch (pOutcome.act)
            {
                case Act.Join:
                    text = LM.Get("vd_clan_pol_join").Replace("$bloc$", Blocs.Name(pOutcome.bloc));
                    color = GodColor;
                    break;
                case Act.Found:
                    text = LM.Get("vd_clan_pol_found").Replace("$clan$", pOutcome.partner.clan.name).Replace("$bloc$", FoundName(pOutcome.partner));
                    color = GodColor;
                    break;
                case Act.Leave:
                    text = LM.Get("vd_clan_pol_leave").Replace("$bloc$", Blocs.Name(_own));
                    color = Minus;
                    break;
                case Act.Locked:
                    text = LM.Get("vd_clan_pol_locked");
                    color = Minus;
                    break;
                case Act.Full:
                    text = LM.Get("vd_clan_pol_full");
                    color = Minus;
                    break;
            }
            _hint.text = text;
            _hint.color = color;
        }

        // 预览时集团一行显示保存后的归属，以金色标出
        static void Side(float pX, float pY, Faction pFaction, Outcome pOutcome)
        {
            Clear(_side);
            float y = 0f;
            Text(_side, LM.Get(ParliamentWindow.FactionKey(pFaction, _kingdom)), 0f, y, SideW, 12f, 9, ParliamentWindow.FactionColor(pFaction), TextAnchor.MiddleLeft);
            y += 13f;
            string name = _own != null ? Blocs.Name(_own) : null;
            Color color = name != null ? Color.white : Hex("#8f8a7c");
            switch (pOutcome.act)
            {
                case Act.Join: name = Blocs.Name(pOutcome.bloc); color = GodColor; break;
                case Act.Found: name = FoundName(pOutcome.partner); color = GodColor; break;
                case Act.Leave: name = null; color = GodColor; break;
            }
            string bloc = "<color=" + Tag(color) + ">" + (name ?? LM.Get("vd_clan_pol_none")) + "</color>";
            Text(_side, LM.Get("vd_bloc_window_tab") + "  " + bloc, 0f, y, SideW, RowH, 6, Muted, TextAnchor.MiddleLeft);
            y += RowH + 4f;
            Parliament.StanceParts p = _parts;
            y = Axis(y, pX, "vd_parliament_radical", "vd_parliament_conservative", new[]
            {
                ("vd_stance_lineage", p.lineage), ("vd_stance_voice", p.voiceX), ("vd_stance_members", p.members), ("vd_stance_style", p.styleX)
            }, p.naturalX - p.baseX, pX - p.naturalX);
            y += 3f;
            Axis(y, pY, "vd_parliament_central", "vd_parliament_local", new[]
            {
                ("vd_stance_near", p.near), ("vd_stance_voice", p.voiceY), ("vd_stance_style", p.styleY)
            }, p.naturalY - p.baseY, pY - p.naturalY);
        }

        static float Axis(float pY, float pFinal, string pPlus, string pMinus, (string key, float v)[] pRows, float pTrait, float pGod)
        {
            Text(_side, LM.Get(pFinal >= 0f ? pPlus : pMinus), 0f, pY, SideW, 9f, 6, Color.white, TextAnchor.MiddleLeft);
            Text(_side, Mathf.Abs(pFinal).ToString("0.00"), 0f, pY, SideW, 9f, 6, Color.white, TextAnchor.MiddleRight);
            Rect(_side, 0f, pY + 9f, SideW, 1f, Line);
            pY += 10f;
            foreach (var (key, v) in pRows) pY = Row(pY, LM.Get(key), v, Muted);
            pY = Row(pY, LM.Get("vd_stance_trait"), pTrait, Muted);
            return Row(pY, LM.Get("vd_stance_god"), pGod, GodColor);
        }

        static float Row(float pY, string pName, float pValue, Color pLabel)
        {
            if (Mathf.Abs(pValue) < 0.005f) return pY;
            Text(_side, pName, 0f, pY, SideW, RowH, 6, pLabel, TextAnchor.MiddleLeft);
            string v = (pValue > 0f ? "+" : "−") + Mathf.Abs(pValue).ToString("0.00");
            Text(_side, v, 0f, pY, SideW, RowH, 6, pValue > 0f ? Plus : Minus, TextAnchor.MiddleRight);
            return pY + RowH;
        }

        // 复原立即清零神意并放弃未保存的落点，集团归属不变
        static void Revert()
        {
            if (Dragging || _self?.branch == null) return;
            _pending = null;
            _self.branch.gx = _self.branch.gy = 0f;
            Branches.SaveVoice(_self.branch);
            _key = null;
            Refresh();
        }

        static void Save()
        {
            if (Dragging || _pending == null) return;
            Vector2 target = _pending.Value;
            _pending = null;
            if (_kingdom == null || !_kingdom.isAlive() || !ParliamentClan.Live(_self.clan)) return;
            float x = target.x, y = target.y;
            Politics.Apply(_self.clan, ref x, ref y);
            Outcome o = Judge(ToMap(x, y));
            Parliament.SetGod(_self, _parts, target.x, target.y);
            switch (o.act)
            {
                case Act.Join: Blocs.GodJoin(_kingdom, o.bloc, _self); break;
                case Act.Found: Blocs.GodFound(_kingdom, _self, o.partner); break;
                case Act.Leave: Blocs.GodLeave(_kingdom, _self); break;
            }
            _key = null;
            Refresh();
        }

        internal static bool Grab(Vector2 pMap, out Vector2 pOffset)
        {
            pOffset = Vector2.zero;
            if (_kingdom == null || _self?.branch == null || !_kingdom.isAlive()) return false;
            Vector2 start = _pending ?? new Vector2(_self.x, _self.y);
            float x = start.x, y = start.y;
            Politics.Apply(_self.clan, ref x, ref y);
            Vector2 me = ToMap(x, y);
            if (Vector2.Distance(me, pMap) > GrabDist) return false;
            pOffset = me - pMap;
            Dragging = true;
            _target = start;
            return true;
        }

        internal static void Move(Vector2 pMap)
        {
            _target = ToStance(pMap);
            Live(_target, true);
        }

        // 松手只记录落点，点击「保存」才写入神意并结算集团
        internal static void Drop(Vector2 pMap)
        {
            Dragging = false;
            _target = ToStance(pMap);
            _pending = _target;
            _pendingOwner = SelectedMetas.selected_clan?.id + "|" + _kingdomId;
            Live(_target, false);
        }

        // 点击其他势力即把氏族窗口切换为该氏族，沿用原版上一个/下一个的切换方式，页签保持不变
        internal static void Pick(Vector2 pMap)
        {
            if (_kingdom == null || _clans == null) return;
            ParliamentClan best = null;
            float dist = PickDist;
            foreach (ParliamentClan pc in _clans)
            {
                if (pc.clan == _self.clan || !ParliamentClan.Live(pc.clan)) continue;
                float d = Vector2.Distance(ToMap(pc.x, pc.y), pMap);
                if (d <= dist)
                {
                    dist = d;
                    best = pc;
                }
            }
            if (best == null) return;
            SelectedMetas.selected_clan = best.clan;
            _key = null;
            WindowHistory.popHistory();
            ScrollWindow.showWindow(ClanWindowId);
            MetaSwitchManager.refresh();
        }

        internal static void Cancel()
        {
            Dragging = false;
            Live(_pending ?? new Vector2(_self.x, _self.y), false);
        }
    }

    public class ClanCompassDrag : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        bool _grab, _moved, _passed;
        Vector2 _offset;
        ScrollRect _scroll;

        Vector2 Local(PointerEventData pEvent)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, pEvent.position, pEvent.pressEventCamera, out Vector2 v);
            return new Vector2(v.x, -v.y);
        }

        static bool Guard(System.Action pAction, string pWhere)
        {
            if (!Safety.On(Sys.Interface)) return false;
            try
            {
                pAction();
                return true;
            }
            catch (System.Exception e)
            {
                ClanPoliticsTab.Dragging = false;
                Safety.Fail(Sys.Interface, pWhere, e);
                return false;
            }
        }

        public void OnPointerDown(PointerEventData pEvent)
        {
            _moved = false;
            _passed = false;
            Guard(() => _grab = ClanPoliticsTab.Grab(Local(pEvent), out _offset), "政治页签拖动");
        }

        public void OnPointerUp(PointerEventData pEvent)
        {
            if (!_grab)
            {
                if (!_passed) Guard(() => ClanPoliticsTab.Pick(Local(pEvent)), "政治页签切换氏族");
                return;
            }
            if (_moved) return;
            _grab = false;
            Guard(ClanPoliticsTab.Cancel, "政治页签拖动");
        }

        // 未抓住本族时把拖动交还给窗口滚动
        public void OnInitializePotentialDrag(PointerEventData pEvent)
        {
            _scroll = GetComponentInParent<ScrollRect>();
            _scroll?.OnInitializePotentialDrag(pEvent);
        }

        public void OnBeginDrag(PointerEventData pEvent)
        {
            if (_grab) return;
            _passed = true;
            if (_scroll == null) return;
            pEvent.pointerDrag = _scroll.gameObject;
            _scroll.OnBeginDrag(pEvent);
        }

        public void OnDrag(PointerEventData pEvent)
        {
            if (!_grab) return;
            _moved = true;
            Guard(() => ClanPoliticsTab.Move(Local(pEvent) + _offset), "政治页签拖动");
        }

        public void OnEndDrag(PointerEventData pEvent)
        {
            if (!_grab) return;
            _grab = false;
            Guard(() => ClanPoliticsTab.Drop(Local(pEvent) + _offset), "政治页签拖动");
        }

        void OnDisable()
        {
            if (!_grab) return;
            _grab = false;
            ClanPoliticsTab.Dragging = false;
        }
    }

    public class ClanPoliticsTicker : MonoBehaviour
    {
        float _timer;

        void OnEnable() => _timer = 0f;

        void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = 1f;
            if (!Safety.On(Sys.Interface)) return;
            try { ClanPoliticsTab.Refresh(); }
            catch (System.Exception e) { Safety.Fail(Sys.Interface, "政治页签刷新", e); }
        }
    }
}
