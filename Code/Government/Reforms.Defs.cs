using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    // 效果种类：以实例作键，写错即无法编译。sources 为授予该效果的各级改革，由 Reforms.Define 填充
    public sealed class Fx
    {
        public readonly string key;
        internal (int dom, int side, int lv, float value)[] sources = System.Array.Empty<(int, int, int, float)>();

        Fx(string pKey) => key = pKey;

        public static readonly Fx CityIncome = new Fx("vd_rf_e_city_income");
        public static readonly Fx Loyalty = new Fx("vd_rf_e_loyalty");
        public static readonly Fx TaxWaste = new Fx("vd_rf_e_tax_waste");
        public static readonly Fx TreasuryIncome = new Fx("vd_rf_e_treasury_income");
        public static readonly Fx LoyaltyNonCapital = new Fx("vd_rf_e_loyalty_noncapital");
        public static readonly Fx Tribute = new Fx("vd_rf_e_tribute");
        public static readonly Fx WorksCost = new Fx("vd_rf_e_works_cost");
        public static readonly Fx GuardDamage = new Fx("vd_rf_e_guard_damage");
        public static readonly Fx ArmsCost = new Fx("vd_rf_e_arms_cost");
        public static readonly Fx GuardQuota = new Fx("vd_rf_e_guard_quota");
        public static readonly Fx LocalQuota = new Fx("vd_rf_e_local_quota");
        public static readonly Fx LocalDamage = new Fx("vd_rf_e_local_damage");
        public static readonly Fx Governance = new Fx("vd_rf_e_governance");
        public static readonly Fx Overreach = new Fx("vd_rf_e_overreach");
        public static readonly Fx VassalFavor = new Fx("vd_rf_e_vassal_favor");
        public static readonly Fx HarshLand = new Fx("vd_rf_e_harsh_land");
        public static readonly Fx Integration = new Fx("vd_rf_e_integration");
        public static readonly Fx ForeignPenalty = new Fx("vd_rf_e_foreign_penalty");
        public static readonly Fx NoAssimilation = new Fx("vd_rf_e_no_assimilation");
        public static readonly Fx Independence = new Fx("vd_rf_e_independence");
        public static readonly Fx Dissent = new Fx("vd_rf_e_dissent");
        public static readonly Fx HereditaryLoyalty = new Fx("vd_rf_e_hereditary_loyalty");
        public static readonly Fx LoyaltyNonRuling = new Fx("vd_rf_e_loyalty_nonruling");
        public static readonly Fx ReformSpeed = new Fx("vd_rf_e_reform_speed");
        public static readonly Fx RulerMandate = new Fx("vd_rf_e_ruler_mandate");
        public static readonly Fx LoyaltyLocalClans = new Fx("vd_rf_e_loyalty_local_clans");
        public static readonly Fx Efficiency = new Fx("vd_rf_e_efficiency");
    }

    // 一项效果：种类、数值（0 表示纯文字效果）、单位
    public class ReformEffect
    {
        public readonly Fx fx;
        public readonly float value;
        public readonly string unit;

        public string key => fx.key;

        public ReformEffect(Fx pFx, float pValue = 0f, string pUnit = "")
        {
            fx = pFx;
            value = pValue;
            unit = pUnit;
        }
    }

    public class ReformLevel
    {
        public int dom, side, lv;
        public string id;
        public readonly List<ReformEffect> effects = new List<ReformEffect>();
        // 取舍标签：+ 为利、- 为弊，其后为箭头方向（^ 升、v 降）与标签键
        public string[] tags;

        public string Name => id;
        public string Desc => id + "_desc";
    }

    public class ReformBranch
    {
        public int dom, side;
        public readonly ReformLevel[] levels = new ReformLevel[3];
        // 第 3 级解锁的新增政策档：政策 id 与存储值
        public string policy;
        public int tierOption;
        public string tierKey;
    }

    public static partial class Reforms
    {
        public const int Finance = 0, Army = 1, Local = 2, Office = 3;
        public const int L = 0, R = 1;
        public const int DomainCount = 4;
        public const string Icon = "ui/Icons/vd_gov_wreath";

        public static readonly string[] DomainKeys = { "vd_rf_dom_finance", "vd_rf_dom_army", "vd_rf_dom_local", "vd_rf_dom_office" };
        public static readonly string[] DomainIcons = { "ui/Icons/iconMoney", "ui/Icons/iconArmy", "ui/Icons/iconVillages", "ui/Icons/iconLeaders" };
        public static readonly string[] SideKeys = { "vd_rf_side_local", "vd_rf_side_central" };

        public static readonly ReformBranch[,] Branches = new ReformBranch[DomainCount, 2];

        // 行政效率梯度：财政、地方、吏治三个领域，集权支每级 +1 / +1 / +2，分权支取负；军制不参与
        public static readonly int[] Gradient = { 1, 1, 2 };
        public static bool HasGradient(int pDom) => pDom != Army;
        public static int GradientOf(int pDom, int pSide, int pLv) => HasGradient(pDom) ? (pSide == R ? 1 : -1) * Gradient[pLv - 1] : 0;

        static ReformLevel Lv(int pDom, int pSide, int pLv, string[] pTags, params ReformEffect[] pEffects)
        {
            var level = new ReformLevel { dom = pDom, side = pSide, lv = pLv, id = "vd_rf_" + pDom + "_" + pSide + "_" + pLv, tags = pTags };
            level.effects.AddRange(pEffects);
            return level;
        }

        static void Branch(int pDom, int pSide, string pPolicy, int pTier, ReformLevel a, ReformLevel b, ReformLevel c)
        {
            var br = new ReformBranch { dom = pDom, side = pSide, policy = pPolicy, tierOption = pTier };
            br.levels[0] = a;
            br.levels[1] = b;
            br.levels[2] = c;
            br.tierKey = pPolicy + "_" + pTier;
            Branches[pDom, pSide] = br;
        }

        static ReformEffect N(Fx pFx, float pValue = 0f, string pUnit = "") => new ReformEffect(pFx, pValue, pUnit);

        // 改革数值的唯一来源，界面说明与实际效果均取自此表；生效条件见 Reforms.Effects.cs。
        // 数值为 0 的效果由代码中的规则实现
        static void Define()
        {
            Branch(Finance, R, Policies.Tax, 4,
                Lv(Finance, R, 1, new[] { "+^vd_rf_tag_tax", "-vvd_rf_tag_loyalty" }, N(Fx.CityIncome, 10, "%"), N(Fx.Loyalty, -15)),
                Lv(Finance, R, 2, new[] { "+vvd_rf_tag_waste" }, N(Fx.TaxWaste, -50, "%")),
                Lv(Finance, R, 3, new[] { "+^vd_rf_tag_treasury", "-vvd_rf_tag_loyalty" }, N(Fx.TreasuryIncome, 10, "%"), N(Fx.LoyaltyNonCapital, -25)));
            Branch(Finance, L, Policies.Tax, 3,
                Lv(Finance, L, 1, new[] { "+^vd_rf_tag_loyalty", "-vvd_rf_tag_tribute" }, N(Fx.Loyalty, 15), N(Fx.Tribute, -5, "%")),
                Lv(Finance, L, 2, new[] { "+vvd_rf_tag_cost" }, N(Fx.WorksCost, -15, "%")),
                Lv(Finance, L, 3, new[] { "+^vd_rf_tag_loyalty" }, N(Fx.Loyalty, 25)));
            Branch(Army, R, Policies.Army, 5,
                Lv(Army, R, 1, new[] { "+^vd_rf_tag_guard" }, N(Fx.GuardDamage, 5, "%")),
                Lv(Army, R, 2, new[] { "+vvd_rf_tag_arms" }, N(Fx.ArmsCost, -15, "%")),
                Lv(Army, R, 3, new[] { "+^vd_rf_tag_quota", "-vvd_rf_tag_loyalty" }, N(Fx.GuardQuota, 10, "%"), N(Fx.Loyalty, -15)));
            Branch(Army, L, Policies.Army, 4,
                Lv(Army, L, 1, new[] { "+^vd_rf_tag_quota" }, N(Fx.LocalQuota, 15, "%")),
                Lv(Army, L, 2, new[] { "+^vd_rf_tag_garrison" }, N(Fx.LocalDamage, 10, "%")),
                Lv(Army, L, 3, new[] { "+^vd_rf_tag_garrison", "-vvd_rf_tag_guard" }, N(Fx.LocalDamage, 10, "%"), N(Fx.GuardDamage, -5, "%")));
            Branch(Local, R, Policies.Territory, 4,
                Lv(Local, R, 1, new[] { "+^vd_rf_tag_governance", "-vvd_rf_tag_favor" }, N(Fx.Governance, 2), N(Fx.Overreach, -OverreachCost), N(Fx.VassalFavor, -5)),
                Lv(Local, R, 2, new[] { "+^vd_rf_tag_settle", "+^vd_rf_tag_governance" }, N(Fx.HarshLand), N(Fx.Governance, 3), N(Fx.Overreach, -OverreachCost)),
                Lv(Local, R, 3, new[] { "+^vd_rf_tag_governance", "-vvd_rf_tag_favor" }, N(Fx.Governance, 3), N(Fx.Integration, 1), N(Fx.Overreach, -OverreachCost), N(Fx.VassalFavor, -10)));
            Branch(Local, L, Policies.Territory, 3,
                Lv(Local, L, 1, new[] { "+^vd_rf_tag_loyalty", "-vvd_rf_tag_assimilation" }, N(Fx.ForeignPenalty), N(Fx.NoAssimilation)),
                Lv(Local, L, 2, new[] { "+^vd_rf_tag_favor" }, N(Fx.VassalFavor, 15)),
                Lv(Local, L, 3, new[] { "+vvd_rf_tag_independence" }, N(Fx.Independence)));
            Branch(Office, L, Policies.Office, 3,
                Lv(Office, L, 1, new[] { "+^vd_rf_tag_loyalty" }, N(Fx.Dissent, -25, "%")),
                Lv(Office, L, 2, new[] { "+^vd_rf_tag_loyalty" }, N(Fx.HereditaryLoyalty, 15)),
                Lv(Office, L, 3, new[] { "+^vd_rf_tag_loyalty", "-vvd_rf_tag_reform" }, N(Fx.LoyaltyNonRuling, 25), N(Fx.ReformSpeed, -15, "%")));
            Branch(Office, R, Policies.Office, 4,
                Lv(Office, R, 1, new[] { "+^vd_rf_tag_mandate", "-vvd_rf_tag_loyalty" }, N(Fx.RulerMandate), N(Fx.LoyaltyLocalClans, -15)),
                Lv(Office, R, 2, new[] { "+^vd_rf_tag_reform", "-vvd_rf_tag_loyalty" }, N(Fx.ReformSpeed, 20, "%"), N(Fx.Loyalty, -15)),
                Lv(Office, R, 3, new[] { "+^vd_rf_tag_efficiency", "-vvd_rf_tag_loyalty" }, N(Fx.Efficiency, 3), N(Fx.LoyaltyNonRuling, -25)));
            IndexEffects();
        }

        static void IndexEffects()
        {
            var map = new Dictionary<Fx, List<(int, int, int, float)>>();
            foreach (ReformBranch branch in Branches)
                foreach (ReformLevel level in branch.levels)
                    foreach (ReformEffect e in level.effects)
                    {
                        if (!map.TryGetValue(e.fx, out var list)) map[e.fx] = list = new List<(int, int, int, float)>();
                        list.Add((level.dom, level.side, level.lv, e.value));
                    }
            foreach (var pair in map) pair.Key.sources = pair.Value.ToArray();
        }

        public static ReformLevel Level(int pDom, int pSide, int pLv) => Branches[pDom, pSide].levels[pLv - 1];
    }
}
