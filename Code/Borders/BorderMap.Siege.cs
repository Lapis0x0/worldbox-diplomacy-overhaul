using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 攻城与战线：原版攻城只有整座城的进度（0~100），满了整城易手，进度画成从城中心按块铺开的方片。
    // 这里把进度画成从进攻方那一侧推进的一条线：城里每格按「沿进攻方向有多远」加一点噪声排好序，进度到哪，前面那么多格就画成进攻方的。
    // 吃下的格子在图上直接归进攻方（国界跟着推进线走）；交战双方相接处（城市、王国、联盟图层）描成朱红色的战线
    internal static partial class BorderMap
    {
        const float WarInterval = 1f;
        // 推进线的起伏：占城内纵深的比例
        const float FrontWobble = 0.12f;

        sealed class Siege
        {
            public City City;
            public Kingdom By;
            public int Slot, Meta, Zones;
            // 城里的格子按被吃下的先后排好；前 Shown 格已画成进攻方的
            public int[] Tiles;
            public float[] Keys;
            public int Shown;
            public bool Rebuild;
        }

        // 各格被哪一次攻城吃下（编号 = 下标 + 1，0 没有）
        static ushort[] _cap = Array.Empty<ushort>();
        static readonly List<Siege> _sieges = new List<Siege>();
        static readonly Stack<int> _freeSieges = new Stack<int>();
        static readonly Dictionary<City, int> _siegeOf = new Dictionary<City, int>();
        static readonly List<City> _endedSieges = new List<City>();
        static readonly HashSet<int> _touched = new HashSet<int>();

        // 交战的国家对（id 小的在前）
        static HashSet<(long, long)> _wars = new HashSet<(long, long)>(), _nextWars = new HashSet<(long, long)>();
        static readonly HashSet<long> _warChanged = new HashSet<long>();
        static float _warAt;

        static bool AtWar(Kingdom a, Kingdom b) => _wars.Contains(a.id < b.id ? (a.id, b.id) : (b.id, a.id));

        // 换世界：编号全部作废
        static void ResetSieges()
        {
            _sieges.Clear();
            _freeSieges.Clear();
            _siegeOf.Clear();
            _wars.Clear();
            _warAt = 0f;
        }

        // 换图层：进攻方在新图层上是哪一方要重取，各次攻城重建
        static void ClearSieges()
        {
            if (_cap.Length > 0) Array.Clear(_cap, 0, _cap.Length);
            _sieges.Clear();
            _freeSieges.Clear();
            _siegeOf.Clear();
        }

        // 交战关系每秒对一遍；变了的国家，它的城连同四周重判边
        static void UpdateWars()
        {
            float now = Time.unscaledTime;
            if (now < _warAt) return;
            _warAt = now + WarInterval;
            _nextWars.Clear();
            foreach (War war in World.world.wars)
            {
                if (war == null || war.hasEnded()) continue;
                foreach (Kingdom a in war.getAttackers())
                {
                    if (a == null || !a.isAlive()) continue;
                    foreach (Kingdom d in war.getDefenders())
                        if (d != null && d.isAlive() && d != a) _nextWars.Add(a.id < d.id ? (a.id, d.id) : (d.id, a.id));
                }
            }
            if (_nextWars.SetEquals(_wars)) return;
            _warChanged.Clear();
            foreach ((long a, long b) in _nextWars)
                if (!_wars.Contains((a, b))) { _warChanged.Add(a); _warChanged.Add(b); }
            foreach ((long a, long b) in _wars)
                if (!_nextWars.Contains((a, b))) { _warChanged.Add(a); _warChanged.Add(b); }
            (_wars, _nextWars) = (_nextWars, _wars);
            for (int slot = 1; slot < _slots.Count; slot++)
            {
                if (!(_slotKingdom[slot] is Kingdom kingdom) || !_warChanged.Contains(kingdom.id)) continue;
                MarkSlot(slot);
            }
            // 攻城吃下的格子算进攻方的国家
            foreach (Siege siege in _sieges)
                if (siege != null && _warChanged.Contains(siege.By.id)) MarkSlot(siege.Slot);
        }

        static void MarkSlot(int pSlot)
        {
            foreach (int id in _slotZones[pSlot])
            {
                MarkAround(id % _zonesX, id / _zonesX, 1, _edgeDirty);
                MarkAround(id % _zonesX, id / _zonesX, 1, _paintDirty);
            }
        }

        // 只在城市、王国、联盟一类的图层上画（原版的攻城方片也只画在这几种图层上）
        static void UpdateSieges()
        {
            bool show = EnemyLayer && Tune.SiegeLine.On;
            _endedSieges.Clear();
            foreach (KeyValuePair<City, int> pair in _siegeOf)
            {
                City city = pair.Key;
                if (!show || !Capturing(city, out _, out _) || _sieges[pair.Value - 1].By != city.being_captured_by)
                    _endedSieges.Add(city);
            }
            foreach (City city in _endedSieges) EndSiege(city);
            if (!show) return;

            foreach (City city in World.world.cities)
            {
                if (!Capturing(city, out Kingdom by, out float progress)) continue;
                if (!_slotOf.TryGetValue(city, out int slot)) continue;
                Siege siege;
                if (_siegeOf.TryGetValue(city, out int id)) siege = _sieges[id - 1];
                else
                {
                    id = _freeSieges.Count > 0 ? _freeSieges.Pop() : _sieges.Count + 1;
                    if (id > ushort.MaxValue) continue;
                    siege = new Siege { City = city, By = by, Slot = slot, Rebuild = true };
                    if (id > _sieges.Count) _sieges.Add(siege);
                    else _sieges[id - 1] = siege;
                    _siegeOf[city] = id;
                }
                if (siege.Rebuild || siege.Zones != city.zones.Count)
                {
                    Retreat(siege, id, 0);
                    Build(siege);
                }
                int shown = Count(siege.Keys, progress);
                if (shown != siege.Shown) Retreat(siege, id, shown);
            }
        }

        static bool Capturing(City pCity, out Kingdom pBy, out float pProgress)
        {
            pBy = pCity.being_captured_by;
            pProgress = Mathf.Clamp01(pCity.last_visual_capture_ticks / 100f);
            return pBy != null && pBy.isAlive() && pBy != pCity.kingdom && pProgress > 0f && !pCity.isRekt() && pCity.hasZones();
        }

        static void EndSiege(City pCity)
        {
            if (!_siegeOf.TryGetValue(pCity, out int id)) return;
            Retreat(_sieges[id - 1], id, 0);
            _sieges[id - 1] = null;
            _freeSieges.Push(id);
            _siegeOf.Remove(pCity);
        }

        // 已画的格数改成 pShown：多出的格子归进攻方，退回的格子还给城；只重画这些格子所在的块和四周
        static void Retreat(Siege pSiege, int pId, int pShown)
        {
            if (pSiege.Tiles == null) return;
            int from = Math.Min(pShown, pSiege.Shown), to = Math.Max(pShown, pSiege.Shown);
            _touched.Clear();
            for (int i = from; i < to; i++)
            {
                int t = pSiege.Tiles[i];
                // 几何重算过的格子可能已不归这座城
                if (_tile[t] == pSiege.Slot) _cap[t] = i < pShown ? (ushort)pId : (ushort)0;
                else if (_cap[t] == pId) _cap[t] = 0;
                _touched.Add(t % _w / BorderGeometry.ZoneSize + t / _w / BorderGeometry.ZoneSize * _zonesX);
            }
            foreach (int zone in _touched)
            {
                MarkAround(zone % _zonesX, zone / _zonesX, 1, _edgeDirty);
                MarkAround(zone % _zonesX, zone / _zonesX, 1, _paintDirty);
            }
            pSiege.Shown = pShown;
        }

        // 城里的格子按被吃下的先后排序：沿「进攻方那一侧 → 城中心」的方向投影，归一到 0~1，加一点噪声
        static void Build(Siege pSiege)
        {
            City city = pSiege.City;
            Kingdom by = pSiege.By;
            pSiege.Rebuild = false;
            pSiege.Zones = city.zones.Count;
            pSiege.Shown = 0;

            var tiles = new List<int>();
            foreach (int zone in _slotZones[pSiege.Slot])
            {
                int x0 = zone % _zonesX * BorderGeometry.ZoneSize, y0 = zone / _zonesX * BorderGeometry.ZoneSize;
                for (int y = y0; y < y0 + BorderGeometry.ZoneSize && y < _h; y++)
                for (int x = x0; x < x0 + BorderGeometry.ZoneSize && x < _w; x++)
                    if (_tile[x + y * _w] == pSiege.Slot) tiles.Add(x + y * _w);
            }
            if (tiles.Count == 0)
            {
                pSiege.Tiles = Array.Empty<int>();
                pSiege.Keys = Array.Empty<float>();
                return;
            }

            // 城中心：各格的平均位置；进攻方：挨着这座城的进攻方地块的平均位置，没有（渡海来攻）就用进攻方的都城
            Vector2 center = Vector2.zero;
            foreach (int t in tiles) center += new Vector2(t % _w, t / _w);
            center /= tiles.Count;
            Vector2 origin = Vector2.zero;
            int near = 0;
            foreach (TileZone zone in city.zones)
                foreach (TileZone n in zone.neighbours)
                    if (n.city != null && n.city.kingdom == by)
                    {
                        origin += new Vector2(n.centerTile.x, n.centerTile.y);
                        near++;
                    }
            if (near > 0) origin /= near;
            else if (by.capital?.getTile() is WorldTile capital) origin = new Vector2(capital.x, capital.y);
            else origin = center - Vector2.right;
            Vector2 dir = center - origin;
            dir = dir.sqrMagnitude < 0.01f ? Vector2.right : dir.normalized;

            float min = float.MaxValue, max = float.MinValue;
            var depth = new float[tiles.Count];
            for (int i = 0; i < tiles.Count; i++)
            {
                int t = tiles[i];
                depth[i] = Vector2.Dot(new Vector2(t % _w, t / _w), dir);
                if (depth[i] < min) min = depth[i];
                if (depth[i] > max) max = depth[i];
            }
            float span = Math.Max(1f, max - min);
            var keys = new float[tiles.Count];
            int seed = unchecked((int)city.id);
            for (int i = 0; i < tiles.Count; i++)
            {
                int t = tiles[i];
                keys[i] = (depth[i] - min) / span + FrontWobble * (BorderGeometry.Fbm(t % _w, t / _w, seed) - 0.5f);
            }
            int[] order = tiles.ToArray();
            Array.Sort(keys, order);
            pSiege.Tiles = order;
            pSiege.Keys = keys;

            // 进攻方在这一图层上是哪一方：按它的一座城取（和各城的取法一样）
            TileZone anchor = by.capital != null && by.capital.hasZones() ? by.capital.zones[0] : null;
            if (anchor == null)
                foreach (City c in by.getCities())
                    if (c.hasZones()) { anchor = c.zones[0]; break; }
            if (!_custom.TryGetValue(_layer, out MetaZoneGetMetaSimple getter)) getter = AssetManager.meta_type_library.getZoneDelegate(_layer);
            pSiege.Meta = anchor == null ? 0 : MetaOf(getter(anchor));
            if (pSiege.Meta != 0 && _metaAnchor[pSiege.Meta] == null) _metaAnchor[pSiege.Meta] = anchor;
        }

        // 排好序的键里不超过 pProgress 的个数
        static int Count(float[] pKeys, float pProgress)
        {
            if (pKeys.Length == 0) return 0;
            if (pProgress >= 1f) return pKeys.Length;
            int lo = 0, hi = pKeys.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (pKeys[mid] <= pProgress) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        // 几何重算了一块地：块里的攻城标记清掉，牵涉的攻城下次重建
        static void ReshapedSieges(int pZone, int[] pOld, int[] pNew)
        {
            if (_siegeOf.Count == 0) return;
            int x0 = pZone % _zonesX * BorderGeometry.ZoneSize, y0 = pZone / _zonesX * BorderGeometry.ZoneSize;
            for (int y = y0; y < y0 + BorderGeometry.ZoneSize && y < _h; y++)
            for (int x = x0; x < x0 + BorderGeometry.ZoneSize && x < _w; x++)
                _cap[x + y * _w] = 0;
            foreach (Siege siege in _sieges)
            {
                if (siege == null || siege.Rebuild) continue;
                if (pOld != null && Array.IndexOf(pOld, siege.Slot) >= 0 || Array.IndexOf(pNew, siege.Slot) >= 0) siege.Rebuild = true;
            }
        }
    }

    // 原版攻城的方片：接手的图层上由平滑边界画成推进线
    [HarmonyPatch(typeof(QuantumSpriteLibrary), "drawCapturingZones")]
    static class Patch_SmoothBorderCapture
    {
        static bool Prefix()
        {
            if (!Safety.On(Sys.Interface)) return true;
            try { return !BorderMap.Owns(World.world?.getCachedMapMetaAsset()); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, "平滑边界·攻城", e);
                return true;
            }
        }
    }
}
