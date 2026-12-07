using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 攻城与战线：原版攻城只有整座城的进度（0~100），满了整城易手，进度画成从城中心按块铺开的方片。
    // 这里把进度画成从进攻方那一侧推进的一条线：城里每格按「多晚被吃下」加一点噪声排好序，进度到哪，前面那么多格就画成进攻方的。
    // 推进的方向和形状每座城记一阵子（战线记忆），反复争夺的城沿同一条轴来回推。
    // 吃下的格子在图上直接归进攻方（国界跟着推进线走）；交战双方相接处（城市、王国、联盟图层）描成朱红色的战线
    internal static partial class BorderMap
    {
        const float WarInterval = 1f;
        // 推进线的起伏：占城内纵深的比例
        const float FrontWobble = 0.12f;
        // 战线记忆的有效期（游戏年），开打、收场时刷新
        const int FrontMemoryYears = 5;
        // 记下的可信度低于这个（上一场是合围，方向近乎随机）不沿用
        const float MemoMinTrust = 0.35f;
        // 这次接壤的可信度至少这么高、方向和记下的夹角余弦低于这个：打到了背面，重定方向
        const float ReaxisTrust = 0.5f, ReaxisDot = -0.2f;
        // 退兵时推进线每秒至多退回全城的多少
        const float RetreatRate = 0.6f;

        sealed class Siege
        {
            public City City;
            public Kingdom By, Defender;
            public int Slot, Meta, Zones;
            // 城里的格子按被吃下的先后排好；前 Shown 格已画成进攻方的
            public int[] Tiles;
            public float[] Keys;
            public int Shown;
            public float Progress;
            public bool Rebuild;
            // 推进场：开打时定下，中途重建（城的地块变了、几何重算）只重排格子，场不变，没动的格子键不变
            public bool Aimed;
            public Vector2 Center, Dir;
            public float Trust, Radius, Min, Span;
            // 新开的一场先按原版的攻城计数画，等原版的显示进度（上一场退兵的残影）降下来再跟它
            public bool Fresh;
        }

        // 战线记忆：每座城最近一场的推进方向、可信度和交战双方（宗主和阵营都记，打到一半结盟、退盟也认得出）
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
            _fronts.Clear();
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

        // 交战关系每秒对一遍；变了的国家，它挨着别国的块重判边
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
            // 攻城吃下的格子算进攻方的国家
            foreach (Siege siege in _sieges)
                if (siege != null && _warChanged.Contains(siege.By.id)) MarkSlot(siege.Slot);
        }

        // 交战关系变了：战线只出现在两国相接处，只有挨着另一个交战关系也变了的国家的块要重判边（连同四周重涂浅带），不重画整座城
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

        // 这块地连同周围一圈里，有没有格子归交战关系也变了的别国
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

        // 只在城市、王国、联盟一类的图层上画（原版的攻城方片也只画在这几种图层上）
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
                int shown = Count(siege.Keys, siege.Progress);
                if (shown != siege.Shown) Retreat(siege, id, shown);
            }
        }

        // 有敌国在攻这座城：开一场
        static bool Capturing(City pCity, out Kingdom pBy)
        {
            pBy = pCity.being_captured_by;
            return pBy != null && pBy.isAlive() && pBy != pCity.kingdom && pBy.isEnemy(pCity.kingdom)
                && pCity.last_visual_capture_ticks > 0 && !pCity.isRekt() && pCity.hasZones();
        }

        // 这一场的进度推到哪；返回 false 时收场。城易手、进攻方亡国、换了进攻方都当场收掉（换的进攻方另开一场）；
        // 原版清掉了进攻方（守住了）跟着原版的显示进度退回，已停战的自己退回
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
            Retreat(_sieges[id - 1], id, 0);
            _sieges[id - 1] = null;
            _freeSieges.Push(id);
            _siegeOf.Remove(pCity);
            if (_fronts.TryGetValue(pCity.id, out FrontMemo memo)) memo.At = World.world.getCurWorldTime();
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

        // 城里的格子按被吃下的先后排序：键是推进场的深度归一到 0~1，加一点噪声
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

            // 进攻方在这一图层上是哪一方：按它的一座城取（和各城的取法一样）
            TileZone anchor = by.capital != null && by.capital.hasZones() ? by.capital.zones[0] : null;
            if (anchor == null)
                foreach (City c in by.getCities())
                    if (c.hasZones()) { anchor = c.zones[0]; break; }
            if (!_custom.TryGetValue(_layer, out MetaZoneGetMetaSimple getter)) getter = AssetManager.meta_type_library.getZoneDelegate(_layer);
            pSiege.Meta = anchor == null ? 0 : MetaOf(getter(anchor));
            if (pSiege.Meta != 0 && _metaAnchor[pSiege.Meta] == null) _metaAnchor[pSiege.Meta] = anchor;
        }

        // 推进场的深度，越大越晚被吃下。u 是格子相对城中心的位置除以半径，d 是推进方向，c 是可信度：
        // 最后陷落的点随 c 从城中心（c=0，四面往中心收）移到守方后门（c=0.5，两翼包抄）再移到无穷远（c=1，直线推进），
        // 等深线是以它为圆心的圆弧；守方后门总在最后，不会从背后先塌
        static float Depth(Vector2 u, Vector2 d, float c)
        {
            float a = 1f - c;
            return (2f * c * Vector2.Dot(u, d) - a * u.sqrMagnitude) / (c + (a * u - c * d).magnitude + 1e-5f);
        }

        // 定这一场的推进场：城中心、半径，方向和可信度先看战线记忆，用不上再按接壤估计，定下后记住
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
                // 同一方再攻沿用；原守方反攻取反方向；接壤明确且打到了背面才重定
                int sign = memo.AtkRoot == atkRoot || memo.AtkCamp == atkCamp ? 1
                    : memo.DefRoot == atkRoot || memo.DefCamp == atkCamp ? -1 : 0;
                Vector2 kept = memo.Dir * sign;
                if (sign != 0 && !(trust >= ReaxisTrust && Vector2.Dot(kept, dir) < ReaxisDot))
                {
                    dir = kept;
                    trust = memo.Trust;
                    // 同一方接力（盟友换手、换图层后重开），接着上一场的进度画
                    if (sign > 0) pSiege.Fresh = false;
                }
            }

            pSiege.Aimed = true;
            pSiege.Center = center;
            pSiege.Radius = Mathf.Sqrt(r2);
            pSiege.Dir = dir;
            pSiege.Trust = trust;
            if (memo == null) _fronts[city.id] = memo = new FrontMemo();
            memo.Dir = dir;
            memo.Trust = trust;
            memo.AtkRoot = atkRoot;
            memo.AtkCamp = atkCamp;
            memo.DefRoot = defRoot;
            memo.DefCamp = defCamp;
            memo.At = World.world.getCurWorldTime();
        }

        // 按接壤估计：城中心指向各块接壤的进攻方阵营地块的单位向量取平均，反过来是推进方向，长短是可信度
        // （一面受敌接近 1，四面合围接近 0）；不接壤（渡海来攻）从最近的一座同阵营的城推过来，算一面受敌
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

        // 开发命令 borders sieges：各场攻城的推进场和进度，及战线记忆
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

        // 开发命令 borders verify：全图重新判一遍边，和增量维护的结果逐格比（只在没有待重算、待判边的块时比）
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

        // 过期的战线记忆每秒清一次
        static void PruneFronts()
        {
            if (_fronts.Count == 0) return;
            _staleFronts.Clear();
            foreach (KeyValuePair<long, FrontMemo> pair in _fronts)
                if (Date.getYearsSince(pair.Value.At) > FrontMemoryYears) _staleFronts.Add(pair.Key);
            foreach (long id in _staleFronts) _fronts.Remove(id);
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
