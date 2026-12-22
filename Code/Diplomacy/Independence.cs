using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Independence
    {
        public static PlotAsset plot_independence;
        const float DeclineRatio = 120f;
        const int GrudgeOpinion = 0;

        public static void Init()
        {
            plot_independence = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_independence",
                is_basic_plot = true,
                path_icon = "plots/icons/plot_rebellion",
                group_id = "diplomacy",
                min_level = 3,
                money_cost = 20,
                can_be_done_by_king = true,
                check_target_kingdom = true,
                requires_diplomacy = true,
                check_is_possible = pActor =>
                {
                    if (!Tune.Independence.On) return false;
                    Kingdom k = pActor.kingdom;
                    Kingdom lord = Vassals.GetOverlord(k);
                    if (lord == null) return false;
                    if (Motives.IsPlotRunning(plot_independence, k)) return false;
                    CyclePhase phase = Cycle.Get(lord);
                    if (phase == CyclePhase.Decline || phase == CyclePhase.Collapse) return true;
                    float ratio = DeclineRatio * (1f - Integration.Get(k) / 200f);
                    return Vassals.Power(lord) * 100 < Vassals.Power(k) * ratio;
                },
                try_to_start_advanced = (pActor, pAsset, pForced) =>
                {
                    Kingdom lord = Vassals.GetOverlord(pActor.kingdom);
                    if (lord == null) return false;
                    Plot plot = World.world.plots.newPlot(pActor, pAsset, pForced);
                    plot.target_kingdom = lord;
                    return true;
                },
                check_can_be_forced = pActor => Vassals.IsVassal(pActor.kingdom),
                check_should_continue = pActor =>
                {
                    Plot plot = pActor.plot;
                    return plot.target_kingdom != null && plot.target_kingdom.isAlive()
                           && Vassals.GetOverlord(pActor.kingdom) == plot.target_kingdom;
                },
                action = pActor =>
                {
                    Kingdom rebel = pActor.kingdom;
                    Kingdom lord = Vassals.GetOverlord(rebel);
                    if (lord == null) return false;
                    StartWar(rebel, lord);
                    return true;
                }
            });
            if (!AssetManager.plots_library.basic_plots.Contains(plot_independence))
                AssetManager.plots_library.basic_plots.Add(plot_independence);
            Motives.Register(plot_independence, Sys.Vassal, Motive);
        }

        static float Motive(Actor pActor)
        {
            Kingdom k = pActor.kingdom;
            Kingdom lord = Vassals.GetOverlord(k);
            if (lord == null) return 0f;
            int opinion = World.world.diplomacy.getOpinion(k, lord).total;
            float grudge = Mathf.Clamp((GrudgeOpinion - opinion) / 50f, 0f, 2f);
            if (grudge <= 0f) return 0f;
            float integration = Integration.Get(k);
            grudge *= 1.2f - integration / 100f;
            if (LordAtWar(lord)) grudge *= 1f + Mathf.Clamp01(1f - integration / 50f);
            grudge *= Policies.IndependenceFactor(k) * Reforms.IndependenceFactor(lord);
            return grudge * Motives.Personality(pActor, Motives.Stat(pActor, Motives.Aggression), true);
        }

        static bool LordAtWar(Kingdom pLord)
        {
            foreach (War w in pLord.getWars())
            {
                if (!w.hasEnded() && (w.isMainAttacker(pLord) || w.isMainDefender(pLord))) return true;
            }
            return false;
        }

        public static War StartWar(Kingdom pRebel, Kingdom pLord)
        {
            float integration = Integration.Get(pRebel);
            Vassals.Release(pRebel);
            War war = World.world.diplomacy.startWar(pRebel, pLord, WarTypeLibrary.normal, false);
            if (war == null)
            {
                Vassals.MakeVassal(pLord, pRebel, integration);
                return null;
            }
            war.data.set(Vassals.KeyWarLord, pLord.id);
            war.data.set(Vassals.KeyWarRebel, pRebel.id);
            LeaveLordWars(pRebel, pLord, war);
            Report(WorldLogs.VassalRevolt, pRebel, pLord);
            return war;
        }

        public static War JoinRebellion(Kingdom pRebel, Kingdom pLord, War pWar)
        {
            float integration = Integration.Get(pRebel);
            Vassals.Release(pRebel);
            // 先退出随宗主参加的战争，避免附庸仍位于同一场叛乱战争的攻方
            LeaveLordWars(pRebel, pLord, null);
            if (pWar != null && !pWar.hasEnded()) pWar.joinDefenders(pRebel);
            else pWar = World.world.diplomacy.startWar(pLord, pRebel, WarTypeLibrary.rebellion, false);
            if (pWar == null || !pWar.isDefender(pRebel))
            {
                Vassals.MakeVassal(pLord, pRebel, integration);
                return null;
            }
            return pWar;
        }

        static void LeaveLordWars(Kingdom pRebel, Kingdom pLord, War pIndependence)
        {
            foreach (War w in new List<War>(pRebel.getWars()))
            {
                if (w == pIndependence || w.hasEnded() || w.isTotalWar()) continue;
                if (w.isMainAttacker(pRebel) || w.isMainDefender(pRebel)) continue;
                bool sameSide = (w.isAttacker(pRebel) && w.isAttacker(pLord))
                                || (w.isDefender(pRebel) && w.isDefender(pLord));
                if (sameSide) w.removeFromWar(pRebel, true);
            }
        }

        public static void OnWarEnded(War pWar, WarWinner pWinner)
        {
            if (pWar?.data == null) return;
            pWar.data.get(Vassals.KeyWarLord, out long lordId, -1L);
            if (lordId < 0) return;
            // 经和谈结束的独立战争由和约决定归属，避免此处重复触发战败称臣
            Treaty treaty = PeaceTalks.TreatyOf(pWar);
            bool submitted = treaty == Treaty.Submission && pWinner == WarWinner.Defenders;
            if (treaty != Treaty.None) pWinner = WarWinner.Nobody;
            pWar.data.get(Vassals.KeyWarRebel, out long rebelId, -1L);
            pWar.data.removeLong(Vassals.KeyWarLord);
            pWar.data.removeLong(Vassals.KeyWarRebel);

            Kingdom lord = Vassals.Find(lordId);
            Kingdom rebel = Vassals.Find(rebelId);
            if (lord == null || rebel == null) return;
            // 无和约的议和不记日志：玩家重新册封附庸时即以此结束战争；和约使其重新称臣时由和谈记录
            if (pWinner == WarWinner.Attackers || (treaty != Treaty.None && !submitted)) Report(WorldLogs.VassalFreed, rebel, lord);
            if (pWinner == WarWinner.Defenders && !Vassals.IsVassal(lord) && !Vassals.HasVassals(rebel)
                && Vassals.MakeVassal(lord, rebel, Integration.Conquered) == null) Report(WorldLogs.VassalCrushed, rebel, lord);
        }

        const int NamedBreaks = 2;

        // 大叛乱中脱离的附庸：不超过 NamedBreaks 个时逐一播报，更多时合并播报，各条仍写入历史
        internal static void ReportBreaks(List<Kingdom> pRebels, Kingdom pLord)
        {
            bool named = pRebels.Count <= NamedBreaks;
            foreach (Kingdom k in pRebels) Report(WorldLogs.VassalBroke, k, pLord, named);
            if (!named) WorldLogs.Add(WorldLogs.VassalsBroke, Regime.Location(pLord), pLord.king, new[] { pLord.data.name, pRebels.Count.ToString() }, new[] { pLord });
        }

        static void Report(string pLog, Kingdom pRebel, Kingdom pLord, bool pPopup = true) =>
            WorldLogs.Add(pLog, Regime.Location(pRebel), pRebel.king, new[] { pRebel.data.name, pLord.data.name }, new[] { pRebel, pLord }, pPopup);
    }
}
