using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 各系统查询改革效果的接口。国家级效果只读 kingdom.data 中的已推行等级，可在并行属性线程调用
    public static partial class Reforms
    {
        const string KeyApplied = "vd_rf_applied";

        static void InitEffects()
        {
            Core.Upsert(AssetManager.loyalty_library, new LoyaltyAsset
            {
                id = "vd_reform",
                translation_key = "loyalty_vd_reform",
                translation_key_negative = "loyalty_vd_reform",
                calc = Safety.Loyalty(Sys.Reform, "改革忠诚", CityLoyalty)
            });
            Core.Upsert(AssetManager.loyalty_library, new LoyaltyAsset
            {
                id = "vd_reform_resist",
                translation_key = "loyalty_vd_reform_resist",
                translation_key_negative = "loyalty_vd_reform_resist",
                calc = Safety.Loyalty(Sys.Reform, "抵制改革", ResistLoyaltyOf)
            });
            Core.Upsert(AssetManager.opinion_library, new OpinionAsset
            {
                id = "opinion_vd_reform",
                translation_key = "opinion_vd_reform",
                calc = Safety.Opinion(Sys.Reform, "改革好感", (pMain, pTarget) => Vassals.GetOverlord(pMain) == pTarget ? VassalOpinion(pTarget) : 0)
            });
            // 贵族共治：城主与君主异家族的忠诚惩罚减半
            LoyaltyAsset clan = AssetManager.loyalty_library.get("clan");
            if (clan != null)
            {
                LoyaltyDelegateCalc vanilla = Safety.VanillaOf(clan.calc);
                clan.calc = Safety.Loyalty(Sys.Reform, "家族忠诚", c =>
                {
                    int v = vanilla?.Invoke(c) ?? 0;
                    return v < 0 && c.kingdom != null ? Mathf.RoundToInt(v * ClanPenaltyFactor(c.kingdom)) : v;
                }, vanilla);
            }
            _clanStance.Clear();
        }

        // 换档时清空按王国 id 缓存的立场：不同存档的王国 id 可能重复
        public static void ResetSession()
        {
            _clanStance.Clear();
            _abilityYear = int.MinValue;
        }

        // 已推行等级变化：清除议会忠诚缓存，国家级伤害变化时令单位重算属性
        static void EffectsChanged(Kingdom pKingdom)
        {
            Parliament.Forget(pKingdom);
            _clanStance.Remove(pKingdom.id);
            RefreshDamage(pKingdom);
        }

        // 伤害相关的等级、城市或兵制新增档变化时令本国单位重算属性
        public static void RefreshDamage(Kingdom pKingdom)
        {
            int applied = DamageSignature(pKingdom);
            pKingdom.data.get(KeyApplied, out int was, 0);
            if (applied == was) return;
            pKingdom.data.set(KeyApplied, applied);
            foreach (Actor a in pKingdom.units) a?.setStatsDirty();
        }

        static int DamageSignature(Kingdom pKingdom) =>
            (!On || Suspended(pKingdom) ? 1000 : 0) + Level(pKingdom, Army, R) * 10 + Level(pKingdom, Army, L) + 100 * Policies.Get(Policies.Army).Raw(pKingdom);

        // 原「城」范围的效果：改为所属国家推行即对全国各城生效
        static bool CityOn(City pCity, int pDom, int pSide, int pLv) => pCity?.kingdom != null && Has(pCity.kingdom, pDom, pSide, pLv);

        public static float UnitDamageFactor(Actor pActor)
        {
            Kingdom k = pActor.kingdom;
            if (!On || k?.data == null) return 1f;
            if (Guard.IsMember(pActor)) return DamageFactor(k, true);
            return DamageFactor(k, false) * LocalDamageFactor(pActor.city);
        }

        // ---- 财政 ----

        public static float CityIncomeFactor(City pCity) => On && CityOn(pCity, Finance, R, 1) ? 1.1f : 1f;

        public static float TributeShift(City pCity) => On && CityOn(pCity, Finance, L, 1) ? -0.05f : 0f;

        public static float LossFactor(Kingdom pKingdom) => Has(pKingdom, Finance, R, 2) ? 0.5f : 1f;

        public static float TreasuryFactor(Kingdom pKingdom) => Has(pKingdom, Finance, R, 3) ? 1.1f : 1f;

        public static float WorksCostFactor(Kingdom pKingdom) => Has(pKingdom, Finance, L, 2) ? 0.85f : 1f;

        // ---- 军制 ----

        public static float ArmsCostFactor(Kingdom pKingdom) => Has(pKingdom, Army, R, 2) ? 0.85f : 1f;

        public static float DamageFactor(Kingdom pKingdom, bool pGuard)
        {
            if (!On || pKingdom?.data == null) return 1f;
            float pct = 0f;
            if (Suspended(pKingdom)) return 1f;
            int central = Level(pKingdom, Army, R), local = Level(pKingdom, Army, L);
            if (pGuard)
            {
                if (central >= 1) pct += 5f;
                if (local >= 3) pct -= 5f;
            }
            else
            {
                if (local >= 3) pct += 10f;
                if (Policies.Get(Policies.Army).Tier(pKingdom) < 0) pct += 10f;
            }
            return 1f + pct / 100f;
        }

        // 城市级：地方军伤害（领主卫队）
        public static float LocalDamageFactor(City pCity) => On && pCity != null && CityOn(pCity, Army, L, 2) ? 1.1f : 1f;

        public static float GuardQuotaFactor(City pCity) => On && CityOn(pCity, Army, R, 3) ? 1.1f : 1f;

        public static float LocalQuotaFactor(City pCity) => On && CityOn(pCity, Army, L, 1) ? 1.15f : 1f;

        // 兵制新增档：封建征召时首都禁军 50%，普遍动员时非首都城禁军 100%
        public static float GuardRate(City pCity, float pRate)
        {
            int tier = On ? Policies.Get(Policies.Army).Tier(pCity.kingdom) : 0;
            if (tier < 0 && pCity.isCapitalCity()) return 0.5f;
            if (tier > 0 && !pCity.isCapitalCity()) return 1f;
            return pRate;
        }

        // 城市兵额：禁军与地方军两部分各按改革修正
        public static float ArmyMaxFactor(City pCity)
        {
            if (!On || pCity?.kingdom == null || !Military.On) return 1f;
            float gq = GuardQuotaFactor(pCity), lq = LocalQuotaFactor(pCity);
            if (gq == 1f && lq == 1f) return 1f;
            float r = Guard.CityRate(pCity);
            return r * gq + (1f - r) * lq;
        }

        // ---- 地方 ----

        public static int MaxCitiesBonus(Kingdom pKingdom)
        {
            return LocalLimit(pKingdom) + MeritLimit(pKingdom);
        }

        static readonly int[] LocalLimits = { 0, 2, 5, 8 };
        const int OverreachCost = 2;

        static int LocalLimit(Kingdom pKingdom) => Has(pKingdom, Local, R, 1) ? LocalLimits[Level(pKingdom, Local, R)] : 0;

        static int MeritLimit(Kingdom pKingdom) => On && Policies.Get(Policies.Office).Tier(pKingdom) > 0 ? 2 : 0;

        // 地方集权所增上限内实际管辖的城，每座扣减行政效率。
        // 原有上限按原版公式计算，不经 getMaxCities：其行政效率加成取自本结果，会形成循环
        public static int Overreach(Kingdom pKingdom)
        {
            int extra = LocalLimit(pKingdom);
            if (extra == 0) return 0;
            int own = pKingdom.getActorAsset().civ_base_cities;
            if (pKingdom.hasKing()) own += (int)pKingdom.king.stats["cities"];
            own = Mathf.Max(1, own) + MeritLimit(pKingdom);
            return -OverreachCost * Mathf.Clamp(pKingdom.countCities() - own, 0, extra);
        }

        static int VassalOpinion(Kingdom pLord)
        {
            if (!On) return 0;
            int v = 0;
            if (Has(pLord, Local, R, 1)) v -= 5;
            if (Has(pLord, Local, R, 3)) v -= 10;
            if (Has(pLord, Local, L, 2)) v += 15;
            return v;
        }

        public static int IntegrationDrift(Kingdom pLord) => Has(pLord, Local, R, 3) ? 1 : 0;

        public static float IndependenceFactor(Kingdom pLord) => pLord != null && Has(pLord, Local, L, 3) ? 0.5f : 1f;

        public static float ForeignPenaltyFactor(City pCity) => On && CityOn(pCity, Local, L, 1) ? 0.5f : 1f;

        public static bool BlocksAssimilation(City pCity) => On && CityOn(pCity, Local, L, 1);

        // 新增档：永世分封禁止收归直辖、分封概率翻倍；疆土一体禁止分封、收归直辖意愿翻倍
        static int TerritoryTier(Kingdom pKingdom) => On ? Policies.Get(Policies.Territory).Tier(pKingdom) : 0;
        public static bool ForbidsGrant(Kingdom pKingdom) => TerritoryTier(pKingdom) > 0;
        public static bool ForbidsDirectRule(Kingdom pKingdom) => TerritoryTier(pKingdom) < 0;
        public static float GrantFactor(Kingdom pKingdom) => TerritoryTier(pKingdom) < 0 ? 2f : 1f;
        public static float ReclaimFactor(Kingdom pKingdom) => TerritoryTier(pKingdom) > 0 ? 2f : 1f;

        // ---- 吏治 ----

        public static float DissentFactor(Kingdom pKingdom) => Has(pKingdom, Office, L, 1) ? 0.75f : 1f;

        public static float RulerPenaltyFactor(Kingdom pKingdom) => Has(pKingdom, Office, R, 1) ? 0.5f : 1f;

        // 贵族共治：沿用世袭选任；文官治国：沿用唯才是举
        public static bool Hereditary(Kingdom pKingdom) => On && Policies.Get(Policies.Office).Tier(pKingdom) < 0;
        public static bool Merit(Kingdom pKingdom) => On && Policies.Get(Policies.Office).Tier(pKingdom) > 0;

        // 贵族共治：城主与君主异家族的忠诚惩罚减半
        public static float ClanPenaltyFactor(Kingdom pKingdom) => Hereditary(pKingdom) ? 0.5f : 1f;

        public static float SpeedFactor(Kingdom pKingdom, City pCity)
        {
            float f = 1f;
            if (Has(pKingdom, Office, L, 3)) f *= 0.85f;
            if (CityOn(pCity, Office, R, 2)) f *= 1.2f;
            return f;
        }

        public static int EfficiencyShift(Kingdom pKingdom)
        {
            if (!On || pKingdom?.data == null || Suspended(pKingdom)) return 0;
            int v = 0;
            for (int d = 0; d < DomainCount; d++)
            {
                if (!HasGradient(d)) continue;
                for (int s = 0; s < 2; s++)
                {
                    int level = Level(pKingdom, d, s);
                    for (int l = 1; l <= level; l++) v += GradientOf(d, s, l);
                }
            }
            if (Has(pKingdom, Office, R, 3)) v += 3;
            return v;
        }

        // ---- 城市忠诚 ----

        // 各城对集权方向的立场，按国家缓存至下次年结或等级变化
        static readonly Dictionary<long, Dictionary<City, float>> _clanStance = new Dictionary<long, Dictionary<City, float>>();

        // 立场按国家缓存，年结与等级变化时失效；密谋判定与忠诚计算共用，避免反复重算议会
        internal static Dictionary<City, float> CachedStances(Kingdom pKingdom)
        {
            if (!_clanStance.TryGetValue(pKingdom.id, out Dictionary<City, float> map))
            {
                map = Stances(pKingdom, out _);
                _clanStance[pKingdom.id] = map;
            }
            return map;
        }

        static float CentralStance(City pCity) => CachedStances(pCity.kingdom).TryGetValue(pCity, out float v) ? v : 0f;

        static bool RulingClanCity(City pCity)
        {
            Clan ruling = Parliament.RulingClan(pCity.kingdom);
            return ruling != null && pCity.leader != null && pCity.leader.clan == ruling;
        }

        public static int CityLoyalty(City pCity)
        {
            if (!On || pCity?.data == null) return 0;
            Kingdom k = pCity.kingdom;
            if (k == null || !k.isCiv()) return 0;
            bool capital = pCity.isCapitalCity();
            int v = 0;
            if (CityOn(pCity, Finance, R, 1)) v -= 15;
            if (CityOn(pCity, Finance, L, 1)) v += 15;
            if (CityOn(pCity, Finance, L, 3)) v += 25;
            if (CityOn(pCity, Army, R, 3)) v -= 15;
            if (CityOn(pCity, Office, R, 2)) v -= 15;
            if (CityOn(pCity, Office, L, 2) && Offices.Inherited(pCity)) v += 15;
            if (capital) return v;
            if (Has(k, Finance, R, 3)) v -= 25;
            if (Policies.Get(Policies.Tax).Tier(k) < 0) v += 25;
            bool ruling = RulingClanCity(pCity);
            if (!ruling)
            {
                if (Has(k, Office, L, 3)) v += 25;
                if (Has(k, Office, R, 3)) v -= 25;
                if (Merit(k)) v -= 25;
            }
            if (Has(k, Office, R, 1) && CentralStance(pCity) < 0f) v -= 15;
            return v;
        }
    }
}
