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
            WorldCache.OnClear(() => _abilityYear = int.MinValue);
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

        // 该国已推行的各级改革中，此项效果的数值之和
        static float Sum(Kingdom pKingdom, Fx pFx)
        {
            if (!On || pKingdom?.data == null || Suspended(pKingdom)) return 0f;
            float sum = 0f;
            foreach (var (dom, side, lv, value) in pFx.sources)
                if (Level(pKingdom, dom, side) >= lv) sum += value;
            return sum;
        }

        // 百分比效果的倍率，多级同时生效时连乘
        static float Factor(Kingdom pKingdom, Fx pFx)
        {
            if (!On || pKingdom?.data == null || Suspended(pKingdom)) return 1f;
            float factor = 1f;
            foreach (var (dom, side, lv, value) in pFx.sources)
                if (Level(pKingdom, dom, side) >= lv) factor *= (100f + value) / 100f;
            return factor;
        }

        // 指定一级改革授予的数值，未推行时为 0
        static float Granted(Kingdom pKingdom, int pDom, int pSide, int pLv, Fx pFx)
        {
            if (!Has(pKingdom, pDom, pSide, pLv)) return 0f;
            foreach (var (dom, side, lv, value) in pFx.sources)
                if (dom == pDom && side == pSide && lv == pLv) return value;
            return 0f;
        }

        public static float UnitDamageFactor(Actor pActor)
        {
            Kingdom k = pActor.kingdom;
            if (!On || k?.data == null) return 1f;
            if (Guard.IsMember(pActor)) return DamageFactor(k, true);
            return DamageFactor(k, false) * LocalDamageFactor(pActor.city);
        }

        // ---- 政策新增档：数值由此处与 Policies.TierEffects 共用 ----

        public const int TaxTierLoyalty = 25, MeritLoyalty = -25, MeritGovernance = 2;
        public const float CapitalGuardRate = 0.5f, FullGuardRate = 1f, FeudalLocalDamage = 10f;
        public const float GrantBoost = 2f, ReclaimBoost = 2f, HereditaryClanPenalty = 0.5f;

        // ---- 财政 ----

        public static float CityIncomeFactor(City pCity) => Factor(pCity?.kingdom, Fx.CityIncome);

        public static float TributeShift(City pCity) => Sum(pCity?.kingdom, Fx.Tribute) / 100f;

        public static float LossFactor(Kingdom pKingdom) => Factor(pKingdom, Fx.TaxWaste);

        public static float TreasuryFactor(Kingdom pKingdom) => Factor(pKingdom, Fx.TreasuryIncome);

        public static float WorksCostFactor(Kingdom pKingdom) => Factor(pKingdom, Fx.WorksCost);

        // ---- 军制 ----

        public static float ArmsCostFactor(Kingdom pKingdom) => Factor(pKingdom, Fx.ArmsCost);

        // 地方军伤害中，武装自治与兵制新增档相加，领主卫队另行相乘（LocalDamageFactor）
        public static float DamageFactor(Kingdom pKingdom, bool pGuard)
        {
            if (!On || pKingdom?.data == null || Suspended(pKingdom)) return 1f;
            float pct = pGuard ? Sum(pKingdom, Fx.GuardDamage) : Granted(pKingdom, Army, L, 3, Fx.LocalDamage);
            if (!pGuard && Policies.Get(Policies.Army).Tier(pKingdom) < 0) pct += FeudalLocalDamage;
            return 1f + pct / 100f;
        }

        // 领主卫队的地方军伤害
        public static float LocalDamageFactor(City pCity) => 1f + Granted(pCity?.kingdom, Army, L, 2, Fx.LocalDamage) / 100f;

        public static float GuardQuotaFactor(City pCity) => Factor(pCity?.kingdom, Fx.GuardQuota);

        public static float LocalQuotaFactor(City pCity) => Factor(pCity?.kingdom, Fx.LocalQuota);

        // 兵制新增档：封建征召限定首都的禁军比例，普遍动员限定非首都城的禁军比例
        public static float GuardRate(City pCity, float pRate)
        {
            int tier = On ? Policies.Get(Policies.Army).Tier(pCity.kingdom) : 0;
            if (tier < 0 && pCity.isCapitalCity()) return CapitalGuardRate;
            if (tier > 0 && !pCity.isCapitalCity()) return FullGuardRate;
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

        // 每座超限城固定扣减，不随等级累加
        const int OverreachCost = 2;

        static int LocalLimit(Kingdom pKingdom) => (int)Sum(pKingdom, Fx.Governance);

        static int MeritLimit(Kingdom pKingdom) => On && Policies.Get(Policies.Office).Tier(pKingdom) > 0 ? MeritGovernance : 0;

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

        static int VassalOpinion(Kingdom pLord) => (int)Sum(pLord, Fx.VassalFavor);

        public static int IntegrationDrift(Kingdom pLord) => (int)Sum(pLord, Fx.Integration);

        public static float IndependenceFactor(Kingdom pLord) => pLord != null && Has(pLord, Local, L, 3) ? 0.5f : 1f;

        public static float ForeignPenaltyFactor(City pCity) => On && CityOn(pCity, Local, L, 1) ? 0.5f : 1f;

        public static bool BlocksAssimilation(City pCity) => On && CityOn(pCity, Local, L, 1);

        // 新增档：永世分封禁止收归直辖、分封概率翻倍；疆土一体禁止分封、收归直辖意愿翻倍
        static int TerritoryTier(Kingdom pKingdom) => On ? Policies.Get(Policies.Territory).Tier(pKingdom) : 0;
        public static bool ForbidsGrant(Kingdom pKingdom) => TerritoryTier(pKingdom) > 0;
        public static bool ForbidsDirectRule(Kingdom pKingdom) => TerritoryTier(pKingdom) < 0;
        public static float GrantFactor(Kingdom pKingdom) => TerritoryTier(pKingdom) < 0 ? GrantBoost : 1f;
        public static float ReclaimFactor(Kingdom pKingdom) => TerritoryTier(pKingdom) > 0 ? ReclaimBoost : 1f;

        // ---- 吏治 ----

        public static float DissentFactor(Kingdom pKingdom) => Factor(pKingdom, Fx.Dissent);

        public static float RulerPenaltyFactor(Kingdom pKingdom) => Has(pKingdom, Office, R, 1) ? 0.5f : 1f;

        // 贵族共治：沿用世袭选任；文官治国：沿用唯才是举
        public static bool Hereditary(Kingdom pKingdom) => On && Policies.Get(Policies.Office).Tier(pKingdom) < 0;
        public static bool Merit(Kingdom pKingdom) => On && Policies.Get(Policies.Office).Tier(pKingdom) > 0;

        // 贵族共治：城主与君主异家族的忠诚惩罚减半
        public static float ClanPenaltyFactor(Kingdom pKingdom) => Hereditary(pKingdom) ? HereditaryClanPenalty : 1f;

        public static float SpeedFactor(Kingdom pKingdom) => Factor(pKingdom, Fx.ReformSpeed);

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
            return v + (int)Sum(pKingdom, Fx.Efficiency);
        }

        // ---- 城市忠诚 ----

        // 各城对集权方向的立场
        static readonly Dictionary<long, Dictionary<City, float>> _clanStance = WorldCache.Map<long, Dictionary<City, float>>();

        internal static void ForgetStances(long pKingdom) => _clanStance.Remove(pKingdom);

        // 立场按国家缓存，年结、等级变化与支系立场或集团归属改写时失效；密谋判定与忠诚计算共用，避免反复重算议会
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
            if (!k.IsRealm()) return 0;
            bool capital = pCity.isCapitalCity();
            float v = Sum(k, Fx.Loyalty), inherited = Sum(k, Fx.HereditaryLoyalty);
            if (inherited != 0f && Offices.Inherited(pCity)) v += inherited;
            if (capital) return (int)v;
            v += Sum(k, Fx.LoyaltyNonCapital);
            if (Policies.Get(Policies.Tax).Tier(k) < 0) v += TaxTierLoyalty;
            if (!RulingClanCity(pCity))
            {
                v += Sum(k, Fx.LoyaltyNonRuling);
                if (Merit(k)) v += MeritLoyalty;
            }
            float localClans = Sum(k, Fx.LoyaltyLocalClans);
            if (localClans != 0f && CentralStance(pCity) < 0f) v += localClans;
            return (int)v;
        }
    }
}
