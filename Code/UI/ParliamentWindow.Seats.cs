using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    public static partial class ParliamentWindow
    {
        const float ListW = 176f, RowH = 15f, ListY = Top + 24f + 146f;
        const float ListH = H - 14f - ListY, CompassSize = LeftW - ListW - 4f;

        static void ClanList(List<ParliamentClan> pClans)
        {
            List<Unit> units = ListUnits(pClans);
            int rows = 0;
            foreach (Unit u in units) rows += u.bloc != null ? u.members.Count + 1 : 1;
            RectTransform content = Scroll("scroll_clans", LeftX, ListY, ListW, ListH, rows * (RowH + 2f));
            float ry = 0f;
            foreach (Unit u in units)
            {
                if (u.bloc == null)
                {
                    ClanRow(content, u.members[0], 0f, ry);
                    ry += RowH + 2f;
                    continue;
                }
                Bloc b = u.bloc;
                long key = b.Key;
                Color color = BlocColor(b);
                RectTransform row = Button(content, 0f, ry, ListW - 6f, RowH, Slot, () => Select(key));
                Bar(row, 6f, (RowH - 9f) / 2f, color);
                Text(row, UiKit.Fit(Blocs.Name(b), 7, 90f), 16f, 0f, 90f, RowH, 7, color, TextAnchor.MiddleLeft);
                Text(row, LM.Get(FactionKey(b.faction, _kingdom)), 108f, 0f, 36f, RowH, 6, Muted, TextAnchor.MiddleLeft);
                Text(row, b.seats.ToString(), ListW - 40f, 0f, 28f, RowH, 7, Gold, TextAnchor.MiddleRight);
                _section.frames[key] = Frame(row, -1f).gameObject;
                ry += RowH + 2f;
                foreach (ParliamentClan m in b.members)
                {
                    ClanRow(content, m, MemberIndent, ry);
                    ry += RowH + 2f;
                }
            }
        }

        const float MemberIndent = 8f;

        static void ClanRow(RectTransform pContent, ParliamentClan pc, float pIndent, float pY)
        {
            long id = pc.Key;
            RectTransform row = Button(pContent, pIndent, pY, ListW - 6f - pIndent, RowH, Slot, () => Select(id));
            Swatch(row, 6f, (RowH - 6f) / 2f, 6f, FactionColor(pc.faction), 1f);
            string tag = Tag(pc);
            float nameW = 90f - pIndent;
            float tagW = tag != null ? Measure(tag, 6) + 3f : 0f;
            string name = UiKit.Fit(pc.clan.name, 7, nameW - tagW);
            Text(row, name, 16f, 0f, nameW, RowH, 7, Ink, TextAnchor.MiddleLeft);
            if (tag != null) Text(row, tag, 16f + Measure(name, 7) + 3f, 0f, 30f, RowH, 6, Gold, TextAnchor.MiddleLeft);
            Text(row, LM.Get(FactionKey(pc.faction, _kingdom)), 108f - pIndent, 0f, 36f, RowH, 6, Muted, TextAnchor.MiddleLeft);
            Text(row, pc.seats.ToString(), ListW - 40f - pIndent, 0f, 28f, RowH, 7, Gold, TextAnchor.MiddleRight);
            _section.frames[id] = Frame(row, -1f).gameObject;
        }

        static void Bar(RectTransform pParent, float pX, float pY, Color pColor)
        {
            RectTransform bar = UiKit.Rect(pParent, pX, pY, 3f, 9f, pColor);
            var outline = bar.gameObject.AddComponent<Outline>();
            outline.effectColor = Edge;
            outline.effectDistance = new Vector2(0.5f, -0.5f);
        }

        class Unit
        {
            public Bloc bloc;
            public List<ParliamentClan> members;
            public Faction faction;
            public int seats;
        }

        static List<Unit> Units(List<ParliamentClan> pClans, bool pBlocs = true)
        {
            var units = new List<Unit>();
            if (pBlocs)
                foreach (Bloc b in _blocs) units.Add(new Unit { bloc = b, members = b.members, faction = b.faction, seats = b.seats });
            foreach (ParliamentClan pc in pClans)
                if (!pBlocs || !_blocOf.ContainsKey(pc.Key)) units.Add(new Unit { members = new List<ParliamentClan> { pc }, faction = pc.faction, seats = pc.seats });
            units.Sort((a, b) =>
            {
                int fa = Parliament.FactionOrder(a.faction), fb = Parliament.FactionOrder(b.faction);
                return fa != fb ? fa.CompareTo(fb) : b.seats.CompareTo(a.seats);
            });
            return units;
        }

        // 集团模式席位排序：按派系从激进至保守排序，同派系内按所属集团的议席加权派系均值排列，使跨相邻派系的集团在交界处连成一块；连续同集团或无集团氏族各自合并为一段。
        static List<Unit> SeatRuns(List<ParliamentClan> pClans)
        {
            var lean = new Dictionary<long, float>();
            foreach (Bloc b in _blocs)
            {
                float sum = 0f;
                int seats = 0;
                foreach (ParliamentClan m in b.members)
                {
                    sum += Parliament.FactionOrder(m.faction) * m.seats;
                    seats += m.seats;
                }
                lean[b.Key] = seats > 0 ? sum / seats : 0f;
            }
            long BlocKey(ParliamentClan pc) => _blocOf.TryGetValue(pc.Key, out long k) ? k : -1;
            float Lean(ParliamentClan pc) => _blocOf.TryGetValue(pc.Key, out long k) ? lean[k] : Parliament.FactionOrder(pc.faction);
            var order = new List<ParliamentClan>(pClans);
            order.Sort((x, y) =>
            {
                int c = Parliament.FactionOrder(x.faction).CompareTo(Parliament.FactionOrder(y.faction));
                if (c == 0) c = Lean(x).CompareTo(Lean(y));
                if (c == 0) c = BlocKey(x).CompareTo(BlocKey(y));
                if (c == 0) c = y.seats.CompareTo(x.seats);
                return c != 0 ? c : x.Key.CompareTo(y.Key);
            });
            var runs = new List<Unit>();
            foreach (ParliamentClan pc in order)
            {
                long key = BlocKey(pc);
                Bloc bloc = key < 0 ? null : _blocs.Find(b => b.Key == key);
                Unit last = runs.Count > 0 ? runs[runs.Count - 1] : null;
                if (last != null && last.bloc == bloc)
                {
                    last.members.Add(pc);
                    last.seats += pc.seats;
                }
                else runs.Add(new Unit { bloc = bloc, members = new List<ParliamentClan> { pc }, faction = pc.faction, seats = pc.seats });
            }
            return runs;
        }

        static List<Unit> ListUnits(List<ParliamentClan> pClans)
        {
            List<Unit> list = Units(pClans);
            int at = 0;
            foreach (System.Predicate<ParliamentClan> match in new System.Predicate<ParliamentClan>[] { c => c.ruling, c => c.cadet })
            {
                int i = list.FindIndex(u => u.members.Exists(match));
                if (i < at) continue;
                Unit u = list[i];
                list.RemoveAt(i);
                list.Insert(at++, u);
            }
            return list;
        }

        static string Tag(ParliamentClan pClan)
        {
            if (pClan.ruling) return LM.Get(Government.IsRepublic(_kingdom) ? "vd_parliament_ruling" : "vd_parliament_royal");
            return pClan.cadet ? LM.Get("vd_parliament_cadet") : null;
        }

        internal static string FactionKey(Faction pFaction, Kingdom pKingdom)
        {
            string key = "vd_faction_" + pFaction.ToString().ToLowerInvariant();
            bool republic = pKingdom != null && Government.IsRepublic(pKingdom);
            if (republic && (pFaction == Faction.Royalist || pFaction == Faction.Republican)) key += "_republic";
            return key;
        }

        const float RingBand = 11f;

        static void Hemicycle(List<ParliamentClan> pClans, float pX, float pY)
        {
            const float aw = 262f, ah = 132f;
            RectTransform area = Box(_parent, pX + 2f, pY, aw, ah);
            bool blocs = _showBlocs && _blocs.Count > 0;
            List<Unit> units = blocs ? SeatRuns(pClans) : Units(pClans, false);
            var segments = new List<int>();
            var segmentOf = new int[units.Count];
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].bloc != null || i == 0 || units[i - 1].bloc != null) segments.Add(0);
                segmentOf[i] = segments.Count - 1;
                segments[segments.Count - 1] += units[i].seats;
            }
            List<Vector3> seats = SeatLayout(segments.ToArray(), aw, ah, blocs ? RingBand : 0f, out float size, out Ring ring, out float[] bounds);
            var ranges = new List<(Unit unit, int first, int end)>();
            int s = 0;
            foreach (Unit u in units)
            {
                int first = s;
                s = Mathf.Min(seats.Count, s + u.seats);
                ranges.Add((u, first, s));
            }

            float rIn = ring.rIn - size / 2f - 2f, rOut = ring.rOut + size / 2f + 2f;
            var arcs = new List<(Bloc bloc, float t1, float t2)>();
            for (int i = 0; i < ranges.Count; i++)
            {
                var (u, first, end) = ranges[i];
                if (u.bloc == null || end <= first) continue;
                int seg = segmentOf[i];
                float t1 = bounds[seg], t2 = bounds[seg + 1];
                float pad1 = seg == 0 ? size / 2f + 2f : 0f, pad2 = seg == segments.Count - 1 ? size / 2f + 2f : 0f;
                BlocShape shape = Shape(area, aw, ah, BlocColor(u.bloc));
                shape.Sector(ring.cx, ring.cy, rIn, rOut, t1, t2, pad1, pad2);
                DimShape(u.bloc, shape, BlocAlpha, BlocDim);
                BlocShape border = Shape(area, aw, ah, BlocColor(u.bloc), BorderAlpha);
                border.stroke = BorderWidth;
                border.Sector(ring.cx, ring.cy, rIn, rOut, t1, t2, pad1, pad2);
                DimShape(u.bloc, border, BorderAlpha, BorderDim);
                arcs.Add((u.bloc, t1, t2));
            }

            var owners = new long[seats.Count];
            s = 0;
            foreach (var (u, _, _) in ranges)
                foreach (ParliamentClan pc in u.members)
                {
                    Color color = FactionColor(pc.faction);
                    for (int i = 0; i < pc.seats && s < seats.Count; i++, s++)
                    {
                        Dimmable(pc, Swatch(area, seats[s].x - size / 2f, seats[s].y - size / 2f, size, color, 1f), 0.25f);
                        owners[s] = pc.Key;
                    }
                }
            PointClicks(area, seats, owners, size);
            RingNames(area, arcs, ring, rOut + 5f);

            string label, text;
            Color top;
            Bloc largest = null;
            if (blocs)
                foreach (Bloc b in _blocs)
                    if (largest == null || b.seats > largest.seats) largest = b;
            if (largest != null)
            {
                label = LM.Get("vd_parliament_largest_bloc");
                text = largest.city + " " + largest.seats;
                top = BlocColor(largest);
            }
            else
            {
                var bySeats = new Dictionary<Faction, int>();
                foreach (ParliamentClan pc in pClans) bySeats[pc.faction] = (bySeats.TryGetValue(pc.faction, out int n) ? n : 0) + pc.seats;
                Faction f = Faction.Royalist;
                int topSeats = -1;
                foreach (KeyValuePair<Faction, int> pair in bySeats)
                {
                    if (pair.Value > topSeats) { f = pair.Key; topSeats = pair.Value; }
                }
                label = LM.Get("vd_parliament_largest");
                text = LM.Get(FactionKey(f, _kingdom)) + " " + topSeats;
                top = FactionColor(f);
            }
            Text(area, label, 0f, ah - 34f, aw, 10f, 6, Muted, TextAnchor.MiddleCenter);
            Text(area, text, 0f, ah - 24f, aw, 18f, 14, top, TextAnchor.MiddleCenter);
        }

        static void BlocToggle(float pX, float pY)
        {
            RectTransform button = Button(_parent, pX, pY, ToggleW, 10f, null, () =>
            {
                _showBlocs = !_showBlocs;
                Refresh();
            });
            ToggleIcon dot = PowerButton.get("clan_layer")?.transform.Find("ToggleIcon")?.GetComponent<ToggleIcon>();
            Sprite sprite = dot == null ? null : _showBlocs ? dot.spriteON : dot.spriteOFF;
            // 视觉对齐：字形视觉中心低于文本框中线，圆点下移 3px。
            if (sprite != null) UiKit.Picture(button, sprite, 0f, 3f, 9f, 9f);
            Text(button, LM.Get("vd_parliament_show_blocs"), 11f, 0f, ToggleW - 11f, 10f, 6, _showBlocs ? Color.white : Muted, TextAnchor.MiddleLeft);
        }

        internal const float ToggleW = 39f;

        const float BlocAlpha = StanceMap.BlocAlpha, BlocDim = 0.08f, BorderAlpha = StanceMap.EdgeAlpha, BorderDim = 0.2f, BorderWidth = 1f;

        static BlocShape Shape(RectTransform pParent, float pW, float pH, Color pColor, float pAlpha = BlocAlpha)
        {
            RectTransform rt = Box(pParent, 0f, 0f, pW, pH, "bloc");
            BlocShape shape = rt.gameObject.AddComponent<BlocShape>();
            shape.color = new Color(pColor.r, pColor.g, pColor.b, pAlpha);
            shape.raycastTarget = false;
            return shape;
        }

        // 集团名沿外环居中逐字排布；与左侧已排名称冲突时退回为魁首城市名，仍冲突则省略。
        static void RingNames(RectTransform pArea, List<(Bloc bloc, float t1, float t2)> pArcs, Ring pRing, float pRadius)
        {
            const int font = 6;
            const float limit = 0.05f;
            float edge = Mathf.PI + limit;
            foreach (var (b, t1, t2) in pArcs)
            {
                string placed = null;
                float hi = 0f;
                foreach (string name in new[] { Blocs.Name(b), b.city })
                {
                    if (string.IsNullOrEmpty(name)) continue;
                    float half = Measure(name, font) / 2f / pRadius, mid = (t1 + t2) / 2f;
                    float h = Mathf.Min(mid + half, Mathf.PI + limit), l = h - 2f * half;
                    if (l < -limit)
                    {
                        l = -limit;
                        h = l + 2f * half;
                    }
                    if (h > edge) continue;
                    placed = name;
                    hi = h;
                    edge = l - 3f / pRadius;
                    break;
                }
                if (placed == null) continue;
                Color color = BlocColor(b);
                float along = 0f;
                foreach (char c in placed)
                {
                    float w = Measure(c.ToString(), font);
                    float t = hi - (along + w / 2f) / pRadius;
                    along += w;
                    float x = pRing.cx + pRadius * Mathf.Cos(t), y = pRing.cy - pRadius * Mathf.Sin(t);
                    RectTransform rt = Text(pArea, c.ToString(), 0f, 0f, 12f, 12f, font, color, TextAnchor.MiddleCenter);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(x, -y);
                    rt.localEulerAngles = new Vector3(0f, 0f, t * Mathf.Rad2Deg - 90f);
                    DimShape(b, rt.GetComponent<Graphic>(), 1f, 0.3f);
                }
            }
        }

        static void PointClicks(RectTransform pArea, List<Vector3> pSeats, long[] pOwners, float pSize)
        {
            Image hit = pArea.GetComponent<Image>();
            if (hit == null)
            {
                hit = pArea.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
            }
            hit.raycastTarget = true;
            var trigger = pArea.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var click = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick };
            click.callback.AddListener(data =>
            {
                var e = (UnityEngine.EventSystems.PointerEventData)data;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(pArea, e.position, e.pressEventCamera, out Vector2 local)) return;
                var point = new Vector2(local.x, -local.y);
                int best = -1;
                float bestDist = pSize;
                for (int i = 0; i < pSeats.Count; i++)
                {
                    float d = Vector2.Distance(point, pSeats[i]);
                    if (d < bestDist) { bestDist = d; best = i; }
                }
                if (best >= 0) Select(pOwners[best]);
            });
            trigger.triggers.Add(click);
        }

        static void Compass(List<ParliamentClan> pClans, float pX, float pY, float pW, float pH)
        {
            RectTransform slot = Sliced(_parent, "ui/special/windowInnerSlicedRound", pX, pY, pW, pH);
            float cx = pW / 2f, cy = pH / 2f;
            Rect(slot, cx - 0.5f, 8f, 1f, pH - 16f, Line);
            Rect(slot, 4f, cy - 0.5f, pW - 8f, 1f, Line);
            Text(slot, LM.Get("vd_parliament_central"), 0f, 1f, pW, 8f, 5, Muted, TextAnchor.MiddleCenter);
            Text(slot, LM.Get("vd_parliament_local"), 0f, pH - 9f, pW, 8f, 5, Muted, TextAnchor.MiddleCenter);
            Text(slot, LM.Get("vd_parliament_radical"), 4f, cy - 9f, 30f, 8f, 5, Muted, TextAnchor.MiddleLeft);
            Text(slot, LM.Get("vd_parliament_conservative"), pW - 34f, cy - 9f, 30f, 8f, 5, Muted, TextAnchor.MiddleRight);
            var map = new StanceMap(slot, new Vector2(pW / 2f - 8f, pH / 2f - 12f), _kingdom, pClans, _blocs);
            foreach (Bloc b in _blocs)
            {
                (BlocShape fill, BlocShape edge) = map.DrawBloc(b, false);
                DimShape(b, fill, BlocAlpha, BlocDim);
                DimShape(b, edge, BorderAlpha, BorderDim);
            }
            foreach (ParliamentClan pc in pClans)
            {
                (RectTransform dot, RectTransform crown) = map.DrawClan(pc);
                Dimmable(pc, dot, 0.3f);
                if (crown != null) Dimmable(pc, crown, 0.3f);
            }
            Text hint = Text(_parent, "", pX, pY + pH + 3f, pW, 30f, 6, Muted, TextAnchor.UpperCenter).GetComponent<Text>();
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;

            slot.name = "vd_stance_map";
            slot.GetComponent<Image>().raycastTarget = true;
            StanceDrag drag = slot.gameObject.AddComponent<StanceDrag>();
            drag.map = map;
            drag.grab = p =>
            {
                ParliamentClan pc = map.Nearest(p, GrabDist, _selected);
                return pc?.branch != null ? pc : null;
            };
            drag.begin = pc =>
            {
                if (_selected != pc.Key) _selected = -1;
                _dragged = pc.Key;
                _will.root.gameObject.SetActive(false);
                ApplySelection();
            };
            drag.move = (pc, p) => (hint.text, hint.color) = map.Describe(pc, map.Highlight(pc, p, true).outcome);
            drag.drop = (pc, p) =>
            {
                map.Commit(pc, p);
                _compass.key = null;
                Refresh();
            };
            drag.click = p =>
            {
                ParliamentClan pc = map.Nearest(p, GrabDist);
                if (pc != null) Select(pc.Key);
            };
            drag.cancel = () => _compass.key = null;
        }

        const float GrabDist = 8f, ResetW = 34f, ResetH = 11f;

        // 坐标图下方：被拖动过的氏族与「复原」。优先取选中的氏族，未选中时取最近拖动的一家
        static ParliamentClan WillTarget(List<ParliamentClan> pClans)
        {
            long key = _selected >= 0 ? _selected : _dragged;
            ParliamentClan pc = key >= 0 ? pClans.Find(c => c.Key == key) : null;
            return StanceMap.Moved(pc) ? pc : null;
        }

        static void Will(ParliamentClan pClan)
        {
            if (pClan == null) return;
            float x = LeftX + ListW + 4f, y = ListY + CompassSize + 3f, w = CompassSize - ResetW - 3f;
            Text(_parent, UiKit.Fit(pClan.clan.name, 6, w), x, y, w, ResetH, 6, Muted, TextAnchor.MiddleLeft);
            RectTransform reset = Button(_parent, x + CompassSize - ResetW, y, ResetW, ResetH, "ui/special/special_buttonGray", () =>
            {
                StanceMap.Reset(pClan);
                Refresh();
            });
            reset.name = "vd_stance_reset";
            Text(reset, LM.Get("vd_clan_pol_reset"), 0f, 0f, ResetW, ResetH, 6, Color.white, TextAnchor.MiddleCenter);
        }

        static void Dimmable(ParliamentClan pClan, RectTransform pTarget, float pAlpha)
        {
            _section.dims.Add(new Dim
            {
                clan = pClan.Key, bloc = _blocOf.TryGetValue(pClan.Key, out long b) ? b : -1, graphic = pTarget.GetComponent<Graphic>(),
                outline = pTarget.GetComponent<Outline>(), alpha = pAlpha, lit = 1f
            });
        }

        static void DimShape(Bloc pBloc, Graphic pGraphic, float pLit, float pDim)
        {
            _section.dims.Add(new Dim { clan = -1, bloc = pBloc.Key, shape = true, graphic = pGraphic, alpha = pDim, lit = pLit });
        }
    }
}
