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
            var borders = new Dictionary<NanoObject, List<(City city, List<Kingdom> foreign)>>();
            var posts = new Dictionary<City, List<Army>>();
            foreach (var kv in byKingdom) Deploy(kv.Key, kv.Value, borders, posts);
            foreach (var kv in posts) Sally(kv.Key, kv.Value);
        }

        // 和平期归建，本城遇袭回防；其余编入最近的阵营边境城，由 Sally 决定出击或驻防
        static void Deploy(Kingdom pKingdom, List<Army> pArmies, Dictionary<NanoObject, List<(City, List<Kingdom>)>> pBorders, Dictionary<City, List<Army>> pPosts)
        {
            bool war = World.world.wars.hasWars(pKingdom);
            List<City> frontier = war ? Frontier(pKingdom, pBorders) : null;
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

                City station = Post(pKingdom, frontier, a) ?? home;
                if (!pPosts.TryGetValue(station, out List<Army> list)) pPosts[station] = list = new List<Army>();
                list.Add(a);
            }
        }

        // 盟邦与附庸的边境仅限同大陆，本国边境可跨海驻防
        static City Post(Kingdom pKingdom, List<City> pFrontier, Army a)
        {
            WorldTile from = GuardAI.Tile(a);
            return GuardAI.NearestCity(pFrontier.FindAll(c => c.kingdom == pKingdom || (c.getTile()?.isSameIsland(from) ?? false)), GuardAI.Position(a), from);
        }

        // 同驻一城的各国地方军合并计算兵力，各自只进攻本国的交战方
        static void Sally(City pStation, List<Army> pGroup)
        {
            WorldTile from = pStation.getTile();
            var targets = new List<(City city, float score)>();
            if (from != null)
                foreach (City n in pStation.neighbours_cities)
                {
                    if (n.isRekt() || n.kingdom == null || !n.kingdom.isAlive() || !n.reachableFrom(pStation)) continue;
                    int strength = 0;
                    foreach (Army a in pGroup)
                        if (Orders.KingdomOf(a)?.isEnemy(n.kingdom) == true) strength += a.countUnits();
                    if (strength > 0 && strength >= GuardAI.Defenders(n) * GuardAI.StrikeRatio) targets.Add((n, GuardAI.Score(n, from)));
                }
            foreach (Army a in pGroup)
            {
                Kingdom kingdom = Orders.KingdomOf(a);
                if (kingdom == null) continue;
                City target = null;
                float best = 0f;
                foreach (var (city, score) in targets)
                {
                    if (score <= best || !kingdom.isEnemy(city.kingdom)) continue;
                    target = city;
                    best = score;
                }
                if (target != null)
                {
                    Orders.Order(a, target);
                    SetTask(a, TaskAttack);
                    continue;
                }
                if (Orders.GetGarrison(a) != pStation) Orders.MoveArmy(a, pStation);
                SetTask(a, TaskStation);
            }
        }

        // 阵营内与本国交战方接壤的城市。阵营外边界每轮按阵营计算一次，各成员国再按自身交战方筛选
        static List<City> Frontier(Kingdom pKingdom, Dictionary<NanoObject, List<(City city, List<Kingdom> foreign)>> pBorders)
        {
            NanoObject camp = Camp.Of(pKingdom);
            if (!pBorders.TryGetValue(camp, out var border)) pBorders[camp] = border = Border(camp);
            var list = new List<City>();
            foreach (var (city, foreign) in border)
                if (!city.kingdom.isEnemy(pKingdom) && foreign.Exists(k => k.isEnemy(pKingdom))) list.Add(city);
            return list;
        }

        static List<(City, List<Kingdom>)> Border(NanoObject pCamp)
        {
            var border = new List<(City, List<Kingdom>)>();
            foreach (Kingdom member in World.world.kingdoms)
            {
                if (!member.isAlive() || !member.isCiv() || Camp.Of(member) != pCamp) continue;
                foreach (City c in member.getCities())
                {
                    List<Kingdom> foreign = null;
                    foreach (City n in c.neighbours_cities)
                    {
                        Kingdom k = n.kingdom;
                        if (k == null || k == member || !k.isAlive() || (foreign != null && foreign.Contains(k))) continue;
                        (foreign = foreign ?? new List<Kingdom>()).Add(k);
                    }
                    if (foreign != null) border.Add((c, foreign));
                }
            }
            return border;
        }
    }
}
