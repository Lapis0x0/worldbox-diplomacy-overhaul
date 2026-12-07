using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    // 开发命令 borders siege <城名> <秒> [国名]：挑一个挨着这座城的别国（或给定的国家），没开战就宣战，在给定秒数内把攻城进度从 0 推到 99，
    // 然后放手，进度照原版慢慢退回。看攻城推进线和战线的画法用，不让城真的易手
    static class SiegeDev
    {
        static City _city;
        static Kingdom _by;
        static float _start, _seconds;

        public static string Start(string pCity, float pSeconds, string pKingdom = null)
        {
            City city = World.world.cities.FirstOrDefault(c => c.name == pCity && !c.isRekt());
            if (city == null) return "! no city " + pCity;
            Kingdom by = pKingdom == null ? null : World.world.kingdoms.FirstOrDefault(k => k.data.name == pKingdom && k.isAlive());
            if (pKingdom != null && (by == null || by == city.kingdom)) return "! no kingdom " + pKingdom;
            if (by == null)
            foreach (TileZone zone in city.zones)
            {
                foreach (TileZone n in zone.neighbours)
                {
                    Kingdom k = n.city?.kingdom;
                    if (k != null && k != city.kingdom && k.isAlive() && k.isCiv()) { by = k; break; }
                }
                if (by != null) break;
            }
            if (by == null) return "! no neighbor kingdom for " + pCity;
            if (!by.isEnemy(city.kingdom)) World.world.diplomacy.startWar(by, city.kingdom, WarTypeLibrary.normal, false);
            _city = city;
            _by = by;
            _start = Time.unscaledTime;
            _seconds = Mathf.Max(1f, pSeconds);
            return $"  {by.name} → {city.name}（{city.kingdom.name}）{_seconds:0}s";
        }

        // borders wars <对数>：按城市数从多到少，让每个国家和一个接壤的、不属同一宗藩、还没交战的国家开战（盟友也算），凑够对数为止（测打仗时的边界开销）
        public static string Wars(int pPairs)
        {
            var lines = new List<string>();
            foreach (Kingdom k in World.world.kingdoms.Where(k => k.isAlive() && k.isCiv()).OrderByDescending(k => k.countCities()).ToList())
            {
                if (lines.Count >= pPairs) break;
                Kingdom target = null;
                foreach (City c in k.getCities())
                {
                    foreach (City n in c.neighbours_cities)
                    {
                        Kingdom o = n.kingdom;
                        if (o == null || o == k || !o.isAlive() || !o.isCiv() || Vassals.Root(o) == Vassals.Root(k) || k.isEnemy(o)) continue;
                        target = o;
                        break;
                    }
                    if (target != null) break;
                }
                if (target == null) continue;
                World.world.diplomacy.startWar(k, target, WarTypeLibrary.normal, false);
                lines.Add($"  {k.name}（{k.countCities()}）→ {target.name}（{target.countCities()}）");
            }
            return lines.Count == 0 ? "  (no new pair)" : string.Join("\n", lines);
        }

        public static bool Running => _city != null;

        // borders annex <城名> [国名]：把这座城划给给定的国家，不给就划给挨着它的一个别国（看翻牌用）
        public static string Annex(string pCity, string pKingdom)
        {
            City city = World.world.cities.FirstOrDefault(c => c.name == pCity && !c.isRekt());
            if (city == null) return "! no city " + pCity;
            Kingdom by = pKingdom != null ? World.world.kingdoms.FirstOrDefault(k => k.data.name == pKingdom && k.isAlive()) : Neighbor(city);
            if (by == null) return "! no kingdom for " + pCity;
            string from = city.kingdom?.name;
            // 取消选中的神力，录动画时不叠外交神力的高亮
            PowerButtonSelector.instance?.unselectAll();
            city.joinAnotherKingdom(by);
            WorldTile tile = city.getTile();
            return $"  {city.name}：{from} → {by.name} at {tile?.x} {tile?.y}";
        }

        static Kingdom Neighbor(City pCity)
        {
            foreach (TileZone zone in pCity.zones)
                foreach (TileZone n in zone.neighbours)
                {
                    Kingdom k = n.city?.kingdom;
                    if (k != null && k != pCity.kingdom && k.isAlive() && k.isCiv()) return k;
                }
            return null;
        }

        public static void Tick()
        {
            if (_city == null) return;
            if (_city.isRekt() || _by == null || !_by.isAlive())
            {
                _city = null;
                return;
            }
            float t = (Time.unscaledTime - _start) / _seconds;
            if (t >= 1f)
            {
                _city = null;
                return;
            }
            _city.being_captured_by = _by;
            _city._capture_ticks = Mathf.Lerp(0f, 99f, t);
        }
    }
}
