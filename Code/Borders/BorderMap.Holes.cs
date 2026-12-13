using System;
using System.Collections.Generic;

namespace DiplomacyOverhaul.Borders
{
    // 版图空洞填补：不触及边界、被同色键环绕且陆地块 <= HoleCap 的八连通无主区域，仅在几何投票中并入邻接最多的城市，不改实际归属。
    internal static partial class BorderMap
    {
        // 实测存档中同色环绕空洞最大 11 块；多国交界山脉因异色不会并入。
        const int HoleCap = 12;
        const int HoleReach = 6;

        static int[] _holeFill = Array.Empty<int>();
        static int[] _zoneVote = Array.Empty<int>();
        static bool[] _zoneLand = Array.Empty<bool>();
        static int[] _holeMark = Array.Empty<int>(), _holeQueue = Array.Empty<int>();
        static int _holeStamp;
        static bool _holesDirty;
        static readonly Dictionary<int, int> _holeTouch = new Dictionary<int, int>();

        static readonly List<(int zone, int size, int land, int slot)> _holeList = new List<(int, int, int, int)>();

        static void ResetHoles(int pZones)
        {
            _holeFill = new int[pZones];
            _zoneVote = new int[pZones];
            _zoneLand = new bool[pZones];
            _holeMark = new int[pZones];
            _holeQueue = new int[pZones];
            _holeStamp = 0;
            _holesDirty = true;
            _holeList.Clear();
        }

        static void SetZoneSlot(int pZone, int pSlot)
        {
            _zoneSlot[pZone] = pSlot;
            _holeFill[pZone] = 0;
            _zoneVote[pZone] = pSlot;
            _holesDirty = true;
        }

        static void FindHoles()
        {
            if (!_holesDirty) return;
            _holesDirty = false;
            HolePasses++;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try { FindHolesInner(); }
            finally { HoleMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
        }

        public static int HolePasses;
        public static double HoleMs;

        static void FindHolesInner()
        {
            _holeList.Clear();
            if (++_holeStamp == int.MaxValue)
            {
                Array.Clear(_holeMark, 0, _holeMark.Length);
                _holeStamp = 1;
            }
            int zones = _zoneSlot.Length;
            for (int start = 0; start < zones; start++)
            {
                if (_zoneSlot[start] != 0 || _holeMark[start] == _holeStamp) continue;
                int head = 0, tail = 0, land = 0, key = int.MinValue;
                bool edge = false, mixed = false;
                _holeTouch.Clear();
                _holeMark[start] = _holeStamp;
                _holeQueue[tail++] = start;
                while (head < tail)
                {
                    int z = _holeQueue[head++];
                    int x = z % _zonesX, y = z / _zonesX;
                    if (x == 0 || y == 0 || x == _zonesX - 1 || y == _zonesY - 1) edge = true;
                    if (_zoneLand[z]) land++;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= _zonesY) continue;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx;
                            if (nx < 0 || nx >= _zonesX || dx == 0 && dy == 0) continue;
                            int n = nx + ny * _zonesX;
                            int slot = _zoneSlot[n];
                            if (slot == 0)
                            {
                                if (_holeMark[n] == _holeStamp) continue;
                                _holeMark[n] = _holeStamp;
                                _holeQueue[tail++] = n;
                                continue;
                            }
                            if (mixed) continue;
                            int m = _slotMeta[slot];
                            int k = m == 0 ? -1 : _key[m];
                            if (k < 0 || key != int.MinValue && k != key) mixed = true;
                            else
                            {
                                key = k;
                                _holeTouch.TryGetValue(slot, out int count);
                                _holeTouch[slot] = count + 1;
                            }
                        }
                    }
                }
                int fill = 0;
                if (!edge && !mixed && key != int.MinValue && land > 0 && land <= HoleCap)
                {
                    int top = 0;
                    foreach (KeyValuePair<int, int> pair in _holeTouch)
                    {
                        if (pair.Value < top || pair.Value == top && pair.Key > fill) continue;
                        fill = pair.Key;
                        top = pair.Value;
                    }
                    _holeList.Add((start, tail, land, fill));
                }
                for (int i = 0; i < tail; i++)
                {
                    int z = _holeQueue[i];
                    if (_holeFill[z] == fill) continue;
                    _holeFill[z] = fill;
                    _zoneVote[z] = fill;
                    MarkAround(z % _zonesX, z / _zonesX, BorderGeometry.Reach, _reshape);
                }
            }
        }

        public static IEnumerable<string> DescribeHoles()
        {
            int zones = 0;
            foreach (var hole in _holeList) zones += hole.size;
            yield return $"@holes 并入={_holeList.Count} 片 {zones} 块 判定={HolePasses} 次 {HoleMs:F1}ms";
            HolePasses = 0;
            HoleMs = 0;
            foreach (var hole in _holeList)
            {
                City city = hole.slot < _slots.Count ? _slots[hole.slot] : null;
                int x = hole.zone % _zonesX * BorderGeometry.ZoneSize + BorderGeometry.ZoneSize / 2, y = hole.zone / _zonesX * BorderGeometry.ZoneSize + BorderGeometry.ZoneSize / 2;
                yield return $"  {hole.size} 块（陆地 {hole.land}）→ {city?.name}（{city?.kingdom?.name}） at {x} {y}";
            }
        }
    }
}
