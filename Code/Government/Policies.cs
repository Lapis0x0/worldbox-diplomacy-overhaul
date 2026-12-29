using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DiplomacyOverhaul
{
    public enum PolicyAxis
    {
        Radical,
        Central
    }

    public enum PolicyTab
    {
        Domestic,
        Military,
        Diplomacy
    }

    public class Policy : Issue
    {
        public string id;
        public PolicyTab tab;
        public string icon;
        public float threshold = 0.5f;
        public Func<Kingdom, bool> shown = _ => true;
        public Func<Kingdom, bool> proposable;
        public Func<Kingdom, int> read;
        public Action<Kingdom, int> write;
        public bool crown;

        // 改革新增档：lo 存为 count（保守/分权端外侧），hi 存为 count + 1（激进/集权端外侧）
        public bool lo, hi;

        public bool IsTier(int pOption) => lo && pOption == count || hi && pOption == count + 1;

        // 原始档位，含新增档；议会与界面使用
        public int Raw(Kingdom pKingdom)
        {
            if (read != null) return read(pKingdom);
            if (!Settings.ParliamentEnabled) return Policies.Default;
            pKingdom.data.get(id, out int value, -1);
            if (value >= 0 && value < count) return value;
            // 改革关闭期间新增档按相邻端档处理，存储值保留
            if (IsTier(value)) return Reforms.On ? value : value == count ? 0 : count - 1;
            return Policies.Default;
        }

        // 新增档按相邻端档返回，现有效果不受影响；新增档自身的效果经 Tier 判定
        public int Get(Kingdom pKingdom)
        {
            int v = Raw(pKingdom);
            return lo && v == count ? 0 : hi && v == count + 1 ? count - 1 : v;
        }

        public int Tier(Kingdom pKingdom)
        {
            if (!lo && !hi) return 0;
            int v = Raw(pKingdom);
            return lo && v == count ? -1 : hi && v == count + 1 ? 1 : 0;
        }

        public bool TierOpen(Kingdom pKingdom, int pOption) => IsTier(pOption) && Reforms.TierOpen(pKingdom, this, pOption == count ? Reforms.L : Reforms.R);

        public bool OptionOpen(Kingdom pKingdom, int pOption) => pOption >= 0 && pOption < count || TierOpen(pKingdom, pOption);

        // 含新增档的存储值上界（不含），供热路径按下标遍历而不分配列表
        public int Span => hi ? count + 2 : lo ? count + 1 : count;

        // 按政治轴从左到右排列的可见档位：已解锁的新增档，以及现行所处的新增档
        public bool Unlocked(Kingdom pKingdom, int pOption) => !IsTier(pOption) || Raw(pKingdom) == pOption || TierOpen(pKingdom, pOption);

        // 界面所列档位，自保守/分权端至激进/集权端；改革开启时含未解锁的新增档
        public List<int> Choices(Kingdom pKingdom)
        {
            var list = new List<int>(count + 2);
            bool all = Reforms.On;
            if (lo && (all || Unlocked(pKingdom, count))) list.Add(count);
            for (int o = 0; o < count; o++) list.Add(o);
            if (hi && (all || Unlocked(pKingdom, count + 1))) list.Add(count + 1);
            return list;
        }

        public void Set(Kingdom pKingdom, int pOption)
        {
            if (id == Policies.Tax && Raw(pKingdom) != pOption) Ledger.Log(pKingdom, "vd_ledger_tax", OptionKey(pOption));
            if (write != null) write(pKingdom, pOption);
            else pKingdom.data.set(id, pOption);
            if (id == Policies.Navy)
                foreach (Actor a in pKingdom.units) a.setStatsDirty();
            // 兵制新增档改变禁军与地方军伤害
            else if (id == Policies.Army) Reforms.RefreshDamage(pKingdom);
        }

        public bool CanPropose(Kingdom pKingdom) => shown(pKingdom) && !Parliament.Dissolved(pKingdom) && (proposable == null || proposable(pKingdom));

        public string OptionKey(int pOption) => id + "_" + pOption;

        public string OptionName(Kingdom pKingdom, int pOption)
        {
            string key = OptionKey(pOption);
            if (Government.IsRepublic(pKingdom) && LocalizedTextManager.stringExists(key + "_republic")) key += "_republic";
            return key;
        }
    }

    public static class Policies
    {
        public const int Default = 1;

        public const string Tax = "vd_pol_tax";
        public const string Territory = "vd_pol_territory";
        public const string Form = "vd_pol_form";
        public const string Office = "vd_pol_office";
        public const string Customs = "vd_pol_customs";
        public const string Migration = "vd_pol_migration";
        public const string Army = "vd_pol_army";
        public const string Navy = "vd_pol_navy";
        public const string Arms = "vd_pol_arms";
        public const string War = "vd_pol_war";
        public const string Vassals = "vd_pol_vassals";
        public const string Overlord = "vd_pol_overlord";
        public const string VassalTax = "vd_pol_vassal_tax";

        public const int TaxFarming = 0, TaxShared = 1, TaxCentral = 2;
        public const int Feudal = 0, LimitedFeudal = 1, DirectRule = 2;
        public const int Hereditary = 0, RoyalFirst = 1, Merit = 2;
        public const int LocalCustoms = 0, NaturalCourse = 1, Uniformity = 2;
        public const int RebuildProvinces = 0, FreeMovement = 1, GrowCapital = 2;
        public const int LandPower = 0, BalancedForces = 1, SeaPower = 2;
        public const int Pacifism = 0, Balance = 1, Expansion = 2;
        public const int Autonomy = 0, Contract = 1, Assimilation = 2;
        public const int SeekAutonomy = 0, Obligation = 1, Loyal = 2;
        public const int PrivateArmies = 0, LimitedLevy = 1, BalancedLevy = 2, CentralLegions = 3;
        public const int SelfArmed = 0, Replacement = 1, RegularBudget = 2, ArmsFirst = 3;
        public const int NoTribute = 0, CustomaryTribute = 1, HeavyTribute = 2, RuinousTribute = 3;

        const float CrownLean = 0.3f;
        const float PersonalityLean = 0.3f;
        const float HoldThrone = 10f;
        const float BecomeRoyal = 0.4f;
        const float TakeTurns = 0.2f;
        const float OfficeLocal = 0.2f;
        const float OfficeRuler = 0.3f;
        const float OfficePromoted = 0.3f;
        const float TerritoryFar = 0.3f;
        const float TerritoryCadet = 0.2f;
        const float TerritoryRoyal = 0.1f;
        const float CustomsForeign = 1f;
        const float CustomsUnify = 0.5f;
        const float NavyCoast = 1.2f;
        const float WorksNeed = 1f;
        const float ArmsFront = 0.6f;
        const float VassalsMild = 0.2f;

        const string TributeLow = "tax_rate_tribute_low";
        const string TributeHigh = "tax_rate_tribute_high";
        const string TributeGroup = "tribute";
        const string KeyTributeRestored = "vd_tribute_restored";
        // 新增档：特许制上缴 10%，专营制上缴 90%
        static float TributeRate(int pOption) => pOption == 3 ? 0.1f : pOption == 4 ? 0.9f : Tune.TaxRates[pOption].Share;

        public static readonly List<Policy> All = new List<Policy>();
        static readonly Dictionary<string, Policy> _byId = new Dictionary<string, Policy>();

        public static Policy Get(string pId) => _byId.TryGetValue(pId, out Policy p) ? p : null;

        public static int Value(Kingdom pKingdom, string pId) => Get(pId).Get(pKingdom);

        static Actor V(ParliamentClan pc) => pc.voice;
        static bool Is(ParliamentClan pc, string pPersonality) => Parliament.Personality(pc.voice) == pPersonality;
        static float Crown(ParliamentClan pc) => pc.Local ? -CrownLean : CrownLean;

        public static void Init()
        {
            All.Clear();
            _byId.Clear();
            Tune.FormThreshold.changed = () =>
            {
                Policy form = Get(Form);
                if (form != null) form.threshold = Tune.FormThreshold.Share;
            };
            Add(new Policy
            {
                id = Form, tab = PolicyTab.Domestic, axis = PolicyAxis.Radical, count = 2, icon = "ui/Icons/iconKings",
                threshold = Tune.FormThreshold.Share,
                proposable = k => !Integration.IsProvince(k) && !Situations.IsActive(k, Vacancy.Def),
                read = k => (int)Government.Form(k),
                write = (k, v) => Regime.Reform(k, (GovForm)v),
                lean = (k, pc) =>
                {
                    if (Government.IsRepublic(k)) return pc.ruling ? -BecomeRoyal : 0f;
                    return pc.ruling || pc.cadet ? -HoldThrone : TakeTurns;
                }
            });
            Add(new Policy
            {
                id = Office, tab = PolicyTab.Domestic, axis = PolicyAxis.Radical, icon = "ui/Icons/iconLeaders", lo = true, hi = true,
                lean = (k, pc) => (pc.Local ? -OfficeLocal : OfficeRuler) + OfficePromoted * pc.promoted
            });
            Add(new Policy
            {
                id = Territory, tab = PolicyTab.Domestic, axis = PolicyAxis.Central, icon = "ui/Icons/iconVillages", lo = true, hi = true,
                shown = k => !DiplomacyOverhaul.Vassals.IsVassal(k),
                lean = (k, pc) => (Is(pc, "administrator") ? PersonalityLean : 0f) - TerritoryFar * pc.far
                    - (pc.cadet ? TerritoryCadet : 0f) - (pc.ruling && !Government.IsRepublic(k) ? TerritoryRoyal : 0f)
            });
            Add(new Policy
            {
                id = Tax, tab = PolicyTab.Domestic, axis = PolicyAxis.Central, icon = "ui/Icons/iconMoney", crown = true, lo = true, hi = true,
                lean = (k, pc) => (Is(pc, "administrator") ? PersonalityLean : 0f) + Crown(pc)
            });
            Add(new Policy
            {
                id = Arms, tab = PolicyTab.Domestic, axis = PolicyAxis.Radical, count = 4, icon = "ui/Icons/iconReforge", load = 0.5f,
                shown = _ => Military.On,
                lean = (k, pc) => (Is(pc, "militarist") ? PersonalityLean : 0f) + Crown(pc)
                    - WorksNeed * Works.NeedGap(k, pc) + ArmsFront * Works.FrontShare(k, pc)
            });
            Add(new Policy
            {
                id = Customs, tab = PolicyTab.Domestic, axis = PolicyAxis.Central, icon = "ui/Icons/iconCulture",
                lean = (k, pc) => -CustomsForeign * pc.foreign + (pc.ruling ? CustomsUnify * Parliament.KingdomForeign(k) : 0f)
            });
            Add(new Policy
            {
                id = Migration, tab = PolicyTab.Domestic, axis = PolicyAxis.Central, icon = "ui/Icons/iconHoused",
                shown = k => k.countCities() > 1,
                lean = (k, pc) => Crown(pc) + DiplomacyOverhaul.Migration.Lean(k, pc)
            });
            Add(new Policy
            {
                id = Army, tab = PolicyTab.Military, axis = PolicyAxis.Central, count = 4, icon = "ui/Icons/iconArmy", crown = true, lo = true, hi = true,
                shown = _ => Military.On,
                lean = (k, pc) => (Is(pc, "militarist") ? PersonalityLean : 0f) + Crown(pc)
            });
            Add(new Policy
            {
                id = Navy, tab = PolicyTab.Military, axis = PolicyAxis.Radical, icon = "ui/Icons/iconBoat", load = 0f,
                shown = _ => Military.On,
                lean = (k, pc) => NavyCoast * (pc.coast - 0.5f)
            });
            Add(new Policy
            {
                id = War, tab = PolicyTab.Diplomacy, axis = PolicyAxis.Radical, icon = "ui/Icons/iconWar", load = 0.5f,
                shown = k => !DiplomacyOverhaul.Vassals.IsVassal(k),
                lean = (k, pc) =>
                {
                    float v = 0f;
                    string personality = Parliament.Personality(pc.voice);
                    if (personality == "militarist") v += PersonalityLean;
                    else if (personality == "diplomat") v -= PersonalityLean;
                    if (Parliament.Has(V(pc), "hotheaded") || Parliament.Has(V(pc), "bloodlust")) v += PersonalityLean;
                    if (Parliament.Has(V(pc), "peaceful") || Parliament.Has(V(pc), "pacifist")) v -= PersonalityLean;
                    return v;
                }
            });
            Add(new Policy
            {
                id = Vassals, tab = PolicyTab.Diplomacy, axis = PolicyAxis.Central, icon = "ui/Icons/iconKingdomList",
                shown = k => DiplomacyOverhaul.Vassals.GetVassals(k).Count > 0,
                lean = (k, pc) => Parliament.Has(V(pc), "honest") || Parliament.Has(V(pc), "peaceful") || Parliament.Has(V(pc), "pacifist") ? -VassalsMild : 0f
            });
            Add(new Policy
            {
                id = VassalTax, tab = PolicyTab.Diplomacy, axis = PolicyAxis.Central, count = 4, icon = "ui/Icons/iconMoney", load = 0.5f,
                shown = k => DiplomacyOverhaul.Vassals.GetVassals(k).Count > 0,
                lean = (k, pc) => Get(VassalTax).Center(Treasury.TributeBest(k, pc.voice))
            });
            Add(new Policy
            {
                id = Overlord, tab = PolicyTab.Diplomacy, axis = PolicyAxis.Central, icon = "ui/Icons/iconKingdom",
                shown = k => DiplomacyOverhaul.Vassals.IsVassal(k)
            });
            ShowTributeTraits(!Settings.ParliamentEnabled);
        }

        static void Add(Policy pPolicy)
        {
            All.Add(pPolicy);
            _byId[pPolicy.id] = pPolicy;
        }

        // 议会启用时仅从 list 移除原版贡赋特质以在编辑器隐藏，保留 dict 引用供物种默认特质与旧存档查表转换
        public static void ShowTributeTraits(bool pShow)
        {
            foreach (string id in new[] { TributeLow, TributeHigh })
            {
                KingdomTrait t = AssetManager.kingdoms_traits.get(id);
                if (t == null) continue;
                AssetManager.kingdoms_traits.list.Remove(t);
                if (pShow) AssetManager.kingdoms_traits.list.Add(t);
            }
            KingdomTraitGroupAsset group = AssetManager.kingdoms_traits_groups.get(TributeGroup);
            if (group == null) return;
            AssetManager.kingdoms_traits_groups.list.Remove(group);
            if (pShow) AssetManager.kingdoms_traits_groups.list.Add(group);
        }

        public static void RestoreTribute(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyTributeRestored, out bool done, false);
            if (done) return;
            pKingdom.data.get(Tax, out int value, -1);
            // 新增档按相邻端档换成原版贡赋特质；重新开启议会时取回的是端档
            value = EndOf(Tax, value);
            if (value == TaxFarming) pKingdom.addTrait(TributeLow, true);
            else if (value == TaxCentral) pKingdom.addTrait(TributeHigh, true);
            pKingdom.data.set(KeyTributeRestored, true);
        }

        static void TakeBackTribute(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyTributeRestored, out bool done, false);
            if (!done) return;
            int value = pKingdom.hasTrait(TributeLow) ? TaxFarming : pKingdom.hasTrait(TributeHigh) ? TaxCentral : TaxShared;
            pKingdom.data.set(Tax, value);
            pKingdom.data.removeBool(KeyTributeRestored);
        }

        // 将原版物种默认（如精灵低贡物、羊族高贡物）及旧存档残留的贡赋特质转换为税收政策初始值
        public static void ConvertTribute(Kingdom pKingdom)
        {
            TakeBackTribute(pKingdom);
            foreach (KingdomTrait t in new List<KingdomTrait>(pKingdom.getTraits()))
            {
                if (t.id != TributeLow && t.id != TributeHigh) continue;
                pKingdom.data.get(Tax, out int current, -1);
                if (current < 0) pKingdom.data.set(Tax, t.id == TributeLow ? TaxFarming : TaxCentral);
                pKingdom.removeTrait(t);
            }
        }

        // 新增档对应的端档（非新增档原样返回）
        static int EndOf(string pPolicy, int pValue)
        {
            Policy p = Get(pPolicy);
            return p.lo && pValue == p.count ? 0 : p.hi && pValue == p.count + 1 ? p.count - 1 : pValue;
        }

        public static float TributeRate(Kingdom pKingdom)
        {
            pKingdom.data.get(Tax, out int value, -1);
            if (Get(Tax).IsTier(value)) return TributeRate(Settings.ParliamentEnabled ? value : EndOf(Tax, value));
            if (value < 0)
            {
                if (pKingdom.hasTrait(TributeLow)) return TributeRate(TaxFarming);
                if (pKingdom.hasTrait(TributeHigh)) return TributeRate(TaxCentral);
                value = TaxShared;
            }
            return TributeRate(value);
        }

        static readonly float[] GrantFactors = { 1.5f, 1f, 0.5f };
        static readonly float[] AppanageFactors = { 2f, 1f, 0.5f };
        static readonly float[] ReclaimFactors = { 0.5f, 1f, 2f };

        public static float FeudalChance(Kingdom pLord) => Reforms.ForbidsGrant(pLord) ? 0f : GrantFactors[Value(pLord, Territory)] * Reforms.GrantFactor(pLord);
        public static float AppanageFactor(Kingdom pKingdom) => AppanageFactors[Value(pKingdom, Territory)] * Reforms.GrantFactor(pKingdom);
        public static float ReclaimFactor(Kingdom pKingdom) => ReclaimFactors[Value(pKingdom, Territory)] * Reforms.ReclaimFactor(pKingdom);

        static readonly float[] ForeignLoyaltyFactors = { 0.5f, 1f, 1.5f };

        public static float ForeignLoyaltyFactor(Kingdom pKingdom) => ForeignLoyaltyFactors[Value(pKingdom, Customs)];

        public const string TransportBoat = "boat_type_transport";
        static readonly int[] TransportLimit = { 1, 2, 4 };
        public static readonly int MaxTransports = 4;
        static readonly float[] LandDamageFactors = { 1.15f, 1f, 0.85f };

        public static float LandDamageFactor(Kingdom pKingdom) => Military.On ? LandDamageFactors[Value(pKingdom, Navy)] : 1f;

        public static int TransportCap(Docks pDocks)
        {
            Kingdom k = pDocks?.building?.city?.kingdom;
            if (k == null || !k.isAlive() || !Military.On) return 1;
            return TransportLimit[Value(k, Navy)];
        }

        static readonly float[] WarTimeoutFactors = { 2f, 1f, 0.5f };
        static readonly float[] WarStrengthFactors = { 0.5f, 1f, 1.25f };

        public static float WarTimeoutFactor(Kingdom pKingdom) =>
            DiplomacyOverhaul.Vassals.IsVassal(pKingdom) ? 1f : WarTimeoutFactors[Value(pKingdom, War)];

        public static float WarStrengthFactor(Kingdom pKingdom) =>
            DiplomacyOverhaul.Vassals.IsVassal(pKingdom) ? 1f : WarStrengthFactors[Value(pKingdom, War)];

        static readonly float[] VassalsDrift = { -1f, 0f, 0f };
        static readonly float[] OverlordDrift = { -1f, 0f, 1f };
        static readonly float[] IndependenceFactors = { 1.5f, 1f, 0.5f };

        public static float IntegrationDrift(Kingdom pVassal, Kingdom pLord) =>
            VassalsDrift[Value(pLord, Vassals)] + OverlordDrift[Value(pVassal, Overlord)];

        public static float IndependenceFactor(Kingdom pVassal) => IndependenceFactors[Value(pVassal, Overlord)];

        static float VassalTaxShare(int pOption) => Tune.VassalTaxRates[pOption].Share;
        static readonly int[] VassalTaxOpinions = { 20, 0, -60, -100 };

        public static float VassalTaxRate(Kingdom pLord) => Settings.ParliamentEnabled ? VassalTaxShare(Value(pLord, VassalTax)) : 0f;

        public static int VassalTaxOpinion(Kingdom pLord) => Settings.ParliamentEnabled ? VassalTaxOpinions[Value(pLord, VassalTax)] : 0;

        public static int VassalTaxOpinionOf(int pOption) => VassalTaxOpinions[pOption];

        public static List<(string key, string value)> Effects(Kingdom pKingdom, Policy pPolicy, int pOption)
        {
            var rows = new List<(string, string)>();
            bool republic = Government.IsRepublic(pKingdom);
            if (pPolicy.IsTier(pOption))
            {
                TierEffects(rows, pPolicy, pOption == pPolicy.count, republic);
                return rows;
            }
            switch (pPolicy.id)
            {
                case Tax:
                    rows.Add((republic ? "vd_eff_tribute_republic" : "vd_eff_tribute", Percent(TributeRate(pOption))));
                    break;
                case Territory:
                    if (pOption == LimitedFeudal) break;
                    rows.Add(("vd_eff_grant", Change(GrantFactors[pOption])));
                    if (!republic) rows.Add(("vd_eff_appanage", Change(AppanageFactors[pOption])));
                    rows.Add(("vd_eff_reclaim", Change(ReclaimFactors[pOption])));
                    break;
                case Customs:
                    if (pOption == NaturalCourse) break;
                    if (pOption == Uniformity) rows.Add(("vd_eff_uniformity", Percent(DiplomacyOverhaul.Assimilation.DomesticYearlyShare)));
                    rows.Add(("vd_eff_foreign_loyalty", Change(ForeignLoyaltyFactors[pOption])));
                    break;
                case Migration:
                    if (pOption == FreeMovement) break;
                    rows.Add(("vd_eff_migration_max", DiplomacyOverhaul.Migration.YearlyMax.ToString()));
                    rows.Add(("vd_eff_migration_cost", Efficiency.Price(pKingdom, DiplomacyOverhaul.Migration.Cost).ToString()));
                    break;
                case Navy:
                    rows.Add(("vd_eff_transports", TransportLimit[pOption].ToString()));
                    if (LandDamageFactors[pOption] != 1f) rows.Add(("vd_eff_land_damage", Change(LandDamageFactors[pOption])));
                    break;
                case War:
                    if (pOption == Balance) break;
                    rows.Add(("vd_eff_war_timeout", Change(WarTimeoutFactors[pOption])));
                    rows.Add(("vd_eff_war_strength", Change(WarStrengthFactors[pOption])));
                    break;
                case Vassals:
                    if (pOption == Autonomy)
                    {
                        rows.Add(("vd_eff_vassal_opinion", Signed(DiplomacyOverhaul.Assimilation.AutonomyOpinion)));
                        rows.Add(("vd_eff_vassal_integration", Signed(VassalsDrift[pOption])));
                    }
                    else if (pOption == Assimilation)
                    {
                        rows.Add(("vd_eff_assimilation", Percent(DiplomacyOverhaul.Assimilation.VassalYearlyShare)));
                        rows.Add(("vd_eff_vassal_resent", Signed(DiplomacyOverhaul.Assimilation.ResentOpinion)));
                    }
                    break;
                case Army:
                    rows.Add(("vd_eff_guard_share", Percent(Guard.RateOf(pOption))));
                    break;
                case Arms:
                    rows.Add(("vd_eff_arms_budget", Percent(Armory.BudgetRate(pOption))));
                    if (Buildings.On) rows.Add(("vd_eff_works_budget", Percent(1f - Armory.BudgetRate(pOption))));
                    break;
                case VassalTax:
                    rows.Add(("vd_eff_vassal_tax", Percent(VassalTaxShare(pOption))));
                    if (VassalTaxOpinions[pOption] != 0) rows.Add(("vd_eff_vassal_opinion", Signed(VassalTaxOpinions[pOption])));
                    break;
                case Overlord:
                    if (pOption == Obligation) break;
                    rows.Add(("vd_eff_integration", Signed(OverlordDrift[pOption])));
                    rows.Add(("vd_eff_independence", Change(IndependenceFactors[pOption])));
                    break;
            }
            return rows;
        }

        // 改革新增档的效果说明
        static void TierEffects(List<(string, string)> pRows, Policy pPolicy, bool pLo, bool pRepublic)
        {
            switch (pPolicy.id)
            {
                case Tax:
                    pRows.Add((pRepublic ? "vd_eff_tribute_republic" : "vd_eff_tribute", Percent(TributeRate(pLo ? 3 : 4))));
                    if (pLo) pRows.Add(("vd_eff_noncapital_loyalty", Signed(Reforms.TaxTierLoyalty)));
                    break;
                case Army:
                    if (pLo)
                    {
                        pRows.Add(("vd_eff_capital_guard", Percent(Reforms.CapitalGuardRate)));
                        pRows.Add(("vd_eff_local_damage", Signed(Reforms.MilitiaLocalDamage) + "%"));
                    }
                    else pRows.Add(("vd_eff_guard_share", Percent(Reforms.FullGuardRate)));
                    break;
                case Territory:
                    if (pLo)
                    {
                        pRows.Add(("vd_eff_grant", Change(GrantFactors[Feudal] * Reforms.GrantBoost)));
                        if (!pRepublic) pRows.Add(("vd_eff_appanage", Change(AppanageFactors[Feudal] * Reforms.GrantBoost)));
                        pRows.Add(("vd_eff_no_reclaim", ""));
                    }
                    else
                    {
                        pRows.Add(("vd_eff_no_grant", ""));
                        pRows.Add(("vd_eff_reclaim", Change(ReclaimFactors[DirectRule] * Reforms.ReclaimBoost)));
                    }
                    break;
                case Office:
                    if (pLo)
                    {
                        pRows.Add(("vd_eff_office_hereditary", ""));
                        pRows.Add(("vd_eff_clan_penalty", Change(Reforms.HereditaryClanPenalty)));
                    }
                    else
                    {
                        pRows.Add(("vd_eff_office_merit", ""));
                        pRows.Add(("vd_eff_governance", Signed(Reforms.MeritGovernance)));
                        pRows.Add(("vd_eff_nonruling_loyalty", Signed(Reforms.MeritLoyalty)));
                    }
                    break;
            }
        }

        static string Percent(float pValue) => UnityEngine.Mathf.RoundToInt(pValue * 100f) + "%";

        static string Signed(float pValue)
        {
            int v = UnityEngine.Mathf.RoundToInt(pValue);
            return v > 0 ? "+" + v : v.ToString();
        }

        static string Change(float pFactor) => Signed((pFactor - 1f) * 100f) + "%";
    }

    [HarmonyPatch(typeof(Kingdom), nameof(Kingdom.getTaxRateTribute))]
    static class Patch_TributeRate
    {
        static bool Prefix(Kingdom __instance, ref float __result)
        {
            if (!Settings.ParliamentEnabled || !Safety.On(Sys.Parliament)) return true;
            try
            {
                __result = Policies.TributeRate(__instance);
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Parliament, "上缴比例", e); return true; }
        }
    }

    // updateStats 在原版并行任务中执行，无法经由 Isolation 捕获，异常需在此内部隔离；
    // 仅在 isStatsDirty 为真时叠加倍率，避免非脏重入（如单位窗口读取）重复累乘
    [HarmonyPatch(typeof(Actor), "updateStats")]
    static class Patch_LandDamage
    {
        [SafeBy("只读一个字段存起来")]
        static void Prefix(Actor __instance, out bool __state) => __state = __instance.isStatsDirty();

        static void Postfix(Actor __instance, bool __state)
        {
            if (!__state) return;
            try
            {
                Kingdom k = __instance.kingdom;
                if (k == null || !k.isCiv()) return;
                float factor = __instance.asset.is_boat ? 1f : Policies.LandDamageFactor(k);
                factor *= 1f + Cycle.DamagePercent(k) / 100f;
                factor *= 1f + Situations.DamagePercent(k) / 100f;
                factor *= 1f - Treasury.Penalty(__instance);
                factor *= Armory.WeaponFactor(__instance);
                if (!__instance.asset.is_boat && __instance.isWarrior()) factor *= Reforms.UnitDamageFactor(__instance);
                if (factor != 1f) __instance.stats["damage"] *= factor;
            }
            catch (Exception e) { Isolation.Report("单位伤害倍数", e); }
        }
    }

    // 原版港口单船型上限硬编码为 1；isOverfilled 始终按最大上限判定，防止政策调低时误毁已有运输船
    [HarmonyPatch(typeof(Docks), nameof(Docks.isFull))]
    static class Patch_DocksFull
    {
        static bool Prefix(Docks __instance, string pType, ref bool __result)
        {
            if (!Safety.On(Sys.Parliament)) return true;
            try
            {
                if (pType != Policies.TransportBoat) return true;
                __result = __instance.countBoatTypes(pType) >= Policies.TransportCap(__instance);
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Parliament, "港口运输船满额", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Docks), nameof(Docks.isOverfilled))]
    static class Patch_DocksOverfilled
    {
        static bool Prefix(Docks __instance, string pType, ref bool __result)
        {
            if (!Safety.On(Sys.Parliament)) return true;
            try
            {
                if (pType != Policies.TransportBoat) return true;
                __result = __instance.countBoatTypes(pType) > Policies.MaxTransports;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Parliament, "港口运输船超额", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Docks), nameof(Docks.buildBoatFromHere))]
    static class Patch_DocksBuildBoat
    {
        static bool Prefix(Docks __instance, City pCity, ref Actor __result)
        {
            if (!Safety.On(Sys.Parliament)) return true;
            Actor boat = null;
            try
            {
                __result = null;
                ActorAsset asset = __instance.building.asset.getRandomBoatAssetToBuild(pCity);
                if (asset == null) return false;
                int limit = asset.boat_type == Policies.TransportBoat ? Policies.TransportCap(__instance) : 1;
                if (__instance.countBoatTypes(asset.boat_type) >= limit) return false;
                if (!pCity.hasEnoughResourcesFor(asset.cost)) return false;
                if (__instance.tiles_ocean.Count == 0)
                {
                    __instance.recalculateOceanTiles();
                    return false;
                }
                WorldTile tile = __instance.tiles_ocean.GetRandom();
                if (!tile.region.island.goodForDocks()) return false;
                boat = World.world.units.createNewUnit(asset.id, tile);
                if (boat == null) return false;
                __instance.addBoatToDock(boat);
                pCity.spendResourcesForBuildingAsset(asset.cost);
                __result = boat;
                return false;
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Parliament, "港口造船", e);
                // 异常回退前若船只已生成，则不再放行原版逻辑以免重复造船
                __result = boat;
                return boat == null;
            }
        }
    }
}
