using UnityEngine;

namespace DiplomacyOverhaul
{
    // 「推行改革」密谋：统治者按掌权家族的立场、集团领袖按集团的立场立项，执行即开始推行
    public static partial class Reforms
    {
        const int PlotLevel = 1;
        const int PlotCost = 20;
        // 与原版「撰写书籍」同权重：10 级以上且国库充裕的统治者随时可写书，按默认权重 1 改革几乎抽不中
        const int PlotWeight = 5;
        const float UrgencyDecay = 30f;

        public static PlotAsset plot_reform;

        static void InitPlot()
        {
            plot_reform = Motives.AddPlot(Sys.Reform, PlotMotive, new PlotAsset
            {
                id = "vd_reform",
                path_icon = Icon,
                group_id = "diplomacy",
                min_level = PlotLevel,
                money_cost = PlotCost,
                pot_rate = PlotWeight,
                can_be_done_by_king = true,
                can_be_done_by_leader = true,
                can_be_done_by_clan_member = true,
                check_target_kingdom = true,
                check_is_possible = pActor => Tune.AiReform.On && CanPlot(pActor) && !Motives.IsPlotRunning(plot_reform, pActor.kingdom),
                check_can_be_forced = CanPlot,
                try_to_start_advanced = (pActor, pAsset, pForced) =>
                {
                    Plot plot = World.world.plots.newPlot(pActor, pAsset, pForced);
                    plot.target_kingdom = pActor.kingdom;
                    return true;
                },
                check_should_continue = CanPlot,
                action = ExecutePlot
            });
        }

        static bool CanPlot(Actor pActor)
        {
            Kingdom k = pActor?.kingdom;
            if (!On || k?.data == null || !k.isCiv() || Agenda(k) >= 0 || !Eligible(k)) return false;
            return Pick(pActor, out _, out _) >= 0;
        }

        static bool ExecutePlot(Actor pActor)
        {
            Kingdom k = pActor.kingdom;
            if (!CanPlot(pActor)) return false;
            int code = Pick(pActor, out Bloc bloc, out _);
            if (code < 0) return false;
            Decode(code, out int dom, out int side, out int lv);
            Start(k, dom, side, lv, pActor, bloc);
            return true;
        }

        static float PlotMotive(Actor pActor)
        {
            Pick(pActor, out _, out float will);
            return will * Motives.Personality(pActor, Motives.Stat(pActor, Motives.Administration), false);
        }

        // 该单位所推的改革：统治者代表掌权家族，集团领袖代表集团；其余单位返回 −1
        static int Pick(Actor pActor, out Bloc pBloc, out float pWill)
        {
            pBloc = null;
            pWill = 0f;
            if (pActor.isKing()) return Pick(pActor.kingdom, false, out pWill);
            pBloc = Blocs.LedBy(pActor, out float share);
            return pBloc != null ? Pick(pActor.kingdom, pBloc, share, out pWill) : -1;
        }

        // 集团的意愿按议席占比折算，且不计积弊；革除积弊只由统治者推行
        internal static int Pick(Kingdom pKingdom, Bloc pBloc, float pShare, out float pWill)
        {
            pWill = 0f;
            if (pBloc.leader.cities.Count == 0 || !CachedStances(pKingdom).TryGetValue(pBloc.leader.cities[0], out CityStance view)) return -1;
            int code = Pick(pKingdom, view, pBloc.x, pBloc.y, false, out float share);
            if (code >= 0) pWill = BaseWill * (1f - share) * pShare;
            return code;
        }

        const int AbilitySample = 3;
        // 净反对超过此值时推行迟缓且随时可能倒退，统治者不主动立项；玩家仍可推行至过半为止
        const float RulerLimit = 0.4f;
        // 无积弊、无反对时的改革意愿，各家族相同，与立场是否极端无关
        const float BaseWill = 1.15f;

        // 统治者所推的改革；意愿由国内反对与积弊决定
        public static int Pick(Kingdom pKingdom, bool pIgnoreCooldown, out float pWill)
        {
            pWill = 0f;
            RealmStances stances = CachedStances(pKingdom);
            int best = Pick(pKingdom, stances.ruling, stances.radical, stances.central, pIgnoreCooldown, out float share);
            float will = best >= 0 ? BaseWill * (1f - share) : 0f;
            if (PrefersRelief(pKingdom, pIgnoreCooldown, will, out float relief))
            {
                best = ReliefCode;
                will = relief;
            }
            if (best >= 0) pWill = will + 0.5f * Mathf.Clamp01(Cycle.DecayOf(pKingdom) / UrgencyDecay);
            return best;
        }

        // 推行者的坐标即其理想的改革构成：选推成一级后全国构成最接近理想的象限，自身反对的象限不推；
        // 象限内先推等级较低的一线，同级取净反对较低者。pShare 为所选象限的反对人口占比
        static int Pick(Kingdom pKingdom, CityStance pOwn, float pRadical, float pCentral, bool pIgnoreCooldown, out float pShare)
        {
            int best = -1, year = Date.getCurrentYear(), radical = 0, central = 0, total = 1;
            for (int q = 0; q < QuadCount; q++)
            {
                int n = QuadLevels(pKingdom, q);
                total += n;
                radical += RadicalQuad(q) ? n : -n;
                central += CentralQuad(q) ? n : -n;
            }
            float bestGap = 0f, bestNet = 0f;
            pShare = 0f;
            for (int q = 0; q < QuadCount; q++)
            {
                if (pOwn != null && Resists(pOwn.toward[q])) continue;
                float dx = (radical + (RadicalQuad(q) ? 1 : -1)) / (float)total - pRadical;
                float dy = (central + (CentralQuad(q) ? 1 : -1)) / (float)total - pCentral;
                float gap = dx * dx + dy * dy, share = Opposition(pKingdom, q), net = 0f;
                int code = -1, low = 0;
                foreach (var (d, s) in Quads[q])
                {
                    int lv = Level(pKingdom, d, s) + 1;
                    if (lv > 3 || State(pKingdom, d, s, lv) != ReformState.Open) continue;
                    if (!pIgnoreCooldown && CoolUntil(pKingdom, d, s) > year) continue;
                    float n = share - Subdue(pKingdom, DomainOf(d, s, lv));
                    if (n > RulerLimit || code >= 0 && (lv > low || lv == low && n >= net)) continue;
                    code = Code(d, s, lv);
                    low = lv;
                    net = n;
                }
                if (code < 0 || best >= 0 && (gap > bestGap + Eps || gap > bestGap - Eps && net >= bestNet)) continue;
                best = code;
                bestGap = gap;
                bestNet = net;
                pShare = share;
            }
            return best;
        }

        // 压制反对所看的能力：财政看管理、军制看军事、地方看外交、吏治看智力
        static int Ability(Actor pRuler, int pDom) =>
            pDom == Finance ? pRuler.stewardship : pDom == Army ? pRuler.warfare : pDom == Local ? pRuler.diplomacy : pRuler.intelligence;

        static readonly float[] _abilityMean = new float[DomainCount];
        static int _abilityYear = int.MinValue;

        // 当世统治者各项能力的均值，每年重算一次；统治者不足 3 人时为 0，按均值水平计
        static void RulerNorms()
        {
            int year = Date.getCurrentYear();
            if (_abilityYear == year) return;
            _abilityYear = year;
            var sum = new float[DomainCount];
            int n = 0;
            foreach (Kingdom k in World.world.kingdoms)
            {
                Actor king = k.king;
                if (!k.isAlive() || !k.isCiv() || king == null || !king.isAlive()) continue;
                n++;
                for (int d = 0; d < DomainCount; d++) sum[d] += Ability(king, d);
            }
            for (int d = 0; d < DomainCount; d++) _abilityMean[d] = n < AbilitySample ? 0f : sum[d] / n;
        }
    }
}
