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
        public static readonly Fx TreasuryIncome = new Fx("vd_rf_e_treasury_income");
        public static readonly Fx LoyaltyNonCapital = new Fx("vd_rf_e_loyalty_noncapital");
        public static readonly Fx Tribute = new Fx("vd_rf_e_tribute");
        public static readonly Fx WorksCost = new Fx("vd_rf_e_works_cost");
        public static readonly Fx GuardDamage = new Fx("vd_rf_e_guard_damage");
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
        // 不计入超辖损耗的治理上限
        public static readonly Fx FreeGovernance = new Fx("vd_rf_e_governance");
        public static readonly Fx GuardRate = new Fx("vd_rf_e_guard_rate");
        public static readonly Fx Grant = new Fx("vd_rf_e_grant");
        public static readonly Fx Reclaim = new Fx("vd_rf_e_reclaim");
        public static readonly Fx ClanPenalty = new Fx("vd_rf_e_clan_penalty");
        public static readonly Fx Decay = new Fx("vd_rf_e_decay");
        public static readonly Fx DecayToScar = new Fx("vd_rf_e_decay_to_scar");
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
        // 卡片所属领域，决定图标与对应的统治者能力；可与所在线的领域不同
        public int domain;
        public string id;
        public readonly List<ReformEffect> effects = new List<ReformEffect>();
        // 取舍标签：+ 为利、- 为弊，其后为箭头方向（^ 升、v 降）与标签键
        public string[] tags;

        public string Name => id;
        public string Desc => id + "_desc";
    }

    public class ReformBranch
    {
        public int dom, side, quad;
        public readonly ReformLevel[] levels = new ReformLevel[3];
        // 整条线推满后与第 3 级一同生效的奖励
        public string rewardKey;
        public ReformEffect reward;
    }

    public static partial class Reforms
    {
        public const int Finance = 0, Army = 1, Local = 2, Office = 3;
        public const int L = 0, R = 1;
        public const int DomainCount = 4;
        public const string Icon = "ui/Icons/vd_gov_wreath";

        public static readonly string[] DomainKeys = { "vd_rf_dom_finance", "vd_rf_dom_army", "vd_rf_dom_local", "vd_rf_dom_office" };
        public static readonly string[] DomainIcons = { "ui/Icons/iconMoney", "ui/Icons/iconArmy", "ui/Icons/iconVillages", "ui/Icons/iconLeaders" };

        // 八条线沿用（领域，支）编号存档；横轴（激进 / 保守）与纵轴（集权 / 分权）划出四个象限，每象限两条线
        public static readonly ReformBranch[,] Branches = new ReformBranch[DomainCount, 2];

        public const int QuadCount = 4;
        // 象限按界面排布：左上激进集权、右上保守集权、左下激进分权、右下保守分权
        public static readonly (int dom, int side)[][] Quads =
        {
            new[] { (Finance, R), (Office, R) },
            new[] { (Army, R), (Local, R) },
            new[] { (Finance, L), (Army, L) },
            new[] { (Local, L), (Office, L) }
        };

        public static bool RadicalQuad(int pQuad) => pQuad % 2 == 0;
        public static bool CentralQuad(int pQuad) => pQuad < 2;
        // 革除积弊不属于任何象限，返回 −1
        public static int QuadOf(int pDom, int pSide) => pDom == Relief ? -1 : Branches[pDom, pSide].quad;
        public static int DomainOf(int pDom, int pSide, int pLv) => Level(pDom, pSide, pLv).domain;

        // 行政效率梯度按线计：财政、地方、吏治三线集权支每级 +1 / +1 / +2，分权支取负；军制两线不参与
        public static readonly int[] Gradient = { 1, 1, 2 };
        public static bool HasGradient(int pDom) => pDom != Army && pDom != Relief;
        public static int GradientOf(int pDom, int pSide, int pLv) => HasGradient(pDom) ? (pSide == R ? 1 : -1) * Gradient[pLv - 1] : 0;

        static ReformLevel Lv(int pDom, int pSide, int pLv, string[] pTags, params ReformEffect[] pEffects)
        {
            var level = new ReformLevel { dom = pDom, side = pSide, lv = pLv, domain = pDom, id = "vd_rf_" + pDom + "_" + pSide + "_" + pLv, tags = pTags };
            level.effects.AddRange(pEffects);
            return level;
        }

        static ReformLevel As(int pDomain, ReformLevel pLevel)
        {
            pLevel.domain = pDomain;
            return pLevel;
        }

        static void Branch(int pDom, int pSide, ReformEffect pReward, ReformLevel a, ReformLevel b, ReformLevel c)
        {
            var br = new ReformBranch { dom = pDom, side = pSide, rewardKey = "vd_rf_reward_" + pDom + "_" + pSide, reward = pReward };
            br.levels[0] = a;
            br.levels[1] = b;
            br.levels[2] = c;
            Branches[pDom, pSide] = br;
        }

        static ReformEffect N(Fx pFx, float pValue = 0f, string pUnit = "") => new ReformEffect(pFx, pValue, pUnit);

        // 改革数值的唯一来源，界面说明与实际效果均取自此表；生效条件见 Reforms.Effects.cs。
        // 数值为 0 的效果由代码中的规则实现
        static void Define()
        {
            // 激进集权
            Branch(Finance, R, N(Fx.Tribute, 15, "%"),
                Lv(Finance, R, 1, new[] { "+^vd_rf_tag_tax", "-vvd_rf_tag_loyalty" }, N(Fx.CityIncome, 10, "%"), N(Fx.Loyalty, -15)),
                Lv(Finance, R, 2, new[] { "+^vd_rf_tag_treasury" }, N(Fx.TreasuryIncome, 10, "%")),
                Lv(Finance, R, 3, new[] { "+^vd_rf_tag_treasury", "-vvd_rf_tag_loyalty" }, N(Fx.TreasuryIncome, 15, "%"), N(Fx.LoyaltyNonCapital, -25)));
            Branch(Office, R, N(Fx.FreeGovernance, 2),
                Lv(Office, R, 1, new[] { "+^vd_rf_tag_mandate", "-vvd_rf_tag_loyalty" }, N(Fx.RulerMandate), N(Fx.LoyaltyLocalClans, -15)),
                Lv(Office, R, 2, new[] { "+^vd_rf_tag_reform", "-vvd_rf_tag_loyalty" }, N(Fx.ReformSpeed, 20, "%"), N(Fx.Loyalty, -15)),
                Lv(Office, R, 3, new[] { "+^vd_rf_tag_efficiency", "-vvd_rf_tag_loyalty" }, N(Fx.Efficiency, 3), N(Fx.LoyaltyNonRuling, -25)));
            // 保守集权
            Branch(Army, R, N(Fx.GuardRate, 25, "%"),
                Lv(Army, R, 1, new[] { "+^vd_rf_tag_guard" }, N(Fx.GuardDamage, 5, "%")),
                Lv(Army, R, 2, new[] { "+^vd_rf_tag_guard" }, N(Fx.GuardDamage, 5, "%")),
                Lv(Army, R, 3, new[] { "+^vd_rf_tag_quota", "-vvd_rf_tag_loyalty" }, N(Fx.GuardQuota, 10, "%"), N(Fx.Loyalty, -15)));
            Branch(Local, R, N(Fx.Reclaim, 100, "%"),
                Lv(Local, R, 1, new[] { "+^vd_rf_tag_governance", "-vvd_rf_tag_favor" }, N(Fx.Governance, 2), N(Fx.Overreach, -OverreachCost), N(Fx.VassalFavor, -5)),
                Lv(Local, R, 2, new[] { "+^vd_rf_tag_governance" }, N(Fx.Governance, 3), N(Fx.Overreach, -OverreachCost)),
                Lv(Local, R, 3, new[] { "+^vd_rf_tag_governance", "-vvd_rf_tag_favor" }, N(Fx.Governance, 3), N(Fx.Integration, 1), N(Fx.Overreach, -OverreachCost), N(Fx.VassalFavor, -10)));
            // 激进分权
            Branch(Finance, L, N(Fx.CityIncome, 10, "%"),
                Lv(Finance, L, 1, new[] { "+^vd_rf_tag_loyalty", "-vvd_rf_tag_tribute" }, N(Fx.Loyalty, 15), N(Fx.Tribute, -5, "%")),
                As(Local, Lv(Finance, L, 2, new[] { "+^vd_rf_tag_settle", "+vvd_rf_tag_cost" }, N(Fx.HarshLand), N(Fx.WorksCost, -15, "%"))),
                Lv(Finance, L, 3, new[] { "+^vd_rf_tag_loyalty" }, N(Fx.Loyalty, 25)));
            Branch(Army, L, N(Fx.LocalDamage, 10, "%"),
                As(Local, Lv(Army, L, 1, new[] { "+^vd_rf_tag_loyalty", "-vvd_rf_tag_assimilation" }, N(Fx.ForeignPenalty), N(Fx.NoAssimilation))),
                Lv(Army, L, 2, new[] { "+^vd_rf_tag_quota" }, N(Fx.LocalQuota, 15, "%")),
                Lv(Army, L, 3, new[] { "+^vd_rf_tag_garrison", "-vvd_rf_tag_guard" }, N(Fx.LocalDamage, 10, "%"), N(Fx.GuardDamage, -5, "%")));
            // 保守分权
            Branch(Local, L, N(Fx.Grant, 100, "%"),
                As(Army, Lv(Local, L, 1, new[] { "+^vd_rf_tag_garrison" }, N(Fx.LocalDamage, 10, "%"))),
                Lv(Local, L, 2, new[] { "+^vd_rf_tag_favor" }, N(Fx.VassalFavor, 15)),
                Lv(Local, L, 3, new[] { "+vvd_rf_tag_independence" }, N(Fx.Independence)));
            Branch(Office, L, N(Fx.ClanPenalty),
                Lv(Office, L, 1, new[] { "+^vd_rf_tag_loyalty" }, N(Fx.Dissent, -25, "%")),
                Lv(Office, L, 2, new[] { "+^vd_rf_tag_loyalty" }, N(Fx.HereditaryLoyalty, 15)),
                Lv(Office, L, 3, new[] { "+^vd_rf_tag_loyalty" }, N(Fx.LoyaltyNonRuling, 25)));
            for (int q = 0; q < QuadCount; q++)
                foreach (var (dom, side) in Quads[q]) Branches[dom, side].quad = q;
            IndexEffects();
        }

        static void IndexEffects()
        {
            var map = new Dictionary<Fx, List<(int, int, int, float)>>();
            foreach (ReformBranch branch in Branches)
            {
                foreach (ReformLevel level in branch.levels)
                    foreach (ReformEffect e in level.effects) Add(e, level.lv);
                Add(branch.reward, branch.levels.Length);

                void Add(ReformEffect pEffect, int pLv)
                {
                    if (!map.TryGetValue(pEffect.fx, out var list)) map[pEffect.fx] = list = new List<(int, int, int, float)>();
                    list.Add((branch.dom, branch.side, pLv, pEffect.value));
                }
            }
            foreach (var pair in map) pair.Key.sources = pair.Value.ToArray();
        }

        public static ReformLevel Level(int pDom, int pSide, int pLv) => pDom == Relief ? _relief : Branches[pDom, pSide].levels[pLv - 1];
    }
}
