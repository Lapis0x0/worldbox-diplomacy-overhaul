using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    // 疆域地图：以区块为像素绘制本国疆域，按所选改革在各城的状态上色
    public static partial class ReformWindow
    {
        const int ZonePx = 3, MapMargin = 2;
        static readonly Color Water = Hex("#2f5f9e"), Land = Hex("#5e665a"), CityEdge = Hex("#1a1a18");

        static RawImage _map;
        static Texture2D _mapTex;
        static int _mapX0, _mapY0, _mapW, _mapH;
        static TileZone[,] _mapZones;
        static RectTransform _ring, _mapBox;
        static readonly Dictionary<City, Color> _cityColor = new Dictionary<City, Color>();

        static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.Clamp01(t));

        static Color MarkColor(CityRow r)
        {
            if (r.held) return Mix(BandLit[SubduedBand], DoneGold, r.f);
            switch (r.mark)
            {
                case CityMark.Done: return Mix(Hex("#3a3e33"), DoneGold, r.f);
                case CityMark.Active: return Mix(Hex("#4a4433"), Hex("#c08a26"), r.f);
                case CityMark.Dissent: return Hex("#96402f");
                case CityMark.Resist: return Hex("#96402f");
                case CityMark.Support: return Hex("#8a6a26");
                default: return Hex("#3a3e33");
            }
        }

        static void Map(float pX, float pY, float pW, float pH)
        {
            _mapBox = Rect(_body, pX, pY, pW, pH, Water);
            _mapBox.gameObject.AddComponent<Outline>().effectColor = Edge;
            _cityColor.Clear();
            foreach (CityRow r in _rows) _cityColor[r.city] = MarkColor(r);

            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            foreach (City c in _kingdom.getCities())
                foreach (TileZone z in c.zones)
                {
                    if (z.x < x0) x0 = z.x;
                    if (z.y < y0) y0 = z.y;
                    if (z.x > x1) x1 = z.x;
                    if (z.y > y1) y1 = z.y;
                }
            if (x0 > x1) return;
            ZoneCalculator zc = World.world.zone_calculator;
            // 补边使长宽比与画框一致
            int bw = x1 - x0 + 1 + 2 * MapMargin, bh = y1 - y0 + 1 + 2 * MapMargin;
            float aspect = pW / pH;
            if ((float)bw / bh < aspect) { int nw = Mathf.CeilToInt(bh * aspect); x0 -= (nw - bw) / 2; bw = nw; }
            else { int nh = Mathf.CeilToInt(bw / aspect); y0 -= (nh - bh) / 2; bh = nh; }
            x0 -= MapMargin;
            y0 -= MapMargin;
            _mapX0 = x0;
            _mapY0 = y0;
            _mapW = bw;
            _mapH = bh;
            _mapZones = new TileZone[bw, bh];
            for (int x = 0; x < bw; x++)
                for (int y = 0; y < bh; y++)
                {
                    int zx = x0 + x, zy = y0 + y;
                    if (zx < 0 || zy < 0 || zx >= zc.zones_total_x || zy >= zc.zones_total_y) continue;
                    _mapZones[x, y] = zc.getZoneUnsafe(zx, zy);
                }

            int tw = bw * ZonePx, th = bh * ZonePx;
            if (_mapTex == null || _mapTex.width != tw || _mapTex.height != th)
            {
                if (_mapTex != null) Object.Destroy(_mapTex);
                _mapTex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            }
            var px = new Color32[tw * th];
            for (int x = 0; x < bw; x++)
                for (int y = 0; y < bh; y++)
                {
                    TileZone z = _mapZones[x, y];
                    City city = z?.city;
                    Color fill = z == null || z.centerTile == null || z.centerTile.Type.liquid ? Water
                        : city != null && city.kingdom == _kingdom && _cityColor.TryGetValue(city, out Color cc) ? cc : Land;
                    bool own = city != null && city.kingdom == _kingdom;
                    for (int dx = 0; dx < ZonePx; dx++)
                        for (int dy = 0; dy < ZonePx; dy++)
                        {
                            Color c = fill;
                            // 城界：与右侧、上侧相邻区块分属不同城时描暗边
                            if (own && (dx == ZonePx - 1 && Other(x + 1, y, city) || dy == ZonePx - 1 && Other(x, y + 1, city))) c = Mix(fill, CityEdge, 0.6f);
                            px[(y * ZonePx + dy) * tw + x * ZonePx + dx] = c;
                        }
                }
            _mapTex.SetPixels32(px);
            _mapTex.Apply();
            RectTransform img = Box(_mapBox, 0f, 0f, pW, pH, "map");
            _map = img.gameObject.AddComponent<RawImage>();
            _map.texture = _mapTex;
            _map.raycastTarget = true;

            foreach (City c in _kingdom.getCities())
            {
                Vector2 at = MapPoint(c, pW, pH);
                if (c.isCapitalCity())
                {
                    RectTransform badge = Rect(_mapBox, at.x - 5f, at.y - 5f, 10f, 10f, Hex("#2c2f29"));
                    badge.gameObject.AddComponent<Outline>().effectColor = Gold;
                    Icon(badge, Reforms.Icon, 1f, 1f, 8f);
                }
                else
                {
                    RectTransform dot = Rect(_mapBox, at.x - 1.5f, at.y - 1.5f, 3f, 3f, Ink);
                    dot.gameObject.AddComponent<Outline>().effectColor = Edge;
                }
            }
            _ring = Sliced(_mapBox, "ui/special/buttonSelected", 0f, 0f, 12f, 12f);
            _ring.GetComponent<Image>().fillCenter = false;
            MapRing();
        }

        static bool Other(int pX, int pY, City pCity)
        {
            if (pX >= _mapW || pY >= _mapH) return true;
            City c = _mapZones[pX, pY]?.city;
            return c != pCity;
        }

        static Vector2 MapPoint(City pCity, float pW, float pH)
        {
            TileZone z = pCity.getTile()?.zone;
            if (z == null || _mapW == 0) return Vector2.zero;
            float fx = (z.x - _mapX0 + 0.5f) / _mapW, fy = (z.y - _mapY0 + 0.5f) / _mapH;
            return new Vector2(fx * pW, (1f - fy) * pH);
        }

        static void MapRing()
        {
            if (_ring == null || _mapBox == null) return;
            // 只圈出悬停过的城；默认显示首都时不加圈
            City c = _hover != null && _hover.isAlive() && _hover.kingdom == _kingdom ? _hover : null;
            if (c == null) { _ring.gameObject.SetActive(false); return; }
            UnityEngine.Rect r = _mapBox.rect;
            Vector2 at = MapPoint(c, r.width, r.height);
            _ring.gameObject.SetActive(true);
            _ring.anchoredPosition = new Vector2(at.x - 6f, -(at.y - 6f));
        }

        static City MapCity(Vector2 pNorm)
        {
            if (_mapZones == null) return null;
            int x = Mathf.Clamp(Mathf.FloorToInt(pNorm.x * _mapW), 0, _mapW - 1), y = Mathf.Clamp(Mathf.FloorToInt(pNorm.y * _mapH), 0, _mapH - 1);
            City c = _mapZones[x, y]?.city;
            return c != null && c.kingdom == _kingdom ? c : null;
        }
    }
}
