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
    // 氏族窗口的「政治」页签：在立场坐标图上拖动本族，松手即改写神意，并按落点加入、退出或结成集团。
    public static class ClanPoliticsTab
    {
        const string ClanWindowId = "clan";
        const string TabName = "vd_clan_politics", BodyName = "vd_clan_politics_body";
        const string Template = "Villages", After = "Kingdoms";
        const float Inner = 210f;
        const float TabsH = 13f, SlotY = TabsH + 3f, SlotH = 138f, HintY = SlotY + SlotH + 3f, HintH = 13f;
        const float Map = 130f, Center = Map / 2f, Radius = 56f;
        const float SideX = Map + 10f, SideW = Inner - SideX - 6f, RowH = 8f;
        const float GrabDist = 10f, PickDist = 6f;
        // 明细数值列宽，标签超出时截断
        const float ValueW = 20f;

        static readonly Color Plus = Hex("#9fe07a");

        static RectTransform _body, _side;
        static Text _hint;
        static string _key;
        static long _kingdomId = -1;

        static Kingdom _kingdom;
        static List<ParliamentClan> _clans;
        static ParliamentClan _self;
        // 氏族在本国分为王室与宗室两支时，当前查看的一支；切换氏族后回到王室
        static bool _cadet;
        static long _cadetOf = -1;
        static List<Bloc> _blocs;
        static Parliament.StanceParts _parts;
        static Bloc _own;
        static StanceMap _map;

        public static void Init()
        {
            _body = null;
            _key = null;
            StanceMap.Dragging = false;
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
            if (StanceMap.Dragging || _body == null || !_body.gameObject.activeInHierarchy) return;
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
                if (_cadetOf != clan.id) _cadet = false;
                _cadetOf = clan.id;
                self = clans.Find(c => c.clan == clan && c.cadet == _cadet) ?? clans.Find(c => c.clan == clan);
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

        static void Build(List<Seat> pSeats, int pAt, List<ParliamentClan> pClans, ParliamentClan pSelf)
        {
            Clear(_body);
            _map = null;
            _side = null;
            _hint = null;
            if (pAt < 0)
            {
                _kingdom = null;
                Text(_body, LM.Get("vd_clan_pol_empty"), 0f, SlotY, Inner, 40f, 7, Muted, TextAnchor.MiddleCenter);
                return;
            }
            _kingdom = pSeats[pAt].kingdom;
            _clans = pClans;
            _blocs = Blocs.Of(_kingdom, _clans);
            Focus(pSelf);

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
            _map = new StanceMap(map, new Vector2(Radius, Radius), _kingdom, _clans, _blocs) { nameCadet = true };
            foreach (Bloc b in _blocs) _map.DrawBloc(b, true);
            foreach (ParliamentClan pc in _clans) _map.DrawClan(pc);
            Image hit = map.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            StanceDrag drag = map.gameObject.AddComponent<StanceDrag>();
            drag.map = _map;
            drag.grab = p => _map.Nearest(p, GrabDist, pMatch: c => c.clan == _self.clan && c.branch != null);
            drag.move = (pc, p) =>
            {
                if (pc != _self)
                {
                    Focus(pc);
                    _cadet = pc.cadet;
                }
                Live(p, true);
            };
            drag.caption = Hint;
            drag.done = Rebuild;
            drag.click = Pick;
            drag.cancel = () => _key = null;

            _side = Box(slot, SideX, 4f, SideW, SlotH - 8f, "side");
            _hint = Text(_body, "", 2f, HintY, Inner - 4f, HintH, 6, Muted, TextAnchor.MiddleLeft).GetComponent<Text>();
            Live(new Vector2(_self.x, _self.y), false);
        }

        static void Focus(ParliamentClan pClan)
        {
            _self = pClan;
            _parts = Parliament.Breakdown(_kingdom, _clans, pClan);
            _own = Blocs.Find(_blocs, pClan);
        }

        static void Rebuild()
        {
            _key = null;
            Refresh();
        }

        static void Axes(RectTransform pMap)
        {
            Rect(pMap, Center - 0.5f, 6f, 1f, Map - 12f, Line);
            Rect(pMap, 6f, Center - 0.5f, Map - 12f, 1f, Line);
            Text(pMap, LM.Get("vd_parliament_central"), 0f, -2f, Map, 8f, 5, Muted, TextAnchor.MiddleCenter);
            Text(pMap, LM.Get("vd_parliament_local"), 0f, Map - 6f, Map, 8f, 5, Muted, TextAnchor.MiddleCenter);
            Text(pMap, LM.Get("vd_parliament_radical"), 0f, Center + 1f, 30f, 8f, 5, Muted, TextAnchor.MiddleLeft);
            Text(pMap, LM.Get("vd_parliament_conservative"), Map - 30f, Center + 1f, 30f, 8f, 5, Muted, TextAnchor.MiddleRight);
        }

        static void Live(Vector2 pTarget, bool pDragging)
        {
            if (_map == null) return;
            (float x, float y, StanceMap.Outcome o) = _map.Highlight(_self, pTarget, pDragging);
            Side(x, y, Parliament.FactionOf(x, y), o);
            (string text, Color color) = _map.Describe(_self, o);
            Hint(text, color);
        }

        static void Hint(string pText, Color pColor)
        {
            _hint.text = pText ?? LM.Get("vd_clan_pol_hint");
            _hint.color = pText != null ? pColor : Muted;
        }

        // 拖动时集团一行显示松手后的归属，以金色标出
        static void Side(float pX, float pY, Faction pFaction, StanceMap.Outcome pOutcome)
        {
            Clear(_side);
            float y = 0f;
            Text(_side, LM.Get(ParliamentWindow.FactionKey(pFaction, _kingdom)), 0f, y, SideW, 12f, 9, ParliamentWindow.FactionColor(pFaction), TextAnchor.MiddleLeft);
            y += 13f;
            string name = _own != null ? Blocs.Name(_own) : null;
            Color color = name != null ? Color.white : Hex("#8f8a7c");
            switch (pOutcome.act)
            {
                case StanceMap.Act.Join: name = Blocs.Name(pOutcome.bloc); color = StanceMap.GodColor; break;
                case StanceMap.Act.Found: name = Blocs.FoundName(_kingdom, _self, pOutcome.partner); color = StanceMap.GodColor; break;
                case StanceMap.Act.Leave: name = null; color = StanceMap.GodColor; break;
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
            return Row(pY, LM.Get("vd_stance_god"), pGod, StanceMap.GodColor);
        }

        static float Row(float pY, string pName, float pValue, Color pLabel)
        {
            if (Mathf.Abs(pValue) < 0.005f) return pY;
            Text(_side, Fit(pName, 6, SideW - ValueW), 0f, pY, SideW - ValueW, RowH, 6, pLabel, TextAnchor.MiddleLeft);
            string v = (pValue > 0f ? "+" : "−") + Mathf.Abs(pValue).ToString("0.00");
            Text(_side, v, 0f, pY, SideW, RowH, 6, pValue > 0f ? Plus : StanceMap.Lost, TextAnchor.MiddleRight);
            return pY + RowH;
        }

        // 点击其他势力即把氏族窗口切换为该氏族，沿用原版上一个/下一个的切换方式，页签保持不变
        static void Pick(Vector2 pMap)
        {
            ParliamentClan best = _map.Nearest(pMap, PickDist);
            if (best == null || best == _self || !ParliamentClan.Live(best.clan)) return;
            if (best.clan == _self.clan)
            {
                _cadet = best.cadet;
                Rebuild();
                return;
            }
            SelectedMetas.selected_clan = best.clan;
            _key = null;
            WindowHistory.popHistory();
            ScrollWindow.showWindow(ClanWindowId);
            MetaSwitchManager.refresh();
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
