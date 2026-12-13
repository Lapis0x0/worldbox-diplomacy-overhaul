using System.Collections.Generic;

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

        // 保守地方军仅在 LocalAI 指派进攻且目标有效时出兵，阻止原版自动选目标
        public static bool Sends(City pCity) => Task(pCity.army) == TaskAttack && pCity.target_attack_city != null;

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
                    if (task == TaskStation || task == TaskAttack)
                    {
                        Orders.ClearStation(a);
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
                if (task == Guard.TaskPlayer)
                {
                    if (!Orders.IsForced(a) && !Orders.HasStation(a)) SetTask(a, Guard.TaskNone);
                    continue;
                }
                Actor lead = a.getCaptain();
                if (lead == null || lead.isRekt() || lead.isInsideSomething()) continue;

                if (!war)
                {
                    if (task != Guard.TaskNone) Orders.ClearStation(a);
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
                if (task == TaskAttack && Orders.AttackTarget(a) != null) continue;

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
                    if (n.isRekt() || n.kingdom == null || !n.kingdom.isAlive() || !n.kingdom.isEnemy(pKingdom) || from == null) continue;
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
