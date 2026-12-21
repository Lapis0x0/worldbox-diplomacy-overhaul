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

        // 城市状态：推满、推行中、倒退、抵制、未推及；未开始的一级按立场预览为赞成、反对
        enum CityMark { Done, Active, Regress, Resist, Unreached, Support, Oppose }

        class CityRow
        {
            public City city;
            public int pop;
            public float f;
            public CityMark mark;
            public float stance;
            public string who;
            public ParliamentClan owner;
        }

        static readonly Color[] BandColors = { Hex("#e0a22a"), Hex("#5a4416"), Hex("#6a3418"), Hex("#3a3628"), Hex("#7a2e22"), Hex("#4e2620") };
        static readonly Color[] BandLit = { Hex("#ffe08a"), Hex("#9a7428"), Hex("#a8582c"), Hex("#6a6552"), Hex("#c0503a"), Hex("#8a4436") };
        static readonly Color GridBack = Hex("#1a1c17");

        static readonly List<CityRow> _rows = new List<CityRow>();
        static Dictionary<City, float> _stances = new Dictionary<City, float>();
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
            Dictionary<City, float> stances = Reforms.Stances(_kingdom, out Dictionary<City, string> who, owners);
            _stances = stances;
            foreach (City c in _kingdom.getCities())
            {
                var r = new CityRow { city = c, pop = Reforms.Population(c), f = Reforms.CityProgress(c, _dom, _side, _lv), owner = owners.TryGetValue(c, out ParliamentClan pc) ? pc : null };
                r.stance = Reforms.StanceToward(stances.TryGetValue(c, out float s) ? s : 0f, _side);
                r.who = who.TryGetValue(c, out string w) && !string.IsNullOrEmpty(w) ? w : c.leader?.clan?.name ?? "";
                bool resist = Reforms.Resists(r.stance);
                if (st == ReformState.Active || st == ReformState.Done)
                {
                    if (r.f >= 0.999f) r.mark = st == ReformState.Done && Reforms.RegressesAt(c, _dom, _side, _lv) ? CityMark.Regress : CityMark.Done;
                    else if (r.f > 0f && Reforms.Regressing(c, _dom, _side)) r.mark = CityMark.Regress;
                    // 已推行而非议程的一级不再推进，未推满的城一律视为未推及
                    else if (st == ReformState.Done) r.mark = CityMark.Unreached;
                    else if (resist) r.mark = CityMark.Resist;
                    else r.mark = r.f > 0f ? CityMark.Active : CityMark.Unreached;
                }
                else r.mark = resist ? CityMark.Oppose : CityMark.Support;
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
            Icon(frame, Reforms.DomainIcons[_dom], 3f, 3f, 16f);
            Text(_body, LM.Get(level.Name), LeftX + 28f, PanelY + 4f, 200f, 14f, 10, Gold, TextAnchor.MiddleLeft);
            Text(_body, Fit(LM.Get(level.Desc), 6, LeftW - 150f), LeftX + 28f, PanelY + 18f, LeftW - 150f, 10f, 6, Muted, TextAnchor.MiddleLeft);
            string effect = EffectLine(_dom, _side, _lv);
            Text(_body, Fit(effect, 7, LeftW - 120f), LeftX, PanelY + 30f, LeftW - 120f, 12f, 7, Ink, TextAnchor.MiddleLeft);
            (string verdict, Color vc) = Verdict(st);
            float right = LeftX + LeftW;
            if (verdict.Length > 0) Text(_body, verdict, right - 160f, PanelY + 4f, 160f, 14f, 8, vc, TextAnchor.MiddleRight);
            Buttons(st, right, PanelY + 22f);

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

        // ---- 结论与按钮 ----

        static float Projected()
        {
            float sum = 0f;
            int total = 0;
            foreach (CityRow r in _rows)
            {
                total += r.pop;
                sum += r.pop * (Reforms.Resists(r.stance) ? r.f : 1f);
            }
            return total > 0 ? sum / total : 0f;
        }

        static (string, Color) Verdict(ReformState pState)
        {
            if (!Reforms.Eligible(_kingdom)) return (LM.Get("vd_rf_verdict_paused"), Bad);
            if (pState == ReformState.Locked) return ("", Muted);
            float cov = Reforms.Coverage(_kingdom, _dom, _side, _lv), proj = Projected();
            int total = 0;
            foreach (CityRow r in _rows) total += r.pop;
            if (pState == ReformState.Done)
            {
                if (!Reforms.Regressing(_kingdom, _dom, _side, _lv)) return (LM.Get("vd_rf_verdict_done"), Gold);
                float loss = 0f;
                foreach (CityRow r in _rows) if (r.mark == CityMark.Regress) loss += r.pop * 0.1f;
                float per = total > 0 ? loss / total : 0f;
                int years = Mathf.Max(1, Mathf.CeilToInt((cov - Reforms.Threshold) / Mathf.Max(per, 0.001f)));
                return (LM.Get("vd_rf_verdict_lapse").Replace("$years$", years.ToString()), Bad);
            }
            if (pState == ReformState.Active)
            {
                // 覆盖过半即生效，议程继续向余下城市推开
                if (cov >= Reforms.Threshold) return (LM.Get("vd_rf_verdict_effective"), Gold);
                if (proj < Reforms.Threshold) return (LM.Get("vd_rf_verdict_fail"), Bad);
                return (LM.Get("vd_rf_verdict_years").Replace("$years$", YearsTo(Reforms.Threshold, cov, total).ToString()), Gold);
            }
            return proj >= Reforms.Threshold ? (LM.Get("vd_rf_verdict_success"), Gold) : (LM.Get("vd_rf_verdict_fail"), Bad);
        }

        // 按当年各城推进速度估算覆盖率到达目标所需年数（不计拨款中断与统治者更替）
        static int YearsTo(float pTarget, float pFrom, int pTotal)
        {
            Dictionary<City, float> stances = _stances;
            float ruler = Reforms.RulerFactor(_kingdom), eff = Reforms.EfficiencyFactor(_kingdom);
            float gain = 0f;
            foreach (CityRow r in _rows)
            {
                if (r.f >= 0.999f || Reforms.Resists(r.stance)) continue;
                float rate = Reforms.Rate(_kingdom, r.city, _side, stances.TryGetValue(r.city, out float s) ? s : 0f, ruler, eff);
                gain += r.pop * Mathf.Min(rate, 1f - r.f) * (r.f > 0f ? 1f : 0.5f);
            }
            float per = pTotal > 0 ? gain / pTotal : 0f;
            return Mathf.Max(1, Mathf.CeilToInt((pTarget - pFrom) / Mathf.Max(per, 0.001f)));
        }

        const float ButtonW = 46f, ButtonH = 15f;

        static void Buttons(ReformState pState, float pRight, float pY)
        {
            var list = new List<(string key, string sprite, System.Action act)>();
            if (pState == ReformState.Open && Reforms.CanStart(_kingdom, _dom, _side, _lv))
                list.Add(("vd_rf_btn_start", "ui/special/special_buttonRed", () => Reforms.Start(_kingdom, _dom, _side, _lv)));
            else if (pState == ReformState.Active)
            {
                if (Reforms.Eligible(_kingdom))
                    list.Add(("vd_rf_btn_enact", "ui/special/special_buttonRed", () => Reforms.Enact(_kingdom)));
                list.Add(("vd_rf_btn_halt", "ui/special/special_buttonGray", () => Reforms.Halt(_kingdom)));
            }
            else if (pState == ReformState.Done && Reforms.CanAbolish(_kingdom, _dom, _side, _lv))
                list.Add(("vd_rf_btn_abolish", "ui/special/special_buttonGray", () => Reforms.Abolish(_kingdom, _dom, _side, _lv)));
            float x = pRight - list.Count * ButtonW - (list.Count - 1) * 4f;
            foreach (var (key, sprite, act) in list)
            {
                RectTransform b = Button(_body, x, pY, ButtonW, ButtonH, sprite, () =>
                {
                    act();
                    _key = null;
                    Refresh();
                });
                Text(b, LM.Get(key), 0f, 0f, ButtonW, ButtonH, 7, Color.white, TextAnchor.MiddleCenter);
                x += ButtonW + 4f;
            }
        }

        // ---- 人口方格 ----

        static int Band(CityMark pMark) =>
            pMark == CityMark.Active || pMark == CityMark.Support ? 1 : pMark == CityMark.Regress ? 2 : pMark == CityMark.Unreached ? 3
            : pMark == CityMark.Resist ? 4 : pMark == CityMark.Oppose ? 5 : 0;

        // 格数对应全国人口，按状态连续排列：已接受者、推行中未轮到者、倒退者、未推及者、抵制者、反对者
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
            for (int i = 0; i < n; i++)
            {
                CityRow r = order[i];
                int lit = Mathf.RoundToInt(counts[i] * r.f);
                for (int m = 0; m < counts[i]; m++) seq.Add((m < lit ? 0 : Band(r.mark), seq.Count, r));
            }
            // List.Sort 不稳定：同一色带内按原次序排，保证一城的格子连成一片
            seq.Sort((a, b) => a.band != b.band ? a.band.CompareTo(b.band) : a.order.CompareTo(b.order));
            for (int i = 0; i < Cells; i++)
            {
                int c = i / GridRows, rr = i % GridRows;
                int row = c % 2 == 1 ? GridRows - 1 - rr : rr;
                int cell = row * GridCols + c;
                _cellOwner[cell] = i < seq.Count ? seq[i].row : null;
                _cellBand[cell] = i < seq.Count ? seq[i].band : 3;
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
            Avatar(back, c.leader, 4f, 4f, av);
            float x = av + 10f;
            string line = c.name + (c.isCapitalCity() ? " · " + LM.Get("vd_rf_capital") : "") + " · " + LM.Get("vd_rf_people").Replace("$count$", r.pop.ToString());
            Text(back, line, x, 3f, LeftW - x - 90f, 11f, 7, Ink, TextAnchor.MiddleLeft);
            Actor leader = c.leader;
            string owner = leader != null ? LM.Get(c.isCapitalCity() ? (Government.IsRepublic(_kingdom) ? "vd_rf_city_consul" : "vd_rf_city_monarch") : "vd_rf_city_lord") + " " + leader.getName() : "";
            Text(back, owner, x, 14f, LeftW - x - 90f, 10f, 6, Muted, TextAnchor.MiddleLeft);
            Clan clan = leader?.clan;
            if (clan != null)
            {
                string faction = r.owner != null ? " <color=" + Tag(Muted) + ">·</color> " + LM.Get(ParliamentWindow.FactionKey(r.owner.faction, _kingdom)) : "";
                Text(back, clan.name + faction, x, 24f, LeftW - x - 90f, 10f, 6, ClanText(clan), TextAnchor.MiddleLeft);
            }
            bool blank = r.mark == CityMark.Support || r.mark == CityMark.Oppose || r.mark == CityMark.Unreached;
            string big = blank ? "—" : Mathf.RoundToInt(r.f * 100f) + "%";
            Color bigC = r.mark == CityMark.Resist || r.mark == CityMark.Regress ? Bad : r.mark == CityMark.Done || r.mark == CityMark.Active ? Gold : Muted;
            Text(back, big, LeftW - 96f, 2f, 90f, 18f, 12, bigC, TextAnchor.MiddleRight);
            Text(back, StatusText(r), LeftW - 160f, 22f, 154f, 10f, 6, Muted, TextAnchor.MiddleRight);
        }

        static string StatusText(CityRow pRow)
        {
            bool pro = pRow.stance > 0f;
            string side = LM.Get(pro ? "vd_rf_city_pro" : "vd_rf_city_con").Replace("$who$", pRow.who);
            switch (pRow.mark)
            {
                case CityMark.Done: return LM.Get("vd_rf_city_done");
                case CityMark.Regress: return LM.Get("vd_rf_city_regress");
                case CityMark.Resist: return LM.Get("vd_rf_city_resist").Replace("$who$", pRow.who);
                case CityMark.Unreached: return LM.Get("vd_rf_city_unreached").Replace("$side$", side);
                case CityMark.Active:
                {
                    Dictionary<City, float> stances = _stances;
                    float rate = Reforms.Rate(_kingdom, pRow.city, _side, stances.TryGetValue(pRow.city, out float s) ? s : 0f,
                        Reforms.RulerFactor(_kingdom), Reforms.EfficiencyFactor(_kingdom));
                    int years = Mathf.Max(1, Mathf.CeilToInt((1f - pRow.f) / Mathf.Max(rate, 0.001f)));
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
