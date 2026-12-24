using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 攻城推进线与战线：将原版城市占领进度映射为由进攻侧推进的格子排序；交战双方接壤处描红。
    internal static partial class BorderMap
    {
        const float WarInterval = 1f;
        const float FrontWobble = 0.12f;
        const int FrontMemoryYears = 5;
        const float MemoMinTrust = 0.35f;
        const float ReaxisTrust = 0.5f, ReaxisDot = -0.2f;
        const float RetreatRate = 0.6f;

        sealed class Siege
        {
            public City City;
            public Kingdom By, Defender;
            public int Slot, Meta, Zones;
            public int[] Tiles;
            public float[] Keys;
            public int Shown;
            public float Progress;
            public bool Rebuild;
            // 推进场在开战时锁定，中途因城块变动重建时保持不变，避免未动格子的排序跳变。
            public bool Aimed;
            public Vector2 Center, Dir;
            public float Trust, Radius, Min, Span;
            // 新开攻城时先跟随原版实际计数，待上一场退兵残影的显示进度回落后再同步。
            public bool Fresh;
            public FrontMemo Memo;
        }

        sealed class FrontMemo
        {
            public Vector2 Dir;
            public float Trust;
            public Kingdom AtkRoot, DefRoot;
            public NanoObject AtkCamp, DefCamp;
            public double At;
        }

        static readonly Dictionary<long, FrontMemo> _fronts = new Dictionary<long, FrontMemo>();
        static readonly List<long> _staleFronts = new List<long>();
        static readonly HashSet<TileZone> _contact = new HashSet<TileZone>();
        static float _siegeAt;

        static ushort[] _cap = Array.Empty<ushort>();
        static readonly List<Siege> _sieges = new List<Siege>();
        static readonly Stack<int> _freeSieges = new Stack<int>();
        static readonly Dictionary<City, int> _siegeOf = new Dictionary<City, int>();
        static readonly List<City> _endedSieges = new List<City>();
        static readonly HashSet<int> _touched = new HashSet<int>();

        static HashSet<(long, long)> _wars = new HashSet<(long, long)>(), _nextWars = new HashSet<(long, long)>();
        static readonly HashSet<long> _warChanged = new HashSet<long>();
        static float _warAt;

        static bool AtWar(Kingdom a, Kingdom b) => _wars.Contains(a.id < b.id ? (a.id, b.id) : (b.id, a.id));

        static void ResetSieges()
        {
            _sieges.Clear();
            _freeSieges.Clear();
            _siegeOf.Clear();
            _fronts.Clear();
            _wars.Clear();
            _warAt = 0f;
        }

        static void ClearSieges()
        {
            if (_cap.Length > 0) Array.Clear(_cap, 0, _cap.Length);
            _sieges.Clear();
            _freeSieges.Clear();
            _siegeOf.Clear();
        }

        static void UpdateWars()
        {
            float now = Time.unscaledTime;
            if (now < _warAt) return;
            _warAt = now + WarInterval;
            PruneFronts();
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
                MarkFrontier(slot);
            }
            foreach (Siege siege in _sieges)
                if (siege != null && _warChanged.Contains(siege.By.id)) MarkSlot(siege.Slot);
        }

        static void MarkFrontier(int pSlot)
        {
            object kingdom = _slotKingdom[pSlot];
            foreach (int id in _slotZones[pSlot])
            {
                if (!TouchesChanged(id, kingdom)) continue;
                _edgeDirty.Add(id);
                MarkAround(id % _zonesX, id / _zonesX, 1, _paintDirty);
            }
        }

        static bool TouchesChanged(int pZone, object pKingdom)
        {
            int zx = pZone % _zonesX, zy = pZone / _zonesX;
            for (int dy = -1; dy <= 1; dy++)
            {
                int y = zy + dy;
                if (y < 0 || y >= _zonesY) continue;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = zx + dx;
                    if (x < 0 || x >= _zonesX) continue;
                    int[] owners = _zoneOwners[x + y * _zonesX];
                    if (owners == null) continue;
                    foreach (int o in owners)
                        if (o != 0 && _slotKingdom[o] is Kingdom other && other != pKingdom && _warChanged.Contains(other.id)) return true;
                }
            }
            return false;
        }

        static void MarkSlot(int pSlot)
        {
            foreach (int id in _slotZones[pSlot])
            {
                MarkAround(id % _zonesX, id / _zonesX, 1, _edgeDirty);
                MarkAround(id % _zonesX, id / _zonesX, 1, _paintDirty);
            }
        }

        static void UpdateSieges()
        {
            bool show = EnemyLayer && Tune.SiegeLine.On;
            float now = Time.unscaledTime;
            float dt = World.world.isPaused() ? 0f : Mathf.Min(now - _siegeAt, 0.5f);
            _siegeAt = now;
            _endedSieges.Clear();
            foreach (KeyValuePair<City, int> pair in _siegeOf)
                if (!show || !Advance(_sieges[pair.Value - 1], dt)) _endedSieges.Add(pair.Key);
            foreach (City city in _endedSieges) EndSiege(city);
            if (!show) return;

            MetaZoneGetMetaSimple getter = LayerGetter;
            foreach (City city in World.world.cities)
            {
                if (!_slotOf.TryGetValue(city, out int slot)) continue;
                if (!_siegeOf.TryGetValue(city, out int id))
                {
                    if (!Capturing(city, out Kingdom by)) continue;
                    id = _freeSieges.Count > 0 ? _freeSieges.Pop() : _sieges.Count + 1;
                    if (id > ushort.MaxValue) continue;
                    var fresh = new Siege { City = city, By = by, Defender = city.kingdom, Slot = slot, Rebuild = true, Fresh = true };
                    if (id > _sieges.Count) _sieges.Add(fresh);
                    else _sieges[id - 1] = fresh;
                    _siegeOf[city] = id;
                    Build(fresh);
                    if (!Advance(fresh, 0f))
                    {
                        EndSiege(city);
                        continue;
                    }
                }
                Siege siege = _sieges[id - 1];
                if (siege.Rebuild || siege.Zones != city.zones.Count)
                {
                    Retreat(siege, id, 0);
                    Build(siege);
                }
                Attribute(siege, getter);
                int shown = Count(siege.Keys, siege.Progress);
                if (shown != siege.Shown) Retreat(siege, id, shown);
            }
        }

        static bool Capturing(City pCity, out Kingdom pBy)
        {
            pBy = pCity.being_captured_by;
            return pBy != null && pBy.isAlive() && pBy != pCity.kingdom && pBy.isEnemy(pCity.kingdom)
                && pCity.last_visual_capture_ticks > 0 && !pCity.isRekt() && pCity.hasZones();
        }

        static bool Advance(Siege pSiege, float pDt)
        {
            City city = pSiege.City;
            if (city.isRekt() || !city.hasZones() || city.kingdom != pSiege.Defender || !pSiege.By.isAlive()) return false;
            Kingdom by = city.being_captured_by;
            if (by != null && by != pSiege.By) return false;
            float visual = Mathf.Clamp01(city.last_visual_capture_ticks / 100f);
            bool enemy = pSiege.By.isEnemy(city.kingdom);
            if (by != null && enemy)
            {
                if (pSiege.Fresh)
                {
                    float ticks = Mathf.Clamp01(city.getCaptureTicks() / 100f);
                    if (visual > ticks + 0.01f) visual = ticks;
                    else pSiege.Fresh = false;
                }
                pSiege.Progress = visual;
            }
            else
            {
                float target = by == null && enemy ? Mathf.Min(visual, pSiege.Progress) : 0f;
                pSiege.Progress = Mathf.MoveTowards(pSiege.Progress, target, RetreatRate * pDt);
            }
            return pSiege.Progress > 0f;
        }

        static void EndSiege(City pCity)
        {
            if (!_siegeOf.TryGetValue(pCity, out int id)) return;
            Siege siege = _sieges[id - 1];
            Retreat(siege, id, 0);
            _sieges[id - 1] = null;
            _freeSieges.Push(id);
            _siegeOf.Remove(pCity);
            // 城市可能已销毁，不得读取其 id。
            if (siege.Memo != null) siege.Memo.At = World.world.getCurWorldTime();
        }

        static void Retreat(Siege pSiege, int pId, int pShown)
        {
            if (pSiege.Tiles == null) return;
            int from = Math.Min(pShown, pSiege.Shown), to = Math.Max(pShown, pSiege.Shown);
            _touched.Clear();
            for (int i = from; i < to; i++)
            {
                int t = pSiege.Tiles[i];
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

        static void Build(Siege pSiege)
        {
            City city = pSiege.City;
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

            bool aim = !pSiege.Aimed;
            if (aim) Aim(pSiege, tiles);
            var depth = new float[tiles.Count];
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < tiles.Count; i++)
            {
                int t = tiles[i];
                Vector2 u = (new Vector2(t % _w, t / _w) - pSiege.Center) / pSiege.Radius;
                depth[i] = Depth(u, pSiege.Dir, pSiege.Trust);
                if (depth[i] < min) min = depth[i];
                if (depth[i] > max) max = depth[i];
            }
            if (aim)
            {
                pSiege.Min = min;
                pSiege.Span = Math.Max(1e-4f, max - min);
            }
            var keys = new float[tiles.Count];
            int seed = unchecked((int)city.id);
            for (int i = 0; i < tiles.Count; i++)
            {
                int t = tiles[i];
                keys[i] = (depth[i] - pSiege.Min) / pSiege.Span + FrontWobble * (BorderGeometry.Fbm(t % _w, t / _w, seed) - 0.5f);
            }
            int[] order = tiles.ToArray();
            Array.Sort(keys, order);
            pSiege.Tiles = order;
            pSiege.Keys = keys;
        }

        // 攻方的归属方随结盟、宗藩与都城变化，且 Remap 会清空锚点，故每次上色重新取值。
        static void Attribute(Siege pSiege, MetaZoneGetMetaSimple pGetter)
        {
            Kingdom by = pSiege.By;
            TileZone anchor = by.capital != null && by.capital.hasZones() ? by.capital.zones[0] : null;
            if (anchor == null)
                foreach (City c in by.getCities())
                    if (c.hasZones()) { anchor = c.zones[0]; break; }
            int meta = anchor == null ? 0 : AnchoredMeta(pGetter, anchor);
            if (meta == pSiege.Meta) return;
            pSiege.Meta = meta;
            if (pSiege.Shown > 0) MarkSlot(pSiege.Slot);
        }

        // 推进场深度（越大越晚陷落）：随可信度 c 从城中心（c=0）移向守方后侧（c=0.5）直至无穷远（c=1，直线推进），等深线为圆弧。
        static float Depth(Vector2 u, Vector2 d, float c)
        {
            float a = 1f - c;
            return (2f * c * Vector2.Dot(u, d) - a * u.sqrMagnitude) / (c + (a * u - c * d).magnitude + 1e-5f);
        }

        static void Aim(Siege pSiege, List<int> pTiles)
        {
            City city = pSiege.City;
            Vector2 center = Vector2.zero;
            foreach (int t in pTiles) center += new Vector2(t % _w, t / _w);
            center /= pTiles.Count;
            float r2 = 1f;
            foreach (int t in pTiles) r2 = Math.Max(r2, (new Vector2(t % _w, t / _w) - center).sqrMagnitude);

            Estimate(city, pSiege.By, center, out Vector2 dir, out float trust);
            Kingdom atkRoot = Vassals.Root(pSiege.By), defRoot = Vassals.Root(pSiege.Defender);
            NanoObject atkCamp = Camp.Of(pSiege.By), defCamp = Camp.Of(pSiege.Defender);
            if (_fronts.TryGetValue(city.id, out FrontMemo memo) && Date.getYearsSince(memo.At) <= FrontMemoryYears && memo.Trust >= MemoMinTrust)
            {
                int sign = memo.AtkRoot == atkRoot || memo.AtkCamp == atkCamp ? 1
                    : memo.DefRoot == atkRoot || memo.DefCamp == atkCamp ? -1 : 0;
                Vector2 kept = memo.Dir * sign;
                if (sign != 0 && !(trust >= ReaxisTrust && Vector2.Dot(kept, dir) < ReaxisDot))
                {
                    dir = kept;
                    trust = memo.Trust;
                    // 同方接力（如盟友换手或切换图层后重建）直接承接原进度。
                    if (sign > 0) pSiege.Fresh = false;
                }
            }

            pSiege.Aimed = true;
            pSiege.Center = center;
            pSiege.Radius = Mathf.Sqrt(r2);
            pSiege.Dir = dir;
            pSiege.Trust = trust;
            if (memo == null) _fronts[city.id] = memo = new FrontMemo();
            pSiege.Memo = memo;
            memo.Dir = dir;
            memo.Trust = trust;
            memo.AtkRoot = atkRoot;
            memo.AtkCamp = atkCamp;
            memo.DefRoot = defRoot;
            memo.DefCamp = defCamp;
            memo.At = World.world.getCurWorldTime();
        }

        // 无接壤（跨海进攻）时以最近同阵营城市为起点，按单侧受敌处理。
        static void Estimate(City pCity, Kingdom pBy, Vector2 pCenter, out Vector2 pDir, out float pTrust)
        {
            NanoObject camp = Camp.Of(pBy);
            _contact.Clear();
            Vector2 sum = Vector2.zero;
            foreach (TileZone zone in pCity.zones)
                foreach (TileZone n in zone.neighbours)
                {
                    City c = n.city;
                    if (c == null || c == pCity || c.kingdom == null || Camp.Of(c.kingdom) != camp || !_contact.Add(n)) continue;
                    Vector2 v = new Vector2(n.centerTile.x, n.centerTile.y) - pCenter;
                    if (v.sqrMagnitude > 0.01f) sum += v.normalized;
                }
            if (_contact.Count > 0)
            {
                Vector2 mean = sum / _contact.Count;
                pTrust = mean.magnitude;
                pDir = pTrust > 1e-4f ? -mean / pTrust : Vector2.right;
                return;
            }
            pTrust = 1f;
            float best = float.MaxValue;
            Vector2 origin = pCenter - Vector2.right;
            foreach (City c in World.world.cities)
            {
                if (c == pCity || c.isRekt() || c.kingdom == null || Camp.Of(c.kingdom) != camp || !(c.getTile() is WorldTile tile)) continue;
                Vector2 p = new Vector2(tile.x, tile.y);
                float d = (p - pCenter).sqrMagnitude;
                if (d < best) { best = d; origin = p; }
            }
            Vector2 dir = pCenter - origin;
            pDir = dir.sqrMagnitude < 0.01f ? Vector2.right : dir.normalized;
        }

        public static IEnumerable<string> DescribeSieges()
        {
            foreach (Siege siege in _sieges)
            {
                if (siege == null) continue;
                yield return $"  siege {siege.City.name}（{Name(siege.Defender)}）← {Name(siege.By)} dir=({siege.Dir.x:F2},{siege.Dir.y:F2}) trust={siege.Trust:F2} progress={siege.Progress:F2} shown={siege.Shown}/{siege.Tiles?.Length ?? 0} fresh={siege.Fresh}";
            }
            foreach (City city in World.world.cities)
                if (_fronts.TryGetValue(city.id, out FrontMemo m))
                    yield return $"  front {city.name} dir=({m.Dir.x:F2},{m.Dir.y:F2}) trust={m.Trust:F2} atk={Name(m.AtkRoot)} def={Name(m.DefRoot)} years={Date.getYearsSince(m.At)}";
        }

        public static string VerifyEdges()
        {
            if (!_owned || _calc == null) return "! not owned";
            if (_reshape.Count > 0 || _edgeDirty.Count > 0) return "! pending";
            byte[] kept = (byte[])_edge.Clone();
            for (int id = 0; id < _zoneSlot.Length; id++) Edges(id);
            int wrong = 0, front = 0;
            for (int t = 0; t < kept.Length; t++)
            {
                if (kept[t] != _edge[t]) wrong++;
                if (_edge[t] == EdgeFront) front++;
            }
            if (wrong > 0)
                for (int id = 0; id < _zoneSlot.Length; id++) _paintDirty.Add(id);
            return $"@verify edges mismatches={wrong} front={front} wars={_wars.Count}";
        }

        static string Name(Kingdom pKingdom) => pKingdom == null || !pKingdom.isAlive() ? "-" : pKingdom.name;

        static void PruneFronts()
        {
            if (_fronts.Count == 0) return;
            _staleFronts.Clear();
            foreach (KeyValuePair<long, FrontMemo> pair in _fronts)
                if (Date.getYearsSince(pair.Value.At) > FrontMemoryYears) _staleFronts.Add(pair.Key);
            foreach (long id in _staleFronts) _fronts.Remove(id);
        }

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

    // 接管的图层上屏蔽原版攻城方片，由平滑边界绘制推进线。
    [HarmonyPatch(typeof(QuantumSpriteLibrary), "drawCapturingZones")]
    static class Patch_SmoothBorderCapture
    {
        static bool Prefix()
        {
            if (!Safety.On(Sys.Interface) || !Tune.SiegeLine.On) return true;
            try { return !BorderMap.Owns(World.world?.getCachedMapMetaAsset()); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, "平滑边界·攻城", e);
                return true;
            }
        }
    }
}
