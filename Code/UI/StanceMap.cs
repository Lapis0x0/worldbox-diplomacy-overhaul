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

        struct Area
        {
            public Bloc bloc;
            public List<Vector2> hull;
            public BlocShape fill;
            public Text label;
        }

        public readonly Kingdom kingdom;
        readonly List<ParliamentClan> _clans;
        readonly List<Bloc> _blocs;
        readonly RectTransform _map;
        readonly Vector2 _center, _radius;
        readonly List<Area> _areas = new List<Area>();
        readonly Dictionary<long, List<GameObject>> _dots = new Dictionary<long, List<GameObject>>();
        RectTransform _live;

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
            _areas.Add(new Area { bloc = pBloc, hull = BlocShape.ConvexHull(points), fill = fill, label = label });
            return (fill, edge);
        }

        // 王室另附皇冠，其余氏族的 crown 为空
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
            return (dot, pClan.ruling ? Icon(pParent, RulerTitles.CrownIcon(kingdom), pAt.x - 5f, pAt.y - size / 2f - 10f - pCrownGap, 10f) : null);
        }

        // 以金边突出 pClan；pDragging 时按拖动目标 pTarget（政见特质约束前的立场）绘制预览。返回约束后的立场与松手结果
        public (float x, float y, Outcome outcome) Highlight(ParliamentClan pClan, Vector2 pTarget, bool pDragging)
        {
            if (_live != null)
            {
                _live.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_live.gameObject);
            }
            _live = Box(_map, 0f, 0f, _map.sizeDelta.x, _map.sizeDelta.y, "live");
            if (_dots.TryGetValue(pClan.Key, out List<GameObject> own))
                foreach (GameObject g in own) g.SetActive(false);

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

        static bool Inside(List<Vector2> pHull, Vector2 pPoint)
        {
            int n = pHull.Count;
            if (n == 0) return false;
            float best = float.MaxValue;
            int pos = 0, neg = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = pHull[i], ab = pHull[(i + 1) % n] - a, ap = pPoint - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector2.Distance(ap, ab * t));
                float c = ab.x * ap.y - ab.y * ap.x;
                if (c > 0f) pos++;
                else if (c < 0f) neg++;
            }
            return best <= HullPad || (n >= 3 && (pos == 0 || neg == 0));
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

        public static bool Moved(ParliamentClan pClan) => pClan?.branch != null && (pClan.branch.gx != 0f || pClan.branch.gy != 0f);

        // 清零神意，集团归属不变
        public static void Reset(ParliamentClan pClan)
        {
            if (Dragging || pClan?.branch == null) return;
            pClan.branch.gx = pClan.branch.gy = 0f;
            Branches.SaveVoice(pClan.branch);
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
        public ParliamentClan Nearest(Vector2 pAt, float pRange, long pPrefer = -1)
        {
            ParliamentClan best = null;
            float dist = pRange;
            foreach (ParliamentClan pc in _clans)
            {
                float d = Vector2.Distance(At(pc), pAt);
                if (d > (pc.Key == pPrefer ? pRange : dist)) continue;
                if (pc.Key == pPrefer) return pc;
                dist = d;
                best = pc;
            }
            return best;
        }
    }

    public class StanceDrag : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public StanceMap map;
        // 按下处可拖动的氏族，无则返回空
        public Func<Vector2, ParliamentClan> grab;
        public Action<ParliamentClan> begin;
        public Action<ParliamentClan, Vector2> move, drop;
        public Action<Vector2> click;
        // 拖动途中界面关闭：落点作废，下次打开须重绘
        public Action cancel;

        ParliamentClan _clan;
        Vector2 _offset, _down;
        bool _moved, _passed;
        ScrollRect _scroll;

        Vector2 Local(PointerEventData pEvent)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, pEvent.position, pEvent.pressEventCamera, out Vector2 v);
            return new Vector2(v.x, -v.y);
        }

        void Guard(Action pAction)
        {
            if (!Safety.On(Sys.Interface)) return;
            try { pAction(); }
            catch (Exception e)
            {
                StanceMap.Dragging = false;
                _clan = null;
                Safety.Fail(Sys.Interface, "立场坐标图拖动", e);
            }
        }

        public void OnPointerDown(PointerEventData pEvent)
        {
            if (pEvent.button != PointerEventData.InputButton.Left) return;
            _moved = _passed = false;
            _down = Local(pEvent);
            _clan = null;
            Guard(() =>
            {
                _clan = map.kingdom.isAlive() ? grab(_down) : null;
                if (_clan == null) return;
                _offset = map.At(_clan) - _down;
                StanceMap.Dragging = true;
            });
        }

        public void OnPointerUp(PointerEventData pEvent)
        {
            if (pEvent.button != PointerEventData.InputButton.Left || _moved || _passed) return;
            if (_clan != null) StanceMap.Dragging = false;
            _clan = null;
            Guard(() => click(Local(pEvent)));
        }

        // 未抓住氏族时把拖动交还给窗口滚动
        public void OnInitializePotentialDrag(PointerEventData pEvent)
        {
            _scroll = GetComponentInParent<ScrollRect>();
            _scroll?.OnInitializePotentialDrag(pEvent);
        }

        public void OnBeginDrag(PointerEventData pEvent)
        {
            if (_clan != null) return;
            _passed = true;
            if (_scroll == null) return;
            pEvent.pointerDrag = _scroll.gameObject;
            _scroll.OnBeginDrag(pEvent);
        }

        public void OnDrag(PointerEventData pEvent)
        {
            if (_clan == null) return;
            Vector2 at = Local(pEvent);
            if (!_moved)
            {
                if (Vector2.Distance(at, _down) <= StanceMap.Still) return;
                _moved = true;
                Guard(() => begin?.Invoke(_clan));
                if (_clan == null) return;
            }
            Guard(() => move(_clan, map.ToStance(at + _offset)));
        }

        public void OnEndDrag(PointerEventData pEvent)
        {
            if (_clan == null) return;
            ParliamentClan clan = _clan;
            _clan = null;
            StanceMap.Dragging = false;
            if (_moved) Guard(() => drop(clan, map.ToStance(Local(pEvent) + _offset)));
        }

        void OnDisable()
        {
            if (_clan == null) return;
            _clan = null;
            StanceMap.Dragging = false;
            Guard(() => cancel());
        }
    }
}
