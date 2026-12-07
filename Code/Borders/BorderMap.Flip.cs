using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 翻牌：城换了国家、在图上显示的那一方也变了时，这座城的地块不当帧换色，而是像一张张牌原地翻过去（牌的画法见 FlipOverlay）。
    //   · 从新主人那一侧一圈圈翻过来：挨着新主人地盘的块先翻，每圈 SweepStep 秒，整片至多 MaxSweep 秒；
    //     每张牌挨着新主人（上一圈）的那一边先翘起来。挨不上新主人（渡海归降）就从离新主人都城最近的一块翻起
    //   · 翻到一半之前牌面是旧样子，过了一半是新样子；翻的时候底下的色块压暗（牌翘起来的缝）
    //   · 平滑的边伸进邻块：邻块不画牌，等挨着的牌翻到一半时直接换成新样子
    //   · 只翻镜头里的块；新旧一样的块不翻；攻城推进线已把整城画成进攻方的（打满后易手）不再翻
    internal static partial class BorderMap
    {
        const float SweepStep = 0.18f, MaxSweep = 4f, SlotShade = 0.55f;
        static float FlipSeconds => Tune.FlipSeconds.Value;   // 单张牌翻转的时长（设置项）
        const int ZoneTiles = BorderGeometry.ZoneSize * BorderGeometry.ZoneSize;

        sealed class Flip
        {
            public Color32[] Old, New;
            public float At;
            public bool Vertical, Follow;
            public float Lift = 1f;
            // 画到哪一步：0 旧样子，1 翻前半（压暗的旧样子），2 翻后半（压暗的新样子），3 翻完
            public int Phase = -1;
        }

        static readonly Dictionary<int, Flip> _flips = new Dictionary<int, Flip>();
        // 这一轮要翻的城和它的新主人；它们（连同四周）上色前的样子
        static readonly Dictionary<City, Kingdom> _flipCities = new Dictionary<City, Kingdom>();
        static readonly Dictionary<int, Color32[]> _oldFaces = new Dictionary<int, Color32[]>();
        static readonly List<int> _flipDone = new List<int>();
        static readonly Queue<int> _bfs = new Queue<int>();

        static void ClearFlips()
        {
            _flips.Clear();
            _flipCities.Clear();
            _oldFaces.Clear();
            FlipOverlay.Hide();
        }

        // Remap 发现城换了国家、显示的一方也变了
        static void NoteFlip(int pSlot, City pCity, Kingdom pBy)
        {
            if (_whole || pCity == null || pBy == null) return;
            // 攻城推进线已把（几乎）整城画成进攻方的：易手时不再翻
            if (_siegeOf.TryGetValue(pCity, out int id))
            {
                Siege siege = _sieges[id - 1];
                if (siege?.Tiles != null && siege.By == pBy && siege.Shown >= siege.Tiles.Length * 9 / 10) return;
            }
            _flipCities[pCity] = pBy;
        }

        // 上色前：记下要翻的城连同四周、镜头里的块眼下的样子（正在翻的取眼下看到的那一面）
        static void CaptureOldFaces()
        {
            _oldFaces.Clear();
            if (_flipCities.Count == 0) return;
            Rect view = FlipOverlay.CameraView();
            foreach (City city in _flipCities.Keys)
                foreach (TileZone zone in city.zones)
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = zone.x + dx, y = zone.y + dy;
                        if (x < 0 || y < 0 || x >= _zonesX || y >= _zonesY) continue;
                        int id = x + y * _zonesX;
                        if (_oldFaces.ContainsKey(id) || !InView(x, y, view)) continue;
                        _oldFaces[id] = Face(id);
                    }
        }

        static bool InView(int pZx, int pZy, Rect pView)
        {
            int x0 = pZx * BorderGeometry.ZoneSize, y0 = pZy * BorderGeometry.ZoneSize;
            return x0 + BorderGeometry.ZoneSize + 2 >= pView.xMin && x0 - 2 <= pView.xMax &&
                   y0 + BorderGeometry.ZoneSize + 2 >= pView.yMin && y0 - 2 <= pView.yMax;
        }

        // 一块地眼下贴图上的样子，行优先
        static Color32[] Face(int pZone)
        {
            var face = new Color32[ZoneTiles];
            Color32[] pixels = _calc.pixels;
            int x0 = pZone % _zonesX * BorderGeometry.ZoneSize, y0 = pZone / _zonesX * BorderGeometry.ZoneSize;
            for (int ly = 0; ly < BorderGeometry.ZoneSize; ly++)
            for (int lx = 0; lx < BorderGeometry.ZoneSize; lx++)
                face[ly * BorderGeometry.ZoneSize + lx] = pixels[x0 + lx + (y0 + ly) * _w];
            return face;
        }

        static bool SameFace(Color32[] a, Color32[] b)
        {
            for (int i = 0; i < ZoneTiles; i++)
                if (!Same(a[i], b[i])) return false;
            return true;
        }

        // 上色后：正在翻的块又重画了（高亮、选中脉动……）：新样子换成刚画的，照眼下这一步重写；再给这一轮换主的块排好翻的时刻
        static void PlanFlips(float pNow, HashSet<int> pPainted)
        {
            foreach (int id in pPainted)
            {
                if (_oldFaces.ContainsKey(id) || !_flips.TryGetValue(id, out Flip running)) continue;
                running.New = Face(id);
                running.Phase = -1;
            }
            if (_flipCities.Count == 0) return;

            // 按新主人分批，每批一道从新主人那边扫过来的波
            var batches = new Dictionary<Kingdom, HashSet<int>>();
            foreach (KeyValuePair<City, Kingdom> pair in _flipCities)
            {
                if (!batches.TryGetValue(pair.Value, out HashSet<int> set)) batches[pair.Value] = set = new HashSet<int>();
                foreach (TileZone zone in pair.Key.zones)
                    if (_oldFaces.ContainsKey(zone.id)) set.Add(zone.id);
            }
            var distance = new Dictionary<int, int>();
            var parent = new Dictionary<int, (int dx, int dy)>();
            foreach (KeyValuePair<Kingdom, HashSet<int>> batch in batches) Sweep(batch.Key, batch.Value, distance, parent);

            int maxRing = 0;
            foreach (int d in distance.Values) maxRing = Math.Max(maxRing, d);
            float step = Math.Min(SweepStep, MaxSweep / (maxRing + 1));

            foreach (KeyValuePair<int, int> pair in distance)
            {
                int id = pair.Key;
                Color32[] old = _oldFaces[id], fresh = Face(id);
                if (SameFace(old, fresh)) continue;
                (int dx, int dy) = parent[id];
                _flips[id] = new Flip
                {
                    Old = old, New = fresh, At = pNow + pair.Value * step,
                    Vertical = dy != 0, Lift = dy != 0 ? dy : dx == 0 ? 1f : dx
                };
                FlipOverlay.Reserve(id, old, fresh);
            }
            // 邻块：挨着的牌翻到一半时直接换
            foreach (KeyValuePair<int, Color32[]> pair in _oldFaces)
            {
                int id = pair.Key;
                if (distance.ContainsKey(id)) continue;
                Color32[] fresh = Face(id);
                if (SameFace(pair.Value, fresh)) continue;
                float at = float.MaxValue;
                int zx = id % _zonesX, zy = id / _zonesX;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = zx + dx, y = zy + dy;
                    if (x < 0 || y < 0 || x >= _zonesX || y >= _zonesY) continue;
                    if (_flips.TryGetValue(x + y * _zonesX, out Flip near) && !near.Follow)
                        at = Math.Min(at, near.At + FlipSeconds / 2f);
                }
                _flips[id] = new Flip { Old = pair.Value, New = fresh, At = at == float.MaxValue ? pNow : at, Follow = true };
            }
            _flipCities.Clear();
            _oldFaces.Clear();
        }

        // 一批块按圈排：挨着新主人地盘（不在这批里）的块是第 0 圈，往里一圈圈扩；记下每块是从哪个方向的邻块翻过来的
        static void Sweep(Kingdom pBy, HashSet<int> pBatch, Dictionary<int, int> pDistance, Dictionary<int, (int, int)> pParent)
        {
            if (pBatch.Count == 0) return;
            _bfs.Clear();
            foreach (int id in pBatch)
            {
                int zx = id % _zonesX, zy = id / _zonesX;
                foreach ((int dx, int dy) in Dirs)
                {
                    TileZone n = _calc.getZone(zx + dx, zy + dy);
                    if (n == null || pBatch.Contains(n.id) || n.city == null || n.city.kingdom != pBy) continue;
                    pDistance[id] = 0;
                    pParent[id] = (dx, dy);
                    _bfs.Enqueue(id);
                    break;
                }
            }
            if (_bfs.Count == 0)
            {
                // 挨不上新主人：从离它都城最近的一块翻起
                WorldTile capital = pBy.capital?.getTile();
                int best = -1;
                float bestDistance = float.MaxValue;
                foreach (int id in pBatch)
                {
                    float x = id % _zonesX * BorderGeometry.ZoneSize, y = id / _zonesX * BorderGeometry.ZoneSize;
                    float d = capital == null ? 0f : (x - capital.x) * (x - capital.x) + (y - capital.y) * (y - capital.y);
                    if (d >= bestDistance) continue;
                    bestDistance = d;
                    best = id;
                }
                pDistance[best] = 0;
                pParent[best] = (capital != null && capital.x > best % _zonesX * BorderGeometry.ZoneSize ? 1 : -1, 0);
                _bfs.Enqueue(best);
            }
            while (_bfs.Count > 0)
            {
                int id = _bfs.Dequeue();
                int zx = id % _zonesX, zy = id / _zonesX;
                foreach ((int dx, int dy) in Dirs)
                {
                    int x = zx + dx, y = zy + dy;
                    if (x < 0 || y < 0 || x >= _zonesX || y >= _zonesY) continue;
                    int n = x + y * _zonesX;
                    if (!pBatch.Contains(n) || pDistance.ContainsKey(n)) continue;
                    pDistance[n] = pDistance[id] + 1;
                    // 上一圈在 (-dx, -dy) 那边：那一边先翘起来
                    pParent[n] = (-dx, -dy);
                    _bfs.Enqueue(n);
                }
            }
        }

        static readonly (int, int)[] Dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        // 每帧：各块按眼下这一步写底下的色块，正在翻的画牌；返回色块有没有改
        static bool Animate(float pNow)
        {
            if (_flips.Count == 0) return false;
            FlipOverlay.Begin();
            bool changed = false;
            _flipDone.Clear();
            foreach (KeyValuePair<int, Flip> pair in _flips)
            {
                Flip flip = pair.Value;
                float progress = (pNow - flip.At) / FlipSeconds;
                int phase = flip.Follow ? pNow >= flip.At ? 3 : 0
                    : progress < 0f ? 0 : progress < 0.5f ? 1 : progress < 1f ? 2 : 3;
                if (phase != flip.Phase)
                {
                    WriteFace(pair.Key, phase <= 1 ? flip.Old : flip.New, phase == 1 || phase == 2);
                    flip.Phase = phase;
                    changed = true;
                }
                if (phase == 1 || phase == 2)
                {
                    int x0 = pair.Key % _zonesX * BorderGeometry.ZoneSize, y0 = pair.Key / _zonesX * BorderGeometry.ZoneSize;
                    FlipOverlay.Card(pair.Key, x0, y0, flip.Old, flip.New, progress, flip.Vertical, flip.Lift);
                }
                if (phase == 3) _flipDone.Add(pair.Key);
            }
            foreach (int id in _flipDone)
            {
                _flips.Remove(id);
                FlipOverlay.Done(id);
            }
            FlipOverlay.End();
            return changed;
        }

        static void WriteFace(int pZone, Color32[] pFace, bool pShade)
        {
            Color32[] pixels = _calc.pixels;
            int x0 = pZone % _zonesX * BorderGeometry.ZoneSize, y0 = pZone / _zonesX * BorderGeometry.ZoneSize;
            for (int ly = 0; ly < BorderGeometry.ZoneSize; ly++)
            for (int lx = 0; lx < BorderGeometry.ZoneSize; lx++)
            {
                Color32 c = pFace[ly * BorderGeometry.ZoneSize + lx];
                if (pShade && c.a > 0) c = new Color32((byte)(c.r * SlotShade), (byte)(c.g * SlotShade), (byte)(c.b * SlotShade), c.a);
                pixels[x0 + lx + (y0 + ly) * _w] = c;
            }
        }
    }
}
