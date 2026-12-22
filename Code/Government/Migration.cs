using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 原版备有向缺人城市迁民的 findCityForMigration，但无处调用，战后空城只能依靠残存居民自然繁衍
    public static class Migration
    {
        // 全国每年迁移人数上限
        public const int YearlyMax = 10;
        // 单座城市每年迁出的人口比例上限
        const float YearlyShare = 0.05f;
        public const int Cost = 5;
        // 原版国王在国内有城市不超过 30 人时不建新城；战争常连同房屋一并摧毁，故床位不足此数时仍按此数安置，但不超过领地所能容纳的房屋数
        public const int MinCapacity = 31;
        // 低于此数的城市不迁出居民
        const int DonorMin = MinCapacity * 2;
        // 迁入城须比迁出城宽松至少此值，防止往返搬迁
        const float FillGap = 0.1f;

        class Site
        {
            public City city;
            public WorldTile tile;
            public int people, capacity, quota;
            // 拥挤程度，大于 1 时人口超出床位
            // 缺人程度：空位数 × 空缺比例，兼顾城市规模与空虚程度
            public float Need => (capacity - people) * (1f - Fill);
            public float Fill => (float)people / capacity;
        }

        public static int Capacity(City pCity) => Mathf.Max(1, pCity.getPopulationMaximum(), Mathf.Min(MinCapacity, pCity.getHouseLimit()));

        // 空缺比例：0 为住满，1 为空城。容量不足 MinCapacity 的小城按比例折减
        static float Vacancy(City pCity)
        {
            int capacity = Capacity(pCity);
            return Mathf.Clamp01(1f - (float)pCity.getPopulationPeople() / capacity) * Mathf.Min(1f, (float)capacity / MinCapacity);
        }

        const float LeanVacancy = 0.5f;

        // 处境对议会立场的修正，正值偏向扩充首都。以空缺最重的地方城市为准，均值会掩盖少数空城；掌权氏族另计首都空缺
        internal static float Lean(Kingdom pKingdom, ParliamentClan pClan)
        {
            float worst = 0f;
            foreach (City c in pKingdom.getCities())
                if (c != pKingdom.capital) worst = Mathf.Max(worst, Vacancy(c));
            return LeanVacancy * ((pClan.ruling && pKingdom.hasCapital() ? Vacancy(pKingdom.capital) : 0f) - worst);
        }

        public static void UpdateAll()
        {
            foreach (Kingdom k in Clock.Settling())
                if (k.isAlive() && k.isCiv()) Update(k);
        }

        // 返回迁移人数
        internal static int Update(Kingdom pKingdom)
        {
            int policy = Policies.Value(pKingdom, Policies.Migration);
            if (policy == Policies.FreeMovement || !pKingdom.hasCapital() || pKingdom.countCities() < 2) return 0;
            int price = Efficiency.Price(pKingdom, Cost);
            int budget = Mathf.Min(YearlyMax, Treasury.Get(pKingdom) / price);
            if (budget <= 0) return 0;

            var sites = new List<Site>();
            foreach (City c in pKingdom.getCities())
            {
                WorldTile tile = c.getTile();
                if (!c.isAlive() || tile == null || c.isGettingCaptured()) continue;
                int people = c.getPopulationPeople();
                sites.Add(new Site { city = c, tile = tile, people = people, capacity = Capacity(c), quota = people < DonorMin ? 0 : Mathf.CeilToInt(people * YearlyShare) });
            }

            // 仅迁往未住满的城市，每年只选一城：扩充首都为首都，重建地方为当时最缺人的城市。最拥挤的城市优先迁出
            Site to = Target(pKingdom, sites, policy == Policies.GrowCapital);
            if (to == null) return 0;
            int moved = 0;
            var family = new List<Actor>();
            sites.Sort((a, b) => b.Fill.CompareTo(a.Fill));
            foreach (Site from in sites)
            {
                if (!CanSend(from, to)) continue;
                var units = new List<Actor>(from.city.units);
                int start = Randy.randomInt(0, units.Count);
                // 先迁夫妻，不足时再迁单身者
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < units.Count && moved < budget && CanSend(from, to); i++)
                    {
                        // 余额容不下整户时改寻人口较少的住户
                        if (!Household(units[(start + i) % units.Count], from.city, pass == 0, family) || moved + family.Count > budget) continue;
                        foreach (Actor m in family) Move(m, to.city);
                        moved += family.Count;
                        from.quota -= family.Count;
                        from.people -= family.Count;
                        to.people += family.Count;
                    }
                if (moved >= budget) break;
            }
            if (moved > 0) Ledger.Record(pKingdom, Ledger.Flow.Migration, Treasury.Take(pKingdom, moved * price));
            return moved;
        }

        static bool CanSend(Site pFrom, Site pTo) =>
            pFrom != pTo && pFrom.quota > 0 && pTo.people < pTo.capacity && pTo.Fill <= pFrom.Fill - FillGap && pTo.tile.isSameIsland(pFrom.tile);

        static Site Target(Kingdom pKingdom, List<Site> pSites, bool pCapital)
        {
            Site best = null;
            foreach (Site s in pSites)
                if (s.city == pKingdom.capital == pCapital && (best == null || s.Need > best.Need) && pSites.Exists(f => CanSend(f, s))) best = s;
            return best;
        }

        // 收集一户：能够生育的夫妻（或单身者）及其未成年子女
        static bool Household(Actor pActor, City pCity, bool pCouple, List<Actor> pFamily)
        {
            pFamily.Clear();
            if (!Movable(pActor, pCity) || pActor.hasLover() != pCouple) return false;
            pFamily.Add(pActor);
            Actor lover = pCouple ? pActor.lover : null;
            if (lover != null)
            {
                if (!Movable(lover, pCity)) return false;
                pFamily.Add(lover);
            }
            if (!pActor.hasFamily()) return true;
            foreach (Actor child in pActor.family.units)
                if (!child.isRekt() && !child.isAdult() && child.city == pCity && (pActor.isParentOf(child) || lover != null && lover.isParentOf(child)))
                    pFamily.Add(child);
            return true;
        }

        static bool Movable(Actor pActor, City pCity) =>
            !pActor.isRekt() && pActor.city == pCity && pActor.isAdult() && pActor.isBreedingAge() && !pActor.hasReachedOffspringLimit()
            && !pActor.isKing() && !pActor.isCityLeader() && !pActor.hasArmy() && !pActor.isWarrior();

        static void Move(Actor pActor, City pCity)
        {
            pActor.clearHomeBuilding();
            pActor.joinCity(pCity);
            pActor.cancelAllBeh();
        }
    }
}
