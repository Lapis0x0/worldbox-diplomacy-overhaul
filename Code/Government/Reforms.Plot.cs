using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 「推行改革」密谋：统治者按评分立项，执行即开始推行
    public static partial class Reforms
    {
        const int PlotLevel = 3;
        const int PlotCost = 20;
        const float UrgencyDecay = 30f;

        public static PlotAsset plot_reform;

        static void InitPlot()
        {
            plot_reform = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_reform",
                is_basic_plot = true,
                path_icon = Icon,
                group_id = "diplomacy",
                min_level = PlotLevel,
                money_cost = PlotCost,
                can_be_done_by_king = true,
                check_target_kingdom = true,
                check_is_possible = Guarded("改革密谋条件", pActor => CanPlot(pActor) && !Motives.IsPlotRunning(plot_reform, pActor.kingdom)),
                check_can_be_forced = Guarded("改革密谋条件", CanPlot),
                try_to_start_advanced = (pActor, pAsset, pForced) =>
                {
                    Plot plot = World.world.plots.newPlot(pActor, pAsset, pForced);
                    plot.target_kingdom = pActor.kingdom;
                    return true;
                },
                check_should_continue = Guarded("改革密谋是否继续", CanPlot),
                action = new PlotAction(Guarded("推行改革", ExecutePlot))
            });
            if (!AssetManager.plots_library.basic_plots.Contains(plot_reform))
                AssetManager.plots_library.basic_plots.Add(plot_reform);
            Motives.Register(plot_reform, Sys.Reform, PlotMotive);
        }

        static bool CanPlot(Actor pActor)
        {
            if (!On || pActor == null || !pActor.isKing()) return false;
            Kingdom k = pActor.kingdom;
            return k != null && k.isCiv() && Eligible(k) && Agenda(k) < 0 && Pick(k, false, out _) >= 0;
        }

        static bool ExecutePlot(Actor pActor)
        {
            Kingdom k = pActor.kingdom;
            if (!CanPlot(pActor)) return false;
            int code = Pick(k, false, out _);
            if (code < 0) return false;
            Decode(code, out int dom, out int side, out int lv);
            Start(k, dom, side, lv);
            return true;
        }

        static float PlotMotive(Actor pActor)
        {
            Pick(pActor.kingdom, false, out float score);
            return Mathf.Min(score, 2f) * Motives.Personality(pActor, Motives.Stat(pActor, Motives.Administration), false);
        }

        // 评分最高的一支：统治者家族的立场 ×（1 − 反对人口占比）+ 积弊迫切度
        public static int Pick(Kingdom pKingdom, bool pIgnoreCooldown, out float pScore)
        {
            pScore = 0f;
            int best = -1;
            Dictionary<City, float> stances = null;
            float ruling = 0f;
            int total = 0;
            int year = Date.getCurrentYear();
            for (int d = 0; d < DomainCount; d++)
                for (int s = 0; s < 2; s++)
                {
                    int lv = Level(pKingdom, d, s) + 1;
                    if (lv > 3 || State(pKingdom, d, s, lv) != ReformState.Open) continue;
                    if (!pIgnoreCooldown && CoolUntil(pKingdom, d, s) > year) continue;
                    if (stances == null)
                    {
                        stances = CachedStances(pKingdom);
                        City capital = pKingdom.capital;
                        if (capital != null) stances.TryGetValue(capital, out ruling);
                        foreach (City c in pKingdom.getCities()) total += Population(c);
                    }
                    float oppose = 0f;
                    foreach (City c in pKingdom.getCities())
                        if (Resists(StanceToward(StanceOf(stances, c), s))) oppose += Population(c);
                    float share = total > 0 ? oppose / total : 0f;
                    float score = (0.5f + 0.5f * StanceToward(ruling, s)) * (1f - share) + 0.5f * Mathf.Clamp01(Cycle.DecayOf(pKingdom) / UrgencyDecay);
                    // 同一统治者在位期间固定的偏好扰动，使各国议程不集中于同一领域
                    if (score > 0f) score += Noise(pKingdom, d, s);
                    if (score > pScore) { pScore = score; best = Code(d, s, lv); }
                }
            return best;
        }

        static float Noise(Kingdom pKingdom, int pDom, int pSide)
        {
            long seed = (pKingdom.king != null ? pKingdom.king.data.id : pKingdom.id) * 31 + pDom * 7 + pSide;
            uint h = (uint)(seed ^ (seed >> 16)) * 2654435761u;
            return (h % 1000) / 1000f * 0.3f;
        }

        static PlotCheckerDelegate Guarded(string pWhere, System.Func<Actor, bool> pCheck) => pActor =>
        {
            if (!Safety.On(Sys.Reform)) return false;
            try { return pCheck(pActor); }
            catch (System.Exception e)
            {
                Safety.Fail(Sys.Reform, pWhere, e);
                return false;
            }
        };

        public static bool TierOpen(Kingdom pKingdom, Policy pPolicy, int pSide)
        {
            for (int d = 0; d < DomainCount; d++)
            {
                ReformBranch br = Branches[d, pSide];
                if (br != null && br.policy == pPolicy.id) return Has(pKingdom, d, pSide, 3);
            }
            return false;
        }
    }
}
