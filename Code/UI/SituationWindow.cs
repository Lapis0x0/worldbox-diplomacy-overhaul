using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    public static class SituationWindow
    {
        const string WindowId = "vd_situation";
        public const float W = 560f, H = 390f;
        const float Top = 26f;
        const float LX = 10f, LW = 150f, CardH = 40f, CardGap = 4f, FramePad = 2f;
        const float RX = 170f, RW = 380f;
        const float HeadY = Top + 24f, StageY = HeadY + 26f, BarY = StageY + 12f, BarH = 18f;
        const float PickY = BarY + BarH + 4f, PickRow = 11f;
        const float TrendY = PickY + 3f * PickRow + 6f, CampY = TrendY + 22f, WatchH = 16f;
        const float Eps = 0.0005f;

        static readonly Color Toward = Hex("#ff7a4a"), Away = Hex("#5fb8f0");
        static readonly Color EndLeft = Hex("#1e90d6"), EndRight = Hex("#d5491b");
        static readonly Color BarBack = Hex("#24261f"), PickGold = Hex("#ffb52e");
        static readonly Color StageFrom = Hex("#e8b53a"), StageTo = Hex("#d5491b");
        static readonly Color TrendBar = Hex("#9a9584");
        const string Ribbon = "ui/special/background_tab_content_2";
        const string TipKey = "vd_sit_tip";

        static KingdomTabWindow _shell;
        static Kingdom _kingdom;
        static UiSection _body;
        static string _selected;

        class Entry
        {
            public SituationDef def;
            public SituationEnded ended;
            public int nth; // 同年内多次落幕的序号
            public float progress;
            public int years;
            public ParliamentClan by;
            public string byName;
            public SituationTally tally;
            public readonly SituationPick[] picks = new SituationPick[Situations.StageCount];
            public bool decline;
            public float mandate;
            public float per, toward;
            public readonly List<Row> trends = new List<Row>();
            public List<SituationPower> powers = new List<SituationPower>();
            public ParliamentClan favorTo;
            public string Key => def.id + (ended != null ? "_end" + ended.year + "_" + nth : "");
        }

        public static void Init()
        {
            _shell = new KingdomTabWindow(WindowId, Situations.IconPath, 3, W, H, Open, Tick) { enabled = () => Settings.ParliamentEnabled, spacer = "space" };
            _shell.Init();
            _body = null;
        }

        public static void Open(Kingdom pKingdom)
        {
            if (pKingdom == null || !pKingdom.isAlive() || !Settings.ParliamentEnabled) return;
            if (_kingdom != pKingdom) _selected = null;
            _kingdom = pKingdom;
            KingdomTabWindow.Current = pKingdom;
            if (_shell.Create()) _body = new UiSection(Box(_shell.root, 0f, 0f, W, H, "vd_section_body"));
            _body.Reset();
            _shell.Show(pKingdom);
            Refresh();
        }

        // 打开窗口并选中该国进行中的指定局势
        internal static void Open(Kingdom pKingdom, SituationDef pDef)
        {
            _kingdom = pKingdom;
            _selected = pDef.id;
            Open(pKingdom);
        }

        internal static string InitiatorName(Kingdom pKingdom, SituationDef pDef) =>
            Situations.Initiator(pKingdom, pDef, Parliament.Clans(pKingdom))?.clan.name ?? "";

        static void Tick()
        {
            if (!_shell.IsOpen) return;
            if (_kingdom == null || !_kingdom.isAlive() || !Settings.ParliamentEnabled)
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
            var sb = new System.Text.StringBuilder();
            sb.Append(_kingdom.id).Append('|').Append(Date.getCurrentYear()).Append('|').Append(_selected);
            foreach (SituationDef d in Situations.All)
            {
                sb.Append('|').Append(d.id).Append(':').Append(Situations.Progress(_kingdom, d).ToString("0.000", CultureInfo.InvariantCulture));
                for (int s = 0; s < Situations.StageCount; s++) sb.Append(',').Append(Situations.Picked(_kingdom, d, s)?.id);
                sb.Append(':').Append(Situations.HistoryKey(_kingdom, d));
            }
            _body.Rebuild(sb.ToString(), _kingdom.id, Build);
        }

        // 原版绸带贴图的九宫格边距异常（超出贴图尺寸），直接拉伸会采样到图集邻域；按原纹理区域重建并设置左右 40px 边距。
        static Sprite _ribbon;

        static Sprite RibbonSprite()
        {
            if (_ribbon != null) return _ribbon;
            Sprite src = SpriteTextureLoader.getSprite(Ribbon);
            if (src == null) return null;
            _ribbon = Sprite.Create(src.texture, src.textureRect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(40f, 0f, 40f, 0f));
            return _ribbon;
        }

        static List<Entry> Entries()
        {
            List<Entry> list = Ongoing(_kingdom);
            var ended = new List<Entry>();
            foreach (SituationDef d in Situations.All)
            {
                int year = -1, nth = 0;
                foreach (SituationEnded end in Situations.History(_kingdom, d))
                {
                    nth = end.year == year ? nth + 1 : 0;
                    year = end.year;
                    var e = new Entry { def = d, ended = end, nth = nth, progress = end.right ? 100f : 0f, years = end.year - end.since, byName = end.by };
                    for (int s = 0; s < Situations.StageCount; s++) e.picks[s] = Situations.EndedPick(d, end, s);
                    ended.Add(e);
                }
            }
            list.AddRange(ended.OrderByDescending(e => e.ended.year).ThenByDescending(e => e.nth));
            return list;
        }

        static List<Entry> Ongoing(Kingdom pKingdom)
        {
            var list = new List<Entry>();
            List<ParliamentClan> clans = null;
            foreach (SituationDef d in Situations.All)
            {
                if (!Situations.IsActive(pKingdom, d)) continue;
                clans ??= Parliament.Clans(pKingdom);
                var e = new Entry { def = d, progress = Situations.Progress(pKingdom, d), years = Situations.Elapsed(pKingdom, d) };
                for (int s = 0; s < Situations.StageCount; s++) e.picks[s] = Situations.Picked(pKingdom, d, s);
                if (d == Decline.Def)
                {
                    e.decline = true;
                    e.mandate = Cycle.Mandate(pKingdom);
                    e.progress = Decline.Position(e.mandate);
                    GenericRows(pKingdom, e, Decline.Tally(pKingdom));
                }
                else
                {
                    e.by = Situations.Initiator(pKingdom, d, clans);
                    e.byName = e.by != null ? e.by.clan.name : "";
                    e.favorTo = d.attitude != null ? null : d.againstCrown ? clans.Find(c => c.ruling) : e.by;
                    if (e.by != null) GenericRows(pKingdom, e, Situations.Tally(pKingdom, d, clans, e.by));
                }
                list.Add(e);
            }
            return list;
        }

        static void GenericRows(Kingdom pKingdom, Entry pEntry, SituationTally pTally)
        {
            pEntry.tally = pTally;
            pEntry.powers = pTally.powers;
            float eps = pEntry.decline ? 0.05f : Eps;
            foreach (var (p, v) in pTally.pressures)
                if (Mathf.Abs(v) > eps) pEntry.trends.Add(new Row { name = Situations.Text(pKingdom, p.id), push = v, color = TrendBar, nameColor = Ink });
            foreach (var (p, v) in pTally.picks)
                pEntry.trends.Add(new Row { name = Situations.Text(pKingdom, p.id), push = v, color = PickGold, nameColor = Ink });
            pEntry.per = pEntry.decline ? pTally.total : pTally.total * 100f / pEntry.def.years;
            pEntry.toward = pEntry.decline ? -pEntry.per * Decline.Slope(pEntry.mandate) : pEntry.per;
        }

        static void Build()
        {
            List<Entry> entries = Entries();
            Header(_body, LX, Top, LW, LM.Get("vd_situation"), Situations.IconPath);
            if (entries.Count == 0)
            {
                Text(_body, LM.Get("vd_sit_empty"), RX, Top, RW, H - Top - 10f, 8, Muted, TextAnchor.MiddleCenter);
                return;
            }
            Entry sel = entries.Find(e => e.Key == _selected) ?? entries[0];
            _selected = sel.Key;
            // 四周各留 FramePad，避免选中框被滚动区遮罩裁切
            float listY = Top + 24f - FramePad;
            RectTransform cards = Scroll(_body, "scroll_cards", LX - FramePad, listY, LW + 2f * FramePad, H - 10f - listY, entries.Count * (CardH + CardGap) - CardGap + 2f * FramePad);
            float y = FramePad;
            foreach (Entry e in entries)
            {
                Card(cards, e, y, e == sel);
                y += CardH + CardGap;
            }
            Detail(sel);
        }

        static void Card(RectTransform pParent, Entry pEntry, float pY, bool pSelected)
        {
            RectTransform card = Button(pParent, FramePad, pY, LW, CardH, Slot, () =>
            {
                _selected = pEntry.Key;
                Refresh();
            });
            if (pEntry.ended != null && !pSelected) card.gameObject.AddComponent<CanvasGroup>().alpha = 0.6f;
            RectTransform frame = Rect(card, 5f, 9f, 22f, 22f, Hex("#2c2f29"));
            frame.gameObject.AddComponent<Outline>().effectColor = Edge;
            Icon(frame, pEntry.def.icon ?? Situations.IconPath, 2f, 2f, 18f);
            float x = 32f, w = LW - x - 6f;
            Text(card, Fit(Situations.Text(_kingdom, pEntry.def.id), 8, w - 34f), x, 3f, w, 11f, 8, Ink, TextAnchor.MiddleLeft);
            (string trend, Color color) = Short(pEntry);
            Text(card, trend, x, 3f, w, 11f, 7, color, TextAnchor.MiddleRight);
            Bar(card, pEntry, x, 17f, w, 5f, 1.5f);
            int end = EndOf(pEntry);
            Text(card, Situations.Text(_kingdom, pEntry.def.id + "_left"), x, 25f, w, 10f, 6, Dim(Light(EndLeft), end == 1), TextAnchor.MiddleLeft);
            Text(card, Situations.Text(_kingdom, pEntry.def.id + "_right"), x, 25f, w, 10f, 6, Dim(Light(EndRight), end == -1), TextAnchor.MiddleRight);
            if (pSelected) Frame(card, -FramePad);
        }

        static (string, Color) Short(Entry pEntry)
        {
            if (pEntry.ended != null) return (Ago(pEntry.ended.year), Muted);
            float per = pEntry.toward;
            if (Mathf.Abs(per) < 0.05f) return (LM.Get("vd_sit_stalemate"), Muted);
            if (pEntry.decline && per < 0f) return (LM.Get("vd_sit_rising"), Away);
            return (LM.Get(pEntry.def.monthly ? "vd_sit_about_month" : "vd_sit_about").Replace("$n$", ToEnd(pEntry)), per > 0f ? Toward : Away);
        }

        // 按当前合力抵达端点的年数（逐月局势为月数）
        static string ToEnd(Entry pEntry) => pEntry.decline
            ? Years(pEntry.mandate - Decline.Bottom, pEntry.per)
            : Years(pEntry.toward > 0f ? 100f - pEntry.progress : pEntry.progress, pEntry.toward);

        // 悬停提示：各进行中局势的去向与时间；pOnly 限定其中一项
        internal static List<(string name, string text, Color color)> Outlook(Kingdom pKingdom, SituationDef pOnly = null)
        {
            var lines = new List<(string, string, Color)>();
            foreach (Entry e in Ongoing(pKingdom))
            {
                if (pOnly != null && e.def != pOnly) continue;
                (string text, Color color) = Short(e);
                if (color != Muted && !(e.decline && e.toward < 0f))
                    text = LM.Get(e.def.monthly ? "vd_sit_eta_end_month" : "vd_sit_eta_end").Replace("$n$", ToEnd(e))
                        .Replace("$end$", Situations.Text(pKingdom, e.def.id + (e.toward > 0f ? "_right" : "_left")));
                lines.Add((Situations.Text(pKingdom, e.def.id), text, color));
            }
            return lines;
        }

        static void Detail(Entry pEntry)
        {
            SituationDef d = pEntry.def;
            Header(_body, RX, Top, RW, Situations.Text(_kingdom, d.id), d.icon ?? Situations.IconPath);

            RectTransform head = Sliced(_body, Slot, RX, HeadY, RW, 20f);
            string age = pEntry.ended != null ? Ago(pEntry.ended.year) : LM.Get(pEntry.def.monthly ? "vd_sit_month" : "vd_sit_year").Replace("$n$", (pEntry.years + 1).ToString());
            Text(head, age, 8f, 0f, RW - 16f, 20f, 7, Muted, TextAnchor.MiddleRight);
            string desc = !string.IsNullOrEmpty(pEntry.ended?.desc) ? pEntry.ended.desc : Situations.Desc(_kingdom, d);
            desc = desc.Replace("$clan$", pEntry.byName).Replace("$kingdom$", _kingdom.data.name);
            Text(head, Fit(desc, 7, RW - 30f - Measure(age, 7)), 8f, 0f, RW - 16f, 20f, 7, Ink, TextAnchor.MiddleLeft);

            float inner = RW - 12f;
            int stage = Situations.StageOf(d, pEntry.progress), end = EndOf(pEntry);
            float[] from = Situations.Edges(d);
            for (int k = 0; k < Situations.StageCount; k++)
            {
                bool now = k == stage && end == 0;
                float mid = RX + 6f + inner * (from[k] + from[k + 1]) / 200f;
                Text(_body, Situations.Text(_kingdom, d.id + "_stage" + k), mid - 40f, StageY - 1f, 80f, 12f, now ? 8 : 6, now ? Light(StageColor(k)) : Muted, TextAnchor.MiddleCenter);
            }
            RectTransform bar = Sliced(_body, Slot, RX, BarY, RW, BarH);
            Bar(bar, pEntry, 6f, 5f, inner, BarH - 10f, 3f, true);

            for (int k = 0; k < Situations.StageCount; k++)
            {
                SituationPick[] picks = d.stages[k];
                if (picks == null) continue;
                // 候选项固定按三等分列宽排布，不受进度条非均匀阶段宽度的挤压。
                float[] cols = Situations.ThirdEdges;
                float cx = RX + 6f + inner * cols[k] / 100f, cw = inner * (cols[k + 1] - cols[k]) / 100f;
                if (k > 0) Rect(_body, cx, PickY, 1f, 3f * PickRow, Line);
                for (int j = 0; j < picks.Length && j < 3; j++) PickRow3(picks[j], picks[j] == pEntry.picks[k], cx + 5f, PickY + j * PickRow, cw - 8f);
            }

            if (pEntry.ended != null)
            {
                Result(pEntry);
                return;
            }

            RectTransform trend = Sliced(_body, Slot, RX, TrendY, RW, 18f);
            float per = pEntry.per, toward = pEntry.toward;
            string perText = Mathf.Abs(toward) < 0.05f ? LM.Get("vd_sit_stalemate") : LM.Get(pEntry.def.monthly ? "vd_sit_per_month" : "vd_sit_per_year").Replace("$v$", Signed(per, 1));
            string progressText = pEntry.decline
                ? LM.Get("vd_sit_mandate").Replace("$n$", Mathf.RoundToInt(pEntry.mandate).ToString())
                : LM.Get("vd_sit_progress").Replace("$n$", Mathf.RoundToInt(pEntry.progress).ToString());
            Text(trend, progressText, 8f, 0f, 80f, 18f, 7, Ink, TextAnchor.MiddleLeft);
            Text(trend, perText, 8f + Measure(progressText, 7) + 6f, 0f, 120f, 18f, 7, Mathf.Abs(toward) < 0.05f ? Muted : toward > 0f ? Toward : Away, TextAnchor.MiddleLeft);
            Text(trend, Eta(pEntry, toward), 8f, 0f, RW - 16f, 18f, 7, Gold, TextAnchor.MiddleRight);

            if (pEntry.trends.Count > 0 || pEntry.powers.Count > 0) Camps(pEntry);
        }

        static void Bar(RectTransform pParent, Entry pEntry, float pX, float pY, float pW, float pH, float pMark, bool pArrow = false)
        {
            Rect(pParent, pX, pY, pW, pH, BarBack);
            float[] from = Situations.Edges(pEntry.def);
            for (int k = 0; k < Situations.StageCount; k++)
            {
                float x0 = pW * from[k] / 100f, x1 = pW * from[k + 1] / 100f;
                Color c = StageColor(k);
                Rect(pParent, pX + x0, pY, x1 - x0, pH, Color.Lerp(BarBack, c, 0.3f));
                float filled = Mathf.Clamp(pW * pEntry.progress / 100f, x0, x1) - x0;
                if (filled > 0f) Rect(pParent, pX + x0, pY, filled, pH, c);
                if (k > 0) Rect(pParent, pX + x0 - 0.5f, pY, 1f, pH, Edge);
            }
            float at = pX + pW * Mathf.Clamp(pEntry.progress, 0f, 100f) / 100f;
            if (pArrow) Arrow(pParent, pEntry, at, pX, pY, pW, pH, pMark);
            RectTransform mark = Rect(pParent, at - pMark / 2f, pY - pMark, pMark, pH + 2f * pMark, Color.white);
            mark.gameObject.AddComponent<Outline>().effectColor = Edge;
        }

        static readonly Color ArrowRight = Color.Lerp(EndRight, Toward, 0.25f);
        const int ArrowRows = 12, ArrowHalf = 5;

        static void Arrow(RectTransform pParent, Entry pEntry, float pAt, float pX, float pY, float pW, float pH, float pMark)
        {
            float per = pEntry.toward;
            if (pEntry.ended != null || Mathf.Abs(per) < 0.05f) return;
            int d = per > 0f ? 1 : -1;
            int tiers = Mathf.Abs(per) >= 7f ? 3 : Mathf.Abs(per) >= 4f ? 2 : 1;
            int body = 5 + 4 * (tiers - 1);
            float u = pH / ArrowRows, start = pAt + d * (pMark / 2f + 1f);
            Color fill = d > 0 ? ArrowRight : EndLeft;
            void Cells(int pRow, int pFrom, int pCount, Color pColor)
            {
                float a = d > 0 ? start + pFrom * u : start - (pFrom + pCount) * u;
                float b = Mathf.Min(a + pCount * u, pX + pW);
                a = Mathf.Max(a, pX);
                if (b > a) Rect(pParent, a, pY + pRow * u, b - a, u, pColor);
            }
            int Dist(int pRow) => Mathf.Min(Mathf.Abs(pRow - ArrowHalf), Mathf.Abs(pRow - (ArrowRows - 1 - ArrowHalf)));
            for (int r = 0; r < ArrowRows; r++)
            {
                int span = body + ArrowHalf - Dist(r);
                Cells(r, 0, span, fill);
                Cells(r, span, 1, Edge);
            }
            for (int i = 0; i < tiers; i++)
                for (int r = ArrowHalf - 2; r <= ArrowRows - ArrowHalf + 1; r++)
                    Cells(r, 2 + 4 * i + 2 - Dist(r), 2, Color.white);
        }

        static void PickRow3(SituationPick pPick, bool pOn, float pX, float pY, float pW)
        {
            Color c = pPick.turn ? EndLeft : EndRight;
            Swatch(_body, pX, pY + 3f, 4f, pOn ? c : Color.Lerp(BarBack, c, 0.35f), 1f);
            string effect = Effect(pPick);
            if (pOn) Text(_body, effect, pX, pY, pW, PickRow, 6, EffectColor(pPick), TextAnchor.MiddleRight);
            float nameW = pOn ? pW - 8f - Measure(effect, 6) - 4f : pW - 8f;
            Text(_body, Fit(Situations.Text(_kingdom, pPick.id), 6, nameW), pX + 7f, pY, nameW, PickRow, 6, pOn ? Ink : Muted, TextAnchor.MiddleLeft);
            Hover(Box(_body, pX, pY, pW, PickRow, "pick_hover"), Situations.Text(_kingdom, pPick.id), new List<(string, string, string)> { (effect, "", Tag(EffectColor(pPick))) });
        }

        static void Result(Entry pEntry)
        {
            SituationDef d = pEntry.def;
            bool right = pEntry.ended.right;
            RectTransform slot = Sliced(_body, Slot, RX, TrendY, RW, 18f);
            float x = 8f;
            string icon = right ? d.rightIcon : d.leftIcon;
            if (icon != null)
            {
                Icon(slot, icon, x, 3.5f, 11f);
                x += 15f;
            }
            string name = Situations.Text(_kingdom, d.id + (right ? "_right" : "_left"));
            Text(slot, name, x, 0f, 100f, 18f, 7, Light(right ? EndRight : EndLeft), TextAnchor.MiddleLeft);
            x += Measure(name, 7) + 8f;
            SituationOutcome o = Situations.EndedOutcome(d, pEntry.ended);
            string result = pEntry.ended.result;
            string what = o != null
                ? Situations.Text(_kingdom, o.id) + (string.IsNullOrEmpty(result) ? "" : " · " + result)
                : !string.IsNullOrEmpty(result) ? result : Situations.Text(_kingdom, d.id + (right ? "_right_desc" : "_left_desc")).Replace("$clan$", pEntry.byName);
            Text(slot, Fit(what, 7, RW - x - 8f), x, 0f, RW - x - 8f, 18f, 7, Ink, TextAnchor.MiddleLeft);
        }

        class Row
        {
            public string name, tag;
            public float push;
            public Color color, nameColor;
            public int rank;
            public bool power;
            public List<(string, string, string)> tip;
        }

        static void Camps(Entry pEntry)
        {
            SituationDef d = pEntry.def;
            List<Row> trends = pEntry.trends;
            List<Row> powers = Powers(pEntry);
            float dir = pEntry.decline ? -1f : 1f;
            int digits = pEntry.decline ? 1 : 2;

            float colW = (RW - 6f) / 2f, h = H - 10f - CampY - WatchH - 4f;
            var watch = powers.Where(r => Mathf.Abs(r.push) <= Eps && r.rank != 0).ToList();
            for (int side = 0; side < 2; side++)
            {
                bool right = side == 1;
                float x = RX + side * (colW + 6f);
                RectTransform box = Sliced(_body, Slot, x, CampY, colW, h);
                box.name = "camp_" + side;
                RectTransform ribbon = Box(box, 6f, 3f, colW - 12f, 16f, "ribbon");
                Image rimg = ribbon.gameObject.AddComponent<Image>();
                rimg.sprite = RibbonSprite();
                rimg.type = Image.Type.Sliced;
                rimg.raycastTarget = false;
                Text(box, Situations.Text(_kingdom, d.id + (right ? "_side_right" : "_side_left")), 0f, 3f, colW, 16f, 8, right ? Toward : Away, TextAnchor.MiddleCenter);
                var rows = new List<Row>();
                List<Row> mineTrends = trends.Where(r => right ? r.push * dir > Eps : r.push * dir < -Eps).OrderByDescending(r => Mathf.Abs(r.push)).ToList();
                List<Row> minePowers = powers.Where(r => right ? r.push * dir > Eps : r.push * dir < -Eps || (r.rank == 0 && Mathf.Abs(r.push) <= Eps))
                    .OrderBy(r => r.rank).ThenByDescending(r => Mathf.Abs(r.push)).ToList();
                float rh = 0f;
                if (mineTrends.Count > 0) rh += 10f + mineTrends.Count * 12f;
                if (minePowers.Count > 0) rh += 10f + minePowers.Count * 12f;
                RectTransform content = Scroll(box, "scroll_" + d.id + side, 4f, 20f, colW - 8f, h - 24f, rh);
                float y = 0f;
                y = Group(content, LM.Get("vd_sit_trends"), mineTrends, y, colW - 8f, right, digits);
                Group(content, LM.Get("vd_sit_powers"), minePowers, y, colW - 8f, right, digits);
            }
            if (watch.Count == 0) return;
            RectTransform w = Sliced(_body, Slot, RX, H - 10f - WatchH, RW, WatchH);
            Text(w, LM.Get("vd_sit_watch"), 8f, 0f, 40f, WatchH, 7, Muted, TextAnchor.MiddleLeft);
            float wx = 12f + Measure(LM.Get("vd_sit_watch"), 7);
            foreach (Row r in watch)
            {
                float nw = Measure(r.name, 7);
                if (wx + nw + 10f > RW - 8f) break;
                Rect(w, wx, 4f, 3f, 8f, r.color);
                Text(w, r.name, wx + 6f, 0f, nw + 4f, WatchH, 7, Ink, TextAnchor.MiddleLeft);
                wx += nw + 16f;
            }
        }

        static float Group(RectTransform pParent, string pLabel, List<Row> pRows, float pY, float pW, bool pRight, int pDigits)
        {
            if (pRows.Count == 0) return pY;
            Text(pParent, pLabel, 4f, pY, pW, 10f, 6, Hex("#9a9584"), TextAnchor.MiddleLeft);
            pY += 10f;
            foreach (Row r in pRows)
            {
                Rect(pParent, 4f, pY + 2f, 3f, 8f, r.color);
                float nx = 10f;
                bool none = Mathf.Abs(r.push) <= Eps;
                string value = none ? "—" : Signed(r.push, pDigits);
                float vw = Measure(value, 7) + 2f, tw = r.tag != null ? Measure(r.tag, 6) + 4f : 0f;
                string name = Fit(r.name, 7, pW - nx - vw - tw - 8f);
                Text(pParent, name, nx, pY, pW, 12f, 7, r.nameColor, TextAnchor.MiddleLeft);
                if (r.tag != null) Text(pParent, r.tag, nx + Measure(name, 7) + 3f, pY, tw, 12f, 6, Gold, TextAnchor.MiddleLeft);
                Text(pParent, value, 0f, pY, pW - 4f, 12f, 7, none ? Muted : pRight ? Toward : Away, TextAnchor.MiddleRight);
                if (r.tip != null) Hover(Box(pParent, 0f, pY, pW, 12f, "row_hover"), r.name, r.tip);
                pY += 12f;
            }
            return pY;
        }

        static List<Row> Powers(Entry pEntry)
        {
            List<SituationPower> all = pEntry.powers;
            var clans = all.Select(p => p.clan).ToList();
            List<Bloc> blocs = Blocs.Of(_kingdom, clans);
            var rows = new List<Row>();
            var done = new HashSet<long>();
            foreach (SituationPower p in all)
            {
                if (done.Contains(p.clan.Key)) continue;
                Bloc bloc = blocs.Find(b => b.Has(p.clan));
                if (bloc == null || bloc.members.Count < 2)
                {
                    done.Add(p.clan.Key);
                    rows.Add(new Row
                    {
                        name = ClanName(p.clan), tag = PowerTag(pEntry, p.clan), push = p.push, rank = Rank(pEntry, p.clan), power = true,
                        color = ClanColor(p.clan.clan), nameColor = Ink, tip = PowerTip(pEntry, p)
                    });
                    continue;
                }
                var members = all.Where(m => bloc.Has(m.clan)).ToList();
                foreach (SituationPower m in members) done.Add(m.clan.Key);
                var tip = members.Select(m => (ClanName(m.clan), Signed(m.push, 2), Tag(m.push > Eps ? Toward : m.push < -Eps ? Away : Muted))).ToList();
                rows.Add(new Row
                {
                    name = Blocs.Name(bloc), tag = members.Select(m => PowerTag(pEntry, m.clan)).FirstOrDefault(s => s != null),
                    push = members.Sum(m => m.push), rank = members.Min(m => Rank(pEntry, m.clan)), power = true,
                    color = ParliamentWindow.BlocColor(bloc), nameColor = Ink, tip = tip
                });
            }
            return rows;
        }

        static string ClanName(ParliamentClan pClan) => pClan.clan.name + (pClan.cadet ? " " + LM.Get("vd_parliament_cadet") : "");

        static int Rank(Entry pEntry, ParliamentClan pClan) =>
            pClan.ruling ? 0 : pClan.cadet ? 1 : pEntry.by != null && pClan.Key == pEntry.by.Key ? 2 : 3;

        static string PowerTag(Entry pEntry, ParliamentClan pClan)
        {
            if (pClan.ruling) return LM.Get(Government.IsRepublic(_kingdom) ? "vd_sit_tag_ruling" : "vd_sit_tag_royal");
            if (pEntry.def.attitude == null && pEntry.by != null && pClan.Key == pEntry.by.Key) return LM.Get("vd_sit_tag_by");
            return null;
        }

        static List<(string, string, string)> PowerTip(Entry pEntry, SituationPower pPower)
        {
            var lines = new List<(string, string, string)> { (LM.Get("vd_sit_tip_seats"), pPower.clan.seats.ToString(), null) };
            if (pEntry.favorTo == null || pPower.clan.Key == pEntry.favorTo.Key) return lines;
            lines.Add((LM.Get("vd_sit_tip_gain"), Signed(pPower.gain, 2), null));
            lines.Add((LM.Get("vd_sit_tip_favor").Replace("$clan$", ClanName(pEntry.favorTo)), (pPower.favor > 0 ? "+" : pPower.favor < 0 ? "−" : "") + Mathf.Abs(pPower.favor), null));
            return lines;
        }

        static void Hover(RectTransform pTarget, string pName, List<(string, string, string)> pLines)
        {
            Image hit = pTarget.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            UiTip.Hover(pTarget, () =>
            {
                // 原版 Tooltip 按语言键查找标题与行名，缺键会报错，故临时注册至当前语言表。
                LM.AddToCurrentLocale(TipKey, pName);
                var lines = new List<(string, string, string)>();
                for (int i = 0; i < pLines.Count; i++)
                {
                    var (label, value, color) = pLines[i];
                    LM.AddToCurrentLocale(TipKey + "_" + i, label);
                    lines.Add((TipKey + "_" + i, value, color));
                }
                UiTip.Show(pTarget.gameObject, TipKey, pLines: lines);
            });
        }

        static string Eta(Entry pEntry, float pPer)
        {
            if (Mathf.Abs(pPer) < 0.05f) return "";
            if (pEntry.decline && pPer < 0f) return LM.Get("vd_sit_rising");
            SituationDef d = pEntry.def;
            float[] from = Situations.Edges(d);
            int stage = Situations.StageOf(d, pEntry.progress);
            if (pPer > 0f && stage < Situations.StageCount - 1)
                return LM.Get(d.monthly ? "vd_sit_eta_stage_month" : "vd_sit_eta_stage").Replace("$n$", Years(from[stage + 1] - pEntry.progress, pPer)).Replace("$stage$", Situations.Text(_kingdom, d.id + "_stage" + (stage + 1)));
            bool right = pPer > 0f;
            return LM.Get(d.monthly ? "vd_sit_eta_end_month" : "vd_sit_eta_end").Replace("$n$", Years(right ? 100f - pEntry.progress : pEntry.progress, pPer))
                .Replace("$end$", Situations.Text(_kingdom, d.id + (right ? "_right" : "_left")));
        }

        static string Years(float pDistance, float pPer) => Mathf.Max(1, Mathf.CeilToInt(pDistance / Mathf.Abs(pPer))).ToString();

        static string Ago(int pYear)
        {
            int n = Date.getCurrentYear() - pYear;
            return n > 0 ? LM.Get("vd_sit_ago").Replace("$n$", n.ToString()) : LM.Get("vd_sit_this_year");
        }

        static int EndOf(Entry pEntry) => pEntry.ended == null ? 0 : pEntry.ended.right ? 1 : -1;

        internal static Color StageColor(int pStage) => Color.Lerp(StageFrom, StageTo, pStage / (float)(Situations.StageCount - 1));

        static Color Light(Color pColor) => Color.Lerp(pColor, Color.white, 0.35f);

        static Color Dim(Color pColor, bool pDim) => pDim ? new Color(pColor.r, pColor.g, pColor.b, 0.4f) : pColor;

        static string Effect(SituationPick pPick)
        {
            if (pPick.loyalty != 0) return LM.Get("vd_sit_eff_loyalty").Replace("$v$", SignedInt(pPick.loyalty));
            if (pPick.damage != 0) return LM.Get("vd_sit_eff_damage").Replace("$v$", SignedInt(pPick.damage));
            if (pPick.efficiency != 0) return LM.Get("vd_sit_eff_efficiency").Replace("$v$", SignedInt(pPick.efficiency));
            if (pPick.threshold != 0) return LM.Get("vd_sit_eff_threshold").Replace("$v$", SignedInt(pPick.threshold));
            return "";
        }

        // 提案通过门槛升高为负面效果，其余各项升高为正面效果。
        static Color EffectColor(SituationPick pPick) => pPick.loyalty + pPick.damage + pPick.efficiency - pPick.threshold >= 0 ? Away : Toward;

        static string SignedInt(int pValue) => (pValue > 0 ? "+" : pValue < 0 ? "−" : "") + Mathf.Abs(pValue);

        static string Signed(float pValue, int pDigits)
        {
            string s = Mathf.Abs(pValue).ToString(pDigits == 1 ? "0.0" : "0.00", CultureInfo.InvariantCulture);
            return (pValue > 0f ? "+" : pValue < 0f ? "−" : "") + s;
        }
    }
}
