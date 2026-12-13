using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DiplomacyOverhaul
{
    static class Betrayal
    {
        static bool Opposite(War pWar, Kingdom a, Kingdom b) =>
            (pWar.isAttacker(a) && pWar.isDefender(b)) || (pWar.isDefender(a) && pWar.isAttacker(b));

        public static void Check(War pWar, Kingdom pJoined)
        {
            if (pWar.isTotalWar()) return;
            Kingdom lord = Vassals.GetOverlord(pJoined);
            if (lord != null && Opposite(pWar, pJoined, lord)) Vassals.Release(pJoined);
            foreach (Kingdom v in Vassals.GetVassals(pJoined))
            {
                if (Opposite(pWar, pJoined, v)) Vassals.Release(v);
            }
        }
    }

    static class VassalWars
    {
        public static void OnJoinAttackers(War pWar, Kingdom pKingdom)
        {
            Betrayal.Check(pWar, pKingdom);
            foreach (Kingdom v in Vassals.GetVassals(pKingdom))
            {
                if (!pWar.hasKingdom(v) && Integration.JoinsOffensive(pWar, v)) pWar.joinAttackers(v);
            }
            Kingdom lord = Vassals.GetOverlord(pKingdom);
            if (lord != null && Vassals.IsOwnRebellion(pWar, pKingdom)) Vassals.SupportSuppression(pWar, pKingdom, lord);
        }

        public static void OnJoinDefenders(War pWar, Kingdom pKingdom)
        {
            if (!pWar.isDefender(pKingdom)) return; // 总体战等场景下 joinDefenders 不生效
            Betrayal.Check(pWar, pKingdom);
            foreach (Kingdom v in Vassals.GetVassals(pKingdom))
            {
                if (!pWar.hasKingdom(v)) pWar.joinDefenders(v);
            }
            Kingdom lord = Vassals.GetOverlord(pKingdom);
            if (lord != null && !pWar.hasKingdom(lord)) pWar.joinDefenders(lord);
        }
    }

    [HarmonyPatch(typeof(War), "removeFromWar")]
    static class Patch_RemoveFromWar
    {
        static void Postfix(War __instance, Kingdom pKingdom, bool pInPeace)
        {
            if (!Safety.On(Sys.Vassal)) return;
            try
            {
                if (__instance.hasEnded()) return;
                foreach (Kingdom v in Vassals.GetVassals(pKingdom))
                {
                    if (__instance.hasEnded()) return;
                    if (__instance.hasKingdom(v)) __instance.removeFromWar(v, pInPeace);
                }
            }
            catch (Exception e) { Safety.Fail(Sys.Vassal, "附庸随宗主退出战争", e); }
        }
    }
}
