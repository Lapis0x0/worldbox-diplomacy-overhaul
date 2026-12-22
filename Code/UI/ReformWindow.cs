using System.Collections.Generic;
using System.Text;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 王国窗口「国政」的「改革」页：上为四个领域的改革串轴，下为所选改革、人口方格与疆域地图。设计见设计稿「改革界面定稿」
    public static partial class ReformWindow
    {
        const string WindowId = "vd_reform";
        public const float W = 560f, H = PanelY + PanelH + 8f;
        const float Top = 26f;
        const float PadX = 10f, RowW = W - 2f * PadX;
        const float RowY = Top + 23f, RowH = 38f, RowGap = 3f;
        const float EndW = 34f, CardW = 64f, CardH = 32f, Gap = 6f, DomW = 52f;
        const float PanelY = RowY + 4f * (RowH + RowGap) + 2f;
        // 疆域地图为正方形，下栏高度由它决定
        const float MapW = 128f, PanelH = MapW + 12f;

        internal static readonly Color DoneGold = Hex("#e0a22a"), ActiveGold = Hex("#8a6a26"), Dark = Hex("#3a3e33");
        static readonly Color LineDone = Hex("#ffb52e"), LineActive = Hex("#9a7428"), LineEmpty = Hex("#4a4d42"), LineEdge = Hex("#1a1a18");
        static readonly Color TierOff = Hex("#3a3d35"), TierLabelOn = Hex("#d8b25a"), TierLabelOff = Hex("#7d796b");
        static readonly Color Benefit = Hex("#7390a6"), Cost = Hex("#a8836a");
        static readonly Color LocalColor = Hex("#5fd0b4"), CentralColor = Hex("#7fb2ff");
        static readonly Color Bad = Hex("#ff8a6a"), RowBack = Hex("#2e302a"), DomBack = Hex("#1f211c");

        static KingdomTabWindow _shell;
        static Kingdom _kingdom;
        static RectTransform _body;
        static string _key;
        static int _dom = -1, _side, _lv;
        static float _lastCheck;
        // 两个方向当前流失的领域，无则为 −1
        static readonly int[] _waning = { -1, -1 };

        public static void Init()
        {
            _shell = new KingdomTabWindow(WindowId, Reforms.Icon, 4, W, H, Open, Tick)
            {
                enabled = () => Reforms.On, frame = PerFrame, host = ParliamentWindow.Shell, pageTip = AgendaTip
            };
            _shell.Init();
            _body = null;
            _key = null;
        }

        public static void Open(Kingdom pKingdom)
        {
            if (pKingdom == null || !pKingdom.isAlive() || !Reforms.On) return;
            if (_kingdom != pKingdom)
            {
                _dom = -1;
                _hover = null;
            }
            _kingdom = pKingdom;
            KingdomTabWindow.Current = pKingdom;
            if (_shell.Create()) _body = Box(_shell.root, 0f, 0f, W, H, "vd_section_body");
            _key = null;
            _shell.Show(pKingdom);
            Refresh();
        }

        internal static void OpenAt(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            Open(pKingdom);
            if (_kingdom == pKingdom && _shell.IsOpen) Select(pDom, pSide, pLv);
        }

        // 右下角国政按钮的悬停提示：推行中的改革、覆盖人口与预计年数
        internal static (string name, string text, Color color)? Outlook(Kingdom pKingdom)
        {
            int agenda = Reforms.On ? Reforms.Agenda(pKingdom) : -1;
            if (agenda < 0) return null;
            Reforms.Decode(agenda, out int dom, out int side, out int lv);
            string verdict;
            Color color = Bad;
            if (Reforms.Opposed(pKingdom, dom, side)) verdict = LM.Get("vd_rf_verdict_receding");
            else if (Reforms.Stalled(pKingdom, dom, side)) verdict = LM.Get("vd_rf_verdict_stalled");
            else
            {
                verdict = LM.Get("vd_rf_verdict_years").Replace("$years$", Reforms.ForecastYears(pKingdom, dom, side, lv).ToString());
                color = ParliamentWindow.YesText;
            }
            return (LM.Get(Reforms.Level(dom, side, lv).Name), Mathf.RoundToInt(Reforms.Coverage(pKingdom, dom, side, lv) * 100f) + "% · " + verdict, color);
        }

        // 页签悬停：推行中的改革与进度
        static void AgendaTip(Kingdom pKingdom, GameObject pTarget)
        {
            if (pKingdom == null || !pKingdom.isAlive()) return;
            int agenda = Reforms.Agenda(pKingdom);
            if (agenda < 0) return;
            Reforms.Decode(agenda, out int dom, out int side, out int lv);
            string name = Reforms.Level(dom, side, lv).Name;
            ParliamentWindow.TipName = name;
            ParliamentWindow.TipEffects = new List<(string, string)>();
            ParliamentWindow.TipLines = new List<(string, string, string)>
                { ("vd_rf_coverage", Mathf.RoundToInt(Reforms.Coverage(pKingdom, dom, side, lv) * 100f) + "%", Tag(Gold)) };
            ParliamentWindow.TipVote = null;
            Tooltip.show(pTarget, "tip", new TooltipData { tip_name = name });
        }

        // 悬停逐帧响应，不随 0.5 秒的刷新周期
        static void PerFrame()
        {
            if (_shell.IsOpen && _kingdom != null && _kingdom.isAlive() && _key != null) Pointer();
        }

        static void Tick()
        {
            if (!_shell.IsOpen) return;
            if (_kingdom == null || !_kingdom.isAlive() || !Reforms.On)
            {
                _shell.window.clickHide();
                return;
            }
            _shell.Fit();
            if (Time.unscaledTime - _lastCheck < 0.5f) return;
            _lastCheck = Time.unscaledTime;
            Refresh();
        }

        static void Refresh()
        {
            if (_shell.root == null || _kingdom == null) return;
            EnsureSelection();
            string key = Signature();
            if (key == _key) return;
            _key = key;
            Clear(_body);
            Build();
        }

        static void Clear(Transform pParent)
        {
            for (int i = pParent.childCount - 1; i >= 0; i--)
            {
                GameObject child = pParent.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
        }

        static string Signature()
        {
            var sb = new StringBuilder();
            sb.Append(_kingdom.id).Append('|').Append(Date.getCurrentYear()).Append('|').Append(Reforms.Agenda(_kingdom));
            sb.Append('|').Append(_dom).Append(_side).Append(_lv).Append('|').Append(_kingdom.countCities()).Append(Reforms.Eligible(_kingdom));
            for (int d = 0; d < Reforms.DomainCount; d++)
                for (int s = 0; s < 2; s++)
                    sb.Append(',').Append(Reforms.Level(_kingdom, d, s));
            // 各国年结错峰进行，等级不变时覆盖率与倒退也会变化
            if (_dom >= 0) sb.Append('|').Append(Mathf.RoundToInt(Reforms.Coverage(_kingdom, _dom, _side, _lv) * 1000f));
            int agenda = Reforms.Agenda(_kingdom);
            if (agenda >= 0)
            {
                Reforms.Decode(agenda, out int ad, out int asd, out int al);
                sb.Append('|').Append(Mathf.RoundToInt(Reforms.Coverage(_kingdom, ad, asd, al) * 1000f));
            }
            // 反对与压制随城主、统治者更替即时变化，不等年结
            for (int s = 0; s < 2; s++) sb.Append('|').Append(Mathf.RoundToInt(Reforms.Opposition(_kingdom, s) * 1000f));
            for (int d = 0; d < Reforms.DomainCount; d++)
            {
                sb.Append('|').Append(Mathf.RoundToInt(Reforms.Subdue(_kingdom, d) * 1000f));
                for (int s = 0; s < 2; s++) sb.Append(',').Append(Mathf.RoundToInt(Reforms.Erosion(_kingdom, d, s) * 1000f));
            }
            return sb.ToString();
        }

        // 默认选中当前议程；无议程时选中首个可推行的一级
        static void EnsureSelection()
        {
            if (_dom >= 0) return;
            int agenda = Reforms.Agenda(_kingdom);
            if (agenda >= 0)
            {
                Reforms.Decode(agenda, out _dom, out _side, out _lv);
                return;
            }
            for (int d = 0; d < Reforms.DomainCount; d++)
                for (int s = 1; s >= 0; s--)
                {
                    int lv = Reforms.Level(_kingdom, d, s) + 1;
                    if (lv > 3) continue;
                    _dom = d;
                    _side = s;
                    _lv = lv;
                    return;
                }
            _dom = 0;
            _side = Reforms.R;
            _lv = 3;
        }

        internal static void Select(int pDom, int pSide, int pLv)
        {
            _dom = pDom;
            _side = pSide;
            _lv = pLv;
            Refresh();
        }

        static void Build()
        {
            ParliamentWindow.RegimeLine(_body, _kingdom, RegimeNames.Of(_kingdom), W);
            Header(_body, PadX, Top, RowW, LM.Get("vd_reform"), Reforms.Icon);
            Text(_body, "◂ " + LM.Get(Reforms.SideKeys[Reforms.L]), PadX + 24f, Top, 80f, 18f, 8, LocalColor, TextAnchor.MiddleLeft);
            Text(_body, LM.Get(Reforms.SideKeys[Reforms.R]) + " ▸", PadX + RowW - 104f, Top, 80f, 18f, 8, CentralColor, TextAnchor.MiddleRight);
            for (int s = 0; s < 2; s++) _waning[s] = Reforms.Eligible(_kingdom) ? Reforms.WaneTarget(_kingdom, s) : -1;
            for (int d = 0; d < Reforms.DomainCount; d++) Row(d, RowY + d * (RowH + RowGap));
            Panel();
        }

        // ---- 改革串轴 ----

        static float CardX(int pSide, int pLv)
        {
            float center = PadX + RowW / 2f;
            float inner = DomW / 2f + Gap + (pLv - 1) * (CardW + Gap);
            return pSide == Reforms.R ? center + inner : center - inner - CardW;
        }

        static Color StateColor(ReformState pState) =>
            pState == ReformState.Done ? LineDone : pState == ReformState.Active ? LineActive : LineEmpty;

        // 以 (pX, pY) 为中心、边长 pSize 的旋转 45° 方块
        static void Diamond(RectTransform pRow, float pX, float pY, float pSize, Color pColor)
        {
            RectTransform rt = Rect(pRow, pX, pY, pSize, pSize, pColor);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(pX, -pY);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        // 轴线一段：深色描边夹一道状态色
        static void Link(RectTransform pRow, float pX, float pY, float pW, Color pColor)
        {
            Rect(pRow, pX, pY - 2f, pW, 4f, LineEdge);
            Rect(pRow, pX, pY - 1f, pW, 2f, pColor);
        }

        static void Row(int pDom, float pY)
        {
            RectTransform row = Rect(_body, PadX, pY, RowW, RowH, RowBack);
            row.name = "row_" + pDom;
            row.gameObject.AddComponent<Outline>().effectColor = Edge;
            float mid = RowH / 2f;
            // 轴线：从端点菱形经各卡片至领域方框，每段颜色取其外侧一级的状态
            for (int s = 0; s < 2; s++)
            {
                for (int l = 1; l <= 3; l++)
                {
                    ReformState st = Reforms.State(_kingdom, pDom, s, l);
                    float x = CardX(s, l) - PadX;
                    float from = s == Reforms.R ? x - Gap : x + CardW, w = Gap;
                    Link(row, from, mid, w, StateColor(st));
                }
                bool tier = Reforms.Has(_kingdom, pDom, s, 3);
                float end = s == Reforms.R ? CardX(s, 3) - PadX + CardW : 0f;
                // 端点：轴线自菱形中心连到最外一级卡片，菱形压在线上，档名写在菱形下方
                float dx = s == Reforms.R ? RowW - EndW : 0f, cx = dx + EndW / 2f;
                Link(row, s == Reforms.R ? end : cx, mid, s == Reforms.R ? cx - end : EndW - cx, tier ? LineDone : LineEmpty);
                Diamond(row, cx, mid, 7f, LineEdge);
                Diamond(row, cx, mid, 4f, tier ? LineDone : TierOff);
                ReformBranch br = Reforms.Branches[pDom, s];
                Text(row, Fit(LM.Get(br.tierKey), 5, EndW + 6f), dx - 3f, mid + 5f, EndW + 6f, 8f, 5, tier ? TierLabelOn : TierLabelOff, TextAnchor.MiddleCenter);
                RectTransform hover = Rect(row, dx, mid - 9f, EndW, 24f, new Color(0f, 0f, 0f, 0f));
                hover.name = "tier_" + pDom + s;
                ParliamentWindow.TierTip(hover, _kingdom, Policies.Get(br.policy), br.tierOption, true);
            }
            float domX = PadX + RowW / 2f - DomW / 2f - PadX;
            RectTransform dom = Rect(row, domX, mid - 12f, DomW, 24f, DomBack);
            dom.gameObject.AddComponent<Outline>().effectColor = Edge;
            bool active = Reforms.Agenda(_kingdom) >= 0 && Reforms.Agenda(_kingdom) / 100 == pDom;
            Icon(dom, Reforms.DomainIcons[pDom], 4f, 5f, 14f);
            Text(dom, LM.Get(Reforms.DomainKeys[pDom]), 18f, 0f, DomW - 20f, 24f, 8, active ? Gold : Ink, TextAnchor.MiddleCenter);
            for (int s = 0; s < 2; s++)
                for (int l = 1; l <= 3; l++)
                    Card(row, pDom, s, l, CardX(s, l) - PadX, mid - CardH / 2f);
        }

        static void Card(RectTransform pRow, int pDom, int pSide, int pLv, float pX, float pY)
        {
            ReformLevel level = Reforms.Level(pDom, pSide, pLv);
            ReformState st = Reforms.State(_kingdom, pDom, pSide, pLv);
            bool selected = pDom == _dom && pSide == _side && pLv == _lv;
            RectTransform card = Button(pRow, pX, pY, CardW, CardH, "ui/special/windowInnerSlicedRound", () => Select(pDom, pSide, pLv));
            float alpha = st == ReformState.Done || st == ReformState.Active ? 1f : st == ReformState.Open ? 0.78f : 0.4f;
            RectTransform content = Box(card, 0f, 0f, CardW, CardH, "content");
            content.gameObject.AddComponent<CanvasGroup>().alpha = alpha;
            RectTransform wm = Icon(content, Reforms.DomainIcons[pDom], CardW - 20f, CardH - 20f, 22f);
            wm.GetComponent<Image>().color = new Color(1f, 1f, 1f, st == ReformState.Done || st == ReformState.Active ? 0.3f : 0.15f);
            Text(content, Fit(LM.Get(level.Name), 7, CardW - 6f), 4f, 2f, CardW - 6f, 12f, 7, Color.white, TextAnchor.MiddleLeft);
            float lost = st == ReformState.Done && Reforms.Level(_kingdom, pDom, pSide) == pLv ? Reforms.Erosion(_kingdom, pDom, pSide) : 0f;
            bool waning = st == ReformState.Done && Reforms.Level(_kingdom, pDom, pSide) == pLv && _waning[pSide] == pDom;
            string label = st == ReformState.Active ? LM.Get("vd_rf_active") : waning ? LM.Get("vd_rf_waning") : null;
            // 状态语占用取舍标签一行，避免与较长的名称重叠
            Text(content, label ?? Tags(level), 4f, 17f, CardW - 6f, 10f, 5, label == null ? Muted : waning ? Bad : Gold, TextAnchor.MiddleLeft);

            // 边框即推行进度：推行中、流失中与中止后留有进度的一级按进度点亮，已推行描满
            float cov = st == ReformState.Locked ? 0f : Reforms.Coverage(_kingdom, pDom, pSide, pLv) * (1f - lost);
            if (st == ReformState.Done && lost <= 0f)
            {
                if (selected) Frame(card, -2f);
                else Straight(card, 1f, 1f);
            }
            else if (st == ReformState.Active || cov > 0f) Progress(card, cov, pSide == Reforms.L, selected);
            else if (selected) Frame(card, -2f);
            CardTip(card, pDom, pSide, pLv, st, cov);
        }

        static string Tags(ReformLevel pLevel)
        {
            var sb = new StringBuilder();
            foreach (string t in pLevel.tags)
            {
                if (sb.Length > 0) sb.Append(' ');
                Color c = t[0] == '+' ? Benefit : Cost;
                sb.Append("<color=").Append(Tag(c)).Append('>').Append(t[1] == '^' ? "▲" : "▼").Append(LM.Get(t.Substring(2))).Append("</color>");
            }
            return sb.ToString();
        }

        static Sprite _white;

        static Sprite White()
        {
            if (_white == null) _white = Sprite.Create(Texture2D.whiteTexture, new UnityEngine.Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
            return _white;
        }

        // 进度框：暗轨打底，亮框按比例自顶端扇形显露；分权一侧顺时针，集权一侧逆时针
        static void Progress(RectTransform pCard, float pFill, bool pClockwise, bool pSelected)
        {
            Frame(pCard, -2f).GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.3f);
            RectTransform mask = Box(pCard, -4f, -4f, CardW + 8f, CardH + 8f, "mask");
            Image img = mask.gameObject.AddComponent<Image>();
            img.sprite = White();
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = pClockwise;
            img.fillAmount = Mathf.Clamp01(pFill);
            img.raycastTarget = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            float alpha = pSelected ? 1f : 0.75f;
            RectTransform frame = Frame(mask, 2f);
            frame.GetComponent<Image>().color = new Color(1f, 1f, 1f, alpha);
        }

        // 直线金框
        static void Straight(RectTransform pTarget, float pAlpha, float pInset)
        {
            Color c = new Color(DoneGold.r, DoneGold.g, DoneGold.b, pAlpha);
            float w = pTarget.rect.width > 0f ? pTarget.rect.width : CardW, h = pTarget.rect.height > 0f ? pTarget.rect.height : CardH;
            const float t = 1.5f;
            Rect(pTarget, pInset, pInset, w - 2f * pInset, t, c);
            Rect(pTarget, pInset, h - pInset - t, w - 2f * pInset, t, c);
            Rect(pTarget, pInset, pInset, t, h - 2f * pInset, c);
            Rect(pTarget, w - pInset - t, pInset, t, h - 2f * pInset, c);
        }

        static void CardTip(RectTransform pCard, int pDom, int pSide, int pLv, ReformState pState, float pCoverage)
        {
            ParliamentWindow.HoverTipOn(pCard, () =>
            {
                ReformLevel level = Reforms.Level(pDom, pSide, pLv);
                ParliamentWindow.TipName = level.Name;
                ParliamentWindow.TipEffects = new List<(string, string)>();
                var lines = new List<(string, string, string)>();
                foreach ((string label, string value) in EffectRows(pDom, pSide, pLv)) lines.Add((label, value, Tag(Ink)));
                if (pLv == 3) lines.Add(("vd_rf_unlock", LM.Get(Reforms.Branches[pDom, pSide].tierKey), Tag(Gold)));
                if (pState != ReformState.Locked && pCoverage > 0f)
                    lines.Add(("vd_rf_coverage", Mathf.RoundToInt(pCoverage * 100f) + "%", Tag(Gold)));
                ParliamentWindow.TipLines = lines;
                ParliamentWindow.TipVote = null;
                Tooltip.show(pCard.gameObject, "tip", new TooltipData { tip_name = level.Name, tip_description = level.Desc });
            });
        }

        // 效果行：行政效率梯度并入同一项
        internal static List<(string label, string value)> EffectRows(int pDom, int pSide, int pLv)
        {
            var rows = new List<(string, string)>();
            ReformLevel level = Reforms.Level(pDom, pSide, pLv);
            int grad = Reforms.GradientOf(pDom, pSide, pLv);
            bool merged = false;
            foreach (ReformEffect e in level.effects)
            {
                float v = e.value;
                if (e.key == "vd_rf_e_efficiency") { v += grad; merged = true; }
                rows.Add((e.key, v == 0f ? "" : Signed(v) + e.unit));
            }
            if (grad != 0 && !merged) rows.Add(("vd_rf_e_efficiency", Signed(grad)));
            return rows;
        }

        static string Signed(float pValue)
        {
            int v = Mathf.RoundToInt(pValue);
            return v > 0 ? "+" + v : "−" + Mathf.Abs(v);
        }
    }
}
