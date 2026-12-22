namespace DiplomacyOverhaul
{
    // 百分比按 0–100 整数存储，通过 Knob.Share 获取 0–1 比例
    public static partial class Tune
    {
        const string Pct = "vd_unit_pct", Cities = "vd_unit_cities", Times = "vd_unit_times", Years = "vd_unit_years",
            Months = "vd_unit_months", Men = "vd_unit_men", Pay = "vd_unit_pay", Tiles = "vd_unit_tiles",
            Buildings = "vd_unit_buildings";

        public static readonly Toggle Feudal = Legacy(Settings.GroupVassal, "vd_feudal_enabled");
        public static readonly Toggle RebelGrant = T("vd_tg_rebel_grant");
        public static readonly Toggle ConquestGrant = T("vd_tg_conquest_grant");
        public static readonly Toggle Appanage = T("vd_tg_appanage");
        public static readonly Toggle Tribute = T("vd_tg_tribute");
        public static readonly Toggle Independence = T("vd_tg_independence");
        public static readonly Toggle Province = T("vd_tg_province");
        public static readonly Knob ProvinceAt = K("vd_t_province_at", 90, 50, 100, 5);
        public static readonly Knob VassalMaxCities = K("vd_t_vassal_max_cities", 3, 1, 10, 1, Cities);
        public static readonly Knob ConquestGrantChance = K("vd_t_conquest_grant", 75, 0, 100, 5, Pct);
        public static readonly Knob TributeRatio = K("vd_t_tribute_ratio", 3, 1, 10, 0.5f, Times);
        public static readonly Knob MinJoinChance = K("vd_t_min_join", 30, 0, 100, 5, Pct);

        public static readonly Toggle Peace = Legacy(Settings.GroupPeace, "vd_peace_enabled");
        public static readonly Toggle Cession = T("vd_tg_cession");
        public static readonly Toggle Submission = T("vd_tg_submission");
        public static readonly Knob PeaceMinYears = K("vd_t_peace_min_years", 3, 0, 20, 1, Years);
        public static readonly Knob TierReparations = K("vd_t_tier_reparations", 20, 0, 100, 5);
        public static readonly Knob TierCession = K("vd_t_tier_cession", 50, 0, 100, 5);
        public static readonly Knob TierSubmission = K("vd_t_tier_submission", 80, 0, 100, 5);
        public static readonly Knob ReparationRate = K("vd_t_reparation_rate", 20, 0, 80, 5, Pct);

        public static readonly Toggle Parliament = Legacy(Settings.GroupParliament, Settings.KeyParliament);
        public static readonly Toggle AiDraft = T("vd_tg_ai_draft");
        public static readonly Toggle Dissent = T("vd_tg_dissent");
        public static readonly Toggle Assimilation = T("vd_tg_assimilation");
        public static readonly Toggle Blocs = T("vd_tg_blocs");
        public static readonly Knob ParlMin = K("vd_t_parl_min", 4, 1, 20, 1, Years);
        public static readonly Knob ParlMax = K("vd_t_parl_max", 6, 1, 20, 1, Years);
        public static readonly Knob FormThreshold = K("vd_t_form_threshold", 75, 50, 100, 5, Pct);
        public static readonly Knob[] TaxRates = { K("vd_t_tax_0", 25, 0, 100, 5, Pct), K("vd_t_tax_1", 50, 0, 100, 5, Pct), K("vd_t_tax_2", 75, 0, 100, 5, Pct) };
        public static readonly Knob[] VassalTaxRates =
        {
            K("vd_t_vtax_0", 0, 0, 100, 5, Pct), K("vd_t_vtax_1", 25, 0, 100, 5, Pct),
            K("vd_t_vtax_2", 50, 0, 100, 5, Pct), K("vd_t_vtax_3", 75, 0, 100, 5, Pct)
        };
        public static readonly Knob[] GuardRates =
        {
            K("vd_t_army_0", 0, 0, 100, 5, Pct), K("vd_t_army_1", 25, 0, 100, 5, Pct),
            K("vd_t_army_2", 50, 0, 100, 5, Pct), K("vd_t_army_3", 75, 0, 100, 5, Pct)
        };

        public static readonly Toggle Reform = T("vd_tg_reform");
        public static readonly Toggle AiReform = T("vd_tg_ai_reform");
        public static readonly Knob ReformCityYears = K("vd_t_reform_city_years", 5, 1, 20, 1, Years);
        public static readonly Knob ReformFund = K("vd_t_reform_fund", 20, 0, 60, 5, Pct);

        public static readonly Toggle Cycle = Legacy(Settings.GroupCycle, "vd_cycle_enabled");
        public static readonly Toggle CycleDamage = T("vd_tg_cycle_damage");
        public static readonly Toggle RiseClans = T("vd_tg_rise_clans");
        public static readonly Toggle RiseCities = T("vd_tg_rise_cities");
        public static readonly Toggle RiseVassals = T("vd_tg_rise_vassals");
        public static readonly Knob EmpireCities = K("vd_t_empire_cities", 6, 3, 20, 1, Cities);
        public static readonly Knob PrimeAt = K("vd_t_prime_at", 70, 50, 100, 1);
        public static readonly Knob DeclineBelow = K("vd_t_decline_below", 50, 20, 80, 1);
        public static readonly Knob RebellionBelow = K("vd_t_rebellion_below", 20, 0, 50, 1);
        public static readonly Knob WarWon = K("vd_t_war_won", 5, 0, 30, 1, "", true);
        public static readonly Knob WarLost = K("vd_t_war_lost", -10, -30, 0, 1, "", true);
        public static readonly Knob CapitalLost = K("vd_t_capital_lost", -15, -50, 0, 1, "", true);

        public static readonly Toggle GovAuto = Legacy(Settings.GroupGovernment, "vd_gov_auto_enabled");
        public static readonly Toggle NewRepublic = T("vd_tg_new_republic");
        public static readonly Toggle ExtinctRepublic = T("vd_tg_extinct_republic");
        public static readonly Toggle Coup = T("vd_tg_coup");
        public static readonly Toggle Inherit = T("vd_tg_inherit");
        public static readonly Knob TermYears = K("vd_t_term_years", 12, 2, 40, 1, Years);
        public static readonly Knob CoupChance = K("vd_t_coup_chance", 10, 0, 50, 1, Pct);

        public static readonly Toggle Mutiny = T("vd_tg_mutiny");
        public static readonly Toggle Regency = T("vd_tg_regency");
        public static readonly Toggle Coronation = T("vd_tg_coronation");
        public static readonly Toggle Vacancy = T("vd_tg_vacancy");
        public static readonly Toggle Strife = T("vd_tg_strife");
        public static readonly Knob MutinyMonths = K("vd_t_mutiny_months", 4, 1, 24, 1, Months);
        public static readonly Knob RegencyYears = K("vd_t_regency_years", 6, 1, 30, 1, Years);
        public static readonly Knob CoronationYears = K("vd_t_coronation_years", 6, 1, 30, 1, Years);
        public static readonly Knob VacancyYears = K("vd_t_vacancy_years", 6, 1, 30, 1, Years);
        public static readonly Knob StrifeYears = K("vd_t_strife_years", 9, 1, 30, 1, Years);

        public static readonly Toggle Military = Legacy(Settings.GroupMilitary, Settings.KeyMilitary);
        public static readonly Toggle Armory = T("vd_tg_armory");
        public static readonly Toggle BoxCommand = T("vd_tg_box_command");
        public static readonly Toggle Transport = T("vd_tg_transport");
        public static readonly Knob GroupCap = K("vd_t_group_cap", 100, 20, 300, 10, Men);
        public static readonly Knob BrokenShare = K("vd_t_broken_share", 50, 10, 90, 5, Pct);
        public static readonly Knob Overwhelm = K("vd_t_overwhelm", 5, 2, 20, 1, Times);
        public static readonly Knob[] WeaponDamage =
        {
            K("vd_t_arms_0", 10, 0, 200, 5, Pct, true), K("vd_t_arms_1", 20, 0, 200, 5, Pct, true),
            K("vd_t_arms_2", 35, 0, 200, 5, Pct, true), K("vd_t_arms_3", 50, 0, 200, 5, Pct, true),
            K("vd_t_arms_4", 65, 0, 200, 5, Pct, true), K("vd_t_arms_5", 80, 0, 200, 5, Pct, true)
        };

        public static readonly Toggle BuildingBoost = Legacy(Settings.GroupEconomy, Settings.KeyBuildings);
        public static readonly Toggle Works = T("vd_tg_works");
        public static readonly Toggle Arrears = T("vd_tg_arrears");
        public static readonly Knob PayPerWarrior = K("vd_t_pay", 0.5f, 0.1f, 3, 0.1f, Pay);
        public static readonly Knob KingShare = K("vd_t_king_share", 20, 0, 80, 5, Pct);
        public static readonly Knob ReserveYears = K("vd_t_reserve_years", 2, 0, 6, 0.5f, Years);
        public static readonly Knob MarketShare = K("vd_t_market", 50, 0, 200, 5, Pct, true);
        public static readonly Knob TempleLoyalty = K("vd_t_temple", 10, 0, 50, 1, "", true);
        public static readonly Knob BarracksArmy = K("vd_t_barracks", 10, 0, 50, 5, Pct, true);
        public static readonly Knob MaxPerType = K("vd_t_max_per_type", 2, 0, 5, 1, Buildings);
        public static readonly Knob WorksPerYear = K("vd_t_works_per_year", 3, 1, 10, 1, Buildings);

        public static readonly Toggle GovName = Legacy(Settings.GroupGovernment, "vd_gov_name_enabled");
        public static readonly Toggle PolicyLog = Legacy(Settings.GroupParliament, "vd_policy_log_enabled");
        public static readonly Toggle Borders = Legacy(Settings.GroupDisplay, "vd_borders_enabled");
        public static readonly Toggle SiegeLine = T("vd_tg_siege_line");
        public static readonly Toggle FrontLine = T("vd_tg_front_line");
        public static readonly Toggle ProvinceLine = T("vd_tg_province_line");
        public static readonly Toggle Flip = T("vd_tg_flip");
        public static readonly Toggle MapLabels = T("vd_tg_map_labels");
        public static readonly Knob Warp = K("vd_t_warp", 3, 0, 3.3f, 0.1f, Tiles);
        public static readonly Knob LabelSplit = K("vd_t_label_split", 8, 0, 20, 0.5f, Pct);

        public static readonly Toggle Perf = Legacy(Settings.GroupPerf, "vd_perf_enabled");
        public static readonly Toggle Throttle = T("vd_tg_throttle");
        public static readonly Toggle HistoryCap = T("vd_tg_history_cap");
    }

    public static class Panel
    {
        // 选项：名称 + 可选开关 + 可选数值；数值归属某开关时与开关同处一格
        public sealed class Item
        {
            public string name;
            public Toggle toggle;
            public Knob knob;
        }

        // 无名称的块为散列选项；有名称的块为功能框，标题栏可带开关，关闭时框内选项灰显
        public sealed class Block
        {
            public string name;
            public Toggle toggle;
            public int columns;
            public Item[] items;
        }

        public sealed class Page
        {
            public string id, icon;
            public Toggle master;
            public Block[] blocks;
        }

        public sealed class Section
        {
            public string name, icon;
            public Page[] pages;
        }

        static Item S(Toggle pToggle, Knob pKnob = null) => new Item { name = pToggle.id, toggle = pToggle, knob = pKnob };
        static Item N(Knob pKnob, string pName = null) => new Item { name = pName ?? pKnob.id, knob = pKnob };

        static Item[] Tiers(string pPrefix, Knob[] pKnobs)
        {
            var items = new Item[pKnobs.Length];
            for (int i = 0; i < items.Length; i++) items[i] = N(pKnobs[i], pPrefix + i);
            return items;
        }

        static Block Grid(params Item[] pItems) => new Block { columns = 2, items = pItems };
        static Block Card(string pName, int pColumns, params Item[] pItems) => new Block { name = pName, columns = pColumns, items = pItems };
        static Block Card(Toggle pToggle, int pColumns, params Item[] pItems) =>
            new Block { name = pToggle.id, toggle = pToggle, columns = pColumns, items = pItems };

        const string IconDiplomacy = "ui/Icons/iconDiplomacy", IconCrown = "ui/Icons/iconCrown", IconWar = "ui/Icons/iconWar",
            IconMoney = "ui/Icons/iconMoney", IconKingdom = "ui/Icons/iconKingdom", IconClock = "ui/Icons/iconClock";

        public static readonly Section[] Sections =
        {
            new Section { name = "vd_settings_diplomacy", icon = IconDiplomacy, pages = new[]
            {
                new Page { id = "vd_page_vassal", icon = IconDiplomacy, master = Tune.Feudal, blocks = new[]
                {
                    Grid(S(Tune.Province, Tune.ProvinceAt), S(Tune.Tribute, Tune.TributeRatio), S(Tune.ConquestGrant, Tune.ConquestGrantChance),
                        S(Tune.RebelGrant), S(Tune.Appanage), S(Tune.Independence), N(Tune.VassalMaxCities), N(Tune.MinJoinChance))
                } },
                new Page { id = "vd_page_peace", icon = IconDiplomacy, master = Tune.Peace, blocks = new[]
                {
                    Grid(N(Tune.PeaceMinYears)),
                    Card("vd_set_treaty", 2, N(Tune.TierReparations), N(Tune.ReparationRate), S(Tune.Cession, Tune.TierCession), S(Tune.Submission, Tune.TierSubmission))
                } }
            } },
            new Section { name = "vd_settings_domestic", icon = IconCrown, pages = new[]
            {
                new Page { id = "vd_page_parliament", icon = IconCrown, master = Tune.Parliament, blocks = new[]
                {
                    Grid(S(Tune.AiDraft), S(Tune.Blocs), S(Tune.Dissent), S(Tune.Assimilation), N(Tune.ParlMin), N(Tune.ParlMax), N(Tune.FormThreshold)),
                    Card("vd_pol_tax", 4, Tiers("vd_pol_tax_", Tune.TaxRates)),
                    Card("vd_pol_vassal_tax", 4, Tiers("vd_pol_vassal_tax_", Tune.VassalTaxRates)),
                    Card("vd_pol_army", 4, Tiers("vd_pol_army_", Tune.GuardRates))
                } },
                new Page { id = "vd_page_reform", icon = IconCrown, master = Tune.Reform, blocks = new[]
                {
                    Grid(S(Tune.AiReform), N(Tune.ReformCityYears), N(Tune.ReformFund))
                } },
                new Page { id = "vd_page_cycle", icon = IconCrown, master = Tune.Cycle, blocks = new[]
                {
                    Grid(N(Tune.EmpireCities), S(Tune.CycleDamage)),
                    Card("vd_set_mandate", 3, N(Tune.PrimeAt), N(Tune.DeclineBelow), N(Tune.RebellionBelow), N(Tune.WarWon), N(Tune.WarLost), N(Tune.CapitalLost)),
                    Card("vd_set_rebellion", 3, S(Tune.RiseClans), S(Tune.RiseCities), S(Tune.RiseVassals))
                } },
                new Page { id = "vd_page_government", icon = IconCrown, blocks = new[]
                {
                    Grid(S(Tune.GovAuto), S(Tune.NewRepublic), S(Tune.ExtinctRepublic), S(Tune.Inherit), S(Tune.Coup, Tune.CoupChance), N(Tune.TermYears))
                } },
                new Page { id = "vd_page_situations", icon = IconCrown, blocks = new[]
                {
                    Grid(S(Tune.Mutiny, Tune.MutinyMonths), S(Tune.Regency, Tune.RegencyYears), S(Tune.Coronation, Tune.CoronationYears),
                        S(Tune.Vacancy, Tune.VacancyYears), S(Tune.Strife, Tune.StrifeYears))
                } }
            } },
            new Section { name = "vd_settings_military_economy", icon = IconWar, pages = new[]
            {
                new Page { id = "vd_page_army", icon = IconWar, master = Tune.Military, blocks = new[]
                {
                    Grid(S(Tune.BoxCommand), S(Tune.Transport), N(Tune.GroupCap), N(Tune.BrokenShare), N(Tune.Overwhelm)),
                    Card(Tune.Armory, 3, Tiers("vd_arms_tier_", Tune.WeaponDamage))
                } },
                new Page { id = "vd_page_economy", icon = IconMoney, blocks = new[]
                {
                    Grid(N(Tune.PayPerWarrior), N(Tune.KingShare), N(Tune.ReserveYears), S(Tune.Arrears)),
                    Card(Tune.BuildingBoost, 3, N(Tune.MarketShare), N(Tune.TempleLoyalty), N(Tune.BarracksArmy), S(Tune.Works), N(Tune.MaxPerType), N(Tune.WorksPerYear))
                } }
            } },
            new Section { name = "vd_settings_display_perf", icon = IconKingdom, pages = new[]
            {
                new Page { id = "vd_page_display", icon = IconKingdom, blocks = new[]
                {
                    Card(Tune.Borders, 2, S(Tune.SiegeLine), S(Tune.FrontLine), S(Tune.ProvinceLine), S(Tune.Flip), N(Tune.Warp)),
                    Grid(S(Tune.MapLabels, Tune.LabelSplit), S(Tune.GovName), S(Tune.PolicyLog))
                } },
                new Page { id = "vd_page_perf", icon = IconClock, master = Tune.Perf, blocks = new[]
                {
                    Grid(S(Tune.Throttle), S(Tune.HistoryCap))
                } }
            } }
        };
    }
}
