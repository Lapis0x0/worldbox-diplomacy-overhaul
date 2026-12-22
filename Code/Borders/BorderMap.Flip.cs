using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 城市易主时的地块翻转动画：按 BFS 距新归属地由近及远逐圈翻转；平滑边界伸入的邻块不绘牌面，随邻近牌过半切换。
    internal static partial class BorderMap
    {
        const float SweepStep = 0.18f, MaxSweep = 4f, SlotShade = 0.55f;
        const float FlipSeconds = 0.32f;
        const int ZoneTiles = BorderGeometry.ZoneSize * BorderGeometry.ZoneSize;

        sealed class Flip
        {
            public Color32[] Old, New;
            public float At;
            public bool Vertical, Follow;
            public float Lift = 1f;
            // 0=旧面，1=前半程压暗旧面，2=后半程压暗新面，3=完成。
            public int Phase = -1;
        }

        static readonly Dictionary<int, Flip> _flips = new Dictionary<int, Flip>();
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

        static void NoteFlip(int pSlot, City pCity, Kingdom pBy)
        {
            if (_whole || pCity == null || pBy == null) return;
            // 攻城推进线已覆盖 90% 以上时易主不再触发翻转。
            if (_siegeOf.TryGetValue(pCity, out int id))
            {
                Siege siege = _sieges[id - 1];
                if (siege?.Tiles != null && siege.By == pBy && siege.Shown >= siege.Tiles.Length * 9 / 10) return;
            }
            _flipCities[pCity] = pBy;
        }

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
                        // 翻牌途中的像素已压暗，取该牌当前朝上的原面
                        _oldFaces[id] = _flips.TryGetValue(id, out Flip f) ? f.Phase <= 1 ? f.Old : f.New : Face(id);
                    }
        }

        static bool InView(int pZx, int pZy, Rect pView)
        {
            int x0 = pZx * BorderGeometry.ZoneSize, y0 = pZy * BorderGeometry.ZoneSize;
            return x0 + BorderGeometry.ZoneSize + 2 >= pView.xMin && x0 - 2 <= pView.xMax &&
                   y0 + BorderGeometry.ZoneSize + 2 >= pView.yMin && y0 - 2 <= pView.yMax;
        }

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

        static void PlanFlips(float pNow, HashSet<int> pPainted)
        {
            foreach (int id in pPainted)
            {
                if (!_flips.TryGetValue(id, out Flip running)) continue;
                Color32[] fresh = Face(id);
                // 翻牌期间又变回当前显示的样子：撤销该牌，否则收尾时写回过期的新面。
                if (_oldFaces.TryGetValue(id, out Color32[] shown) && SameFace(shown, fresh))
                {
                    _flips.Remove(id);
                    FlipOverlay.Done(id);
                    continue;
                }
                running.New = fresh;
                running.Phase = -1;
            }
            if (_flipCities.Count == 0) return;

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
                    pParent[n] = (-dx, -dy);
                    _bfs.Enqueue(n);
                }
            }
        }

        static readonly (int, int)[] Dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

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
