using System.Collections.Generic;
using System.Text;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 王国窗口「国政」的「改革」页：上为四象限坐标图，下为所选改革、人口方格与疆域地图。设计见设计稿「改革 · 四象限」
    public static partial class ReformWindow
    {
        const string WindowId = "vd_reform";
        public const float W = 560f, H = PanelY + PanelH + 8f;
        const float Top = 26f;
        const float PadX = 10f, RowW = W - 2f * PadX;
        const float EndW = 34f, CardW = 66f, CardH = 32f, Gap = 6f, LineGap = 4f, QuadPad = 3f;
        // 象限：每象限两条线，每线自轴心向外依次为 1 至 3 级卡片与端点奖励；AxisW、AxisH 为象限之间留给坐标轴的宽高
        const float QuadY = Top + 23f, QuadW = 2f * QuadPad + EndW + 3f * (CardW + Gap), QuadH = 2f * QuadPad + 2f * CardH + LineGap;
        const float AxisW = RowW - 2f * QuadW, AxisH = 14f, ChartH = 2f * QuadH + AxisH;
        // 革除积弊独占一行，位于四象限与下栏之间
        const float ReliefY = QuadY + ChartH + 5f, ReliefH = 19f;
        const float PanelY = ReliefY + ReliefH + 5f;
        // 疆域地图为正方形，下栏高度由它决定
        const float MapW = 128f, PanelH = MapW + 12f;

        internal static readonly Color DoneGold = Hex("#e0a22a"), ActiveGold = Hex("#8a6a26"), Dark = Hex("#3a3e33");
        static readonly Color LineDone = Hex("#ffb52e"), LineActive = Hex("#9a7428"), LineEmpty = Hex("#4a4d42"), LineEdge = Hex("#1a1a18");
        static readonly Color EndOff = Hex("#3a3d35"), RewardOn = Hex("#d8b25a"), RewardOff = Hex("#7d796b");
        static readonly Color Benefit = Hex("#8fc1ee"), Cost = Hex("#e0a07c");
        static readonly Color CentralColor = Hex("#7fb2ff"), LocalColor = Hex("#5fd0b4"), RadicalColor = Hex("#ff8a6a"), ConservativeColor = Hex("#e8c872");
        static readonly Color AxisColor = Hex("#a3a78f"), Bad = Hex("#ff8a6a"), RowBack = Hex("#2e302a"), HubBack = Hex("#1f211c"), HubEdge = Hex("#6b705f");

        static KingdomTabWindow _shell;
        static Kingdom _kingdom;
        static UiSection _body;
        static int _dom = -1, _side, _lv;
        // 各象限当前流失的线（以领域表示），无则为 −1
        static readonly int[] _waning = { -1, -1, -1, -1 };

        public static void Init()
        {
            _shell = new KingdomTabWindow(WindowId, Reforms.Icon, 4, W, H, Open, Tick)
            {
                enabled = () => Reforms.On, frame = PerFrame, host = ParliamentWindow.Shell, pageTip = AgendaTip
            };
            _shell.Init();
            _body = null;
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
            if (_shell.Create()) _body = new UiSection(Box(_shell.root, 0f, 0f, W, H, "vd_section_body"));
            _body.Reset();
            _sweep = SweepOpen;
            _shell.Show(pKingdom);
            Refresh();
        }

        // 右下角国政按钮的悬停提示：推行中的改革、覆盖人口与预计年数
        internal static (string name, string text, Color color)? Outlook(Kingdom pKingdom)
        {
            int agenda = Reforms.On ? Reforms.Agenda(pKingdom) : -1;
            if (agenda < 0) return null;
            Reforms.Decode(agenda, out int dom, out int side, out int lv);
            string verdict;
            Color color = Bad;
            if (Reforms.Opposed(pKingdom, dom, side, lv)) verdict = LM.Get("vd_rf_verdict_receding");
            else if (Reforms.Stalled(pKingdom, dom, side, lv)) verdict = LM.Get("vd_rf_verdict_stalled");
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
            UiTip.Show(pTarget, Reforms.Level(dom, side, lv).Name, pLines: new List<(string, string, string)>
                { ("vd_rf_coverage", Mathf.RoundToInt(Reforms.Coverage(pKingdom, dom, side, lv) * 100f) + "%", Tag(Gold)) });
        }

        // 悬停逐帧响应，不随 0.5 秒的刷新周期
        static void PerFrame()
        {
            if (_shell.IsOpen && _kingdom != null && _kingdom.isAlive() && _body.Built && !_locked)
            {
                MapFrame();
                Pointer();
            }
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
            Refresh();
        }

        static void Refresh()
        {
            if (_shell.root == null || _kingdom == null) return;
            EnsureSelection();
            _body.Rebuild(Signature(), _kingdom.id, Build);
        }

        static string Signature()
        {
            var sb = new StringBuilder();
            sb.Append(_kingdom.id).Append('|').Append(Date.getCurrentYear()).Append('|').Append(Reforms.Agenda(_kingdom));
            sb.Append('|').Append(_dom).Append(_side).Append(_lv).Append('|').Append(_kingdom.countCities()).Append(Reforms.Eligible(_kingdom)).Append(Vassals.GetOverlord(_kingdom)?.id);
            for (int d = 0; d < Reforms.DomainCount; d++)
                for (int s = 0; s < 2; s++)
                    sb.Append(',').Append(Reforms.Level(_kingdom, d, s));
            sb.Append('|').Append(Mathf.RoundToInt(Cycle.DecayOf(_kingdom))).Append(',').Append(Mathf.RoundToInt(Cycle.Scar(_kingdom)));
            if (!Reforms.Eligible(_kingdom)) return sb.ToString();
            // 各国年结错峰进行，等级不变时覆盖率与倒退也会变化
            if (_dom >= 0) sb.Append('|').Append(Mathf.RoundToInt(Reforms.Coverage(_kingdom, _dom, _side, _lv) * 1000f));
            int agenda = Reforms.Agenda(_kingdom);
            if (agenda >= 0)
            {
                Reforms.Decode(agenda, out int ad, out int asd, out int al);
                sb.Append('|').Append(Mathf.RoundToInt(Reforms.Coverage(_kingdom, ad, asd, al) * 1000f));
            }
            // 反对与压制随城主、统治者更替即时变化，不等年结
            for (int q = 0; q < Reforms.QuadCount; q++) sb.Append('|').Append(Mathf.RoundToInt(Reforms.Opposition(_kingdom, q) * 1000f));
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
            for (int q = 0; q < Reforms.QuadCount; q++)
                foreach (var (d, s) in Reforms.Quads[q])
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
            if (pDom != _dom || pSide != _side || pLv != _lv) _sweep = SweepSelect;
            _dom = pDom;
            _side = pSide;
            _lv = pLv;
            Refresh();
        }

        static void Build()
        {
            _locked = !Reforms.Eligible(_kingdom);
            Header(_body, PadX, Top, RowW, LM.Get("vd_reform"), Reforms.Icon);
            FitCards();
            Axes();
            for (int q = 0; q < Reforms.QuadCount; q++)
            {
                _waning[q] = _locked ? -1 : Reforms.WaneTarget(_kingdom, q);
                Quad(q);
            }
            ReliefRow();
            if (_locked) LockPanel();
            else Panel();
        }

        // ---- 四象限 ----

        // 卡片与推满奖励的字号全页统一：取当前语言下全部名称都放得下的最大字号
        static int _nameSize, _tagSize, _rewardSize;

        static void FitCards()
        {
            var names = new List<string>();
            var tags = new List<string>();
            var rewards = new List<string>();
            foreach (ReformBranch br in Reforms.Branches)
            {
                rewards.Add(LM.Get(br.rewardKey));
                foreach (ReformLevel level in br.levels)
                {
                    names.Add(LM.Get(level.Name));
                    tags.Add(Tags(level, false));
                }
            }
            _nameSize = Largest(names, 8, 6, CardW - 6f, true);
            _tagSize = Largest(tags, 6, 4, CardW - 5f);
            _rewardSize = Largest(rewards, 6, 4, EndW + 4f);
        }

        static int Largest(List<string> pTexts, int pMax, int pMin, float pWidth, bool pBold = false)
        {
            int size = pMax;
            foreach (string t in pTexts)
                while (size > pMin && Measure(t, size, pBold) > pWidth) size--;
            return size;
        }

        static bool Waning(int pDom, int pSide) => pDom != Reforms.Relief && _waning[Reforms.QuadOf(pDom, pSide)] == pDom;

        // 坐标轴：上集权、下分权、左激进、右保守，交点为改革徽记
        static void Axes()
        {
            const float labelH = 10f, hub = 20f;
            float midX = PadX + RowW / 2f, midY = QuadY + QuadH + AxisH / 2f;
            string radical = LM.Get("vd_parliament_radical"), conservative = LM.Get("vd_parliament_conservative");
            float left = Measure(radical, 8, true) + 5f, right = Measure(conservative, 8, true) + 5f;
            Rect(_body, midX - 2f, QuadY + labelH + 1f, 4f, ChartH - 2f * labelH - 2f, LineEdge);
            Rect(_body, PadX + left, midY - 2f, RowW - left - right, 4f, LineEdge);
            Rect(_body, midX - 1f, QuadY + labelH + 1f, 2f, ChartH - 2f * labelH - 2f, AxisColor);
            Rect(_body, PadX + left, midY - 1f, RowW - left - right, 2f, AxisColor);
            Pole("vd_parliament_central", QuadY, CentralColor);
            Pole("vd_parliament_local", QuadY + ChartH - labelH, LocalColor);
            Text(_body, radical, PadX, midY - AxisH / 2f, left, AxisH, 8, RadicalColor, TextAnchor.MiddleLeft, true);
            Text(_body, conservative, PadX + RowW - right, midY - AxisH / 2f, right, AxisH, 8, ConservativeColor, TextAnchor.MiddleRight, true);
            RectTransform box = Rect(_body, midX - hub / 2f, midY - hub / 2f, hub, hub, HubBack);
            box.gameObject.AddComponent<Outline>().effectColor = HubEdge;
            Icon(box, Reforms.Icon, 3f, 3f, hub - 6f);

            // 纵轴名写在象限之间的窄栏内，较长的译名缩小字号
            void Pole(string pKey, float pY, Color pColor)
            {
                string text = LM.Get(pKey);
                int size = Largest(new List<string> { text }, 8, 4, AxisW - 1f, true);
                Text(_body, text, midX - AxisW / 2f, pY, AxisW, labelH, size, pColor, TextAnchor.MiddleCenter, true);
            }
        }

        // 激进两象限在左，1 级卡片靠近纵轴，向外依次升级
        static float CardX(bool pRadical, int pLv) =>
            pRadical ? QuadPad + EndW + Gap + (3 - pLv) * (CardW + Gap) : QuadPad + (pLv - 1) * (CardW + Gap);

        static Color StateColor(ReformState pState) =>
            _locked ? pState == ReformState.Done ? LineActive : LineEmpty
            : pState == ReformState.Done ? LineDone : pState == ReformState.Active ? LineActive : LineEmpty;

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

        static void Quad(int pQuad)
        {
            bool radical = Reforms.RadicalQuad(pQuad);
            RectTransform quad = Rect(_body, radical ? PadX : PadX + RowW - QuadW, Reforms.CentralQuad(pQuad) ? QuadY : QuadY + QuadH + AxisH, QuadW, QuadH, RowBack);
            quad.name = "quad_" + pQuad;
            quad.gameObject.AddComponent<Outline>().effectColor = Edge;
            for (int i = 0; i < 2; i++)
            {
                (int dom, int side) = Reforms.Quads[pQuad][i];
                Line(quad, dom, side, radical, QuadPad + i * (CardH + LineGap));
            }
        }

        // 一条线：相邻卡片之间与端点奖励的连线颜色取其外侧一级的状态
        static void Line(RectTransform pQuad, int pDom, int pSide, bool pRadical, float pY)
        {
            float mid = pY + CardH / 2f;
            for (int l = 2; l <= 3; l++)
            {
                float x = CardX(pRadical, l);
                Link(pQuad, pRadical ? x + CardW : x - Gap, mid, Gap, StateColor(Reforms.State(_kingdom, pDom, pSide, l)));
            }
            // 端点：连线自菱形中心连到最外一级卡片，菱形压在线上，奖励名写在菱形下方
            bool full = !_locked && Reforms.Has(_kingdom, pDom, pSide, 3);
            float ex = pRadical ? QuadPad : QuadW - QuadPad - EndW, cx = ex + EndW / 2f;
            Link(pQuad, pRadical ? cx : cx - EndW / 2f - Gap, mid, EndW / 2f + Gap, full ? LineDone : LineEmpty);
            Diamond(pQuad, cx, mid, 7f, LineEdge);
            Diamond(pQuad, cx, mid, 4f, full ? LineDone : EndOff);
            ReformBranch br = Reforms.Branches[pDom, pSide];
            Text(pQuad, Fit(LM.Get(br.rewardKey), _rewardSize, EndW + 4f), ex - 2f, mid + 5.5f, EndW + 4f, 8f, _rewardSize, full ? RewardOn : RewardOff, TextAnchor.MiddleCenter);
            RectTransform hover = Rect(pQuad, ex, mid - 9f, EndW, 24f, new Color(0f, 0f, 0f, 0f));
            hover.name = "reward_" + pDom + pSide;
            RewardTip(hover, br);
            for (int l = 1; l <= 3; l++) Card(pQuad, pDom, pSide, l, CardX(pRadical, l), pY);
        }

        static void Card(RectTransform pRow, int pDom, int pSide, int pLv, float pX, float pY)
        {
            ReformLevel level = Reforms.Level(pDom, pSide, pLv);
            ReformState st = Reforms.State(_kingdom, pDom, pSide, pLv);
            if (_locked)
            {
                LockedCard(pRow, level, pDom, pSide, pLv, st, pX, pY);
                return;
            }
            bool selected = pDom == _dom && pSide == _side && pLv == _lv;
            RectTransform card = Button(pRow, pX, pY, CardW, CardH, "ui/special/windowInnerSlicedRound", () => Select(pDom, pSide, pLv));
            bool lit = st == ReformState.Done || st == ReformState.Active;
            float lost = st == ReformState.Done && Reforms.Level(_kingdom, pDom, pSide) == pLv ? Reforms.Erosion(_kingdom, pDom, pSide) : 0f;
            bool waning = st == ReformState.Done && Reforms.Level(_kingdom, pDom, pSide) == pLv && Waning(pDom, pSide);
            string label = st == ReformState.Active ? LM.Get("vd_rf_active") : waning ? LM.Get("vd_rf_waning") : null;
            // 状态语占用取舍标签一行，避免与较长的名称重叠
            Face(card, level, st != ReformState.Locked, lit ? 0.4f : st == ReformState.Open ? 0.22f : 0.08f, label ?? Tags(level), waning ? Bad : Gold);

            // 边框即推行进度：推行中、流失中与中止后留有进度的一级按进度点亮，已推行描满
            float cov = st == ReformState.Locked ? 0f : Reforms.Coverage(_kingdom, pDom, pSide, pLv) * (1f - lost);
            if (st == ReformState.Done && lost <= 0f)
            {
                if (selected) Frame(card, -2f);
                else Straight(card, 1f, 1f);
            }
            else if (st == ReformState.Active || cov > 0f) Progress(card, cov, Reforms.RadicalQuad(Reforms.QuadOf(pDom, pSide)), selected);
            else if (selected) Frame(card, -2f);
            CardTip(card, pDom, pSide, pLv, st, cov);
        }

        // 革除积弊：不分级、不属象限，右侧写明当前积弊与沉疴；边框自左向右按进度点亮
        static void ReliefRow()
        {
            const int dom = Reforms.Relief;
            ReformLevel level = Reforms.Level(dom, 0, 1);
            bool active = !_locked && Reforms.State(_kingdom, dom, 0, 1) == ReformState.Active, selected = !_locked && _dom == dom;
            float mid = ReliefH / 2f, cov = _locked ? 0f : Reforms.Coverage(_kingdom, dom, 0, 1);
            RectTransform row = _locked ? Rect(_body, PadX, ReliefY, RowW, ReliefH, RowBack)
                : Button(_body, PadX, ReliefY, RowW, ReliefH, null, () => Select(dom, 0, 1));
            row.name = "relief";
            Rect(row, 0f, 0f, RowW, ReliefH, RowBack).gameObject.AddComponent<Outline>().effectColor = Edge;
            Icon(row, Reforms.Icon, 7f, mid - 6.5f, 13f).GetComponent<Image>().color = new Color(1f, 1f, 1f, _locked ? 0.3f : 1f);
            string name = LM.Get(level.Name);
            float x = 25f, w = Measure(name, 8, true);
            Text(row, name, x, 0f, w + 2f, ReliefH, 8, _locked ? NameOff : Color.white, TextAnchor.MiddleLeft, true);
            RectTransform tag = Text(row, active ? LM.Get("vd_rf_active") : Tags(level), x + w + 6f, 0f, 120f, ReliefH, 6, active ? Gold : Muted, TextAnchor.MiddleLeft);
            if (_locked) tag.gameObject.AddComponent<CanvasGroup>().alpha = 0.5f;
            else
            {
                int decay = Mathf.RoundToInt(Cycle.DecayOf(_kingdom)), scar = Mathf.RoundToInt(Cycle.Scar(_kingdom));
                string text = Burden("vd_mandate_decay", decay) + (scar > 0 ? "   " + Burden("vd_mandate_scar", scar) : "");
                Text(row, text, RowW - 187f, 0f, 180f, ReliefH, 7, Muted, TextAnchor.MiddleRight);
            }
            if (active || cov > 0f) Progress(row, cov, true, selected, RowW, ReliefH, true);
            else if (selected) Frame(row, -2f);
            CardTip(row, dom, 0, 1, _locked ? ReformState.Locked : ReformState.Open, cov);

            string Burden(string pKey, int pValue) => LM.Get(pKey) + " <b><color=" + Tag(Bad) + ">" + pValue + "</color></b>";
        }

        static readonly Color NameOff = Hex("#8d8a7c");

        // 卡片底面：领域图标水印、改革名与下方一行；未解锁的名称用灰字，下方一行减半
        static void Face(RectTransform pCard, ReformLevel pLevel, bool pOpen, float pMark, string pLine, Color pLineColor)
        {
            RectTransform content = Box(pCard, 0f, 0f, CardW, CardH, "content");
            RectTransform wm = Icon(content, Reforms.DomainIcons[pLevel.domain], CardW - 20f, CardH - 20f, 22f);
            wm.GetComponent<Image>().color = new Color(1f, 1f, 1f, pMark);
            Text(content, Fit(LM.Get(pLevel.Name), _nameSize, CardW - 6f, true), 4f, 3f, CardW - 6f, 12f, _nameSize, pOpen ? Color.white : NameOff, TextAnchor.MiddleLeft, true);
            RectTransform line = Text(content, pLine, 4f, 17f, CardW - 6f, 10f, _tagSize, pLineColor, TextAnchor.MiddleLeft);
            if (!pOpen) line.gameObject.AddComponent<CanvasGroup>().alpha = 0.5f;
        }

        static string Tags(ReformLevel pLevel, bool pColor = true)
        {
            var sb = new StringBuilder();
            foreach (string t in pLevel.tags)
            {
                if (sb.Length > 0) sb.Append(' ');
                Color c = t[0] == '+' ? Benefit : Cost;
                if (pColor) sb.Append("<color=").Append(Tag(c)).Append('>');
                sb.Append(t[1] == '^' ? "▲" : "▼").Append(LM.Get(t.Substring(2)));
                if (pColor) sb.Append("</color>");
            }
            return sb.ToString();
        }

        static Sprite _white;

        static Sprite White()
        {
            if (_white == null) _white = Sprite.Create(Texture2D.whiteTexture, new UnityEngine.Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
            return _white;
        }

        // 进度框：暗轨打底，亮框按比例自顶端扇形显露；左侧两象限顺时针，右侧两象限逆时针
        static void Progress(RectTransform pCard, float pFill, bool pClockwise, bool pSelected, float pW = CardW, float pH = CardH, bool pHorizontal = false)
        {
            Frame(pCard, -2f).GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.3f);
            RectTransform mask = Box(pCard, -4f, -4f, pW + 8f, pH + 8f, "mask");
            Image img = mask.gameObject.AddComponent<Image>();
            img.sprite = White();
            img.type = Image.Type.Filled;
            img.fillMethod = pHorizontal ? Image.FillMethod.Horizontal : Image.FillMethod.Radial360;
            img.fillOrigin = pHorizontal ? (int)Image.OriginHorizontal.Left : (int)Image.Origin360.Top;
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
            UiTip.Hover(pCard, () =>
            {
                ReformLevel level = Reforms.Level(pDom, pSide, pLv);
                var lines = new List<(string, string, string)>();
                foreach ((string label, string value) in EffectRows(pDom, pSide, pLv)) lines.Add((label, value, Tag(Ink)));
                if (pLv == 3) lines.Add(("vd_rf_reward", LM.Get(Reforms.Branches[pDom, pSide].rewardKey), Tag(Gold)));
                if (pState != ReformState.Locked && pCoverage > 0f)
                    lines.Add(("vd_rf_coverage", Mathf.RoundToInt(pCoverage * 100f) + "%", Tag(Gold)));
                UiTip.Show(pCard.gameObject, level.Name, level.Desc, lines);
            });
        }

        // 推满奖励：说明奖励效果；尚未推满时注明所需的第 3 级改革
        static void RewardTip(RectTransform pTarget, ReformBranch pBranch)
        {
            UiTip.Hover(pTarget, () =>
            {
                ReformEffect e = pBranch.reward;
                var lines = new List<(string, string, string)> { (e.key, e.value == 0f ? "" : Signed(e.value) + e.unit, Tag(Ink)) };
                if (!Reforms.Has(_kingdom, pBranch.dom, pBranch.side, 3)) lines.Add(("vd_rf_reward_need", LM.Get(pBranch.levels[2].Name), Tag(Gold)));
                UiTip.Show(pTarget.gameObject, pBranch.rewardKey, pBranch.rewardKey + "_desc", lines);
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
