using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Appanage
    {
        const int MinLevel = 4;
        const int MoneyCost = 30;
        const int MaxCities = 3;

        public static PlotAsset plot_appanage;

        public static void Init()
        {
            plot_appanage = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_appanage",
                is_basic_plot = true,
                path_icon = "plots/icons/plot_clan_ascension",
                group_id = "diplomacy",
                min_level = MinLevel,
                money_cost = MoneyCost,
                can_be_done_by_king = true,
                check_target_kingdom = true,
                check_is_possible = pActor => Tune.Appanage.On && CanStart(pActor) && !Motives.IsPlotRunning(plot_appanage, pActor.kingdom),
                check_can_be_forced = CanStart,
                try_to_start_advanced = (pActor, pAsset, pForced) =>
                {
                    Plot plot = World.world.plots.newPlot(pActor, pAsset, pForced);
                    plot.target_kingdom = pActor.kingdom;
                    return true;
                },
                check_should_continue = pActor => pActor.isKing() && Excess(pActor.kingdom) > 0,
                action = pActor => Execute(pActor)
            });
            if (!AssetManager.plots_library.basic_plots.Contains(plot_appanage))
                AssetManager.plots_library.basic_plots.Add(plot_appanage);
            Motives.Register(plot_appanage, Sys.Vassal, Motive);
        }

        static int Excess(Kingdom pKingdom)
        {
            if (!Feudal.CanGrant(pKingdom) || Government.Form(pKingdom) != GovForm.Monarchy || Reforms.ForbidsGrant(pKingdom)) return 0;
            return Mathf.Max(0, pKingdom.countCities() - pKingdom.getMaxCities());
        }

        static bool CanStart(Actor pActor) =>
            pActor.isKing() && Excess(pActor.kingdom) > 0 && FindHeir(pActor) != null && PickCities(pActor.kingdom, 1).Count > 0;

        static Actor FindHeir(Actor pKing)
        {
            if (!pKing.hasClan()) return null;
            Actor best = null;
            foreach (Actor a in pKing.clan.units)
            {
                if (a == pKing || !a.isAlive() || !a.isAdult() || a.isKing() || a.kingdom != pKing.kingdom) continue;
                if (!a.isUnitFitToRule()) continue;
                if (a.isChildOf(pKing)) return a;
                if (best == null) best = a;
            }
            return best;
        }

        static List<City> PickCities(Kingdom pKingdom, int pCount)
        {
            var result = new List<City>();
            City capital = pKingdom.capital;
            if (capital == null) return result;
            Vector2 center = capital.last_city_center;
            var candidates = new List<City>();
            foreach (City c in pKingdom.getCities())
            {
                if (!Feudal.NearCapital(c)) candidates.Add(c);
            }
            if (candidates.Count == 0) return result;
            candidates.Sort((a, b) => Vector2.Distance(b.last_city_center, center).CompareTo(Vector2.Distance(a.last_city_center, center)));
            result.Add(candidates[0]);
            while (result.Count < pCount)
            {
                City next = null;
                foreach (City c in candidates)
                {
                    if (result.Contains(c)) continue;
                    c.recalculateNeighbourCities();
                    bool connected = false;
                    foreach (City r in result)
                    {
                        if (c.neighbours_cities.Contains(r)) { connected = true; break; }
                    }
                    if (connected) { next = c; break; }
                }
                if (next == null) break;
                result.Add(next);
            }
            return result;
        }

        static bool Execute(Actor pKing)
        {
            Kingdom lord = pKing.kingdom;
            int count = Mathf.Min(Excess(lord), MaxCities);
            Actor heir = FindHeir(pKing);
            if (count <= 0 || heir == null) return false;
            List<City> cities = PickCities(lord, count);
            if (cities.Count == 0) return false;

            Kingdom vassal = Feudal.Grant(cities[0], heir, lord, Integration.Granted);
            if (vassal == null) return false;
            for (int i = 1; i < cities.Count; i++) cities[i].joinAnotherKingdom(vassal);
            // 宗室分封固定建立君主制，不走随机政体
            Government.SetForm(vassal, GovForm.Monarchy);
            vassal.trySetRoyalClan();
            if (Settings.GovernmentAutoEnabled) Government.Update(vassal);
            WorldLogs.Add(WorldLogs.Appanage, cities[0].last_city_center, heir,
                new[] { lord.data.name, cities[0].data.name, heir.getName() }, new[] { lord, vassal, vassal });
            return true;
        }

        static float Motive(Actor pActor)
        {
            float situation = Mathf.Min(Excess(pActor.kingdom) * 0.5f, 2f);
            return situation * Policies.AppanageFactor(pActor.kingdom) * Motives.Personality(pActor, Motives.Stat(pActor, Motives.Administration), false);
        }
    }
}
