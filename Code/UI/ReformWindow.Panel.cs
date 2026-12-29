using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    // 下栏：所选改革、人口方格、城市条与疆域地图
    public static partial class ReformWindow
    {
        const int GridCols = 72, GridRows = 8, Cells = GridCols * GridRows, CellPx = 5;
        const float LeftX = PadX + 8f, LeftW = RowW - MapW - 26f;
        const float GridY = PanelY + 44f, GridH = 46f;
        const float StripY = GridY + GridH + 6f, StripH = PanelH - (StripY - PanelY) - 8f;

        // 城市状态：推满、推行中（未开始的一级预览为不反对）、未推及、推满但反对、反对且未推满
        enum CityMark { Done, Active, Unreached, Dissent, Resist, Support }

        class CityRow
        {
            public City city;
            public int pop;
            public float f;
            public CityMark mark;
            public float stance;
            // 该城反对者过半被统治者压制
            public bool held;
            public string who;
            public ParliamentClan owner;
        }

        static readonly Color[] BandColors = { Hex("#e0a22a"), Hex("#5a4416"), Hex("#3a3628"), Hex("#8e3528"), Hex("#6b6d68") };
        static readonly Color[] BandLit = { Hex("#ffe08a"), Hex("#9a7428"), Hex("#6a6552"), Hex("#c85a45"), Hex("#a0a29c") };
        static readonly Color GridBack = Hex("#1a1c17"), HalfLine = Hex("#b8a878");

        static readonly List<CityRow> _rows = new List<CityRow>();
        static CityRow[] _cellOwner = new CityRow[Cells];
        static int[] _cellBand = new int[Cells];
        static Texture2D _gridTex;
        static RawImage _grid;
        static RectTransform _strip;
        static City _hover, _live;

        static ReformState SelState => Reforms.State(_kingdom, _dom, _side, _lv);

        static void Collect()
        {
            _rows.Clear();
            ReformState st = SelState;
            var owners = new Dictionary<City, ParliamentClan>();
            RealmStances stances = Reforms.Stances(_kingdom, out Dictionary<City, string> who, owners);
            int quad = Reforms.QuadOf(_dom, _side);
            List<City> reach = st == ReformState.Active ? Reforms.Reachable(_kingdom, _dom, _side, _lv) : null;
            float lost = st == ReformState.Done && Reforms.Level(_kingdom, _dom, _side) == _lv ? Reforms.Erosion(_kingdom, _dom, _side) : 0f;
            foreach (City c in _kingdom.getCities())
            {
                var r = new CityRow { city = c, pop = Reforms.Population(c), f = Reforms.CityProgress(c, _dom, _side, _lv), owner = owners.TryGetValue(c, out ParliamentClan pc) ? pc : null };
                r.stance = Reforms.StanceOf(stances, c, quad);
                r.who = who.TryGetValue(c, out string w) && !string.IsNullOrEmpty(w) ? w : c.leader?.clan?.name ?? "";
                bool oppose = Reforms.Resists(r.stance);
                if (r.f >= 0.999f) r.mark = oppose ? CityMark.Dissent : CityMark.Done;
                else if (oppose) r.mark = CityMark.Resist;
                else if (st == ReformState.Active) r.mark = reach.Contains(c) ? CityMark.Active : CityMark.Unreached;
                // 已推行一级里没推满的城（多为新征服的城）视为未推及
                else r.mark = st == ReformState.Done ? CityMark.Unreached : CityMark.Support;
                r.f *= 1f - lost;
                _rows.Add(r);
            }
        }

        static void Panel()
        {
            RectTransform panel = Sliced(_body, "ui/special/windowInnerSliced", PadX, PanelY, RowW, PanelH);
            Collect();
            ReformLevel level = Reforms.Level(_dom, _side, _lv);
            ReformState st = SelState;

            // 标题区
            RectTransform frame = Rect(_body, LeftX, PanelY + 6f, 22f, 22f, Hex("#2c2f29"));
            frame.gameObject.AddComponent<Outline>().effectColor = Edge;
            Icon(frame, level.dom == Reforms.Relief ? Reforms.Icon : Reforms.DomainIcons[level.domain], 3f, 3f, 16f);
            Text(_body, LM.Get(level.Name), LeftX + 28f, PanelY + 4f, 200f, 14f, 12, Gold, TextAnchor.MiddleLeft, true);
            Text(_body, Fit(LM.Get(level.Desc), 7, LeftW - 130f), LeftX + 28f, PanelY + 18.5f, LeftW - 130f, 10f, 7, Muted, TextAnchor.MiddleLeft);
            (string verdict, Color vc) = Verdict(st);
            float right = LeftX + LeftW, infoX = LeftX + 28f + Measure(LM.Get(level.Name), 12, true) + 8f;
            if (level.dom != Reforms.Relief) Resistance(level, st, infoX, right - Measure(verdict, 9, true) - 6f - infoX);
            if (verdict.Length > 0) Text(_body, verdict, right - 160f, PanelY + 4f, 160f, 14f, 9, vc, TextAnchor.MiddleRight, true);
            float effectW = Buttons(st, right, PanelY + 22f) - LeftX - 6f;
            Effects(level, LeftX, PanelY + 30.5f, effectW);

            // 人口方格
            RectTransform gridBox = Rect(_body, LeftX, GridY, LeftW, GridH, GridBack);
            gridBox.gameObject.AddComponent<Outline>().effectColor = Edge;
            RectTransform img = Box(gridBox, 1f, 1f, LeftW - 2f, GridH - 2f, "grid");
            _grid = img.gameObject.AddComponent<RawImage>();
            _grid.raycastTarget = true;
            Layout();
            Paint();

            // 城市条
            _strip = Box(_body, LeftX, StripY, LeftW, StripH, "strip");
            Strip();

            // 疆域地图
            Map(PadX + RowW - MapW - 8f, PanelY + 6f, MapW, PanelH - 12f);
        }

        // ---- 效果行 ----

        static readonly Color Gain = Hex("#8fe07a"), Loss = Hex("#ff8f7a");

        static readonly Dictionary<string, string> EffectIcons = new Dictionary<string, string>
        {
            { "vd_rf_e_city_income", "iconMoney" }, { "vd_rf_e_treasury_income", "iconMoney" }, { "vd_rf_e_tribute", "iconTax" },
            { "vd_rf_e_works_cost", "iconBuildings" }, { "vd_rf_e_guard_damage", "iconDamage" }, { "vd_rf_e_local_damage", "iconDamage" },
            { "vd_rf_e_guard_quota", "iconArmy" }, { "vd_rf_e_local_quota", "iconArmy" }, { "vd_rf_e_governance", "iconVillages" },
            { "vd_rf_e_overreach", "iconStewardship" }, { "vd_rf_e_efficiency", "iconStewardship" }, { "vd_rf_e_vassal_favor", "iconDiplomacy" },
            { "vd_rf_e_integration", "vd_integ_unity" }, { "vd_rf_e_independence", "vd_power_incite_independence" }, { "vd_rf_e_ruler_mandate", "vd_power_mandate" },
            { "vd_rf_e_no_assimilation", "iconCulture" }, { "vd_rf_e_reform_speed", "vd_gov_wreath" }, { "vd_rf_e_harsh_land", "iconSeedDesert" },
            { "vd_rf_e_decay", "vd_power_mandate" }, { "vd_rf_e_decay_to_scar", "vd_power_mandate" }
        };

        // 数值为负即为利的效果；其余效果为正即为利
        static readonly HashSet<string> LowerIsBetter = new HashSet<string> { "vd_rf_e_works_cost", "vd_rf_e_dissent", "vd_rf_e_decay" };

        static bool IsGain(ReformEffect pEffect) =>
            pEffect.value == 0f ? pEffect.key != "vd_rf_e_no_assimilation" && pEffect.key != "vd_rf_e_decay_to_scar" : pEffect.value > 0f != LowerIsBetter.Contains(pEffect.key);

        // 只列该级独有的效果，各级通用的行政效率梯度见卡片悬停；放不下时缩小字号与间距
        static void Effects(ReformLevel pLevel, float pX, float pY, float pW)
        {
            const float iconW = 10f;
            var items = new List<(string icon, string label, string value, Color color)>();
            foreach (ReformEffect e in pLevel.effects)
            {
                string label = LocalizedTextManager.stringExists(e.key + "_short") ? e.key + "_short" : e.key;
                float v = e.value + (e.key == "vd_rf_e_efficiency" ? Reforms.GradientOf(pLevel.dom, pLevel.side, pLevel.lv) : 0f);
                items.Add((EffectIcons.TryGetValue(e.key, out string icon) ? icon : "iconLoyalty", LM.Get(label), v == 0f ? "" : Signed(v) + e.unit, IsGain(e) ? Gain : Loss));
            }
            int size = 7;
            float gap = 7f;
            while (size > 5 && Width() > pW) { size--; gap -= 1.5f; }
            float Width()
            {
                float total = -gap;
                foreach (var i in items) total += iconW + 2f + Measure(i.label, size) + (i.value.Length > 0 ? 2.5f + Measure(i.value, size + 1, true) : 0f) + gap;
                return total;
            }
            float x = pX;
            foreach (var i in items)
            {
                Icon(_body, "ui/Icons/" + i.icon, x, pY + 1f, iconW);
                x += iconW + 2f;
                float w = Measure(i.label, size);
                Text(_body, i.label, x, pY, w, 12f, size, i.value.Length > 0 ? Muted : i.color, TextAnchor.MiddleLeft);
                x += w;
                if (i.value.Length > 0)
                {
                    x += 2.5f;
                    w = Measure(i.value, size + 1, true);
                    Text(_body, i.value, x, pY, w, 12f, size + 1, i.color, TextAnchor.MiddleLeft, true);
                    x += w;
                }
                x += gap;
            }
        }

        // 推动改革的集团、反对的人口比例，以及其中被统治者压制的部分；未解锁时不写反对
        static void Resistance(ReformLevel pLevel, ReformState pState, float pX, float pW)
        {
            string sponsor = pState == ReformState.Active ? Reforms.Sponsor(_kingdom) : null;
            string text = sponsor != null ? LM.Get("vd_rf_sponsor").Replace("$who$", sponsor) : "";
            float share = pState == ReformState.Locked ? 0f : Reforms.Opposition(_kingdom, Reforms.QuadOf(_dom, _side));
            int oppose = Mathf.RoundToInt(share * 100f);
            if (oppose > 0)
            {
                int held = Mathf.RoundToInt(Mathf.Min(share, Reforms.Subdue(_kingdom, pLevel.domain)) * 100f);
                text += (text.Length > 0 ? " · " : "") + LM.Get("vd_rf_oppose").Replace("$n$", oppose.ToString());
                if (held > 0)
                    text += LM.Get((held >= oppose ? "vd_rf_subdue_all" : "vd_rf_subdue") + (Government.IsRepublic(_kingdom) ? "_republic" : "")).Replace("$n$", held.ToString());
            }
            if (text.Length == 0) return;
            int size = Largest(new List<string> { text }, 7, 5, pW);
            Text(_body, Fit(text, size, pW), pX, PanelY + 5f, pW, 14f, size, Muted, TextAnchor.MiddleLeft);
        }

        // ---- 结论与按钮 ----

        static (string, Color) Verdict(ReformState pState)
        {
            if (pState == ReformState.Locked) return ("", Muted);
            bool opposed = Reforms.Opposed(_kingdom, _dom, _side, _lv);
            if (pState == ReformState.Done)
            {
                if (Reforms.Level(_kingdom, _dom, _side) != _lv) return (LM.Get("vd_rf_verdict_done"), Gold);
                if (Waning(_dom, _side)) return (LM.Get("vd_rf_verdict_waning_in").Replace("$years$", Reforms.WaneYears(_kingdom, _dom, _side).ToString()), Bad);
                if (opposed) return (LM.Get("vd_rf_verdict_waning"), Bad);
                return (LM.Get(Reforms.Erosion(_kingdom, _dom, _side) > 0f ? "vd_rf_verdict_recovering" : "vd_rf_verdict_done"), Gold);
            }
            if (opposed) return (LM.Get(pState == ReformState.Active ? "vd_rf_verdict_receding" : "vd_rf_verdict_opposed"), Bad);
            if (Reforms.Stalled(_kingdom, _dom, _side, _lv)) return (LM.Get("vd_rf_verdict_stalled"), Bad);
            string years = Reforms.ForecastYears(_kingdom, _dom, _side, _lv).ToString();
            return (LM.Get("vd_rf_verdict_years").Replace("$years$", years), pState == ReformState.Active ? Gold : Muted);
        }

        const float ButtonW = 46f, ButtonH = 15f;

        // 返回按钮组左缘，无按钮时为右边界
        static float Buttons(ReformState pState, float pRight, float pY)
        {
            var list = new List<(string key, string sprite, System.Action act)>();
            // 反对过半的结论旁给出议会入口，便于查看反对者
            if (pState != ReformState.Locked && Reforms.Opposed(_kingdom, _dom, _side, _lv))
                list.Add(("vd_parliament", "ui/special/special_buttonGray", () => ParliamentWindow.Open(_kingdom)));
            if (pState == ReformState.Open && Reforms.CanStart(_kingdom, _dom, _side, _lv))
                list.Add(("vd_rf_btn_start", "ui/special/special_buttonRed", () => Reforms.Start(_kingdom, _dom, _side, _lv)));
            else if (pState == ReformState.Active)
            {
                list.Add(("vd_rf_btn_enact", "ui/special/special_buttonRed", () =>
                {
                    Reforms.Enact(_kingdom);
                    _sweep = SweepAct;
                    _enacted = true;
                }));
                list.Add(("vd_rf_btn_halt", "ui/special/special_buttonGray", () => Reforms.Halt(_kingdom)));
            }
            else if (pState == ReformState.Done && Reforms.CanAbolish(_kingdom, _dom, _side, _lv))
                list.Add(("vd_rf_btn_abolish", "ui/special/special_buttonGray", () =>
                {
                    Reforms.Abolish(_kingdom, _dom, _side, _lv);
                    _sweep = SweepAct;
                }));
            if (list.Count == 0) return pRight;
            float left = pRight - list.Count * ButtonW - (list.Count - 1) * 4f, x = left;
            foreach (var (key, sprite, act) in list)
            {
                RectTransform b = Button(_body, x, pY, ButtonW, ButtonH, sprite, () =>
                {
                    act();
                    if (!_shell.IsOpen) return;
                    _body.Reset();
                    Refresh();
                });
                Text(b, LM.Get(key), 0f, 0f, ButtonW, ButtonH, 8, Color.white, TextAnchor.MiddleCenter, true);
                x += ButtonW + 4f;
            }
            return left;
        }

        // ---- 人口方格 ----

        static int Band(CityMark pMark) =>
            pMark == CityMark.Active || pMark == CityMark.Support ? 1 : pMark == CityMark.Unreached ? 2
            : pMark == CityMark.Dissent || pMark == CityMark.Resist ? OpposedBand : 0;

        const int OpposedBand = 3, SubduedBand = 4;

        // 反对者排在最末
        static int Rank(int pBand) => pBand == OpposedBand ? SubduedBand + 1 : pBand;

        // 格数对应全国人口，按状态连续排列：已推满、推行中、未推及、被压制、反对。
        // 被压制者推行到之前为灰，推行后与其他人一样转金；仍在反对者不论进度一律为红，与中线对照即知净反对是否过半
        static void Layout()
        {
            int total = 0;
            foreach (CityRow r in _rows) total += r.pop;
            var order = new List<CityRow>(_rows);
            order.Sort((a, b) => b.pop.CompareTo(a.pop));
            int n = order.Count;
            var counts = new int[n];
            var rest = new List<(float frac, int i)>();
            int used = 0;
            for (int i = 0; i < n; i++)
            {
                float exact = total > 0 ? (float)order[i].pop / total * Cells : 0f;
                counts[i] = Mathf.Max(order[i].pop > 0 ? 1 : 0, Mathf.FloorToInt(exact));
                used += counts[i];
                rest.Add((exact - Mathf.Floor(exact), i));
            }
            rest.Sort((a, b) => b.frac.CompareTo(a.frac));
            for (int j = 0; used < Cells && j < rest.Count; j++, used++) counts[rest[j].i]++;
            while (used > Cells)
            {
                int max = 0;
                for (int i = 1; i < n; i++) if (counts[i] > counts[max]) max = i;
                counts[max]--;
                used--;
            }
            var seq = new List<(int band, int order, CityRow row)>(Cells);
            int subdued = Mathf.RoundToInt(Reforms.Subdue(_kingdom, Reforms.DomainOf(_dom, _side, _lv)) * Cells);
            for (int i = 0; i < n; i++)
            {
                CityRow r = order[i];
                bool against = Band(r.mark) == OpposedBand;
                int held = against ? Mathf.Min(subdued, counts[i]) : 0;
                subdued -= held;
                r.held = held * 2 > counts[i];
                int calm = against ? held : counts[i], lit = Mathf.RoundToInt(calm * r.f);
                int idle = against ? SubduedBand : r.mark == CityMark.Done ? 2 : Band(r.mark);
                for (int m = 0; m < counts[i]; m++) seq.Add((m < lit ? 0 : m < calm ? idle : OpposedBand, seq.Count, r));
            }
            // List.Sort 不稳定：同一色带内按原次序排，保证一城的格子连成一片
            seq.Sort((a, b) => a.band != b.band ? Rank(a.band).CompareTo(Rank(b.band)) : a.order.CompareTo(b.order));
            for (int i = 0; i < Cells; i++)
            {
                int c = i / GridRows, rr = i % GridRows;
                int row = c % 2 == 1 ? GridRows - 1 - rr : rr;
                int cell = row * GridCols + c;
                _cellOwner[cell] = i < seq.Count ? seq[i].row : null;
                _cellBand[cell] = i < seq.Count ? seq[i].band : 2;
            }
        }

        static void Paint()
        {
            int w = GridCols * CellPx, h = GridRows * CellPx;
            if (_gridTex == null || _gridTex.width != w)
            {
                _gridTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            }
            var px = new Color32[w * h];
            Color32 back = GridBack;
            for (int i = 0; i < px.Length; i++) px[i] = back;
            for (int cell = 0; cell < Cells; cell++)
            {
                int col = cell % GridCols, row = cell / GridCols;
                CityRow owner = _cellOwner[cell];
                bool lit = owner != null && _live != null && owner.city == _live;
                Color32 c = (lit ? BandLit : BandColors)[_cellBand[cell]];
                for (int y = 0; y < CellPx - 1; y++)
                {
                    int ty = h - 1 - (row * CellPx + y);
                    for (int x = 0; x < CellPx - 1; x++) px[ty * w + col * CellPx + x] = c;
                }
            }
            // 中线：方格按列蛇形排布，前一半格子恰为左半边
            Color32 half = HalfLine;
            int hx = GridCols / 2 * CellPx - 1;
            for (int y = 0; y < h; y++) px[y * w + hx] = half;
            _gridTex.SetPixels32(px);
            _gridTex.Apply();
            if (_grid != null) _grid.texture = _gridTex;
        }

        // ---- 城市条 ----

        static City Shown => _hover != null && _hover.isAlive() && _hover.kingdom == _kingdom ? _hover : _kingdom.capital;

        static void Strip()
        {
            if (_strip == null) return;
            Clear(_strip);
            City c = Shown;
            if (c == null) return;
            CityRow r = _rows.Find(x => x.city == c);
            if (r == null) return;
            RectTransform back = Sliced(_strip, "ui/special/windowInnerSliced", 0f, 0f, LeftW, StripH);
            float av = StripH - 8f;
            // 首都城主未必是统治者
            Actor leader = c.isCapitalCity() && _kingdom.king != null ? _kingdom.king : c.leader;
            Avatar(back, leader, 4f, 4f, av);
            float x = av + 10f;
            string line = c.name + (c.isCapitalCity() ? " · " + LM.Get("vd_rf_capital") : "") + " · " + LM.Get("vd_rf_people").Replace("$count$", r.pop.ToString());
            Text(back, line, x, 3f, LeftW - x - 90f, 11f, 8, Ink, TextAnchor.MiddleLeft, true);
            string owner = leader != null ? LM.Get(c.isCapitalCity() ? (Government.IsRepublic(_kingdom) ? "vd_rf_city_consul" : "vd_rf_city_monarch") : "vd_rf_city_lord") + " " + leader.getName() : "";
            Text(back, owner, x, 13.5f, LeftW - x - 90f, 10f, 7, Muted, TextAnchor.MiddleLeft);
            Clan clan = leader?.clan;
            if (clan != null)
            {
                string faction = r.owner != null ? " <color=" + Tag(Muted) + ">·</color> " + LM.Get(ParliamentWindow.FactionKey(r.owner.faction, _kingdom)) : "";
                Text(back, clan.name + faction, x, 23.5f, LeftW - x - 90f, 10f, 7, ClanText(clan), TextAnchor.MiddleLeft);
            }
            bool blank = r.mark == CityMark.Support || r.mark == CityMark.Unreached
                || r.mark == CityMark.Resist && r.f <= 0f && SelState != ReformState.Active;
            string big = blank ? "—" : Mathf.RoundToInt(r.f * 100f) + "%";
            Color bigC = !r.held && (r.mark == CityMark.Resist || r.mark == CityMark.Dissent) ? Bad : r.held && r.f > 0f ? Gold : r.mark == CityMark.Done || r.mark == CityMark.Active ? Gold : Muted;
            Text(back, big, LeftW - 96f, 2f, 90f, 18f, 13, bigC, TextAnchor.MiddleRight, true);
            Text(back, StatusText(r), LeftW - 180f, 22f, 174f, 10f, 7, Muted, TextAnchor.MiddleRight);
        }

        static string StatusText(CityRow pRow)
        {
            // 反对者另有标记，其余城市只分赞成与中立
            string side = LM.Get(pRow.stance > 0f ? "vd_rf_city_pro" : "vd_rf_city_neutral").Replace("$who$", pRow.who);
            switch (pRow.mark)
            {
                case CityMark.Done: return LM.Get("vd_rf_city_done");
                case CityMark.Dissent: return LM.Get("vd_rf_city_dissent").Replace("$who$", pRow.who);
                case CityMark.Resist:
                    return SelState == ReformState.Active && !Reforms.Opposed(_kingdom, _dom, _side, _lv)
                        ? LM.Get("vd_rf_city_resist").Replace("$who$", pRow.who)
                        : LM.Get("vd_rf_city_con").Replace("$who$", pRow.who);
                case CityMark.Unreached: return LM.Get("vd_rf_city_unreached").Replace("$side$", side);
                case CityMark.Active:
                {
                    if (Reforms.Opposed(_kingdom, _dom, _side, _lv)) return LM.Get("vd_rf_verdict_receding");
                    if (Reforms.Stalled(_kingdom, _dom, _side, _lv)) return LM.Get("vd_rf_verdict_stalled");
                    float need = _lv - Reforms.Adoption(pRow.city, _dom, _side);
                    int years = Mathf.Max(1, Mathf.CeilToInt(need / Mathf.Max(Reforms.Rate(_kingdom, Reforms.Pace(_kingdom, _dom, _side, _lv)), 0.001f) - 0.0001f));
                    return LM.Get("vd_rf_city_active").Replace("$years$", years.ToString());
                }
                default: return side;
            }
        }

        // ---- 指针：悬停方格或地图上的城即切换，移开后城市条与地图保留最后看过的城，方格不再提亮 ----

        // 开发命令固定悬停对象时不读真实指针
        internal static bool DevFreeze;

        internal static void DevHover(City pCity, bool pLive)
        {
            DevFreeze = pCity != null;
            if (pCity == null) return;
            _hover = pCity;
            _live = pLive ? pCity : null;
            Paint();
            Strip();
            MapRing();
        }

        static void Pointer()
        {
            if (DevFreeze) return;
            City over = null;
            if (_grid != null && Over(_grid.rectTransform, out Vector2 g))
            {
                int col = Mathf.Clamp(Mathf.FloorToInt(g.x * GridCols), 0, GridCols - 1);
                int row = Mathf.Clamp(Mathf.FloorToInt((1f - g.y) * GridRows), 0, GridRows - 1);
                over = _cellOwner[row * GridCols + col]?.city;
            }
            else if (_map != null && Over(_map.rectTransform, out Vector2 m)) over = MapCity(m);
            if (over != _live)
            {
                _live = over;
                Paint();
            }
            if (over != null && over != _hover)
            {
                _hover = over;
                Strip();
                MapRing();
            }
        }

        // 指针在矩形内时给出 0–1 的归一化坐标（左下为原点）
        static bool Over(RectTransform pRect, out Vector2 pNorm)
        {
            pNorm = Vector2.zero;
            Canvas canvas = pRect.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(pRect, Input.mousePosition, cam, out Vector2 local)) return false;
            UnityEngine.Rect r = pRect.rect;
            if (!r.Contains(local)) return false;
            pNorm = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
            return true;
        }
    }
}
