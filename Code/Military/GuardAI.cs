using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityPools;

namespace DiplomacyOverhaul
{
    public static class GuardAI
    {
        const int TaskAttack = 1, TaskRescue = 2, TaskRest = 3, TaskStandby = 4;
        // 任务编号 5 保留给 Guard.TaskPlayer
        const int TaskCapital = 6, TaskPatrol = 7, TaskRelieve = 8;
        internal const int TaskMutiny = 9;
        const string KeyTaskCity = "vd_army_task_city";
        const string KeyStart = "vd_army_start";
        const string KeySince = "vd_army_since";
        const string KeyDuty = "vd_guard_duty";
        const string KeySector = "vd_guard_sector";
        const string KeyStep = "vd_guard_step";
        const string KeyArrived = "vd_guard_arrived";

        internal const float StrikeRatio = 1f;
        const float RescueRatio = 1.5f;
        static float BrokenShare => Tune.BrokenShare.Share;
        const float RestedShare = 0.8f;
        const int RestMonths = 6;
        const int LingerMonths = 1;
        const int RotateYears = 10;
        const int PatrolMonths = 6;
        const int TravelMonths = 12;
        const float PatrolShare = 0.5f;
        const int PointSpacing = 24;

        static int Task(Army a)
        {
            a.data.get(Guard.KeyTask, out int t, Guard.TaskNone);
            return t;
        }

        static void SetTask(Army a, int pTask, City pCity)
        {
            a.data.set(Guard.KeyTask, pTask);
            if (pCity == null) a.data.removeLong(KeyTaskCity);
            else a.data.set(KeyTaskCity, pCity.id);
            a.data.set(KeyStart, a.countUnits());
            a.data.set(KeySince, (float)World.world.getCurWorldTime());
        }

        static City TaskCity(Army a)
        {
            a.data.get(KeyTaskCity, out long id, -1L);
            City c = id < 0 ? null : World.world.cities.get(id);
            return c == null || c.isRekt() ? null : c;
        }

        static int Start(Army a)
        {
            a.data.get(KeyStart, out int n, 0);
            return Mathf.Max(n, 1);
        }

        static double Since(Army a)
        {
            a.data.get(KeySince, out float t, 0f);
            return World.world.getCurWorldTime() - t;
        }

        internal static Vector2 Position(Army a)
        {
            Actor lead = a.getCaptain();
            if (lead == null || lead.isRekt()) lead = a.units[0];
            return lead.current_position;
        }

        internal static WorldTile Tile(Army a)
        {
            Actor lead = a.getCaptain();
            if (lead == null || lead.isRekt()) lead = a.units[0];
            return lead.current_tile;
        }

        static readonly Dictionary<Kingdom, Dictionary<City, int>> _defenders = WorldCache.Map<Kingdom, Dictionary<City, int>>();

        internal static int Defenders(City pCity)
        {
            Kingdom k = pCity.kingdom;
            if (k == null) return 0;
            if (!_defenders.TryGetValue(k, out Dictionary<City, int> map))
            {
                map = new Dictionary<City, int>();
                foreach (Actor a in k.units)
                {
                    if (a.isRekt() || !(a.isWarrior() || a.isCityLeader() || a.isKing())) continue;
                    City at = a.current_tile?.zone_city;
                    if (at == null || at.kingdom != k) continue;
                    map.TryGetValue(at, out int n);
                    map[at] = n + 1;
                }
                _defenders[k] = map;
            }
            return map.TryGetValue(pCity, out int count) ? count : 0;
        }

        // 每月开头按队长当前及邻近区块建立城市索引；本轮结算内队长位置不变（合并保留原队长）
        static readonly Dictionary<City, List<Army>> _near = WorldCache.Map<City, List<Army>>();

        static void IndexNear(List<Army> pAll)
        {
            _near.Clear();
            foreach (Army a in pAll)
            {
                Actor lead = a.getCaptain();
                if (lead == null || lead.isRekt()) continue;
                TileZone zone = lead.current_tile?.zone;
                if (zone == null) continue;
                AddNear(zone.city, a);
                foreach (TileZone z in zone.neighbours_all) AddNear(z.city, a);
            }
        }

        // 同一军队连续追加，检查队尾即可去重
        static void AddNear(City pCity, Army pArmy)
        {
            if (pCity == null) return;
            if (!_near.TryGetValue(pCity, out List<Army> list)) _near[pCity] = list = new List<Army>();
            if (list.Count == 0 || list[list.Count - 1] != pArmy) list.Add(pArmy);
        }

        internal static int Pressure(City pCity)
        {
            Kingdom owner = pCity.kingdom;
            if (owner == null || !owner.isAlive()) return 0;
            if (!_near.TryGetValue(pCity, out List<Army> armies)) return 0;
            int sum = 0;
            foreach (Army a in armies)
            {
                Kingdom k = Orders.KingdomOf(a);
                if (k == null || !k.isAlive() || !k.isEnemy(owner)) continue;
                Actor lead = a.getCaptain();
                if (lead == null || lead.isRekt() || lead.isInsideSomething()) continue;
                TileZone zone = lead.current_tile?.zone;
                if (zone == null) continue;
                bool near = zone.city == pCity;
                if (!near)
                    foreach (TileZone z in zone.neighbours_all)
                        if (z.city == pCity)
                        {
                            near = true;
                            break;
                        }
                if (near) sum += a.countUnits();
            }
            return sum;
        }

        public static void UpdateAll()
        {
            _defenders.Clear();
            _near.Clear();
            if (!Military.On) return;
            var all = new List<Army>();
            var byKingdom = new Dictionary<Kingdom, List<Army>>();
            foreach (Army a in World.world.armies)
            {
                if (!Orders.HasUnits(a)) continue;
                Kingdom k = Orders.KingdomOf(a);
                if (k == null || !k.isAlive()) continue;
                all.Add(a);
                if (!Guard.Is(a) || Mutinous(k, a)) continue;
                if (!byKingdom.TryGetValue(k, out List<Army> list)) byKingdom[k] = list = new List<Army>();
                list.Add(a);
            }
            IndexNear(all);
            // 本轮只下达调动指令，附庸关系不变
            var vassals = new Dictionary<Kingdom, List<Kingdom>>();
            foreach (Kingdom k in World.world.kingdoms)
            {
                Kingdom lord = Vassals.GetOverlord(k);
                if (lord == null || lord == k) continue;
                if (!vassals.TryGetValue(lord, out List<Kingdom> list)) vassals[lord] = list = new List<Kingdom>();
                list.Add(k);
            }
            Transport.Quiet = true;
            try
            {
                foreach (var kv in byKingdom) Update(kv.Key, kv.Value, vassals);
                all.RemoveAll(a => Guard.Is(a) || Mutinous(Orders.KingdomOf(a), a));
                LocalAI.UpdateAll(all);
                foreach (Kingdom k in World.world.kingdoms) March(k, Mutiny.Troops(k));
            }
            finally
            {
                Transport.Quiet = false;
            }
        }

        // 兵变期间领头将领所部只听将领号令，国家与城主不得调动
        static bool Mutinous(Kingdom pKingdom, Army a) => Mutiny.Troops(pKingdom) == a;

        static void March(Kingdom pKingdom, Army a)
        {
            City capital = pKingdom.capital;
            if (!Orders.HasUnits(a) || Task(a) == Guard.TaskPlayer || capital == null || capital.isRekt()) return;
            if (Task(a) == TaskMutiny && Orders.GetGarrison(a) == capital) return;
            Orders.MoveArmy(a, capital);
            SetTask(a, TaskMutiny, capital);
        }

        static void Update(Kingdom pKingdom, List<Army> pGroups, Dictionary<Kingdom, List<Kingdom>> pVassals)
        {
            foreach (Army g in pGroups) Expire(pKingdom, g);
            Merge(pGroups);
            var idle = new List<Army>();
            foreach (Army g in pGroups)
                if (Keep(pKingdom, g)) continue;
                else idle.Add(g);

            var threatened = new List<(City city, int enemy)>();
            foreach (City c in OwnAndVassalCities(pKingdom, pVassals))
            {
                int enemy = Pressure(c);
                if (enemy > Defenders(c)) threatened.Add((c, enemy));
            }
            threatened.Sort((a, b) =>
            {
                bool ca = a.city == pKingdom.capital, cb = b.city == pKingdom.capital;
                if (ca != cb) return ca ? -1 : 1;
                return b.city.getPopulationPeople().CompareTo(a.city.getPopulationPeople());
            });

            foreach (var (city, enemy) in threatened)
            {
                int have = Defenders(city);
                foreach (Army g in pGroups)
                    // 守军只含城主国单位：附庸城内的本国编队须另计，本国城内的已计入
                    if (Task(g) == TaskRescue && TaskCity(g) == city && (city.kingdom != pKingdom || Tile(g).zone_city != city)) have += g.countUnits();
                float need = enemy * RescueRatio;
                List<Army> pool = idle;
                if (city == pKingdom.capital && have + Sum(idle) < need)
                {
                    pool = new List<Army>(idle);
                    foreach (Army g in pGroups)
                        if (Task(g) == TaskAttack) pool.Add(g);
                }
                while (have < need && pool.Count > 0)
                {
                    Army g = Nearest(pool, city.city_center);
                    pool.Remove(g);
                    idle.Remove(g);
                    Orders.MoveArmy(g, city);
                    SetTask(g, TaskRescue, city);
                    have += g.countUnits();
                }
            }

            if (idle.Count == 0) return;
            if (HasWar(pKingdom)) Attack(pKingdom, pGroups, idle);
            else Peace(pKingdom, idle);
        }

        // 任务已结束的编队先行解除，使其能参与本月合并；战损撤退在合并后判定
        static void Expire(Kingdom pKingdom, Army g)
        {
            int task = Task(g);
            bool over = false;
            if (task == TaskAttack) over = Orders.Target(g) == null;
            else if (task == TaskRescue)
            {
                City city = TaskCity(g);
                if (city == null) over = true;
                else if (Own(pKingdom, city.kingdom)) over = Pressure(city) == 0 && Since(g) >= LingerMonths * Clock.MonthLength;
                else over = city.kingdom == null || !city.kingdom.isAlive() || !pKingdom.isEnemy(city.kingdom);
            }
            if (over) g.data.set(Guard.KeyTask, Guard.TaskNone);
        }

        static bool Keep(Kingdom pKingdom, Army g)
        {
            int task = Task(g);
            switch (task)
            {
                case Guard.TaskPlayer:
                    return true;
                case TaskAttack:
                    if (g.countUnits() < Start(g) * BrokenShare) return Rest(pKingdom, g);
                    return true;
                case TaskRescue:
                {
                    City city = TaskCity(g);
                    if (!Own(pKingdom, city.kingdom))
                    {
                        Orders.Order(g, city);
                        SetTask(g, TaskAttack, city);
                        return true;
                    }
                    if (g.countUnits() < Start(g) * BrokenShare) return Rest(pKingdom, g);
                    if (Pressure(city) > 0) g.data.set(KeySince, (float)World.world.getCurWorldTime());
                    return true;
                }
                case TaskRest:
                    if (g.countUnits() >= Start(g) * RestedShare) return false;
                    if (Since(g) >= RestMonths * Clock.MonthLength) return false;
                    if (!Orders.HasStation(g)) return Rest(pKingdom, g);
                    return true;
                case TaskStandby:
                    if (!Orders.HasStation(g)) g.data.set(Guard.KeyTask, Guard.TaskNone);
                    return false;
                case TaskMutiny:
                    g.data.set(Guard.KeyTask, Guard.TaskNone);
                    return false;
                default:
                    return false;
            }
        }

        // 休整保留出发时的 KeyStart 作为补员基准
        static bool Rest(Kingdom pKingdom, Army g)
        {
            City home = NearestCity(CampCities(pKingdom), Position(g), Tile(g));
            if (home == null) return false;
            int start = Start(g);
            Orders.MoveArmy(g, home);
            SetTask(g, TaskRest, home);
            g.data.set(KeyStart, start);
            return true;
        }

        static void Attack(Kingdom pKingdom, List<Army> pGroups, List<Army> pIdle)
        {
            var candidates = new List<City>();
            using (var pool = new ListPool<City>(World.world.cities.Count))
            {
                World.world.wars.getWarCities(pKingdom, pool);
                foreach (City c in pool)
                    if (!c.isRekt() && c.getTile() != null) candidates.Add(c);
            }
            if (candidates.Count == 0)
            {
                Peace(pKingdom, pIdle);
                return;
            }
            var committed = new Dictionary<City, int>();
            foreach (Army g in pGroups)
            {
                if (Task(g) != TaskAttack) continue;
                City t = Orders.Target(g);
                if (t == null) continue;
                committed.TryGetValue(t, out int n);
                committed[t] = n + g.countUnits();
            }

            pIdle.Sort((a, b) => b.countUnits().CompareTo(a.countUnits()));
            int spare = Sum(pIdle);
            foreach (Army g in pIdle)
            {
                spare -= g.countUnits();
                WorldTile from = Tile(g);
                bool port = HasPort(pKingdom, from);
                City best = null, bestAny = null;
                float bestScore = 0f, bestAnyScore = 0f;
                bool bestJoins = false;
                foreach (City c in candidates)
                {
                    if (!port && !c.getTile().isSameIsland(from)) continue;
                    float need = (Defenders(c) + 0f) * StrikeRatio;
                    committed.TryGetValue(c, out int have);
                    if (have > 0 && have >= need) continue;
                    float score = Score(c, from);
                    if (score > bestAnyScore)
                    {
                        bestAny = c;
                        bestAnyScore = score;
                    }
                    if (have + g.countUnits() + spare < need) continue;
                    bool joins = have > 0;
                    if (best != null && bestJoins && !joins) continue;
                    if (best == null || (joins && !bestJoins) || score > bestScore)
                    {
                        best = c;
                        bestScore = score;
                        bestJoins = joins;
                    }
                }
                if (best != null)
                {
                    Orders.Order(g, best);
                    SetTask(g, TaskAttack, best);
                    committed.TryGetValue(best, out int n);
                    committed[best] = n + g.countUnits();
                    continue;
                }
                // 已待命或驻守都城的编队不随目标分值波动重复调动
                if (bestAny != null && !((Task(g) == TaskStandby || Task(g) == TaskCapital) && Orders.HasStation(g))) Standby(pKingdom, g, bestAny.city_center);
            }
        }

        internal static float Score(City c, WorldTile pFrom)
        {
            float value = c.getPopulationPeople() + 1f;
            if (c.isCapitalCity()) value *= 2f;
            float dist = Mathf.Max(10f, Mathf.Sqrt(Toolbox.SquaredDistVec2Float(pFrom.posV, c.city_center)));
            return value / (Defenders(c) + 1f) / dist;
        }

        // 港口位于水面，须用 Docks.getIsland() 获取其所属城市的大陆
        static bool HasPort(Kingdom pKingdom, WorldTile pFrom)
        {
            foreach (City own in pKingdom.getCities())
                foreach (Building b in own.buildings)
                    if (b.component_docks != null && !b.isRekt() && b.component_docks.getIsland() == pFrom.region.island) return true;
            return false;
        }

        static void Standby(Kingdom pKingdom, Army g, Vector2 pToward)
        {
            City post = NearestCity(CampCities(pKingdom), pToward, Tile(g));
            if (post == null) return;
            if (Task(g) == TaskStandby && Orders.GetGarrison(g) == post) return;
            Orders.MoveArmy(g, post);
            SetTask(g, TaskStandby, post);
        }

        static void Peace(Kingdom pKingdom, List<Army> pIdle)
        {
            City capital = pKingdom.capital;
            if (capital == null || capital.isRekt() || capital.getTile() == null)
            {
                foreach (Army g in pIdle)
                    if (!(Task(g) == TaskStandby && Orders.HasStation(g))) Standby(pKingdom, g, Position(g));
                return;
            }
            float now = (float)World.world.getCurWorldTime();
            var patrols = new Dictionary<long, int>();
            Army duty = null, relief = null;
            foreach (Army g in pIdle)
            {
                int task = Task(g);
                if (task == TaskCapital && duty == null) duty = g;
                else if (task == TaskRelieve && relief == null) relief = g;
                else if (task == TaskPatrol) Count(patrols, Sector(g), 1);
            }
            if (duty == null && relief != null)
            {
                duty = relief;
                relief = null;
            }
            if (duty == null) duty = PickDuty(pIdle, capital);
            if (duty != null) Garrison(duty, capital, now);

            var done = new HashSet<Army> { duty };
            if (relief != null)
            {
                done.Add(relief);
                if (Tile(relief).zone_city == capital)
                {
                    Garrison(relief, capital, now);
                    if (duty.countUnits() < Guard.GroupCap * PatrolShare || !StartPatrol(pKingdom, duty, patrols, now)) Reserve(duty, capital);
                    duty = relief;
                    relief = null;
                }
                else if (Since(relief) >= TravelMonths * Clock.MonthLength)
                {
                    relief.data.set(Guard.KeyTask, Guard.TaskNone);
                    relief = null;
                }
            }

            foreach (Army g in pIdle)
            {
                if (done.Contains(g)) continue;
                bool fit = g.countUnits() >= Guard.GroupCap * PatrolShare;
                if (fit && ((Task(g) == TaskPatrol && Patrol(g, now)) || StartPatrol(pKingdom, g, patrols, now))) continue;
                Reserve(g, capital);
            }

            if (relief != null || duty == null || Tile(duty).zone_city != capital) return;
            duty.data.get(KeyDuty, out float since, now);
            if (now - since < RotateYears * Clock.YearLength) return;
            Army next = null;
            float nextSince = float.MaxValue;
            foreach (Army g in pIdle)
            {
                if (Task(g) != TaskPatrol || g.countUnits() < Guard.GroupCap * PatrolShare) continue;
                g.data.get(KeyDuty, out float s, now);
                if (s >= nextSince) continue;
                next = g;
                nextSince = s;
            }
            if (next == null) return;
            Orders.MoveArmy(next, capital);
            SetTask(next, TaskRelieve, capital);
        }

        static Army PickDuty(List<Army> pIdle, City pCapital)
        {
            Army best = null;
            int bestScore = int.MinValue;
            foreach (Army g in pIdle)
            {
                int score = g.countUnits();
                if (Tile(g).zone_city == pCapital) score += 2000;
                if (Task(g) != TaskPatrol) score += 1000;
                if (score <= bestScore) continue;
                best = g;
                bestScore = score;
            }
            return best;
        }

        static void Garrison(Army g, City pCapital, float pNow)
        {
            if (Task(g) == TaskCapital && TaskCity(g) == pCapital && Orders.GetGarrison(g) == pCapital) return;
            bool fresh = Task(g) != TaskCapital;
            Orders.MoveArmy(g, pCapital);
            SetTask(g, TaskCapital, pCapital);
            if (fresh) g.data.set(KeyDuty, pNow);
        }

        static void Reserve(Army g, City pCapital)
        {
            if (Task(g) == TaskStandby && Orders.GetGarrison(g) == pCapital) return;
            Orders.MoveArmy(g, pCapital);
            SetTask(g, TaskStandby, pCapital);
        }

        static long Sector(Army g)
        {
            g.data.get(KeySector, out long id, -1L);
            return id;
        }

        static void Count(Dictionary<long, int> pMap, long pKey, int pAdd)
        {
            pMap.TryGetValue(pKey, out int n);
            pMap[pKey] = n + pAdd;
        }

        static bool StartPatrol(Kingdom pKingdom, Army g, Dictionary<long, int> pPatrols, float pNow)
        {
            WorldTile from = Tile(g);
            bool port = HasPort(pKingdom, from);
            bool patrolling = Task(g) == TaskPatrol;
            long current = patrolling ? Sector(g) : -1;
            Vector2 home = pKingdom.capital.city_center;
            long best = -1;
            float bestScore = -1f;
            WorldTile bestAnchor = null;
            foreach (KeyValuePair<long, List<WorldTile>> kv in Sectors(pKingdom))
            {
                Kingdom other = World.world.kingdoms.get(kv.Key);
                if (other == null || !other.isAlive()) continue;
                WorldTile anchor = null;
                float dist = float.MaxValue;
                foreach (WorldTile t in kv.Value)
                {
                    if (!port && !t.isSameIsland(from)) continue;
                    float d = Toolbox.SquaredDistVec2Float(t.posV, home);
                    if (d >= dist) continue;
                    anchor = t;
                    dist = d;
                }
                if (anchor == null) continue;
                pPatrols.TryGetValue(kv.Key, out int n);
                if (kv.Key == current) n--;
                float score = (Vassals.Power(other) + 1f) / (n + 1) / Mathf.Max(10f, Mathf.Sqrt(dist));
                if (score < bestScore || (score == bestScore && kv.Key != current)) continue;
                best = kv.Key;
                bestScore = score;
                bestAnchor = anchor;
            }
            if (best < 0) return false;
            if (best == current)
            {
                List<WorldTile> same = Points(pKingdom, best, Orders.GetHold(g) ?? from);
                if (same.Count > 0)
                {
                    g.data.get(KeyStep, out int step, 0);
                    GoTo(g, same, step + 1, pNow);
                    return true;
                }
            }
            if (patrolling) Count(pPatrols, current, -1);
            else g.data.set(KeyDuty, pNow);
            Count(pPatrols, best, 1);
            g.data.set(KeySector, best);
            List<WorldTile> points = Points(pKingdom, best, bestAnchor);
            int start = 0;
            float nearest = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                float d = Toolbox.SquaredDistVec2Float(points[i].posV, Position(g));
                if (d >= nearest) continue;
                start = i;
                nearest = d;
            }
            GoTo(g, points, start, pNow);
            return true;
        }

        // 跨海途中编队尚未抵达目标大陆，此处不校验同岛
        static bool Patrol(Army g, float pNow)
        {
            if (Orders.GetHold(g) == null) return false;
            g.data.get(KeyArrived, out float arrived, -1f);
            if (arrived < 0f)
            {
                if (!Orders.AtStation(g)) return Since(g) < TravelMonths * Clock.MonthLength;
                g.data.set(KeyArrived, pNow);
                return true;
            }
            return pNow - arrived < PatrolMonths * Clock.MonthLength;
        }

        static void GoTo(Army g, List<WorldTile> pPoints, int pStep, float pNow)
        {
            int n = pPoints.Count, period = 2 * n - 2;
            int i = n <= 1 ? 0 : pStep % period;
            if (i >= n) i = period - i;
            Orders.MoveArmy(g, null, pPoints[i]);
            g.data.set(Guard.KeyTask, TaskPatrol);
            g.data.set(KeyStep, pStep);
            g.data.set(KeySince, pNow);
            g.data.removeFloat(KeyArrived);
        }

        static List<WorldTile> Points(Kingdom pKingdom, long pSector, WorldTile pAt)
        {
            var list = new List<WorldTile>();
            if (!Sectors(pKingdom).TryGetValue(pSector, out List<WorldTile> all)) return list;
            foreach (WorldTile t in all)
                if (t.isSameIsland(pAt)) list.Add(t);
            return list;
        }

        // 按阵营缓存防区路线，年份或阵营城市总数变化时重算
        static readonly Dictionary<NanoObject, (int cities, List<Kingdom> members, Dictionary<long, List<WorldTile>> sectors)> _sectors =
            WorldCache.Map<NanoObject, (int, List<Kingdom>, Dictionary<long, List<WorldTile>>)>();
        static int _sectorsYear = -1;

        static Dictionary<long, List<WorldTile>> Sectors(Kingdom pKingdom)
        {
            int year = Date.getCurrentYear();
            if (year != _sectorsYear)
            {
                _sectors.Clear();
                _sectorsYear = year;
            }
            NanoObject camp = Camp.Of(pKingdom);
            if (_sectors.TryGetValue(camp, out var cached) && cached.cities == CountCities(cached.members)) return cached.sectors;

            var members = new List<Kingdom>();
            foreach (Kingdom k in World.world.kingdoms)
                if (k.isAlive() && k.isCiv() && Camp.Of(k) == camp) members.Add(k);
            var zones = new Dictionary<long, List<TileZone>>();
            var foreign = new Dictionary<Kingdom, bool>();
            foreach (Kingdom member in members)
                foreach (City c in member.getCities())
                    foreach (TileZone z in c.zones)
                    {
                        if (!Orders.CanHold(z.centerTile)) continue;
                        foreach (TileZone n in z.neighbours_all)
                        {
                            Kingdom other = n.city?.kingdom;
                            if (other == null || other == member || !other.isAlive() || !other.isCiv()) continue;
                            if (!foreign.TryGetValue(other, out bool outside)) foreign[other] = outside = Camp.Of(other) != camp;
                            if (!outside || !Orders.CanHold(n.centerTile) || !n.centerTile.isSameIsland(z.centerTile)) continue;
                            if (!zones.TryGetValue(other.id, out List<TileZone> list)) zones[other.id] = list = new List<TileZone>();
                            if (list.Count == 0 || list[list.Count - 1] != z) list.Add(z);
                        }
                    }

            var sectors = new Dictionary<long, List<WorldTile>>();
            foreach (KeyValuePair<long, List<TileZone>> kv in zones) sectors[kv.Key] = Route(kv.Value);
            _sectors[camp] = (CountCities(members), members, sectors);
            return sectors;
        }

        static int CountCities(List<Kingdom> pMembers)
        {
            int n = 0;
            foreach (Kingdom k in pMembers)
                if (k.isAlive()) n += k.countCities();
            return n;
        }

        static List<WorldTile> Route(List<TileZone> pZones)
        {
            float spacing = PointSpacing * PointSpacing;
            var picked = new List<WorldTile>();
            foreach (TileZone z in pZones)
            {
                bool far = true;
                foreach (WorldTile t in picked)
                    if (Toolbox.SquaredDistVec2Float(t.posV, z.centerTile.posV) < spacing)
                    {
                        far = false;
                        break;
                    }
                if (far) picked.Add(z.centerTile);
            }
            if (picked.Count <= 2) return picked;
            Vector2 center = Vector2.zero;
            foreach (WorldTile t in picked) center += (Vector2)t.posV;
            center /= picked.Count;
            WorldTile cur = picked[0];
            foreach (WorldTile t in picked)
                if (Toolbox.SquaredDistVec2Float(t.posV, center) > Toolbox.SquaredDistVec2Float(cur.posV, center)) cur = t;
            var route = new List<WorldTile>();
            picked.Remove(cur);
            route.Add(cur);
            while (picked.Count > 0)
            {
                WorldTile next = picked[0];
                foreach (WorldTile t in picked)
                    if (Toolbox.SquaredDistVec2Float(t.posV, cur.posV) < Toolbox.SquaredDistVec2Float(next.posV, cur.posV)) next = t;
                picked.Remove(next);
                route.Add(next);
                cur = next;
            }
            return route;
        }

        internal static string Duty(Army pArmy)
        {
            if (!Orders.HasUnits(pArmy)) return null;
            if (Task(pArmy) == TaskMutiny) return LM.Get("vd_sit_mutiny_army");
            if (!Guard.Is(pArmy)) return null;
            switch (Task(pArmy))
            {
                case TaskCapital:
                    return LM.Get("vd_guard_duty_capital");
                case TaskPatrol:
                    Kingdom other = World.world.kingdoms.get(Sector(pArmy));
                    return other == null || !other.isAlive() ? null : LM.Get("vd_guard_duty_patrol").Replace("$kingdom$", other.name);
                case TaskRelieve:
                    return LM.Get("vd_guard_duty_relieve");
                default:
                    return null;
            }
        }

        internal static string DescribeSectors(Kingdom pKingdom)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<long, List<WorldTile>> kv in Sectors(pKingdom))
            {
                WorldTile home = pKingdom.capital?.getTile();
                int same = home == null ? 0 : kv.Value.FindAll(t => t.isSameIsland(home)).Count;
                parts.Add($"{World.world.kingdoms.get(kv.Key)?.name ?? kv.Key.ToString()}:{same}/{kv.Value.Count}");
            }
            return parts.Count == 0 ? "-" : string.Join(" ", parts);
        }

        internal static string Describe(Army pArmy)
        {
            pArmy.data.get(KeyDuty, out float duty, -1f);
            pArmy.data.get(KeyStep, out int step, 0);
            pArmy.data.get(KeyArrived, out float arrived, -1f);
            float now = (float)World.world.getCurWorldTime();
            string years = duty < 0f ? "-" : ((now - duty) / Clock.YearLength).ToString("0.0");
            return $"{pArmy.name} units={pArmy.countUnits()} task={Task(pArmy)} at={Tile(pArmy).zone_city?.name ?? "-"} duty={years}y sector={Sector(pArmy)} step={step} arrived={(arrived >= 0f)} target={Orders.Target(pArmy)?.name ?? "-"} doing={pArmy.getCaptain()?.ai?.task?.id ?? "-"}";
        }

        internal static Kingdom StrongestNeighbor(Kingdom pKingdom, out float pPower)
        {
            Kingdom strongest = null;
            pPower = 0f;
            foreach (City c in pKingdom.getCities())
                foreach (City n in c.neighbours_cities)
                {
                    Kingdom k = n.kingdom;
                    if (k == null || k == pKingdom || !k.isCiv() || Camp.Same(k, pKingdom)) continue;
                    float p = Vassals.Power(k);
                    if (p <= pPower) continue;
                    strongest = k;
                    pPower = p;
                }
            return strongest;
        }

        internal static bool Resting(Army a) => Task(a) == TaskRest;

        // 玩家指挥与兵变中的编队不接收新兵
        internal static bool TakesRecruits(Army a) => Task(a) != Guard.TaskPlayer && Task(a) != TaskMutiny;

        // 同城编队合计不超过上限时整队合并，不拆分编队补满他队
        static void Merge(List<Army> pGroups)
        {
            pGroups.Sort((a, b) =>
            {
                bool ca = Task(a) == TaskCapital, cb = Task(b) == TaskCapital;
                if (ca != cb) return ca ? -1 : 1;
                return b.countUnits().CompareTo(a.countUnits());
            });
            for (int i = 0; i < pGroups.Count; i++)
            {
                Army a = pGroups[i];
                if (!Present(a)) continue;
                for (int j = pGroups.Count - 1; j > i; j--)
                {
                    int room = Guard.GroupCap - a.countUnits();
                    if (room <= 0) break;
                    Army b = pGroups[j];
                    if (b.countUnits() > room || !Present(b) || Tile(b).zone_city != Tile(a).zone_city || !SameDuty(a, b)) continue;
                    Guard.Merge(b, a);
                    pGroups.RemoveAt(j);
                }
            }
        }

        static bool Present(Army a) =>
            a.countUnits() > 0 && Tile(a).zone_city != null && !a.getCaptain().isRekt() && !a.getCaptain().isInsideSomething();

        // 出征与救援中的编队仅与同一目标者合并；换防与玩家指挥的编队不参与
        static bool SameDuty(Army a, Army b)
        {
            int ta = Task(a), tb = Task(b);
            if (ta == TaskRelieve || tb == TaskRelieve || ta == Guard.TaskPlayer || tb == Guard.TaskPlayer) return false;
            if (Engaged(ta) || Engaged(tb)) return ta == tb && TaskCity(a) == TaskCity(b);
            return true;
        }

        static bool Engaged(int pTask) => pTask == TaskAttack || pTask == TaskRescue;

        static bool HasWar(Kingdom pKingdom) => World.world.wars.hasWars(pKingdom);

        static bool Own(Kingdom pKingdom, Kingdom pOwner) =>
            pOwner == pKingdom || (pOwner != null && Vassals.GetOverlord(pOwner) == pKingdom);

        static IEnumerable<City> OwnAndVassalCities(Kingdom pKingdom, Dictionary<Kingdom, List<Kingdom>> pVassals)
        {
            foreach (City c in pKingdom.getCities()) yield return c;
            if (!pVassals.TryGetValue(pKingdom, out List<Kingdom> vassals)) yield break;
            foreach (Kingdom v in vassals)
                foreach (City c in v.getCities()) yield return c;
        }

        static int Sum(List<Army> pGroups)
        {
            int n = 0;
            foreach (Army g in pGroups) n += g.countUnits();
            return n;
        }

        static Army Nearest(List<Army> pGroups, Vector2 pTo)
        {
            Army best = null;
            float bestDist = float.MaxValue;
            foreach (Army g in pGroups)
            {
                float d = Toolbox.SquaredDistVec2Float(Position(g), pTo);
                if (d >= bestDist) continue;
                best = g;
                bestDist = d;
            }
            return best;
        }

        // 本国与同阵营友邦的城市，休整与待命均可就近进驻
        static IEnumerable<City> CampCities(Kingdom pKingdom)
        {
            NanoObject camp = Camp.Of(pKingdom);
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (k != pKingdom && (!k.isAlive() || !k.isCiv() || Camp.Of(k) != camp || k.isEnemy(pKingdom))) continue;
                foreach (City c in k.getCities()) yield return c;
            }
        }

        internal static City NearestCity(IEnumerable<City> pCities, Vector2 pTo, WorldTile pFrom)
        {
            City best = null;
            float bestDist = float.MaxValue;
            bool bestSame = false;
            foreach (City c in pCities)
            {
                WorldTile tile = c.getTile();
                if (c.isRekt() || tile == null) continue;
                bool same = pFrom != null && tile.isSameIsland(pFrom);
                float d = Toolbox.SquaredDistVec2Float(c.city_center, pTo);
                if (bestSame && !same) continue;
                if (best != null && same == bestSame && d >= bestDist) continue;
                best = c;
                bestDist = d;
                bestSame = same;
            }
            return best;
        }
    }
}
