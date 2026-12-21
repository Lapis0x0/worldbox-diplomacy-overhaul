using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    // 一项效果：标签键、数值（0 表示纯文字效果）、单位；city 为只在推满该级的城生效
    public class ReformEffect
    {
        public string key;
        public float value;
        public string unit;
        public bool city;

        public ReformEffect(string pKey, float pValue = 0f, string pUnit = "", bool pCity = false)
        {
            key = pKey;
            value = pValue;
            unit = pUnit;
            city = pCity;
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

        static ReformEffect C(string pKey, float pValue = 0f, string pUnit = "") => new ReformEffect(pKey, pValue, pUnit, true);
        static ReformEffect N(string pKey, float pValue = 0f, string pUnit = "") => new ReformEffect(pKey, pValue, pUnit);

        // 数值与 .plans/reform.md「改革内容」一致；效果的实际接入见 Reforms.Effects.cs
        static void Define()
        {
            Branch(Finance, R, Policies.Tax, 4,
                Lv(Finance, R, 1, new[] { "+^vd_rf_tag_tax", "-vvd_rf_tag_loyalty" }, C("vd_rf_e_city_income", 10, "%"), C("vd_rf_e_loyalty", -15)),
                Lv(Finance, R, 2, new[] { "+vvd_rf_tag_waste" }, N("vd_rf_e_tax_waste", -50, "%")),
                Lv(Finance, R, 3, new[] { "+^vd_rf_tag_treasury", "-vvd_rf_tag_loyalty" }, N("vd_rf_e_treasury_income", 10, "%"), N("vd_rf_e_loyalty_noncapital", -25)));
            Branch(Finance, L, Policies.Tax, 3,
                Lv(Finance, L, 1, new[] { "+^vd_rf_tag_loyalty", "-vvd_rf_tag_tribute" }, C("vd_rf_e_loyalty", 15), C("vd_rf_e_tribute", -5, "%")),
                Lv(Finance, L, 2, new[] { "+vvd_rf_tag_cost" }, N("vd_rf_e_works_cost", -15, "%")),
                Lv(Finance, L, 3, new[] { "+^vd_rf_tag_loyalty" }, C("vd_rf_e_loyalty", 25)));
            Branch(Army, R, Policies.Army, 5,
                Lv(Army, R, 1, new[] { "+^vd_rf_tag_guard" }, N("vd_rf_e_guard_damage", 5, "%")),
                Lv(Army, R, 2, new[] { "+vvd_rf_tag_arms" }, N("vd_rf_e_arms_cost", -15, "%")),
                Lv(Army, R, 3, new[] { "+^vd_rf_tag_quota", "-vvd_rf_tag_loyalty" }, C("vd_rf_e_guard_quota", 10, "%"), C("vd_rf_e_loyalty", -15)));
            Branch(Army, L, Policies.Army, 4,
                Lv(Army, L, 1, new[] { "+^vd_rf_tag_quota" }, C("vd_rf_e_local_quota", 15, "%")),
                Lv(Army, L, 2, new[] { "+^vd_rf_tag_garrison" }, C("vd_rf_e_local_damage", 10, "%")),
                Lv(Army, L, 3, new[] { "+^vd_rf_tag_garrison", "-vvd_rf_tag_guard" }, N("vd_rf_e_local_damage", 10, "%"), N("vd_rf_e_guard_damage", -5, "%")));
            Branch(Local, R, Policies.Territory, 4,
                Lv(Local, R, 1, new[] { "+^vd_rf_tag_governance", "-vvd_rf_tag_favor" }, N("vd_rf_e_governance", 2), N("vd_rf_e_vassal_favor", -5)),
                Lv(Local, R, 2, new[] { "+^vd_rf_tag_loyalty" }, C("vd_rf_e_loyalty", 15)),
                Lv(Local, R, 3, new[] { "+^vd_rf_tag_integration", "-vvd_rf_tag_favor" }, N("vd_rf_e_integration", 1), N("vd_rf_e_vassal_favor", -10)));
            Branch(Local, L, Policies.Territory, 3,
                Lv(Local, L, 1, new[] { "+^vd_rf_tag_loyalty", "-vvd_rf_tag_assimilation" }, C("vd_rf_e_foreign_penalty"), C("vd_rf_e_no_assimilation")),
                Lv(Local, L, 2, new[] { "+^vd_rf_tag_favor" }, N("vd_rf_e_vassal_favor", 15)),
                Lv(Local, L, 3, new[] { "+vvd_rf_tag_independence" }, N("vd_rf_e_independence")));
            Branch(Office, L, Policies.Office, 3,
                Lv(Office, L, 1, new[] { "+^vd_rf_tag_loyalty" }, N("vd_rf_e_dissent", -25, "%")),
                Lv(Office, L, 2, new[] { "+^vd_rf_tag_loyalty" }, C("vd_rf_e_hereditary_loyalty", 15)),
                Lv(Office, L, 3, new[] { "+^vd_rf_tag_loyalty", "-vvd_rf_tag_reform" }, N("vd_rf_e_loyalty_nonruling", 25), N("vd_rf_e_reform_speed", -15, "%")));
            Branch(Office, R, Policies.Office, 4,
                Lv(Office, R, 1, new[] { "+^vd_rf_tag_mandate", "-vvd_rf_tag_loyalty" }, N("vd_rf_e_ruler_mandate"), N("vd_rf_e_loyalty_local_clans", -15)),
                Lv(Office, R, 2, new[] { "+^vd_rf_tag_reform", "-vvd_rf_tag_loyalty" }, C("vd_rf_e_reform_speed", 20, "%"), C("vd_rf_e_loyalty", -15)),
                Lv(Office, R, 3, new[] { "+^vd_rf_tag_efficiency", "-vvd_rf_tag_loyalty" }, N("vd_rf_e_efficiency", 3), N("vd_rf_e_loyalty_nonruling", -25)));
        }

        public static ReformLevel Level(int pDom, int pSide, int pLv) => Branches[pDom, pSide].levels[pLv - 1];
    }
}
