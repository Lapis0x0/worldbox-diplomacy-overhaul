using System;
using System.Collections.Generic;
using DiplomacyOverhaul.Borders;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 一国疆域的小地图：疆界与大地图的平滑边界同源，海岸取自地块；每座城内的像素按推进次序排名，
    // 进度为 p 时排名小于 p 的像素即已推及的部分，所占面积恰为 p
    public class RealmMap
    {
        public struct CityPaint
        {
            // 已推及与未推及部分的颜色
            public Color32 lit, dark;
            public float progress;
        }

        const int Size = 256, MinScale = 2, Zone = BorderGeometry.ZoneSize, Margin = 2;
        const float FrontWobble = 0.16f;
        const int Water = -1, Foreign = 0;
        static readonly Color32 Deep = new Color32(43, 84, 140, 255), Shelf = new Color32(52, 99, 160, 255), Shallow = new Color32(74, 126, 186, 255);
        static readonly Color32 Land = new Color32(104, 112, 97, 255), Shore = new Color32(84, 91, 79, 255);
        static readonly Color32 Rim = new Color32(24, 25, 21, 255), Glow = new Color32(255, 236, 190, 255), Front = new Color32(255, 226, 140, 255);

        public Texture2D texture;
        public readonly List<City> cities = new List<City>();
        // 该城开始推进的先后：首都为 0，其后按邻接逐城递增；陆路不通者排在全部陆路城之后
        public int[] hops = Array.Empty<int>();

        Kingdom _kingdom;
        int _hash, _w, _h, _scale, _x0, _y0;
        // 像素归属：Water、Foreign，或 1 起的本国城市序号
        int[] _owner;
        Color32[] _px;
        // 本国像素的描边：0 无，1 城界，2 国界内侧
        byte[] _edge;
        int[][] _cells;
        float[] _rank;
        long[] _rankKey;
        int[] _dist;

        // 疆域未变时沿用上次结果；返回是否可绘制
        public bool Build(Kingdom pKingdom, float pAspect, bool pForce)
        {
            int hash = 17;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            unchecked
            {
                foreach (City c in pKingdom.getCities())
                {
                    hash = hash * 31 + (int)c.id;
                    foreach (TileZone z in c.zones)
                    {
                        hash += (z.x * 7919 + z.y) * (int)(c.id + 1);
                        if (z.x < x0) x0 = z.x;
                        if (z.y < y0) y0 = z.y;
                        if (z.x > x1) x1 = z.x;
                        if (z.y > y1) y1 = z.y;
                    }
                }
            }
            if (x0 > x1) return false;
            if (!pForce && _kingdom == pKingdom && _hash == hash && texture != null) return true;
            _kingdom = pKingdom;
            _hash = hash;

            // 补边使长宽比与画框一致
            int bw = x1 - x0 + 1 + 2 * Margin, bh = y1 - y0 + 1 + 2 * Margin;
            x0 -= Margin;
            y0 -= Margin;
            if ((float)bw / bh < pAspect) { int nw = Mathf.CeilToInt(bh * pAspect); x0 -= (nw - bw) / 2; bw = nw; }
            else { int nh = Mathf.CeilToInt(bw / pAspect); y0 -= (nh - bh) / 2; bh = nh; }
            _x0 = x0;
            _y0 = y0;
            _scale = Mathf.Clamp(Mathf.RoundToInt((float)Size / Mathf.Max(bw, bh)), MinScale, Zone);
            _w = bw * _scale;
            _h = bh * _scale;
            cities.Clear();
            cities.AddRange(pKingdom.getCities());
            Own();
            Clean();
            Base();
            Hops();
            _rank = new float[_w * _h];
            _rankKey = new long[cities.Count + 1];
            _dist = new int[_w * _h];
            if (texture == null || texture.width != _w || texture.height != _h)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                texture = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            }
            return true;
        }

        // ---- 归属 ----

        void Own()
        {
            ZoneCalculator zc = World.world.zone_calculator;
            int zx = zc.zones_total_x, zy = zc.zones_total_y;
            var slots = new int[zx * zy];
            for (int i = 0; i < cities.Count; i++)
                foreach (TileZone z in cities[i].zones) slots[z.x + z.y * zx] = i + 1;
            _owner = new int[_w * _h];
            WorldTile[] tiles = World.world.tiles_list;
            int mw = MapBox.width, mh = MapBox.height;
            for (int cy = 0; cy < _h / _scale; cy++)
            for (int cx = 0; cx < _w / _scale; cx++)
            {
                int gx = _x0 + cx, gy = _y0 + cy;
                bool inside = gx >= 0 && gy >= 0 && gx < zx && gy < zy;
                int uniform = inside ? Uniform(slots, gx, gy, zx, zy) : Water;
                for (int dy = 0; dy < _scale; dy++)
                for (int dx = 0; dx < _scale; dx++)
                {
                    int owner = Water;
                    if (inside)
                    {
                        int tx = gx * Zone + (dx * Zone + Zone / 2) / _scale, ty = gy * Zone + (dy * Zone + Zone / 2) / _scale;
                        TileTypeBase type = tx < mw && ty < mh ? tiles[tx + ty * mw].Type : null;
                        if (type != null && !type.ocean && (!type.liquid || type.lava))
                            owner = uniform >= 0 ? uniform : BorderGeometry.Owner(tx, ty, slots, zx, zy);
                    }
                    _owner[(cy * _scale + dy) * _w + cx * _scale + dx] = owner;
                }
            }
        }

        // 平滑后的归属最远受两块外影响：范围内归属一致时整块直接取值，否则返回 −1
        static int Uniform(int[] pSlots, int pX, int pY, int pZonesX, int pZonesY)
        {
            int slot = pSlots[pX + pY * pZonesX];
            for (int dy = -BorderGeometry.Reach; dy <= BorderGeometry.Reach; dy++)
            for (int dx = -BorderGeometry.Reach; dx <= BorderGeometry.Reach; dx++)
                if (pSlots[Mathf.Clamp(pX + dx, 0, pZonesX - 1) + Mathf.Clamp(pY + dy, 0, pZonesY - 1) * pZonesX] != slot) return -1;
            return slot;
        }

        // 并掉零碎的水洼与孤立像素：同归属连片不足一定面积者改为其邻接的归属
        void Clean()
        {
            int pond = _scale * _scale * 3, speck = Mathf.Max(2, _scale * _scale / 4);
            var seen = new bool[_owner.Length];
            var stack = new Stack<int>();
            var patch = new List<int>();
            for (int s = 0; s < _owner.Length; s++)
            {
                if (seen[s]) continue;
                int own = _owner[s], limit = own == Water ? pond : speck, near = own;
                patch.Clear();
                seen[s] = true;
                stack.Push(s);
                while (stack.Count > 0)
                {
                    int t = stack.Pop(), x = t % _w, y = t / _w;
                    if (patch.Count < limit) patch.Add(t);
                    if (x > 0) Visit(t - 1);
                    if (x < _w - 1) Visit(t + 1);
                    if (y > 0) Visit(t - _w);
                    if (y < _h - 1) Visit(t + _w);
                }
                if (patch.Count < limit && near != own)
                    foreach (int t in patch) _owner[t] = near;

                void Visit(int t)
                {
                    if (_owner[t] != own) { if (near == own || near == Water) near = _owner[t]; }
                    else if (!seen[t])
                    {
                        seen[t] = true;
                        stack.Push(t);
                    }
                }
            }
        }

        // ---- 底图 ----

        void Base()
        {
            int n = _owner.Length;
            _px = new Color32[n];
            _edge = new byte[n];
            float[] shore = Distance(t => _owner[t] != Water), realm = Distance(t => _owner[t] > 0), coast = Distance(t => _owner[t] == Water);
            float[] outside = Distance(t => _owner[t] <= 0);
            float shallow = Mathf.Max(1f, _scale * 0.5f), shelf = Mathf.Max(2f, _scale * 1.25f), rim = _scale >= 4 ? 1.5f : 1f;
            // 两岸均为本国的窄河不描国界：邻近没有离岸更远的像素即为窄河
            float narrow = Mathf.Max(1.5f, _scale * 0.5f);
            float[] open = Distance(t => realm[t] > narrow);
            var cells = new List<int>[cities.Count + 1];
            for (int i = 1; i < cells.Length; i++) cells[i] = new List<int>();
            for (int t = 0; t < n; t++)
            {
                int own = _owner[t];
                if (own > 0)
                {
                    cells[own].Add(t);
                    _edge[t] = outside[t] <= 1f ? (byte)2 : OtherCity(t) ? (byte)1 : (byte)0;
                }
                else if (realm[t] <= rim && (own != Water || open[t] <= narrow + 0.5f)) _px[t] = Rim;
                else if (own == Water) _px[t] = shore[t] <= shallow ? Shallow : shore[t] <= shelf ? Shelf : Deep;
                else _px[t] = coast[t] <= 1f ? Shore : Land;
            }
            _cells = new int[cells.Length][];
            for (int i = 1; i < cells.Length; i++) _cells[i] = cells[i].ToArray();
        }

        // 城界只描在序号较大的一侧，保证各处等宽
        bool OtherCity(int t)
        {
            int own = _owner[t], x = t % _w;
            return x > 0 && Lower(t - 1) || x < _w - 1 && Lower(t + 1) || t >= _w && Lower(t - _w) || t < _owner.Length - _w && Lower(t + _w);
            bool Lower(int o) => _owner[o] > 0 && _owner[o] < own;
        }

        // 各像素到最近源像素的距离，两遍倒角近似
        float[] Distance(Func<int, bool> pSource)
        {
            const float D = 1.4142f;
            int n = _owner.Length;
            var d = new float[n];
            for (int t = 0; t < n; t++) d[t] = pSource(t) ? 0f : 1e6f;
            for (int y = 0, t = 0; y < _h; y++)
                for (int x = 0; x < _w; x++, t++)
                {
                    if (d[t] <= 1f) continue;
                    if (x > 0) d[t] = Math.Min(d[t], d[t - 1] + 1f);
                    if (y == 0) continue;
                    d[t] = Math.Min(d[t], d[t - _w] + 1f);
                    if (x > 0) d[t] = Math.Min(d[t], d[t - _w - 1] + D);
                    if (x < _w - 1) d[t] = Math.Min(d[t], d[t - _w + 1] + D);
                }
            for (int y = _h - 1, t = n - 1; y >= 0; y--)
                for (int x = _w - 1; x >= 0; x--, t--)
                {
                    if (d[t] <= 1f) continue;
                    if (x < _w - 1) d[t] = Math.Min(d[t], d[t + 1] + 1f);
                    if (y == _h - 1) continue;
                    d[t] = Math.Min(d[t], d[t + _w] + 1f);
                    if (x < _w - 1) d[t] = Math.Min(d[t], d[t + _w + 1] + D);
                    if (x > 0) d[t] = Math.Min(d[t], d[t + _w - 1] + D);
                }
            return d;
        }

        // ---- 推进次序 ----

        void Hops()
        {
            hops = new int[cities.Count];
            for (int i = 0; i < hops.Length; i++) hops[i] = -1;
            int last = -1;
            var queue = new Queue<int>();
            int capital = cities.IndexOf(_kingdom.capital);
            if (capital >= 0)
            {
                hops[capital] = 0;
                queue.Enqueue(capital);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                last = Math.Max(last, hops[i]);
                foreach (City c in cities[i].neighbours_cities)
                {
                    int j = cities.IndexOf(c);
                    if (j < 0 || hops[j] >= 0) continue;
                    hops[j] = hops[i] + 1;
                    queue.Enqueue(j);
                }
            }
            for (int i = 0; i < hops.Length; i++) if (hops[i] < 0) hops[i] = last + 1;
        }

        // 某城的推进起点取自已推满的邻城；没有时取次序更早的邻城，再没有则从首都所在一侧登岸（首都自城中心）。
        // 起点不变时沿用上次排名
        public void Aim(int pCity, Func<int, bool> pDone)
        {
            int own = pCity + 1;
            int[] cells = _cells[own];
            if (cells.Length == 0) return;
            long done = 0, early = 0;
            var from = new HashSet<int>();
            foreach (int t in cells)
            {
                int x = t % _w;
                if (x > 0) Near(t - 1);
                if (x < _w - 1) Near(t + 1);
                if (t >= _w) Near(t - _w);
                if (t < _owner.Length - _w) Near(t + _w);
            }
            void Near(int t) { if (_owner[t] > 0 && _owner[t] != own) from.Add(_owner[t]); }
            var sources = new HashSet<int>();
            bool complete = pDone(pCity);
            if (!complete)
                foreach (int o in from) if (pDone(o - 1)) { sources.Add(o); done = unchecked(done * 31 + o * 7L); }
            if (sources.Count == 0)
                foreach (int o in from) if (hops[o - 1] < hops[pCity]) { sources.Add(o); early = unchecked(early * 31 + o * 11L); }
            long key = unchecked(1L + done * 1009L + early);
            if (_rankKey[own] == key) return;
            _rankKey[own] = key;
            Rank(own, cells, sources);
        }

        void Rank(int pOwn, int[] pCells, HashSet<int> pSources)
        {
            // 倒角距离取整数权重 5、7，以环形桶代替优先队列
            const int Buckets = 8;
            int[] dist = _dist;
            var bucket = new List<int>[Buckets];
            for (int i = 0; i < Buckets; i++) bucket[i] = new List<int>();
            foreach (int t in pCells)
            {
                bool start = false;
                int x = t % _w;
                if (pSources.Count > 0)
                    start = x > 0 && pSources.Contains(_owner[t - 1]) || x < _w - 1 && pSources.Contains(_owner[t + 1])
                        || t >= _w && pSources.Contains(_owner[t - _w]) || t < _owner.Length - _w && pSources.Contains(_owner[t + _w]);
                dist[t] = start ? 0 : int.MaxValue;
                if (start) bucket[0].Add(t);
            }
            if (bucket[0].Count == 0)
            {
                int t = Nearest(pCells, Point(_kingdom.capital ?? cities[pOwn - 1]));
                dist[t] = 0;
                bucket[0].Add(t);
            }
            int far = 0;
            for (int d = 0, idle = 0; idle < Buckets; d++)
            {
                List<int> now = bucket[d % Buckets];
                if (now.Count == 0) { idle++; continue; }
                idle = 0;
                for (int i = 0; i < now.Count; i++)
                {
                    int t = now[i], x = t % _w, y = t / _w;
                    if (dist[t] != d) continue;
                    far = d;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0 || x + dx < 0 || y + dy < 0 || x + dx >= _w || y + dy >= _h) continue;
                        int o = t + dx + dy * _w, e = d + (dx == 0 || dy == 0 ? 5 : 7);
                        if (_owner[o] != pOwn || dist[o] <= e) continue;
                        dist[o] = e;
                        bucket[e % Buckets].Add(o);
                    }
                }
                now.Clear();
            }
            var keys = new float[pCells.Length];
            var order = (int[])pCells.Clone();
            int seed = unchecked((int)cities[pOwn - 1].id);
            for (int i = 0; i < order.Length; i++)
            {
                int t = order[i], d = dist[t];
                // 与主体不相连的飞地最后推及
                keys[i] = (d == int.MaxValue ? 1f : (float)d / Math.Max(1, far))
                    + FrontWobble * (BorderGeometry.Fbm(t % _w * Zone / _scale, t / _w * Zone / _scale, seed) - 0.5f);
            }
            Array.Sort(keys, order);
            for (int i = 0; i < order.Length; i++) _rank[order[i]] = (i + 0.5f) / order.Length;
        }

        int Nearest(int[] pCells, Vector2 pAt)
        {
            int best = pCells[0];
            float top = float.MaxValue;
            foreach (int t in pCells)
            {
                float d = (new Vector2((t % _w + 0.5f) / _w, (t / _w + 0.5f) / _h) - pAt).sqrMagnitude;
                if (d < top) { top = d; best = t; }
            }
            return best;
        }

        // ---- 绘制与换算 ----

        public void Paint(CityPaint[] pPaints)
        {
            for (int i = 0; i < pPaints.Length; i++)
            {
                CityPaint p = pPaints[i];
                bool moving = p.progress > 0f && p.progress < 1f;
                foreach (int t in _cells[i + 1])
                {
                    bool lit = _rank[t] < p.progress;
                    Color32 c = lit ? p.lit : p.dark;
                    if (moving && Border(t, i + 1, p.progress, lit)) c = lit ? Front : Color32.Lerp(c, Rim, 0.45f);
                    else if (_edge[t] == 1) c = Color32.Lerp(c, Rim, 0.4f);
                    else if (_edge[t] == 2) c = Color32.Lerp(c, Glow, 0.22f);
                    _px[t] = c;
                }
            }
            texture.SetPixels32(_px);
            texture.Apply();
        }

        // 同城相邻像素分处前沿两侧
        bool Border(int t, int pOwn, float pProgress, bool pLit)
        {
            int x = t % _w;
            return x > 0 && Across(t - 1) || x < _w - 1 && Across(t + 1) || t >= _w && Across(t - _w) || t < _owner.Length - _w && Across(t + _w);
            bool Across(int o) => _owner[o] == pOwn && _rank[o] < pProgress != pLit;
        }

        // 归一化坐标，左下为原点
        public Vector2 Point(City pCity)
        {
            WorldTile tile = pCity.getTile();
            if (tile == null || _w == 0) return new Vector2(0.5f, 0.5f);
            return new Vector2(((tile.x + 0.5f) / Zone - _x0) * _scale / _w, ((tile.y + 0.5f) / Zone - _y0) * _scale / _h);
        }

        public City CityAt(Vector2 pNorm)
        {
            if (_owner == null) return null;
            int x = Mathf.Clamp(Mathf.FloorToInt(pNorm.x * _w), 0, _w - 1), y = Mathf.Clamp(Mathf.FloorToInt(pNorm.y * _h), 0, _h - 1);
            int own = _owner[x + y * _w];
            return own > 0 ? cities[own - 1] : null;
        }
    }
}
