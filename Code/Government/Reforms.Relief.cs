using UnityEngine;

namespace DiplomacyOverhaul
{
    // 革除积弊：四象限之外的第九条线，只有一级，无人反对，推完清空进度、可再次推行。
    // 阻力来自积弊与沉疴本身；减除的积弊部分转为沉疴，王朝因此只能延寿而无法永续
    public static partial class Reforms
    {
        public const int Relief = DomainCount;
        const float ReliefCut = 0.4f, ReliefScar = 1f / 3f;
        // 积弊达到此值时，统治者革除积弊的意愿与推行一项无人反对的改革相等
        const float ReliefDecay = 50f;

        static readonly ReformLevel _relief = Lv(Relief, 0, 1, new[] { "+vvd_mandate_decay" },
            N(Fx.Decay, -ReliefCut * 100f, "%"), N(Fx.DecayToScar));

        public static readonly int ReliefCode = Code(Relief, 0, 1);

        static float ReliefMomentum(Kingdom pKingdom)
        {
            float burden = (Cycle.DecayOf(pKingdom) + Cycle.Scar(pKingdom)) / 100f;
            return Mathf.Max(0f, 1f - burden * burden);
        }

        static void ClearRelief(Kingdom pKingdom)
        {
            foreach (City c in pKingdom.getCities()) SetAdoption(c, Relief, 0, 0f);
        }

        // 统治者在普通改革与革除积弊之间取舍：积弊越深、方案越受反对，越倾向后者
        static bool PrefersRelief(Kingdom pKingdom, bool pIgnoreCooldown, float pReformWill, out float pWill)
        {
            pWill = BaseWill * Mathf.Min(1f, Cycle.DecayOf(pKingdom) / ReliefDecay);
            if (!Settings.CycleEnabled || BaseWill * Cycle.DecayOf(pKingdom) / ReliefDecay <= pReformWill) return false;
            if (!pIgnoreCooldown && CoolUntil(pKingdom, Relief, 0) > Date.getCurrentYear()) return false;
            return !Stalled(pKingdom, Relief, 0, 1);
        }
    }
}
