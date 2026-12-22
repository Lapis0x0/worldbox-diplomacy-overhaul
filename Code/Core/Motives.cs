using System;
using System.Collections.Generic;
using UnityPools;

namespace DiplomacyOverhaul
{
    // 动机以 m / (m + 1) 决定是否进入原版密谋候选池，而非与其他密谋竞争权重
    public static class Motives
    {
        static readonly Dictionary<string, (Sys sys, Func<Actor, float> motive)> _motives = new Dictionary<string, (Sys, Func<Actor, float>)>();

        public const string Aggression = "personality_aggression";
        public const string Administration = "personality_administration";
        public const string Diplomacy = "personality_diplomatic";

        // 模组密谋统一由此注册：各回调在原版单位 AI 中执行，系统停用或异常时一律按不成立处理
        public static PlotAsset AddPlot(Sys pSys, Func<Actor, float> pMotive, PlotAsset pAsset)
        {
            pAsset.is_basic_plot = true;
            pAsset.check_is_possible = Check(pSys, pAsset, "条件", pAsset.check_is_possible);
            pAsset.check_can_be_forced = Check(pSys, pAsset, "强制条件", pAsset.check_can_be_forced);
            pAsset.check_should_continue = Check(pSys, pAsset, "是否继续", pAsset.check_should_continue);
            PlotTryToStart start = pAsset.try_to_start_advanced;
            pAsset.try_to_start_advanced = (pActor, pPlot, pForced) => Run(pSys, pAsset, "发起", () => start(pActor, pPlot, pForced));
            PlotAction action = pAsset.action;
            pAsset.action = pActor => Run(pSys, pAsset, "执行", () => action(pActor));

            PlotAsset plot = Core.Upsert(AssetManager.plots_library, pAsset);
            if (!AssetManager.plots_library.basic_plots.Contains(plot)) AssetManager.plots_library.basic_plots.Add(plot);
            _motives[plot.id] = (pSys, pMotive);
            return plot;
        }

        // 条件由单位 AI 高频轮询，直接调用以避免闭包分配
        static PlotCheckerDelegate Check(Sys pSys, PlotAsset pAsset, string pStage, PlotCheckerDelegate pCheck) => pActor =>
        {
            if (!Safety.On(pSys)) return false;
            try { return pCheck(pActor); }
            catch (Exception e) { return Failed(pSys, pAsset, pStage, e); }
        };

        static bool Run(Sys pSys, PlotAsset pAsset, string pStage, Func<bool> pBody)
        {
            if (!Safety.On(pSys)) return false;
            try { return pBody(); }
            catch (Exception e) { return Failed(pSys, pAsset, pStage, e); }
        }

        static bool Failed(Sys pSys, PlotAsset pAsset, string pStage, Exception pError)
        {
            Safety.Fail(pSys, $"密谋 {pAsset.id} {pStage}", pError);
            return false;
        }

        public static float Personality(Actor pActor, float pStat, bool pPowerGrab)
        {
            float m = 0.5f + 2f * pStat;
            if (pPowerGrab && pActor.hasTrait("ambitious")) m *= 1.5f;
            if (pActor.hasTrait("content")) m *= 0.5f;
            return m;
        }

        public static float Stat(Actor pActor, string pId) => pActor.stats[pId];

        static bool Wants(Actor pActor, Func<Actor, float> pMotive)
        {
            float m = pMotive(pActor);
            if (pActor.stats["personality_rationality"] < 0f) m *= Randy.randomFloat(0f, 2f);
            if (m <= 0f) return false;
            return Randy.randomChance(m / (m + 1f));
        }

        // 按王国范围检查密谋；原版 isPlotTypeAlreadyRunning 为全局检查
        public static bool IsPlotRunning(PlotAsset pAsset, Kingdom pKingdom)
        {
            foreach (Plot plot in World.world.plots)
            {
                if (plot.isActive() && plot.isSameType(pAsset) && plot.getAuthor()?.kingdom == pKingdom) return true;
            }
            return false;
        }

        internal static void Filter(Actor pActor, ListPool<PlotAsset> pPool)
        {
            foreach (KeyValuePair<string, (Sys sys, Func<Actor, float> motive)> pair in _motives)
            {
                PlotAsset asset = AssetManager.plots_library.get(pair.Key);
                if (asset == null || !pPool.Contains(asset)) continue;
                bool wants = false;
                if (Safety.On(pair.Value.sys))
                {
                    try { wants = Wants(pActor, pair.Value.motive); }
                    catch (Exception e) { Safety.Fail(pair.Value.sys, "密谋动机", e); }
                }
                if (!wants) pPool.RemoveAll(p => p == asset);
            }
        }
    }
}
