using System;
using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    public static partial class ParliamentWindow
    {
        const string WindowId = "vd_parliament";
        const string SideName = "vd_parliament_side";
        public const string IconPath = "ui/Icons/vd_parliament";
        // 与改革页同高，切换时外框与页签位置不变
        public const float W = 560f, H = ReformWindow.H;

        static readonly Color YesBar = Hex("#1e90d6");
        static readonly Color NoBar = Hex("#d5491b");
        internal static readonly Color YesText = Hex("#5fb8f0");
        internal static readonly Color NoText = Hex("#ff7a4a");
        static readonly Color RegimeText = Hex("#f5d08a");

        static KingdomTabWindow _shell;
        internal static KingdomTabWindow Shell => _shell;
        static Kingdom _kingdom;
        internal static Kingdom Kingdom => _kingdom;
        static long _selected = -1;
        static PolicyTab _tab = PolicyTab.Domestic;
        internal static string _open;
        static Section _frame, _regime, _seats, _clans, _compass, _policies, _bill;
        static Section[] _sections;
        static Section _section;
        static RectTransform _parent;
        static long _appliedSelected = -2;
        static Text _billWhen;
        static List<Bloc> _blocs = new List<Bloc>();
        static bool _showBlocs = true;
        static readonly Dictionary<long, long> _blocOf = new Dictionary<long, long>();
        static readonly HashSet<long> _expanded = new HashSet<long>();

        class Section
        {
            public RectTransform root;
            public string key;
            public long kingdom = -1;
            public readonly List<Dim> dims = new List<Dim>();
            public readonly Dictionary<long, GameObject> frames = new Dictionary<long, GameObject>();
        }

        struct Dim
        {
            public long clan, bloc;
            public bool shape;
            public Graphic graphic;
            public Outline outline;
            public float alpha, lit;
        }

        public static Color FactionColor(Faction pFaction)
        {
            switch (pFaction)
            {
                case Faction.Reformist: return Hex("#e5473b");
                case Faction.Republican: return Hex("#f2a52e");
                case Faction.Aristocrats: return Hex("#23a98f");
                default: return Hex("#3b7be0");
            }
        }

        public static Color BlocColor(Bloc pBloc) => FactionColor(pBloc.faction);

        public static void Init()
        {
            _shell = new KingdomTabWindow(WindowId, IconPath, 1, W, H, Open, Tick)
            {
                enabled = () => Settings.ParliamentEnabled, spacer = "space (2)", sideKey = "vd_state", sideIcon = "ui/Icons/vd_state"
            };
            _shell.Init();
            foreach (RectTransform t in Resources.FindObjectsOfTypeAll<RectTransform>())
            {
                if (t != null && t.name == SideName) Object.DestroyImmediate(t.gameObject);
            }
            _side = null;
        }

        static UiMover _side;

        static UiMover CreateSide()
        {
            PowerButtonSelector selector = PowerButtonSelector.instance;
            Transform left = selector.cancelUnitSelectedMover.transform;
            RectTransform leftSide = (RectTransform)left.parent;
            Transform canvasRight = leftSide.parent.parent.Find("CanvasRight");
            Transform template = left.Find("Main Container/CancelSpecialSelector");
            if (canvasRight == null || template == null) return null;

            GameObject side = new GameObject(SideName, typeof(RectTransform));
            RectTransform sideRect = (RectTransform)side.transform;
            sideRect.SetParent(canvasRight, false);
            // CanvasRight 挂载了纵向布局组件，须设置 ignoreLayout 以免覆盖手动定位。
            side.AddComponent<LayoutElement>().ignoreLayout = true;
            sideRect.anchorMin = sideRect.anchorMax = new Vector2(1f, 0f);
            sideRect.pivot = leftSide.pivot;
            sideRect.sizeDelta = leftSide.sizeDelta;
            sideRect.anchoredPosition = leftSide.anchoredPosition;

            GameObject moverGo = new GameObject("Mover", typeof(RectTransform));
            RectTransform moverRect = (RectTransform)moverGo.transform;
            moverRect.SetParent(sideRect, false);
            moverRect.sizeDelta = ((RectTransform)left).sizeDelta;
            UiMover leftMover = selector.cancelUnitSelectedMover;
            UiMover mover = moverGo.AddComponent<UiMover>();
            mover.initInitPos = false;
            mover.initPos = new Vector3(-20f, leftMover.initPos.y - 27f, 0f);
            mover.hidePos = new Vector3(-leftMover.hidePos.x, mover.initPos.y, 0f);
            mover.setVisible(false, true);

            GameObject state = SideButton(template, moverRect, "Button", 0f, _shell.sideIcon, () => _shell.OpenLast(SelectedKingdom()));
            state.AddComponent<HoverPointer>().show = () => StateTip(state);
            GameObject situations = null;
            situations = SideButton(template, moverRect, "SituationButton", SideGap, Situations.IconPath, () => SituationWindow.Open(SelectedKingdom()));
            situations.AddComponent<HoverPointer>().show = () => SituationTip(situations);
            return mover;
        }

        const float SideGap = 40f;

        static GameObject SideButton(Transform pTemplate, RectTransform pParent, string pName, float pY, string pIcon, UnityEngine.Events.UnityAction pClick)
        {
            GameObject go = Object.Instantiate(pTemplate.gameObject, pParent);
            go.name = pName;
            foreach (Component c in go.GetComponents<Component>())
            {
                if (c is SelectedPowerTabTopContainer || c is Animator) Object.DestroyImmediate(c);
            }
            Object.DestroyImmediate(go.transform.Find("IconX").gameObject);
            Object.DestroyImmediate(go.transform.Find("bg").gameObject);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, pY);
            rt.sizeDelta = new Vector2(32f, 32f);
            RectTransform icon = (RectTransform)go.transform.Find("Icon");
            icon.anchoredPosition = Vector2.zero;
            icon.GetComponent<Image>().sprite = SpriteTextureLoader.getSprite(pIcon);
            Button button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(pClick);
            return go;
        }

        static void SituationTip(GameObject pTarget)
        {
            Kingdom k = SelectedKingdom();
            SideTip(pTarget, "vd_situation", k == null ? null : SituationWindow.Outlook(k));
        }

        static void StateTip(GameObject pTarget)
        {
            Kingdom k = SelectedKingdom();
            var lines = new List<(string, string, Color)>();
            if (k != null)
            {
                if (Parliament.Dissolved(k))
                    lines.Add((LM.Get("vd_parliament"), LM.Get("vd_state_dissolved").Replace("$years$", Parliament.ReconveneIn(k).ToString()), NoText));
                else if (Parliament.GetBill(k) is Bill bill)
                {
                    bool passes = Parliament.Passes(k, bill, Parliament.Vote(k, bill, Parliament.Clans(k)));
                    int years = Mathf.Max(0, Parliament.NextSession(k) - Date.getCurrentYear());
                    lines.Add((LM.Get(bill.policy.id) + " → " + LM.Get(bill.policy.OptionName(k, bill.option)),
                        LM.Get(years > 0 ? "vd_parliament_vote_in" : "vd_state_vote_now").Replace("$years$", years.ToString()) + " · "
                        + LM.Get(passes ? "vd_state_likely_pass" : "vd_state_likely_fail"), passes ? YesText : NoText));
                }
                if (ReformWindow.Outlook(k) is (string, string, Color) reform) lines.Add(reform);
            }
            SideTip(pTarget, "vd_state", lines);
        }

        // 有进展时逐项列出名称与走向，没有进展时显示按钮介绍。原版提示框的左右两列宽度固定，长文本会重叠，故写入可换行的说明区
        static void SideTip(GameObject pTarget, string pKey, List<(string name, string text, Color color)> pLines)
        {
            if (pTarget == null) return;
            string description = pKey + "_description";
            if (pLines != null && pLines.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var (name, text, color) in pLines)
                {
                    if (sb.Length > 0) sb.Append("\n\n");
                    sb.Append(name).Append("\n<color=").Append(UiKit.Tag(color)).Append('>').Append(text).Append("</color>");
                }
                description = pKey + "_tip";
                LM.AddToCurrentLocale(description, sb.ToString());
            }
            TipName = null;
            Tooltip.show(pTarget, "tip", new TooltipData { tip_name = pKey, tip_description = description });
        }

        static Kingdom SelectedKingdom()
        {
            if (SelectedUnit.isSet() || !SelectedObjects.isNanoObjectSet()) return null;
            return SelectedObjects.getSelectedNanoObject() as Kingdom;
        }

        internal static void OnToggle(bool pEnabled)
        {
            _shell?.Refresh();
            UpdateSide();
        }

        internal static void UpdateSide()
        {
            bool show = Settings.ParliamentEnabled && PowerButtonSelector.instance.cancelUnitSelectedMover.visible && SelectedKingdom() != null;
            if (_side == null)
            {
                if (!show) return;
                _side = CreateSide();
                if (_side == null) return;
            }
            _side.setVisible(show);
        }

        public static void Open(Kingdom pKingdom, PolicyTab pTab)
        {
            _tab = pTab;
            Open(pKingdom);
        }

        public static void Open(Kingdom pKingdom)
        {
            if (pKingdom == null || !pKingdom.isAlive() || !Settings.ParliamentEnabled) return;
            if (_kingdom != pKingdom) _selected = -1;
            _kingdom = pKingdom;
            KingdomTabWindow.Current = pKingdom;
            if (_shell.Create())
            {
                _sections = new[] { _frame = NewSection("frame"), _regime = NewSection("regime"), _seats = NewSection("seats"), _clans = NewSection("clans"), _compass = NewSection("compass"),
                    _policies = NewSection("policies"), _bill = NewSection("bill") };
            }
            // 区块内容含直接写入的译文与按钮闭包持有的氏族，重新打开时一律重建
            foreach (Section s in _sections) s.key = null;
            _shell.Show(pKingdom);
            Refresh();
        }

        public static void OpenBloc(Kingdom pKingdom, long pBloc)
        {
            Open(pKingdom);
            if (_kingdom != pKingdom) return;
            _selected = pBloc;
            Refresh();
            ScrollToSelected();
        }

        static Section NewSection(string pName)
        {
            RectTransform rt = Box(_shell.root, 0f, 0f, W, H, "vd_section_" + pName);
            return new Section { root = rt };
        }

        internal static void Tick()
        {
            if (!_shell.IsOpen) return;
            if (_kingdom == null || !_kingdom.isAlive())
            {
                _shell.window.clickHide();
                return;
            }
            _shell.Fit();
            Refresh();
        }

        static void Refresh()
        {
            if (_shell.root == null || _kingdom == null || StanceMap.Dragging) return;
            List<ParliamentClan> clans = Parliament.Clans(_kingdom);
            _blocs = Blocs.Of(_kingdom, clans);
            _blocOf.Clear();
            foreach (Bloc b in _blocs)
                foreach (ParliamentClan m in b.members) _blocOf[m.Key] = b.Key;
            if (_selected >= 0 && clans.Find(c => c.Key == _selected) == null && _blocs.Find(b => b.Key == _selected) == null) _selected = -1;
            bool republic = Government.IsRepublic(_kingdom);
            string k = _kingdom.id + "|";

            var ck = new System.Text.StringBuilder(k);
            foreach (ParliamentClan pc in clans)
                ck.Append(pc.Key).Append(':').Append(pc.clan.name).Append(':').Append(pc.seats).Append(':').Append((int)pc.faction).Append(':').Append(pc.ruling).Append('|');
            ck.Append(Blocs.Raw(_kingdom));
            foreach (Bloc b in _blocs) ck.Append('|').Append(Blocs.Name(b)).Append((int)b.faction);
            string clanKey = ck.ToString();

            RegimeNames.Rule regime = RegimeNames.Of(_kingdom);
            string assembly = RegimeNames.AssemblyKey(regime, republic);
            bool built = Build(_frame, "frame" + assembly, () => BuildFrame(assembly));
            string regimeKey = regime == null ? "" : regime.id + republic + string.Join(",", RegimeNames.Reasons(_kingdom, regime));
            Build(_regime, k + regimeKey, () => Regime(regime));
            built |= Build(_seats, clanKey + (_showBlocs ? "|B" : "|-"), () =>
            {
                if (clans.Count > 0) Hemicycle(clans, LeftX, Top + 24f);
                if (Blocs.Any(_kingdom)) BlocToggle(LeftX + LeftW - ToggleW - 2f, Top + 26f);
            });
            built |= Build(_clans, clanKey + republic, () => ClanList(clans));

            var pk = new System.Text.StringBuilder(clanKey).Append(republic).Append('|');
            foreach (ParliamentClan pc in clans) pk.Append(pc.x.ToString("F2")).Append(',').Append(pc.y.ToString("F2")).Append('|');
            built |= Build(_compass, pk.ToString(), () => Compass(clans, LeftX + ListW + 4f, ListY, CompassSize, CompassSize));

            Bill bill = Parliament.GetBill(_kingdom);
            var ok = new System.Text.StringBuilder(k).Append((int)_tab).Append('|').Append(_open).Append('|').Append(republic).Append('|');
            foreach (Policy p in Policies.All)
            {
                ok.Append(p.shown(_kingdom) ? p.Raw(_kingdom) : -1).Append(Parliament.Locked(_kingdom, p) ? 'L' : ',').Append(p.CanPropose(_kingdom) ? 'P' : '-');
                if (p.lo) ok.Append(p.Unlocked(_kingdom, p.count) ? '+' : '-');
                if (p.hi) ok.Append(p.Unlocked(_kingdom, p.count + 1) ? '+' : '-');
            }
            ok.Append(Reforms.On);
            if (bill != null) ok.Append('b').Append(bill.policy.id).Append(bill.option).Append(bill.player);
            Build(_policies, ok.ToString(), () => BuildPolicies(bill));

            VoteResult result = bill != null ? Parliament.Vote(_kingdom, bill, clans) : null;
            var bk = new System.Text.StringBuilder(clanKey).Append(Parliament.Dissolved(_kingdom) ? Parliament.ReconveneIn(_kingdom) : -1).Append('|');
            if (bill != null)
            {
                bk.Append('b').Append(bill.policy.id).Append(bill.option).Append(bill.player).Append(bill.proposer).Append('|').Append(bill.policy.Raw(_kingdom)).Append('|').Append(result.yes).Append(':').Append(result.no)
                    .Append('|').Append(Parliament.Threshold(_kingdom, bill.policy).ToString("F2"));
                foreach (ParliamentClan pc in clans) bk.Append(result.votes.TryGetValue(pc.Key, out bool v) && v ? 'y' : 'n');
                foreach (long e in _expanded) bk.Append('e').Append(e);
            }
            if (Build(_bill, bk.ToString(), () => BuildBill(clans, bill, result))) built = true;
            if (bill != null && _billWhen != null)
            {
                string when = BillWhen(bill);
                if (_billWhen.text != when) _billWhen.text = when;
            }

            if (built || _appliedSelected != _selected) ApplySelection();
        }

        static bool Build(Section pSection, string pKey, Action pBuild)
        {
            if (pSection.key == pKey) return false;
            var scrolls = new Dictionary<string, float>();
            if (pSection.kingdom == _kingdom.id)
            {
                foreach (ScrollRect sr in pSection.root.GetComponentsInChildren<ScrollRect>()) scrolls[sr.name] = sr.content.anchoredPosition.y;
            }
            for (int i = pSection.root.childCount - 1; i >= 0; i--)
            {
                GameObject child = pSection.root.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
            pSection.dims.Clear();
            pSection.frames.Clear();
            if (pSection == _bill) _billWhen = null;
            pSection.key = pKey;
            pSection.kingdom = _kingdom.id;
            _section = pSection;
            _parent = pSection.root;
            pBuild();
            foreach (ScrollRect sr in pSection.root.GetComponentsInChildren<ScrollRect>())
            {
                if (!scrolls.TryGetValue(sr.name, out float y)) continue;
                float max = Mathf.Max(0f, sr.content.rect.height - ((RectTransform)sr.transform).rect.height);
                sr.content.anchoredPosition = new Vector2(sr.content.anchoredPosition.x, Mathf.Clamp(y, 0f, max));
            }
            return true;
        }

        static void ApplySelection()
        {
            _appliedSelected = _selected;
            long selectedBloc = _selected >= Bloc.KeyBase ? _selected : _blocOf.TryGetValue(_selected, out long b) ? b : -1;
            foreach (Section s in _sections)
            {
                foreach (Dim d in s.dims)
                {
                    if (d.graphic == null) continue;
                    bool on = _selected < 0 || (s == _compass && StanceMap.Dragging) || (d.shape ? d.bloc == selectedBloc : _selected == d.clan || (d.bloc >= 0 && _selected == d.bloc));
                    float a = on ? d.lit : d.alpha;
                    Color c = d.graphic.color;
                    d.graphic.color = new Color(c.r, c.g, c.b, a);
                    if (d.outline != null) d.outline.effectColor = new Color(Edge.r, Edge.g, Edge.b, a);
                }
                foreach (KeyValuePair<long, GameObject> f in s.frames)
                {
                    if (f.Value != null) f.Value.SetActive(f.Key == _selected);
                }
            }
        }

        static void Select(long pClan)
        {
            _selected = _selected == pClan ? -1 : pClan;
            Refresh();
            ScrollToSelected();
        }

        static void ScrollToSelected()
        {
            if (_selected < 0 || !_clans.frames.TryGetValue(_selected, out GameObject frame) || frame == null) return;
            ScrollInto((RectTransform)frame.transform.parent);
        }

        static void ScrollInto(RectTransform pRow)
        {
            var content = (RectTransform)pRow.parent;
            ScrollRect scroll = content.parent.GetComponent<ScrollRect>();
            float viewH = ((RectTransform)scroll.transform).rect.height;
            float top = -pRow.anchoredPosition.y, bottom = top + pRow.rect.height;
            float y = content.anchoredPosition.y;
            if (top < y) y = top;
            else if (bottom > y + viewH) y = bottom - viewH;
            scroll.StopMovement();
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
        }

        static void BuildFrame(string pAssembly)
        {
            Header(LeftX, Top, LeftW, LM.Get(pAssembly), IconPath);
            Header(RightX, Top, RightW, LM.Get("vd_parliament_policies"), "ui/Icons/iconKings");
            Header(RightX, BillY, RightW, LM.Get("vd_parliament_bill"), "ui/Icons/iconDiplomacy");
        }

        static void Regime(RegimeNames.Rule pRule) => RegimeLine(_parent, _kingdom, pRule, W);

        internal static void RegimeLine(RectTransform pParent, Kingdom pKingdom, RegimeNames.Rule pRule, float pW)
        {
            if (pRule == null) return;
            string key = RegimeNames.Key(pRule, Government.IsRepublic(pKingdom));
            string name = LM.Get(key);
            float w = Measure(name, 9) + 12f;
            RectTransform hover = UiKit.Rect(pParent, (pW - w) / 2f, RegimeY, w, 14f, new Color(0f, 0f, 0f, 0f));
            Text(hover, name, 0f, 0f, w, 14f, 9, RegimeText, TextAnchor.MiddleCenter);
            List<string> reasons = RegimeNames.Reasons(pKingdom, pRule);
            string info = "vd_regime_default_info";
            if (reasons.Count > 0)
            {
                info = "vd_regime_info_" + pKingdom.id;
                LM.AddToCurrentLocale(info, string.Join(LM.Get("vd_parliament_separator"), reasons));
            }
            HoverTip(hover, () => Tooltip.show(hover.gameObject, "tip", new TooltipData { tip_name = key, tip_description = info }));
        }

        const float LeftX = 18f, LeftW = 266f;
        const float RightX = 298f, RightW = 244f;
        const float Top = 26f, RegimeY = 7f;
        const float PolicyY = Top + 43f, PolicyH = 173f, BillY = PolicyY + PolicyH + 4f;

        static void Header(float pX, float pY, float pW, string pText, string pIcon) => UiKit.Header(_parent, pX, pY, pW, pText, pIcon);

        static RectTransform Scroll(string pName, float pX, float pY, float pW, float pH, float pContentH) =>
            UiKit.Scroll(_parent, pName, pX, pY, pW, pH, pContentH);

        internal static string TipName;
        internal static List<(string key, string value)> TipEffects;
        internal static List<(string key, string value, string color)> TipLines;
        internal static Bill TipBill;
        internal static VoteResult TipVote;

        // 新增档：说明效果，不计算表决预测。议会页补充所需改革；改革页的轴线已表明解锁关系，补充所属政策
        internal static void TierTip(RectTransform pTarget, Kingdom pKingdom, Policy pPolicy, int pOption, bool pReformPage)
        {
            HoverTip(pTarget, () =>
            {
                TipName = pPolicy.OptionName(pKingdom, pOption);
                TipEffects = Policies.Effects(pKingdom, pPolicy, pOption);
                int side = pOption == pPolicy.count ? Reforms.L : Reforms.R;
                TipLines = new List<(string, string, string)>
                {
                    pReformPage ? ("vd_rf_tier_policy", LM.Get(pPolicy.id), UiKit.Tag(Ink))
                        : ("vd_policy_need_reform", LM.Get(Reforms.Level(Reforms.TierDomain(pPolicy, side), side, 3).Name), UiKit.Tag(Gold))
                };
                TipBill = null;
                TipVote = null;
                Tooltip.show(pTarget.gameObject, "tip", new TooltipData { tip_name = TipName, tip_description = DescriptionKey(pKingdom, pPolicy, pOption) });
            });
        }

        static void OptionTip(RectTransform pTarget, Policy pPolicy, int pOption)
        {
            HoverTip(pTarget, () =>
            {
                TipName = pPolicy.OptionName(_kingdom, pOption);
                TipEffects = Policies.Effects(_kingdom, pPolicy, pOption);
                TipLines = null;
                TipBill = pPolicy.Raw(_kingdom) != pOption ? new Bill { policy = pPolicy, option = pOption } : null;
                TipVote = TipBill != null ? Parliament.Vote(_kingdom, TipBill, Parliament.Clans(_kingdom)) : null;
                Tooltip.show(pTarget.gameObject, "tip", new TooltipData { tip_name = TipName, tip_description = DescriptionKey(_kingdom, pPolicy, pOption) });
            });
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TooltipLibrary), "showTip")]
    static class Patch_PolicyTip
    {
        static void Postfix(Tooltip pTooltip, TooltipData pData)
        {
            if (pData == null || pData.tip_name != ParliamentWindow.TipName || ParliamentWindow.TipEffects == null) return;
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                foreach (var (key, value) in ParliamentWindow.TipEffects) pTooltip.addLineText(key, value);
                if (ParliamentWindow.TipLines != null)
                {
                    foreach (var (key, value, color) in ParliamentWindow.TipLines) pTooltip.addLineText(key, value, color);
                    pTooltip.showStatValues();
                    return;
                }
                VoteResult vote = ParliamentWindow.TipVote;
                if (vote != null && vote.Total > 0)
                {
                    bool passes = Parliament.Passes(ParliamentWindow.Kingdom, ParliamentWindow.TipBill, vote);
                    pTooltip.addLineText("vd_tip_votes", vote.yes + " : " + vote.no);
                    pTooltip.addLineText("vd_tip_vote", LM.Get(passes ? "vd_parliament_will_pass" : "vd_parliament_will_fail"),
                        "#" + ColorUtility.ToHtmlStringRGB(passes ? ParliamentWindow.YesText : ParliamentWindow.NoText));
                }
                else if (ParliamentWindow.TipEffects.Count == 0) return;
                pTooltip.showStatValues();
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "政策选项提示框", e); }
        }
    }

    // 仅处理指针进出而不拦截拖拽与滚轮事件，保持外层 ScrollRect 正常滚动。
    public class HoverPointer : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public Action show;

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => show?.Invoke();

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => Tooltip.hideTooltip();
    }

    [HarmonyPatch(typeof(PowerButtonSelector), "updateSelectedUnitCancelButton")]
    static class Patch_SelectedCancelButton
    {
        static void Postfix()
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                ParliamentWindow.UpdateSide();
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "议会按钮", e); }
        }
    }
}
