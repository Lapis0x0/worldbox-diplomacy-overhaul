using System.Collections.Generic;
using System.Text;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    public static partial class ElectionWindow
    {
        static City FindCity(long pId)
        {
            if (pId < 0) return null;
            foreach (City c in _kingdom.getCities())
            {
                if (c.id == pId) return c;
            }
            return null;
        }

        static City ShownCity()
        {
            City c = FindCity(_hover) ?? FindCity(_city);
            if (c != null) return c;
            foreach (City x in _kingdom.getCities())
            {
                if (x.isCapitalCity()) return x;
            }
            foreach (City x in _kingdom.getCities()) return x;
            return null;
        }

        static Actor Owner(City pCity)
        {
            if (pCity.isCapitalCity() && _kingdom.hasKing() && _kingdom.king.isAlive()) return _kingdom.king;
            return pCity.leader != null && pCity.leader.isAlive() ? pCity.leader : null;
        }

        static long OwnerClan(City pCity)
        {
            Actor o = pCity != null ? Owner(pCity) : null;
            return o != null && o.hasClan() ? o.clan.id : -1;
        }

        static string MapKey()
        {
            var sb = new StringBuilder().Append(_kingdom.id).Append('|');
            foreach (City c in _kingdom.getCities())
                sb.Append(c.id).Append(':').Append(c.zones.Count).Append(':').Append(OwnerClan(c)).Append(c.isCapitalCity() ? "c" : "").Append(',');
            return sb.ToString();
        }

        static readonly RealmMap _realm = new RealmMap();
        static bool _drawn;
        static readonly Dictionary<long, GameObject> _marks = new Dictionary<long, GameObject>();
        static long _appliedHighlight = -2, _appliedCity = -2;

        static void BuildMap()
        {
            _marks.Clear();
            _drawn = false;
            _appliedHighlight = _appliedCity = -2;
            float y = Top + 23f, h = MapH;
            RectTransform slot = Sliced(_map, Slot, RightX, y, RightW, h);
            float mw = RightW - 6f, mh = h - 6f;
            RectTransform box = Rect(slot, 3f, 3f, mw, mh, Sea);
            // 仅在打开窗口、疆域或城主氏族变化时执行，强制重建以反映地形改动
            if (!_realm.Build(_kingdom, mw / mh, true)) return;
            _drawn = true;
            RectTransform img = Box(box, 0f, 0f, mw, mh, "map");
            RawImage image = img.gameObject.AddComponent<RawImage>();
            image.texture = _realm.texture;
            image.raycastTarget = true;
            img.gameObject.AddComponent<MapPointer>();

            foreach (City c in _kingdom.getCities())
            {
                Vector2 at = _realm.Point(c);
                RectTransform mark = Box(box, at.x * mw - 6f, (1f - at.y) * mh - 6f, 12f, 12f, "mark");
                if (c.isCapitalCity()) Icon(mark, IconPath, 1f, 1f, 10f);
                else Swatch(mark, 4f, 4f, 4f, Ink, 1f);
                _marks[c.id] = Frame(mark, -1f).gameObject;
            }
        }

        static float MapH => H - 12f - DetailH - 4f - (Top + 23f);

        static void ApplyMap()
        {
            if (!_drawn) return;
            long hl = _clan;
            City shown = ShownCity();
            long shownId = shown != null ? shown.id : -1;
            if (hl == _appliedHighlight && shownId == _appliedCity) return;
            if (hl != _appliedHighlight)
            {
                var paints = new RealmMap.CityPaint[_realm.cities.Count];
                for (int i = 0; i < paints.Length; i++)
                {
                    City c = _realm.cities[i];
                    Actor o = Owner(c);
                    Color color = o != null && o.hasClan() ? ClanColor(o.clan) : Vacant;
                    if (hl >= 0 && OwnerClan(c) != hl) color = Color.Lerp(color, Edge, 0.6f);
                    paints[i].dark = color;
                }
                _realm.Paint(paints);
            }
            foreach (KeyValuePair<long, GameObject> m in _marks)
            {
                if (m.Value != null) m.Value.SetActive(m.Key == shownId);
            }
            _appliedHighlight = hl;
            _appliedCity = shownId;
        }

        // 归一化坐标，左下为原点
        internal static City CityAt(Vector2 pNorm)
        {
            City c = _drawn ? _realm.CityAt(pNorm) : null;
            return c != null && c.isAlive() && c.kingdom == _kingdom ? c : null;
        }

        internal static void Hover(City pCity)
        {
            long id = pCity != null ? pCity.id : -1;
            if (id == _hover) return;
            _hover = id;
            Refresh();
        }

        // 点击城市选中其氏族，再次点击同一座城或点击空白处取消
        internal static void Click(City pCity)
        {
            bool off = pCity == null || pCity.id == _city;
            _city = off ? -1 : pCity.id;
            _clan = off ? -1 : OwnerClan(pCity);
            Refresh();
        }

        // 自席位或名单选中氏族时，聚焦其议席最多的城
        static void SelectClan(long pClan)
        {
            bool off = pClan == _clan;
            _clan = off ? -1 : pClan;
            _city = -1;
            int best = -1;
            if (!off)
                foreach (City c in _kingdom.getCities())
                {
                    int seats = OwnerClan(c) == pClan ? Parliament.CitySeats(c) : -1;
                    if (seats <= best) continue;
                    best = seats;
                    _city = c.id;
                }
            Refresh();
        }

        const float DetailH = 62f;

        static string DetailKey(City pCity)
        {
            if (pCity == null) return "";
            Actor o = Owner(pCity);
            var sb = new StringBuilder().Append(pCity.id).Append('|').Append(pCity.data.name).Append('|').Append(pCity.getPopulationPeople()).Append('|');
            if (o != null) sb.Append(o.data.id).Append(':').Append(o.getAge()).Append(':').Append(OwnerClan(pCity));
            long clan = OwnerClan(pCity);
            foreach (City c in _kingdom.getCities())
            {
                if (OwnerClan(c) == clan) sb.Append(',').Append(c.id).Append(':').Append(Parliament.CitySeats(c));
            }
            return sb.ToString();
        }

        static void BuildDetail(City pCity)
        {
            if (pCity == null) return;
            float y = H - 12f - DetailH;
            RectTransform slot = Sliced(_detail, Slot, RightX, y, RightW, DetailH);
            Actor o = Owner(pCity);
            var parts = new List<string> { pCity.data.name };
            if (pCity.isCapitalCity()) parts.Add(LM.Get("vd_election_capital"));
            parts.Add(LM.Get("vd_election_people").Replace("$n$", pCity.getPopulationPeople().ToString()));
            parts.Add(LM.Get("vd_election_city_seats").Replace("$n$", Parliament.CitySeats(pCity).ToString()));
            float tx = o != null ? 40f : 8f, tw = RightW - tx - 8f;
            Text(slot, Fit(string.Join(" · ", parts), 6, tw), tx, 5f, tw, 10f, 6, Muted, TextAnchor.MiddleLeft);
            if (o == null) return;
            Avatar(slot, o, 7f, 5f, 26f);
            string role = o == _kingdom.king ? Government.RulerTitle(_kingdom) : LM.Get("vd_election_leader");
            Text(slot, Fit(role + " " + o.getName() + " · " + Age(o), 8, tw), tx, 16f, tw, 13f, 8, Color.white, TextAnchor.MiddleLeft);

            Rect(slot, 6f, 36f, RightW - 12f, 1f, Line);
            if (!o.hasClan()) return;
            int cities = 0, seats = 0;
            foreach (City c in _kingdom.getCities())
            {
                if (OwnerClan(c) != o.clan.id) continue;
                cities++;
                seats += Parliament.CitySeats(c);
            }
            ClanBanner(slot, o.clan, 10f, 40f, 12f, 19f);
            string stats = LM.Get("vd_election_clan_cities").Replace("$n$", cities.ToString()) + " · " + LM.Get("vd_election_city_seats").Replace("$n$", seats.ToString());
            float sw = Measure(stats, 6) + 4f;
            Text(slot, Fit(ClanName(o.clan), 7, RightW - 34f - sw - 8f), 28f, 40f, RightW - 34f - sw, 18f, 7, ClanText(o.clan), TextAnchor.MiddleLeft);
            Text(slot, stats, RightW - 8f - sw, 40f, sw, 18f, 6, Muted, TextAnchor.MiddleRight);
        }
    }

    public class MapPointer : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler, UnityEngine.EventSystems.IPointerClickHandler
    {
        bool _inside;
        Camera _camera;

        City At(Vector2 pScreen)
        {
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, pScreen, _camera, out Vector2 local)) return null;
            return ElectionWindow.CityAt(UnityEngine.Rect.PointToNormalized(rt.rect, local));
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
        {
            _inside = true;
            _camera = e.enterEventCamera;
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
        {
            _inside = false;
            ElectionWindow.Hover(null);
        }

        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => ElectionWindow.Click(At(e.position));

        void Update()
        {
            if (_inside) ElectionWindow.Hover(At(Input.mousePosition));
        }
    }
}
