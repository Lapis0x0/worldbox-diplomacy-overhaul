using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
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

        public static string Annex(string pCity, string pKingdom)
        {
            City city = World.world.cities.FirstOrDefault(c => c.name == pCity && !c.isRekt());
            if (city == null) return "! no city " + pCity;
            Kingdom by = pKingdom != null ? World.world.kingdoms.FirstOrDefault(k => k.data.name == pKingdom && k.isAlive()) : Neighbor(city);
            if (by == null) return "! no kingdom for " + pCity;
            string from = city.kingdom?.name;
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
