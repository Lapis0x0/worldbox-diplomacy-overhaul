using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Feudal
    {
        static float ConquestChance => Tune.ConquestGrantChance.Share;
        static int VassalMaxCities => Tune.VassalMaxCities.Int;
        static float TributePowerRatio => Tune.TributeRatio.Value;
        static float TributePowerRatioEmpire => Mathf.Max(1f, Tune.TributeRatio.Value - 1f);

        public static PlotAsset plot_tribute;

        internal static bool CanGrant(Kingdom pLord) =>
            Settings.FeudalEnabled && pLord != null && pLord.isAlive() && pLord.isCiv() && !Vassals.IsVassal(pLord);

        static float RebellionChance(Kingdom pLord)
        {
            switch (Cycle.Get(pLord))
            {
                case CyclePhase.Prime: return 0.8f;
                case CyclePhase.Decline: return 0.2f;
                case CyclePhase.Collapse: return 0f;
                default: return 0.5f;
            }
        }

        internal static bool NearCapital(City pCity)
        {
            City capital = pCity.kingdom?.capital;
            if (capital == null) return false;
            if (capital == pCity) return true;
            capital.recalculateNeighbourCities();
            return capital.neighbours_cities.Contains(pCity);
        }

        public static bool TryRebellion(Actor pActor, Plot pPlot)
        {
            City city = pActor.city;
            Kingdom lord = city?.kingdom;
            if (!Tune.RebelGrant.On || !CanGrant(lord) || NearCapital(city)) return false;
            if (!Randy.randomChance(RebellionChance(lord) * Policies.FeudalChance(lord))) return false;

            List<City> joined = JoinedCities(city, pPlot, lord);
            Kingdom vassal = Grant(city, pActor, lord, Integration.Feudal);
            if (vassal == null) return false;
            foreach (City other in joined) other.joinAnotherKingdom(vassal);
            Log(lord, city, vassal);
            return true;
        }

        static List<City> JoinedCities(City pCity, Plot pPlot, Kingdom pLord)
        {
            var plotters = new HashSet<City>();
            foreach (Actor unit in pPlot.units)
            {
                City other = unit.city;
                if (other != null && other != pCity && other.kingdom == pLord && !other.isCapitalCity()) plotters.Add(other);
            }
            var joined = new List<City>();
            var queue = new Queue<City>();
            queue.Enqueue(pCity);
            while (queue.Count > 0)
            {
                City c = queue.Dequeue();
                c.recalculateNeighbourCities();
                foreach (City n in c.neighbours_cities)
                {
                    if (!plotters.Remove(n)) continue;
                    joined.Add(n);
                    queue.Enqueue(n);
                }
            }
            return joined;
        }

        // 返回 true 表示已另立新附庸，跳过原版并入；返回 false 时可能已改写 pConqueror
        public static bool TryConquest(City pCity, ref Kingdom pConqueror)
        {
            if (!Tune.ConquestGrant.On) return false;
            Kingdom overlord = Vassals.GetOverlord(pConqueror);
            if (overlord != null)
            {
                Kingdom vassal = pConqueror;
                bool granted = VassalConquest(pCity, ref pConqueror, overlord);
                if (granted || pConqueror != vassal) Integration.OnSpoilsTaken(vassal, overlord);
                return granted;
            }

            Kingdom lord = pConqueror;
            if (!CanGrant(lord) || Vassals.SameBloc(lord, pCity.kingdom)) return false;
            if (Government.IsMilitary(lord)) return false;
            if (lord.countCities() < lord.getMaxCities()) return false;
            if (!Randy.randomChance(ConquestChance * Policies.FeudalChance(lord))) return false;
            return Redistribute(pCity, ref pConqueror, lord);
        }

        static bool VassalConquest(City pCity, ref Kingdom pConqueror, Kingdom pLord)
        {
            if (Touches(pCity, pConqueror) && pConqueror.countCities() < VassalMaxCities) return false;
            if (!CanGrant(pLord) || Vassals.SameBloc(pLord, pCity.kingdom)) return false;
            if (pLord.countCities() < pLord.getMaxCities() && Touches(pCity, pLord))
            {
                pConqueror = pLord;
                return false;
            }
            return Redistribute(pCity, ref pConqueror, pLord);
        }

        static bool Redistribute(City pCity, ref Kingdom pConqueror, Kingdom pLord)
        {
            Kingdom nearest = null;
            int bestCount = 0;
            foreach (Kingdom v in Vassals.GetVassals(pLord))
            {
                if (!v.isAlive() || v.countCities() >= VassalMaxCities) continue;
                int count = Territory.CountNeighbours(pCity, v);
                if (count > bestCount)
                {
                    nearest = v;
                    bestCount = count;
                }
            }
            if (nearest != null)
            {
                pConqueror = nearest;
                return false;
            }

            Actor ruler = PickFounder(pCity);
            if (ruler == null)
            {
                pConqueror = pLord;
                return false;
            }

            World.world.game_stats.data.citiesConquered++;
            World.world.map_stats.citiesConquered++;
            Kingdom vassal = Grant(pCity, ruler, pLord, Integration.Granted);
            if (vassal == null)
            {
                pConqueror = pLord;
                return false;
            }
            Log(pLord, pCity, vassal);
            return true;
        }

        static bool Touches(City pCity, Kingdom pKingdom) => Territory.Touches(pCity, pKingdom);

        public static void Init()
        {
            plot_tribute = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_tribute",
                is_basic_plot = true,
                path_icon = "plots/icons/plot_clan_ascension",
                group_id = "diplomacy",
                min_level = 4,
                money_cost = 30,
                min_renown_kingdom = 50,
                can_be_done_by_king = true,
                check_target_kingdom = true,
                requires_diplomacy = true,
                check_is_possible = pActor => CanDemand(pActor.kingdom)
                                              && !Motives.IsPlotRunning(plot_tribute, pActor.kingdom)
                                              && FindTarget(pActor.kingdom) != null,
                check_can_be_forced = pActor => CanDemand(pActor.kingdom) && FindTarget(pActor.kingdom) != null,
                try_to_start_advanced = (pActor, pAsset, pForced) =>
                {
                    Kingdom target = FindTarget(pActor.kingdom);
                    if (target == null) return false;
                    Plot plot = World.world.plots.newPlot(pActor, pAsset, pForced);
                    plot.target_kingdom = target;
                    return true;
                },
                check_should_continue = pActor =>
                {
                    Kingdom lord = pActor.kingdom;
                    Kingdom target = pActor.plot.target_kingdom;
                    return CanDemand(lord) && target != null && WillSubmit(target, lord);
                },
                action = pActor =>
                {
                    Kingdom lord = pActor.kingdom;
                    Kingdom target = pActor.plot.target_kingdom;
                    if (!CanDemand(lord) || target == null || !WillSubmit(target, lord)) return false;
                    if (Vassals.MakeVassal(lord, target, Integration.Tribute) != null) return false;
                    WorldLogs.Add(WorldLogs.Tribute, target.hasCapital() ? target.capital.last_city_center : Vector2.zero, target.king,
                        new[] { target.data.name, lord.data.name }, new[] { target, lord });
                    return true;
                }
            });
            if (!AssetManager.plots_library.basic_plots.Contains(plot_tribute))
                AssetManager.plots_library.basic_plots.Add(plot_tribute);
            Motives.Register(plot_tribute, Sys.Vassal, TributeMotive);
        }

        static bool CanDemand(Kingdom pLord)
        {
            if (!Tune.Tribute.On || !CanGrant(pLord)) return false;
            CyclePhase phase = Cycle.Get(pLord);
            return phase != CyclePhase.Decline && phase != CyclePhase.Collapse;
        }

        static Kingdom FindTarget(Kingdom pLord)
        {
            Kingdom best = null;
            float bestDist = float.MaxValue;
            foreach (Kingdom k in Neighbours(pLord))
            {
                if (!WillSubmit(k, pLord)) continue;
                float d = Kingdom.distanceBetweenKingdom(pLord, k);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = k;
                }
            }
            return best;
        }

        static float RequiredRatio(Kingdom pLord) =>
            Government.Current(pLord)?.id == Government.Empire ? TributePowerRatioEmpire : TributePowerRatio;

        static bool WillSubmit(Kingdom pTarget, Kingdom pLord)
        {
            if (!pTarget.isAlive() || !pTarget.isCiv() || pTarget.countCities() == 0) return false;
            if (Vassals.IsVassal(pTarget) || Vassals.HasVassals(pTarget)) return false;
            if (World.world.wars.hasWars(pTarget)) return false;
            if (Vassals.BlocPower(pLord) < Camp.Power(Camp.Of(pTarget)) * RequiredRatio(pLord)) return false;
            return World.world.diplomacy.getOpinion(pTarget, pLord).total >= 0;
        }

        static float TributeMotive(Actor pActor)
        {
            Kingdom lord = pActor.kingdom;
            Kingdom target = FindTarget(lord);
            if (target == null) return 0f;
            float margin = Vassals.BlocPower(lord) / (float)(Camp.Power(Camp.Of(target)) * RequiredRatio(lord));
            float situation = Mathf.Min(0.3f + (margin - 1f), 2f);
            float stat = (Motives.Stat(pActor, Motives.Aggression) + Motives.Stat(pActor, Motives.Diplomacy)) / 2f;
            return situation * Motives.Personality(pActor, stat, true);
        }

        static HashSet<Kingdom> Neighbours(Kingdom pKingdom)
        {
            var result = new HashSet<Kingdom>();
            foreach (City city in pKingdom.getCities())
            {
                foreach (Kingdom k in city.neighbours_kingdoms)
                {
                    if (k != null && k != pKingdom) result.Add(k);
                }
            }
            return result;
        }

        // 原版建国不做前置校验：物种无文明王国或单位仍挂已销毁王国时，建国中途将抛异常，残留无 asset 的空王国并导致后续每帧清理崩溃
        internal static bool CanFound(Actor pActor)
        {
            if (pActor == null || !pActor.isAlive() || pActor.asset == null || !pActor.asset.canBecomeSapient()) return false;
            KingdomAsset asset = AssetManager.kingdoms.get(pActor.asset.kingdom_id_civilization);
            if (asset == null || !asset.civ) return false;
            return !pActor.hasKingdom() || pActor.kingdom.asset != null;
        }

        internal static Actor PickFounder(City pCity)
        {
            foreach (Actor unit in pCity.getUnits())
            {
                if (unit.isAdult() && !unit.isKing() && CanFound(unit)) return unit;
            }
            return null;
        }

        internal static Kingdom Grant(City pCity, Actor pRuler, Kingdom pLord, float pIntegration)
        {
            if (!CanFound(pRuler)) return null;
            if (pRuler.isCityLeader()) pRuler.city.removeLeader();
            Kingdom vassal = pCity.makeOwnKingdom(pRuler);
            pRuler.joinCity(pCity);
            if (Vassals.MakeVassal(pLord, vassal, pIntegration) != null) return null;
            return vassal;
        }

        static void Log(Kingdom pLord, City pCity, Kingdom pVassal)
        {
            Actor ruler = pVassal.king;
            WorldLogs.Add(WorldLogs.Feudal, pCity.last_city_center, ruler,
                new[] { pLord.data.name, pCity.data.name, ruler != null ? ruler.getName() : pVassal.data.name },
                new[] { pLord, pVassal, pVassal });
        }
    }

    [HarmonyPatch(typeof(DiplomacyHelpersRebellion), nameof(DiplomacyHelpersRebellion.startRebellion))]
    static class Patch_FeudalRebellion
    {
        static bool Prefix(Actor pActor, Plot pPlot)
        {
            if (!Safety.On(Sys.Vassal)) return true;
            City city = pActor.city;
            Kingdom owner = city?.kingdom;
            try { return !Feudal.TryRebellion(pActor, pPlot); }
            // 城市已易主说明建国完成，不得回退原版再次建国
            catch (Exception e) { Safety.Fail(Sys.Vassal, "封臣叛乱", e); return city?.kingdom == owner; }
        }
    }
}
