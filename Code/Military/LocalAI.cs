using System.Collections.Generic;
using UnityPools;

namespace DiplomacyOverhaul
{
    public static class LocalAI
    {
        const int TaskAttack = 1, TaskStation = 2;

        public static bool Conservative(Kingdom pKingdom) =>
            pKingdom != null && Policies.Value(pKingdom, Policies.Army) > 0;

        static int Task(Army a)
        {
            a.data.get(Guard.KeyTask, out int t, Guard.TaskNone);
            return t;
        }

        static void SetTask(Army a, int pTask) => a.data.set(Guard.KeyTask, pTask);

        // 城市决策周期调用。贵族私兵由城主按原版规则出兵：兵力达兵额 70% 时进攻最近的可到达敌城，
        // 回城后兵力不足则撤销目标
        internal static void Decide(City pCity, Army pArmy)
        {
            if (Orders.Apply(pArmy))
            {
                City target = Orders.Target(pArmy);
                if (target == null || Task(pArmy) != Guard.TaskNone || Conservative(pCity.kingdom)) return;
                if (!target.reachableFrom(pCity) || (pArmy.isGroupInCityAndHaveLeader() && !pCity.isOkToSendArmy())) Orders.SetTarget(pArmy, null);
                return;
            }
            if (Conservative(pCity.kingdom) || !pCity.isOkToSendArmy()) return;
            City nearest = NearestEnemy(pCity);
            if (nearest != null) Orders.SetTarget(pArmy, nearest);
        }

        static City NearestEnemy(City pCity)
        {
            City best = null;
            float bestDist = float.MaxValue;
            using (var pool = new ListPool<City>(World.world.cities.Count))
            {
                World.world.wars.getWarCities(pCity.kingdom, pool);
                foreach (City c in pool)
                {
                    float d = Toolbox.SquaredDistVec2Float(c.city_center, pCity.city_center);
                    if (d >= bestDist || !c.reachableFrom(pCity)) continue;
                    best = c;
                    bestDist = d;
                }
            }
            return best;
        }

        public static void UpdateAll(List<Army> pAll)
        {
            var byKingdom = new Dictionary<Kingdom, List<Army>>();
            foreach (Army a in pAll)
            {
                if (Guard.Is(a) || a.getCity() == null) continue;
                Kingdom k = Orders.KingdomOf(a);
                if (!Conservative(k))
                {
                    int task = Task(a);
                    if (task == TaskStation || task == TaskAttack || task == GuardAI.TaskMutiny)
                    {
                        Orders.Clear(a);
                        SetTask(a, Guard.TaskNone);
                    }
                    continue;
                }
                if (!byKingdom.TryGetValue(k, out List<Army> list)) byKingdom[k] = list = new List<Army>();
                list.Add(a);
            }
            foreach (var kv in byKingdom) Update(kv.Key, kv.Value);
        }

        static void Update(Kingdom pKingdom, List<Army> pArmies)
        {
            bool war = World.world.wars.hasWars(pKingdom);
            var frontier = war ? Frontier(pKingdom) : null;
            var bases = new Dictionary<City, List<Army>>();

            foreach (Army a in pArmies)
            {
                int task = Task(a);
                if (task == Guard.TaskPlayer) continue;
                Actor lead = a.getCaptain();
                if (lead == null || lead.isRekt() || lead.isInsideSomething()) continue;

                if (!war)
                {
                    if (task != Guard.TaskNone) Orders.Clear(a);
                    SetTask(a, Guard.TaskNone);
                    continue;
                }

                City home = a.getCity();
                if (GuardAI.Pressure(home) > 0)
                {
                    if (Orders.GetGarrison(a) != home) Orders.MoveArmy(a, home);
                    SetTask(a, TaskStation);
                    continue;
                }
                if (task == TaskAttack && Orders.Target(a) != null) continue;

                City station = frontier.Count > 0
                    ? GuardAI.NearestCity(frontier, GuardAI.Position(a), GuardAI.Tile(a))
                    : home;
                if (station == null) continue;
                if (!bases.TryGetValue(station, out List<Army> list)) bases[station] = list = new List<Army>();
                list.Add(a);
            }

            foreach (var kv in bases)
            {
                City station = kv.Key;
                List<Army> group = kv.Value;
                int strength = 0;
                foreach (Army a in group) strength += a.countUnits();
                City target = null;
                float best = 0f;
                WorldTile from = station.getTile();
                foreach (City n in station.neighbours_cities)
                {
                    if (n.isRekt() || n.kingdom == null || !n.kingdom.isAlive() || !n.kingdom.isEnemy(pKingdom) || from == null || !n.reachableFrom(station)) continue;
                    if (strength < GuardAI.Defenders(n) * GuardAI.StrikeRatio) continue;
                    float score = GuardAI.Score(n, from);
                    if (score <= best) continue;
                    best = score;
                    target = n;
                }
                foreach (Army a in group)
                {
                    if (target != null)
                    {
                        Orders.Order(a, target);
                        SetTask(a, TaskAttack);
                        continue;
                    }
                    if (Orders.GetGarrison(a) != station) Orders.MoveArmy(a, station);
                    SetTask(a, TaskStation);
                }
            }
        }

        static List<City> Frontier(Kingdom pKingdom)
        {
            var list = new List<City>();
            foreach (City c in pKingdom.getCities())
                foreach (City n in c.neighbours_cities)
                    if (n.kingdom != null && n.kingdom.isAlive() && n.kingdom.isEnemy(pKingdom))
                    {
                        list.Add(c);
                        break;
                    }
            return list;
        }
    }
}
