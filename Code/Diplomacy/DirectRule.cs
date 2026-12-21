using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class DirectRule
    {
        const int MinLevel = 4;
        const int MoneyCost = 30;
        const int MaxCities = 3;

        public static PlotAsset plot_direct_rule;

        public static void Init()
        {
            plot_direct_rule = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_direct_rule",
                is_basic_plot = true,
                path_icon = "ui/Icons/vd_power_annex",
                group_id = "diplomacy",
                min_level = MinLevel,
                money_cost = MoneyCost,
                can_be_done_by_king = true,
                check_target_kingdom = true,
                check_is_possible = pActor => CanStart(pActor) && !Motives.IsPlotRunning(plot_direct_rule, pActor.kingdom),
                check_can_be_forced = CanStart,
                try_to_start_advanced = (pActor, pAsset, pForced) =>
                {
                    Plot plot = World.world.plots.newPlot(pActor, pAsset, pForced);
                    plot.target_kingdom = pActor.kingdom;
                    return true;
                },
                check_should_continue = CanStart,
                action = pActor => Execute(pActor)
            });
            if (!AssetManager.plots_library.basic_plots.Contains(plot_direct_rule))
                AssetManager.plots_library.basic_plots.Add(plot_direct_rule);
            Motives.Register(plot_direct_rule, Sys.Vassal, Motive);
        }

        static int Free(Kingdom pKingdom)
        {
            if (Vassals.IsVassal(pKingdom) || Reforms.ForbidsDirectRule(pKingdom)) return 0;
            CyclePhase phase = Cycle.Get(pKingdom);
            if (phase == CyclePhase.Decline || phase == CyclePhase.Collapse) return 0;
            return Mathf.Max(0, pKingdom.getMaxCities() - pKingdom.countCities());
        }

        static bool CanStart(Actor pActor) =>
            pActor.isKing() && Free(pActor.kingdom) > 0 && PickProvince(pActor.kingdom) != null;

        static Kingdom PickProvince(Kingdom pLord)
        {
            Kingdom best = null;
            bool bestBorders = false;
            foreach (Kingdom v in Vassals.GetVassals(pLord))
            {
                if (!Integration.IsProvince(v) || v.countCities() == 0) continue;
                bool borders = Borders(v, pLord);
                if (best == null || borders && !bestBorders
                    || borders == bestBorders && Integration.Get(v) > Integration.Get(best))
                {
                    best = v;
                    bestBorders = borders;
                }
            }
            return best;
        }

        static bool Borders(Kingdom pVassal, Kingdom pLord)
        {
            foreach (City c in pVassal.getCities())
            {
                if (TouchesLord(c, pLord)) return true;
            }
            return false;
        }

        static bool TouchesLord(City pCity, Kingdom pLord)
        {
            foreach (City n in pCity.neighbours_cities)
            {
                if (n.kingdom == pLord) return true;
            }
            return false;
        }

        static City Next(Kingdom pProvince, Kingdom pLord)
        {
            Vector2 center = pLord.hasCapital() ? pLord.capital.last_city_center : Vector2.zero;
            HashSet<City> mainland = Territory.Mainland(pProvince);
            City best = null;
            int bestRank = int.MaxValue;
            float bestDistance = float.MaxValue;
            foreach (City c in pProvince.getCities())
            {
                if (c.isCapitalCity()) continue;
                int rank;
                if (!mainland.Contains(c)) rank = 0;
                else if (Territory.CutsMainland(c, mainland)) rank = 3;
                else rank = Territory.Touches(c, pLord) ? 1 : 2;
                float distance = Vector2.Distance(c.last_city_center, center);
                if (rank < bestRank || rank == bestRank && distance < bestDistance)
                {
                    best = c;
                    bestRank = rank;
                    bestDistance = distance;
                }
            }
            return best;
        }

        static bool Execute(Actor pKing)
        {
            Kingdom lord = pKing.kingdom;
            Kingdom province = PickProvince(lord);
            int count = Mathf.Min(Free(lord), MaxCities);
            if (province == null || count <= 0) return false;

            int total = province.countCities();
            Vector2 location = province.hasCapital() ? province.capital.last_city_center : Vector2.zero;
            string name = province.data.name;
            if (count >= total)
            {
                if (CityActions.Annex(lord, province) != null) return false;
                WorldLogs.Add(WorldLogs.DirectRule, location, pKing, new[] { lord.data.name, name }, new[] { lord, lord });
                return true;
            }

            City first = null;
            int taken = 0;
            for (int i = 0; i < count; i++)
            {
                City city = Next(province, lord);
                if (city == null || CityActions.TransferCity(city, lord) != null) break;
                if (first == null) first = city;
                taken++;
            }
            if (taken == 0) return false;
            WorldLogs.Add(WorldLogs.DirectRulePart, first.last_city_center, pKing,
                new[] { lord.data.name, name, taken.ToString() }, new[] { lord, province, lord });
            return true;
        }

        static float Motive(Actor pActor)
        {
            float situation = Mathf.Min(Free(pActor.kingdom) * 0.5f, 2f);
            return situation * Policies.ReclaimFactor(pActor.kingdom) * Motives.Personality(pActor, Motives.Stat(pActor, Motives.Administration), false);
        }
    }
}
