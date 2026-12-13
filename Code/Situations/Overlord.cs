using UnityEngine;

namespace DiplomacyOverhaul
{
    public static partial class Situations
    {
        public const string OverlordId = "vd_sit_overlord";
        const float OverlordWeight = 0.2f;

        public static float OverlordForCrown(Kingdom pKingdom)
        {
            Kingdom lord = Vassals.GetOverlord(pKingdom);
            if (lord == null) return 0f;
            int opinion = World.world.diplomacy.getOpinion(lord, pKingdom).total;
            float stance = Mathf.Clamp(0.5f + opinion / 100f, -1f, 1f);
            return -OverlordReach(pKingdom) * stance;
        }

        public static float OverlordForForm(Kingdom pKingdom)
        {
            Kingdom lord = Vassals.GetOverlord(pKingdom);
            if (lord == null) return 0f;
            return OverlordReach(pKingdom) * (Government.IsRepublic(lord) ? -1f : 1f);
        }

        static float OverlordReach(Kingdom pKingdom) => OverlordWeight * Mathf.Clamp01(Integration.Get(pKingdom) / 100f);
    }
}
