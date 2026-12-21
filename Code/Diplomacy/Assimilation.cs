using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 原版城市文化随城主、国家文化随国王，因此同化仅需转化居民
    public static class Assimilation
    {
        public const int AutonomyOpinion = 15;
        public const int ResentOpinion = -30;
        public const float VassalYearlyShare = 0.05f;
        public const float DomesticYearlyShare = 0.1f;
        public const float MinAssimilatedShare = 0.1f;

        public static void Init()
        {
            Core.Upsert(AssetManager.opinion_library, new OpinionAsset
            {
                id = "opinion_vd_autonomy",
                translation_key = "opinion_vd_autonomy",
                calc = Safety.Opinion(Sys.Vassal, "自治好感", (pMain, pTarget) => Vassals.GetOverlord(pMain) == pTarget
                                           && Policies.Value(pTarget, Policies.Vassals) == Policies.Autonomy ? AutonomyOpinion : 0)
            });
            Core.Upsert(AssetManager.opinion_library, new OpinionAsset
            {
                id = "opinion_vd_assimilation",
                translation_key = "opinion_vd_assimilation",
                calc = Safety.Opinion(Sys.Vassal, "同化好感", (pMain, pTarget) => Vassals.GetOverlord(pMain) == pTarget && Resents(pMain, pTarget) ? ResentOpinion : 0)
            });
            SetLoyalty("culture", CultureLoyalty);
            SetLoyalty("language", LanguageLoyalty);
            SetLoyalty("religion", ReligionLoyalty);
        }

        static void SetLoyalty(string pId, LoyaltyDelegateCalc pCalc)
        {
            LoyaltyAsset asset = AssetManager.loyalty_library.get(pId);
            if (asset != null) asset.calc = Safety.Loyalty(Sys.Vassal, pId + "忠诚", pCalc, asset.calc);
        }

        public static bool Resents(Kingdom pVassal, Kingdom pLord) =>
            Policies.Value(pLord, Policies.Vassals) == Policies.Assimilation && Differs(pVassal, pLord);

        static bool Differs(Kingdom pVassal, Kingdom pLord) =>
            (pLord.culture != null && pVassal.culture != pLord.culture)
            || (pLord.religion != null && pVassal.religion != pLord.religion);

        public static void UpdateAll()
        {
            if (!Tune.Assimilation.On) return;
            foreach (Kingdom lord in Clock.Settling())
            {
                if (!lord.isAlive() || !lord.isCiv() || Vassals.IsVassal(lord)) continue;
                if (Policies.Value(lord, Policies.Vassals) != Policies.Assimilation) continue;
                foreach (Kingdom v in Vassals.GetVassals(lord)) Convert(v, lord.culture, lord.religion, null, VassalYearlyShare);
            }
            foreach (Kingdom k in Clock.Settling())
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                if (Policies.Value(k, Policies.Customs) != Policies.Uniformity) continue;
                Convert(k, k.culture, k.religion, k.language, DomesticYearlyShare);
            }
        }

        static void Convert(Kingdom pTarget, Culture pCulture, Religion pReligion, Language pLanguage, float pShare)
        {
            if (pCulture == null && pReligion == null && pLanguage == null) return;
            var pending = new List<Actor>();
            foreach (City city in pTarget.getCities())
            {
                if (Reforms.BlocksAssimilation(city)) continue;
                pending.Clear();
                int total = 0;
                foreach (Actor a in city.getUnits())
                {
                    if (!a.isAlive() || a.subspecies == null || !a.subspecies.has_advanced_memory) continue;
                    total++;
                    if ((pCulture != null && a.culture != pCulture) || (pReligion != null && a.religion != pReligion)
                        || (pLanguage != null && a.language != pLanguage)) pending.Add(a);
                }
                if (pending.Count == 0) continue;
                float assimilated = Mathf.Max(MinAssimilatedShare, (float)(total - pending.Count) / total);
                // 期望值的小数部分按概率取整，避免小城因保底 1 人导致同化过快
                float expected = pending.Count * pShare * Buildings.AssimilationFactor(city) * assimilated;
                int count = Mathf.FloorToInt(expected);
                if (Randy.randomChance(expected - count)) count++;
                count = Mathf.Min(pending.Count, count);
                for (int i = 0; i < count; i++)
                {
                    int j = Randy.randomInt(i, pending.Count);
                    Actor a = pending[j];
                    pending[j] = pending[i];
                    if (pCulture != null && a.culture != pCulture) a.setCulture(pCulture);
                    if (pReligion != null && a.religion != pReligion) a.setReligion(pReligion);
                    if (pLanguage != null && a.language != pLanguage) a.setLanguage(pLanguage);
                }
            }
        }

        public static int CultureLoyalty(City pCity) =>
            pCity.hasCulture() ? Foreign(pCity, pCity.kingdom.capital?.culture == pCity.culture, 15, -25) : 0;

        public static int LanguageLoyalty(City pCity) =>
            pCity.hasLanguage() ? Foreign(pCity, pCity.kingdom.capital?.language == pCity.language, 15, -20) : 0;

        public static int ReligionLoyalty(City pCity) =>
            pCity.hasReligion() ? Foreign(pCity, pCity.kingdom.capital?.religion == pCity.religion, 15, -30) : 0;

        static int Foreign(City pCity, bool pSame, int pSameValue, int pDifferent)
        {
            if (pCity.isCapitalCity() || !pCity.kingdom.hasCapital()) return 0;
            return pSame ? pSameValue : Mathf.RoundToInt(pDifferent * Policies.ForeignLoyaltyFactor(pCity.kingdom) * Reforms.ForeignPenaltyFactor(pCity));
        }
    }
}
