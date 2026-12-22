using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 「推行改革」密谋：统治者按评分立项，执行即开始推行
    public static partial class Reforms
    {
        const int PlotLevel = 1;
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
                check_is_possible = Guarded("改革密谋条件", pActor => Tune.AiReform.On && CanPlot(pActor) && !Motives.IsPlotRunning(plot_reform, pActor.kingdom)),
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

        const float AptitudeWeight = 0.3f;
        const int AptitudeSample = 3;
        // 净反对超过此值时推行近乎停滞，统治者不主动立项；玩家仍可推行至过半为止
        const float RulerLimit = 0.4f;

        // 评分最高的一支：统治者家族的立场 ×（1 − 反对人口占比）+ 积弊迫切度 + 统治者对该领域的擅长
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
                    if (share - Subdue(pKingdom, d) > RulerLimit) continue;
                    float score = (0.5f + 0.5f * StanceToward(ruling, s)) * (1f - share) + 0.5f * Mathf.Clamp01(Cycle.DecayOf(pKingdom) / UrgencyDecay);
                    if (score > 0f) score += Aptitude(pKingdom.king, d);
                    if (score > pScore) { pScore = score; best = Code(d, s, lv); }
                }
            return best;
        }

        // 统治者擅长的领域：财政看管理、军制看军事、地方看外交、吏治看智力。
        // 原版统治者的管理普遍偏高、军事偏低，按绝对值比较会让大多数国家推财政；
        // 改为与当世统治者比较（标准分），最突出的一项得满分，最弱的一项为 0
        static float Aptitude(Actor pRuler, int pDom)
        {
            if (pRuler == null || !pRuler.isAlive()) return 0f;
            RulerNorms();
            float min = float.MaxValue, max = float.MinValue, v = 0f;
            for (int d = 0; d < DomainCount; d++)
            {
                float z = (Ability(pRuler, d) - _abilityMean[d]) / _abilitySd[d];
                if (z < min) min = z;
                if (z > max) max = z;
                if (d == pDom) v = z;
            }
            return max - min < 0.0001f ? AptitudeWeight : AptitudeWeight * (v - min) / (max - min);
        }

        static int Ability(Actor pRuler, int pDom) =>
            pDom == Finance ? pRuler.stewardship : pDom == Army ? pRuler.warfare : pDom == Local ? pRuler.diplomacy : pRuler.intelligence;

        static readonly float[] _abilityMean = new float[DomainCount], _abilitySd = new float[DomainCount];
        static int _abilityYear = int.MinValue;

        // 当世统治者各项能力的均值与标准差，每年重算一次；统治者不足 3 人时不做标准化
        static void RulerNorms()
        {
            int year = Date.getCurrentYear();
            if (_abilityYear == year) return;
            _abilityYear = year;
            var sum = new float[DomainCount];
            var sq = new float[DomainCount];
            int n = 0;
            foreach (Kingdom k in World.world.kingdoms)
            {
                Actor king = k.king;
                if (!k.isAlive() || !k.isCiv() || king == null || !king.isAlive()) continue;
                n++;
                for (int d = 0; d < DomainCount; d++)
                {
                    float a = Ability(king, d);
                    sum[d] += a;
                    sq[d] += a * a;
                }
            }
            for (int d = 0; d < DomainCount; d++)
            {
                if (n < AptitudeSample)
                {
                    _abilityMean[d] = 0f;
                    _abilitySd[d] = 1f;
                    continue;
                }
                _abilityMean[d] = sum[d] / n;
                _abilitySd[d] = Mathf.Max(1f, Mathf.Sqrt(Mathf.Max(0f, sq[d] / n - _abilityMean[d] * _abilityMean[d])));
            }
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
            int d = TierDomain(pPolicy, pSide);
            return d >= 0 && Has(pKingdom, d, pSide, 3);
        }

        // 解锁该政策该端新增档的领域，无则为 −1
        public static int TierDomain(Policy pPolicy, int pSide)
        {
            for (int d = 0; d < DomainCount; d++)
            {
                ReformBranch br = Branches[d, pSide];
                if (br != null && br.policy == pPolicy.id) return d;
            }
            return -1;
        }
    }
}
