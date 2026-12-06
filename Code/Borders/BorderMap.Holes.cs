using System;
using System.Collections.Generic;

namespace DiplomacyOverhaul.Borders
{
    // 版图连片：王国内部零星的无主地（多是山地、湖岸）不留成一个个描了边的洞，在显示上并给四周的城。
    //   · 一片：相连（八邻）的无主块，水面块也算进片里
    //   · 并入的条件：不碰地图边；四周的有主块在当前图层上颜色相同（颜色键一样，行省和宗主算同色）；陆地块不超过 HoleCap
    //   · 并给四周挨着块数最多的那座城；只参与几何投票，不改归属
    //   · 颜色键随图层变，所以每次上色后对一遍；输入（各块的城、城对应的一方、颜色键、水陆）变了才重算
    internal static partial class BorderMap
    {
        // 五个存档里同色围住的空洞最大 11 块；几国交界的整条山脉是异色围住，本来就不并
        const int HoleCap = 12;
        // 提示、点击：并入的空洞里找并给的城的地块，最多找这么多圈
        const int HoleReach = 6;

        static int[] _holeFill = Array.Empty<int>();    // 每块并给哪个编号，0 不并
        static int[] _zoneVote = Array.Empty<int>();    // 几何投票用：有主是自己的城，并入的空洞是并给的城
        static bool[] _zoneLand = Array.Empty<bool>();  // 块里有没有陆地格
        static int[] _holeMark = Array.Empty<int>(), _holeQueue = Array.Empty<int>();
        static int _holeStamp;
        static bool _holesDirty;
        static readonly Dictionary<int, int> _holeTouch = new Dictionary<int, int>();

        // 开发命令 borders holes 读：并入的片，（起点块, 块数, 陆地块数, 并给的编号）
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

        // 一块地的城变了（Scan）：有主就按自己的城投票，空出来的块等重新判定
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
            bool on = Tune.FillHoles.On;
            if (++_holeStamp == int.MaxValue)
            {
                Array.Clear(_holeMark, 0, _holeMark.Length);
                _holeStamp = 1;
            }
            int zones = _zoneSlot.Length;
            for (int start = 0; start < zones; start++)
            {
                if (_zoneSlot[start] != 0 || _holeMark[start] == _holeStamp) continue;
                // 宽度优先走完这一片，记下大小、陆地块数、是否碰边、四周的颜色键和各城挨着的块数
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
                if (on && !edge && !mixed && key != int.MinValue && land > 0 && land <= HoleCap)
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
            yield return $"@holes 并入={_holeList.Count} 片 {zones} 块 开关={Tune.FillHoles.On} 判定={HolePasses} 次 {HoleMs:F1}ms";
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
