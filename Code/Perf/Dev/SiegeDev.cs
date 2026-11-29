using System.Linq;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    // 开发命令 borders siege <城名> <秒>：挑一个挨着这座城的别国，没开战就宣战，在给定秒数内把攻城进度从 0 推到 99，
    // 然后放手，进度照原版慢慢退回。看攻城推进线和战线的画法用，不让城真的易手
    static class SiegeDev
    {
        static City _city;
        static Kingdom _by;
        static float _start, _seconds;

        public static string Start(string pCity, float pSeconds)
        {
            City city = World.world.cities.FirstOrDefault(c => c.name == pCity && !c.isRekt());
            if (city == null) return "! no city " + pCity;
            Kingdom by = null;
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

        public static bool Running => _city != null;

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
