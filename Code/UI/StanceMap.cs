using System;
using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    // 立场坐标图，议会窗口与氏族政治页签共用：绘制集团范围与氏族，预览拖动并结算落点。
    public class StanceMap
    {
        public enum Act { None, Join, Leave, Found }

        public struct Outcome
        {
            public Act act;
            public Bloc bloc;
            public ParliamentClan partner;
        }

        // 集团底色外扩半径；落点进入此范围即视为进入集团
        const float HullPad = 6f;
        const float PairDist = 8f;
        // 位移不超过此值视为未拖动
        public const float Still = 2f;
        public const float BlocAlpha = 0.3f, EdgeAlpha = 0.8f;
        const float BlocLit = 0.55f;
        public static readonly Color GodColor = Hex("#ffd27a"), Lost = Hex("#ff8a6a");

        // 抓住氏族期间两处界面均暂停刷新，以免重建时中断拖动
        public static bool Dragging;

        public class Area
        {
            internal Bloc bloc;
            internal List<Vector2> hull;
            internal BlocShape fill, edge;
            internal Text label;
        }

        public readonly Kingdom kingdom;
        // 在宗室方块下标注名称
        public bool nameCadet;
        readonly List<ParliamentClan> _clans;
        readonly List<Bloc> _blocs;
        readonly RectTransform _map;
        readonly Vector2 _center, _radius;
        readonly List<Area> _areas = new List<Area>();
        readonly Dictionary<long, List<GameObject>> _dots = new Dictionary<long, List<GameObject>>();
        RectTransform _live, _marks;
        long _liveKey = -1;

        public StanceMap(RectTransform pMap, Vector2 pRadius, Kingdom pKingdom, List<ParliamentClan> pClans, List<Bloc> pBlocs)
        {
            _map = pMap;
            _center = pMap.sizeDelta / 2f;
            _radius = pRadius;
            kingdom = pKingdom;
            _clans = pClans;
            _blocs = pBlocs;
        }

        Vector2 At(float pX, float pY) => new Vector2(_center.x - pX * _radius.x, _center.y - pY * _radius.y);
        public Vector2 At(ParliamentClan pClan) => At(pClan.x, pClan.y);
        public Vector2 ToStance(Vector2 pMap) =>
            new Vector2(Mathf.Clamp((_center.x - pMap.x) / _radius.x, -1f, 1f), Mathf.Clamp((_center.y - pMap.y) / _radius.y, -1f, 1f));

        static float DotSize(ParliamentClan pClan) => 3f + Mathf.Sqrt(pClan.seats) * 0.45f;

        BlocShape Shape(RectTransform pParent, Color pColor, float pAlpha)
        {
            BlocShape shape = Box(pParent, 0f, 0f, _map.sizeDelta.x, _map.sizeDelta.y, "bloc").gameObject.AddComponent<BlocShape>();
            shape.color = new Color(pColor.r, pColor.g, pColor.b, pAlpha);
            shape.raycastTarget = false;
            return shape;
        }

        public (BlocShape fill, BlocShape edge) DrawBloc(Bloc pBloc, bool pLabel)
        {
            var points = new List<Vector2>();
            float top = float.MaxValue, cx = 0f;
            foreach (ParliamentClan m in pBloc.members)
            {
                Vector2 p = At(m);
                points.Add(p);
                top = Mathf.Min(top, p.y);
                cx += p.x / pBloc.members.Count;
            }
            Color color = ParliamentWindow.BlocColor(pBloc);
            BlocShape fill = Shape(_map, color, BlocAlpha), edge = Shape(_map, color, EdgeAlpha);
            fill.Hull(points, HullPad);
            edge.stroke = 1f;
            edge.Hull(points, HullPad);
            Text label = pLabel
                ? Text(_map, Blocs.Name(pBloc), cx - 40f, Mathf.Max(0f, top - HullPad - 9f), 80f, 8f, 5, color, TextAnchor.MiddleCenter).GetComponent<Text>()
                : null;
            _areas.Add(new Area { bloc = pBloc, hull = BlocShape.ConvexHull(points), fill = fill, edge = edge, label = label });
            return (fill, edge);
        }

        // crown 为王室的皇冠或宗室的名称，其余氏族为空
        public (RectTransform dot, RectTransform crown) DrawClan(ParliamentClan pClan)
        {
            (RectTransform dot, RectTransform crown) = Dot(_map, pClan, At(pClan), pClan.faction);
            var list = new List<GameObject> { dot.gameObject };
            if (crown != null) list.Add(crown.gameObject);
            _dots[pClan.Key] = list;
            return (dot, crown);
        }

        (RectTransform dot, RectTransform crown) Dot(RectTransform pParent, ParliamentClan pClan, Vector2 pAt, Faction pFaction, float pCrownGap = 0f)
        {
            float size = DotSize(pClan);
            RectTransform dot = Swatch(pParent, pAt.x - size / 2f, pAt.y - size / 2f, size, ParliamentWindow.FactionColor(pFaction), 1f);
            RectTransform crown = null;
            if (pClan.ruling) crown = Icon(pParent, RulerTitles.CrownIcon(kingdom), pAt.x - 5f, pAt.y - size / 2f - 10f - pCrownGap, 10f);
            else if (nameCadet && pClan.cadet)
                crown = Text(pParent, LM.Get("vd_parliament_cadet"), pAt.x - 20f, pAt.y + size / 2f + pCrownGap, 40f, 8f, 5, Gold, TextAnchor.MiddleCenter);
            return (dot, crown);
        }

        void ShowDot(long pKey, bool pShow)
        {
            if (_dots.TryGetValue(pKey, out List<GameObject> parts))
                foreach (GameObject g in parts) g.SetActive(pShow);
        }

        RectTransform NewLayer(ref RectTransform pLayer, string pName)
        {
            if (pLayer != null)
            {
                pLayer.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(pLayer.gameObject);
            }
            return pLayer = Box(_map, 0f, 0f, _map.sizeDelta.x, _map.sizeDelta.y, pName);
        }

        // 以金边突出 pClan；pDragging 时按拖动目标 pTarget（政见特质约束前的立场）绘制预览。返回约束后的立场与松手结果
        public (float x, float y, Outcome outcome) Highlight(ParliamentClan pClan, Vector2 pTarget, bool pDragging)
        {
            NewLayer(ref _live, "live");
            if (_liveKey != pClan.Key)
            {
                ShowDot(_liveKey, true);
                _liveKey = pClan.Key;
                ShowDot(_liveKey, false);
            }

            float x = pTarget.x, y = pTarget.y;
            Politics.Apply(pClan.clan, ref x, ref y);
            Vector2 at = At(x, y), start = At(pClan);
            Outcome o = pDragging ? Judge(pClan, at) : default;
            foreach (Area a in _areas)
            {
                bool lit = o.act == Act.Join && a.bloc == o.bloc;
                Color c = a.fill.color;
                a.fill.color = new Color(c.r, c.g, c.b, lit ? BlocLit : BlocAlpha);
                if (a.label != null) a.label.color = lit ? Color.white : ParliamentWindow.BlocColor(a.bloc);
            }
            if (o.act == Act.Found)
            {
                ParliamentClan p = o.partner;
                float sum = p.seats + pClan.seats;
                Faction f = Parliament.FactionOf((p.x * p.seats + x * pClan.seats) / sum, (p.y * p.seats + y * pClan.seats) / sum);
                Shape(_live, ParliamentWindow.FactionColor(f), BlocLit).Hull(new List<Vector2> { At(p), at }, HullPad);
            }
            if (pDragging && Vector2.Distance(start, at) > 1f)
            {
                Shape(_live, GodColor, 0.7f).Hull(new List<Vector2> { start, at }, 0.5f);
                Swatch(_live, start.x - 3f, start.y - 3f, 6f, GodColor, 0.45f);
            }
            float rim = DotSize(pClan) + 3f;
            Swatch(_live, at.x - rim / 2f, at.y - rim / 2f, rim, GodColor, 1f);
            Dot(_live, pClan, at, Parliament.FactionOf(x, y), 1.5f);
            return (x, y, o);
        }

        static bool Inside(List<Vector2> pHull, Vector2 pPoint) => Distance(pHull, pPoint, out _) <= HullPad;

        // 至凸包的距离，内部为 0；pNear 为边界上的最近点
        static float Distance(List<Vector2> pHull, Vector2 pPoint, out Vector2 pNear)
        {
            int n = pHull.Count;
            pNear = pPoint;
            float best = float.MaxValue;
            int pos = 0, neg = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = pHull[i], ab = pHull[(i + 1) % n] - a, ap = pPoint - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
                float d = Vector2.Distance(ap, ab * t);
                if (d < best)
                {
                    best = d;
                    pNear = a + ab * t;
                }
                float c = ab.x * ap.y - ab.y * ap.x;
                if (c > 0f) pos++;
                else if (c < 0f) neg++;
            }
            return n >= 3 && (pos == 0 || neg == 0) ? 0f : best;
        }

        // 玩家改动不受派系之争锁定与集团数量上限约束。
        // 未移出原集团范围时归属不变，与他集团重叠处亦然；移出后优先加入落点所在的集团，
        // 其次与紧挨的未入集团氏族结成新集团，否则退出原集团
        Outcome Judge(ParliamentClan pClan, Vector2 pAt)
        {
            var o = new Outcome();
            if (!Tune.Blocs.On || pClan.branch == null || Vector2.Distance(At(pClan), pAt) <= Still) return o;
            Bloc own = Blocs.Find(_blocs, pClan);
            foreach (Area a in _areas)
            {
                if (!Inside(a.hull, pAt)) continue;
                if (a.bloc == own) return o;
                if (o.bloc == null) o.bloc = a.bloc;
            }
            if (o.bloc == null)
            {
                float best = PairDist;
                foreach (ParliamentClan pc in _clans)
                {
                    if (pc == pClan || pc.branch == null || Blocs.Find(_blocs, pc) != null) continue;
                    float d = Vector2.Distance(At(pc), pAt);
                    if (d > best) continue;
                    best = d;
                    o.partner = pc;
                }
            }
            if (o.bloc != null) o.act = Act.Join;
            else if (o.partner != null) o.act = Act.Found;
            else if (own != null) o.act = Act.Leave;
            return o;
        }

        // 将立场改写至 pTarget 并结算集团归属；拖回原处则不作改动
        public void Commit(ParliamentClan pClan, Vector2 pTarget)
        {
            if (!kingdom.isAlive() || !ParliamentClan.Live(pClan.clan) || pClan.branch == null) return;
            float x = pTarget.x, y = pTarget.y;
            Politics.Apply(pClan.clan, ref x, ref y);
            Vector2 at = At(x, y);
            if (Vector2.Distance(At(pClan), at) <= Still) return;
            Outcome o = Judge(pClan, at);
            Parliament.SetGod(pClan, Parliament.Breakdown(kingdom, _clans, pClan), pTarget.x, pTarget.y);
            switch (o.act)
            {
                case Act.Join: Blocs.GodJoin(kingdom, o.bloc, pClan); break;
                case Act.Found: Blocs.GodFound(kingdom, pClan, o.partner); break;
                case Act.Leave: Blocs.GodLeave(kingdom, pClan); break;
            }
        }

        // ---- 拖动集团边线 ----

        const float LineRange = 2.5f;
        Area _line;
        Vector2 _lineNormal;
        readonly List<ParliamentClan> _joining = new List<ParliamentClan>(), _leaving = new List<ParliamentClan>();
        BlocShape _hover;

        public bool OnDot(ParliamentClan pClan, Vector2 pAt) => Vector2.Distance(At(pClan), pAt) <= DotSize(pClan) / 2f + 1.5f;

        // pAt 处的集团边线；多条重叠时优先 pPrefer，其次最近者
        public Area LineAt(Vector2 pAt, long pPrefer = -1)
        {
            Area best = null;
            float dist = LineRange;
            foreach (Area a in _areas)
            {
                float d = Mathf.Abs(Distance(a.hull, pAt, out _) - HullPad);
                if (d > LineRange) continue;
                if (a.bloc.Key == pPrefer) return a;
                if (d > dist) continue;
                dist = d;
                best = a;
            }
            return best;
        }

        public static long KeyOf(Area pArea) => pArea.bloc.Key;

        // 色块覆盖 pAt 的集团，无则返回 -1；重叠时取边线最近者
        public long BlocAt(Vector2 pAt)
        {
            long best = -1;
            float depth = float.MaxValue;
            foreach (Area a in _areas)
            {
                float d = Distance(a.hull, pAt, out _);
                if (d > HullPad || HullPad - d >= depth) continue;
                depth = HullPad - d;
                best = a.bloc.Key;
            }
            return best;
        }

        // 鼠标停在边线上时提亮；pArea 为空时取消
        public void HoverLine(Area pArea)
        {
            if (pArea == null)
            {
                if (_hover != null) _hover.gameObject.SetActive(false);
                return;
            }
            if (_hover == null)
            {
                _hover = Shape(_map, Color.white, 1f);
                _hover.stroke = 1.5f;
            }
            _hover.gameObject.SetActive(true);
            _hover.color = Color.Lerp(ParliamentWindow.BlocColor(pArea.bloc), Color.white, 0.5f);
            _hover.Hull(pArea.hull, HullPad);
        }

        public void GrabLine(Area pArea, Vector2 pAt)
        {
            _line = pArea;
            Distance(pArea.hull, pAt, out Vector2 near);
            _lineNormal = (pAt - near).normalized;
        }

        // 边线随指针外拉或内推并重绘；返回松手结果的说明，无变动时为空
        public (string text, Color color) MoveLine(Vector2 pAt)
        {
            _joining.Clear();
            _leaving.Clear();
            List<Vector2> hull = _line.hull;
            float d = Distance(hull, pAt, out Vector2 near);
            Vector2 direction = d > 0f ? (pAt - near) / d : -_lineNormal;
            var points = new List<Vector2>();
            // 从抓取处一侧移出为外拉；由内部穿过对侧移出仍视为内推
            if (d > HullPad && Vector2.Dot(direction, _lineNormal) > -0.5f)
            {
                points.AddRange(hull);
                points.Add(pAt - direction * HullPad);
                List<Vector2> grown = BlocShape.ConvexHull(points);
                // 原本就在色块内的他家不计入，否则重叠的集团一拉即被整个并入
                foreach (ParliamentClan pc in _clans)
                    if (pc.branch != null && !_line.bloc.Has(pc) && Inside(grown, At(pc)) && !Inside(hull, At(pc))) _joining.Add(pc);
            }
            else
            {
                foreach (ParliamentClan pc in _line.bloc.members)
                    if (Vector2.Dot(At(pc) - pAt, _lineNormal) > 0f) _leaving.Add(pc);
                points = Clip(hull, pAt - _lineNormal * HullPad, _lineNormal);
            }
            _line.fill.Hull(points, HullPad);
            _line.edge.Hull(points, HullPad);

            RectTransform layer = NewLayer(ref _marks, "marks");
            foreach (ParliamentClan pc in _joining)
            {
                float rim = DotSize(pc) + 3f;
                Vector2 at = At(pc);
                Swatch(layer, at.x - rim / 2f, at.y - rim / 2f, rim, GodColor, 1f);
                Dot(layer, pc, at, pc.faction);
            }
            foreach (ParliamentClan pc in _leaving)
            {
                float size = DotSize(pc) + 1f;
                Vector2 at = At(pc);
                Rect(layer, at.x - size / 2f, at.y - size / 2f, size, size, new Color(0.15f, 0.15f, 0.13f, 0.7f));
            }

            string name = Blocs.Name(_line.bloc);
            if (_leaving.Count > 0 && _line.bloc.members.Count - _leaving.Count < 2) return (LM.Get("vd_clan_pol_dissolve").Replace("$bloc$", name), Lost);
            List<ParliamentClan> changed = _joining.Count > 0 ? _joining : _leaving;
            if (changed.Count == 0) return (null, Color.white);
            string who = changed.Count == 1 ? changed[0].clan.name : LM.Get("vd_clan_pol_count").Replace("$count$", changed.Count.ToString());
            return (LM.Get(_joining.Count > 0 ? "vd_clan_pol_join" : "vd_clan_pol_leave").Replace("$bloc$", name) + " · " + who, _joining.Count > 0 ? GodColor : Lost);
        }

        // 凸多边形裁去 pNormal 一侧；整体被裁去时留下最内侧的一点
        static List<Vector2> Clip(List<Vector2> pHull, Vector2 pOn, Vector2 pNormal)
        {
            var kept = new List<Vector2>();
            Vector2 last = pHull[0];
            for (int i = 0; i < pHull.Count; i++)
            {
                Vector2 a = pHull[i], b = pHull[(i + 1) % pHull.Count];
                float da = Vector2.Dot(a - pOn, pNormal), db = Vector2.Dot(b - pOn, pNormal);
                if (Vector2.Dot(a - last, pNormal) < 0f) last = a;
                if (da <= 0f) kept.Add(a);
                if (da < 0f && db > 0f || da > 0f && db < 0f) kept.Add(Vector2.Lerp(a, b, da / (da - db)));
            }
            if (kept.Count == 0) kept.Add(last);
            return kept;
        }

        // 只改集团成员，各家立场不变
        public void CommitLine()
        {
            if (!kingdom.isAlive()) return;
            foreach (ParliamentClan pc in _joining)
                if (ParliamentClan.Live(pc.clan)) Blocs.GodJoin(kingdom, _line.bloc, pc);
            foreach (ParliamentClan pc in _leaving) Blocs.GodLeave(kingdom, pc);
        }

        // 松手后的集团变动；无变动时返回空
        public (string text, Color color) Describe(ParliamentClan pClan, Outcome pOutcome)
        {
            switch (pOutcome.act)
            {
                case Act.Join: return (LM.Get("vd_clan_pol_join").Replace("$bloc$", Blocs.Name(pOutcome.bloc)), GodColor);
                case Act.Found: return (LM.Get("vd_clan_pol_found").Replace("$clan$", pOutcome.partner.clan.name), GodColor);
                case Act.Leave: return (LM.Get("vd_clan_pol_leave").Replace("$bloc$", Blocs.Name(Blocs.Find(_blocs, pClan))), Lost);
                default: return (null, Color.white);
            }
        }

        // 距 pAt 最近且在 pRange 以内的氏族；pPrefer 在范围内时优先
        public ParliamentClan Nearest(Vector2 pAt, float pRange, long pPrefer = -1, Predicate<ParliamentClan> pMatch = null)
        {
            ParliamentClan best = null;
            float dist = pRange;
            foreach (ParliamentClan pc in _clans)
            {
                if (pMatch != null && !pMatch(pc)) continue;
                float d = Vector2.Distance(At(pc), pAt);
                if (d > (pc.Key == pPrefer ? pRange : dist)) continue;
                if (pc.Key == pPrefer) return pc;
                dist = d;
                best = pc;
            }
            return best;
        }
    }

    // 拖动方块改写该氏族的立场，拖动集团边线增减该集团的成员
    public class StanceDrag : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerMoveHandler, IPointerExitHandler
    {
        public StanceMap map;
        // 按下处可拖动的氏族，无则返回空
        public Func<Vector2, ParliamentClan> grab;
        // 边线重叠时优先的集团
        public Func<long> prefer;
        // 开始移动时传入氏族或集团的键
        public Action<long> begin;
        public Action<ParliamentClan, Vector2> move;
        public Action<string, Color> caption;
        public Action done;
        public Action<Vector2> click;
        // 点击集团边线，可为空
        public Action<long> clickBloc;
        // 拖动途中界面关闭：落点作废，下次打开须重绘
        public Action cancel;

        ParliamentClan _clan;
        StanceMap.Area _line;
        Vector2 _offset, _down;
        bool _moved, _passed;
        ScrollRect _scroll;

        bool Holding => _clan != null || _line != null;

        // 未按下时 pressEventCamera 为空，改取射线命中所用的相机
        Vector2 Local(PointerEventData pEvent)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, pEvent.position, pEvent.pressEventCamera ?? pEvent.enterEventCamera, out Vector2 v);
            return new Vector2(v.x, -v.y);
        }

        void Guard(Action pAction)
        {
            if (!Safety.On(Sys.Interface)) return;
            try { pAction(); }
            catch (Exception e)
            {
                Release();
                Safety.Fail(Sys.Interface, "立场坐标图拖动", e);
            }
        }

        void Release()
        {
            StanceMap.Dragging = false;
            _clan = null;
            _line = null;
        }

        // 方块上按方块处理，其次边线，再次方块附近
        StanceMap.Area LineUnder(Vector2 pAt, ParliamentClan pClan) =>
            pClan != null && map.OnDot(pClan, pAt) ? null : map.LineAt(pAt, prefer?.Invoke() ?? -1);

        public void OnPointerMove(PointerEventData pEvent) => Guard(() =>
        {
            Vector2 at = Local(pEvent);
            map.HoverLine(Holding ? null : LineUnder(at, grab(at)));
        });

        public void OnPointerExit(PointerEventData pEvent) => Guard(() => map.HoverLine(null));

        public void OnPointerDown(PointerEventData pEvent)
        {
            if (pEvent.button != PointerEventData.InputButton.Left) return;
            _moved = _passed = false;
            _down = Local(pEvent);
            _clan = null;
            _line = null;
            Guard(() =>
            {
                if (!map.kingdom.isAlive()) return;
                _clan = grab(_down);
                _line = LineUnder(_down, _clan);
                if (_line != null)
                {
                    _clan = null;
                    map.GrabLine(_line, _down);
                }
                else if (_clan != null) _offset = map.At(_clan) - _down;
                if (Holding) StanceMap.Dragging = true;
                map.HoverLine(null);
            });
        }

        public void OnPointerUp(PointerEventData pEvent)
        {
            if (pEvent.button != PointerEventData.InputButton.Left || _moved || _passed) return;
            StanceMap.Area line = _line;
            if (Holding) Release();
            Guard(() =>
            {
                if (line == null) click(Local(pEvent));
                else clickBloc?.Invoke(StanceMap.KeyOf(line));
            });
        }

        // 未抓住氏族或边线时把拖动交还给窗口滚动
        public void OnInitializePotentialDrag(PointerEventData pEvent)
        {
            _scroll = GetComponentInParent<ScrollRect>();
            _scroll?.OnInitializePotentialDrag(pEvent);
        }

        public void OnBeginDrag(PointerEventData pEvent)
        {
            if (Holding) return;
            _passed = true;
            if (_scroll == null) return;
            pEvent.pointerDrag = _scroll.gameObject;
            _scroll.OnBeginDrag(pEvent);
        }

        public void OnDrag(PointerEventData pEvent)
        {
            if (!Holding) return;
            Vector2 at = Local(pEvent);
            if (!_moved)
            {
                if (Vector2.Distance(at, _down) <= StanceMap.Still) return;
                _moved = true;
                Guard(() => begin?.Invoke(_clan?.Key ?? StanceMap.KeyOf(_line)));
                if (!Holding) return;
            }
            Guard(() => Follow(at));
        }

        void Follow(Vector2 pAt)
        {
            if (_clan != null)
            {
                move(_clan, map.ToStance(pAt + _offset));
                return;
            }
            (string text, Color color) = map.MoveLine(pAt);
            caption(text, color);
        }

        public void OnEndDrag(PointerEventData pEvent)
        {
            if (!Holding) return;
            ParliamentClan clan = _clan;
            Vector2 at = Local(pEvent);
            Release();
            if (!_moved) return;
            Guard(() =>
            {
                if (clan != null) map.Commit(clan, map.ToStance(at + _offset));
                else
                {
                    map.MoveLine(at);
                    map.CommitLine();
                }
            });
            Guard(done);
        }

        void OnDisable()
        {
            if (!Holding) return;
            Release();
            Guard(() => cancel());
        }
    }
}
