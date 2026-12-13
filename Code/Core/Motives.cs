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

        public static void Register(PlotAsset pAsset, Sys pSys, Func<Actor, float> pMotive) => _motives[pAsset.id] = (pSys, pMotive);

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
