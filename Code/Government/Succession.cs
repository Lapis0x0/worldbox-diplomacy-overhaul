using System;
using System.Collections.Generic;
using ai.behaviours;
using HarmonyLib;
using UnityEngine;
using UnityPools;

namespace DiplomacyOverhaul
{
    public static class Succession
    {
        internal static Actor TryInherit(Kingdom pKingdom)
        {
            if (!Tune.Inherit.On) return null;
            Actor heir = PickHeir(pKingdom);
            if (heir == null) return null;
            Kingdom fief = heir.kingdom;
            bool empire = Government.Current(pKingdom)?.id == Government.Empire;
            WorldLogs.Add(empire ? WorldLogs.InheritedEmpire : WorldLogs.Inherited, fief.hasCapital() ? fief.capital.last_city_center : Vector2.zero, heir,
                new[] { heir.getName(), pKingdom.data.name, fief.data.name }, new[] { pKingdom, pKingdom, fief });

            fief.removeKing();
            if (CityActions.Annex(pKingdom, fief) != null) return null;
            if (heir.hasCity())
            {
                heir.stopBeingWarrior();
                if (heir.isCityLeader()) heir.city.removeLeader();
            }
            if (pKingdom.hasCapital() && heir.city != pKingdom.capital) heir.joinCity(pKingdom.capital);
            pKingdom.setKing(heir);
            return heir;
        }

        static Actor PickHeir(Kingdom pKingdom)
        {
            List<Actor> heirs = VassalHeirs(pKingdom);
            return heirs.Count > 0 ? heirs[0] : null;
        }

        public static List<Actor> VassalHeirs(Kingdom pKingdom)
        {
            var result = new List<Actor>();
            long royal = pKingdom.data.royal_clan_id;
            if (!royal.hasValue()) return result;
            using (var pool = new ListPool<Actor>())
            {
                foreach (Kingdom v in Vassals.GetVassals(pKingdom))
                {
                    if (!v.hasKing()) continue;
                    Actor king = v.king;
                    if (king.isUnitFitToRule() && king.hasClan() && king.clan.id == royal) pool.Add(king);
                }
                if (pKingdom.hasCulture()) ListSorters.sortUnitsSortedByAgeAndTraits(pool, pKingdom.culture);
                else pool.Sort(ListSorters.sortUnitByAgeOldFirst);
                foreach (Actor u in pool) result.Add(u);
            }
            return result;
        }
    }

    [HarmonyPatch(typeof(KingdomBehCheckKing), "findKingFromRoyalClan")]
    static class Patch_FindKingFromRoyalClan
    {
        static bool Prefix(Kingdom pKingdom, ref Actor __result)
        {
            if (!Safety.On(Sys.Government)) return true;
            try
            {
                if (SuccessionTool.getKingFromRoyalClan(pKingdom) != null) return true;
                Actor heir = Succession.TryInherit(pKingdom);
                if (heir == null) return true;
                __result = heir;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Government, "继承", e); return true; }
        }
    }

    // 原版仅在发起时检查城市满意度，且 AI 密谋默认 pForced = true，无法区分玩家手动发起；
    // 因此通过 KeyByPlayer 单独标记玩家密谋，非玩家叛乱密谋在城市恢复满意后中止
    [HarmonyPatch(typeof(BehCheckPlotBase), "isBasePlotCheckOk")]
    static class Patch_RebellionCalmed
    {
        internal const string KeyByPlayer = "vd_plot_by_player";

        static void Postfix(Actor pActor, ref bool __result)
        {
            if (!__result || !Safety.On(Sys.Government)) return;
            try
            {
                Plot plot = pActor.plot;
                if (!plot.isSameType(PlotsLibrary.rebellion)) return;
                plot.data.get(KeyByPlayer, out bool byPlayer, false);
                if (byPlayer) return;
                if (pActor.hasCity() && pActor.city.isHappy()) __result = false;
            }
            catch (Exception e) { Safety.Fail(Sys.Government, "叛乱密谋平息", e); }
        }
    }

    [HarmonyPatch(typeof(PlotsEditor), "addAugmentation")]
    static class Patch_PlotByPlayer
    {
        static void Postfix(PlotsEditor __instance, bool __result)
        {
            if (!__result || !Safety.On(Sys.Government)) return;
            try
            {
                Actor actor = __instance.getCurrentActor();
                if (actor != null && actor.hasPlot()) actor.plot.data.set(Patch_RebellionCalmed.KeyByPlayer, true);
            }
            catch (Exception e) { Safety.Fail(Sys.Government, "记下玩家发起的密谋", e); }
        }
    }
}
