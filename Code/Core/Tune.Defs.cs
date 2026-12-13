namespace DiplomacyOverhaul
{
    // 设置面板的全部开关和数值。名字的语言 key 就是 id，说明是 id + " Description"；单位是 vd_unit_* 的 key。
    // 百分比按显示的数存（75 表示 75%），代码里用 Share 取 0–1 的比例
    public static partial class Tune
    {
        const string Pct = "vd_unit_pct", Cities = "vd_unit_cities", Times = "vd_unit_times", Years = "vd_unit_years",
            Months = "vd_unit_months", Men = "vd_unit_men", Pay = "vd_unit_pay", Tiles = "vd_unit_tiles", Seconds = "vd_unit_seconds",
            Buildings = "vd_unit_buildings";

        // ---------- 附庸 ----------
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

        // ---------- 和谈 ----------
        public static readonly Toggle Peace = Legacy(Settings.GroupPeace, "vd_peace_enabled");
        public static readonly Toggle Cession = T("vd_tg_cession");
        public static readonly Toggle Submission = T("vd_tg_submission");
        public static readonly Knob PeaceMinYears = K("vd_t_peace_min_years", 3, 0, 20, 1, Years);
        public static readonly Knob TierReparations = K("vd_t_tier_reparations", 20, 0, 100, 5);
        public static readonly Knob TierCession = K("vd_t_tier_cession", 50, 0, 100, 5);
        public static readonly Knob TierSubmission = K("vd_t_tier_submission", 80, 0, 100, 5);
        public static readonly Knob ReparationRate = K("vd_t_reparation_rate", 20, 0, 80, 5, Pct);

        // ---------- 议会与政策 ----------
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

        // ---------- 王朝周期 ----------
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

        // ---------- 政体 ----------
        public static readonly Toggle GovAuto = Legacy(Settings.GroupGovernment, "vd_gov_auto_enabled");
        public static readonly Toggle NewRepublic = T("vd_tg_new_republic");
        public static readonly Toggle ExtinctRepublic = T("vd_tg_extinct_republic");
        public static readonly Toggle Coup = T("vd_tg_coup");
        public static readonly Toggle Inherit = T("vd_tg_inherit");
        public static readonly Knob TermYears = K("vd_t_term_years", 12, 2, 40, 1, Years);
        public static readonly Knob CoupChance = K("vd_t_coup_chance", 10, 0, 50, 1, Pct);

        // ---------- 局势 ----------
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

        // ---------- 军队 ----------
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

        // ---------- 国库与营建 ----------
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

        // ---------- 显示 ----------
        public static readonly Toggle GovName = Legacy(Settings.GroupGovernment, "vd_gov_name_enabled");
        public static readonly Toggle RulerTitles = T("vd_tg_ruler_titles");
        public static readonly Toggle PolicyLog = Legacy(Settings.GroupParliament, "vd_policy_log_enabled");
        public static readonly Toggle Borders = Legacy(Settings.GroupDisplay, "vd_borders_enabled");
        public static readonly Toggle MapLabels = T("vd_tg_map_labels");
        public static readonly Toggle LabelTiers = T("vd_tg_label_tiers");
        public static readonly Toggle Flip = T("vd_tg_flip");
        public static readonly Toggle SiegeLine = T("vd_tg_siege_line");
        public static readonly Toggle ProvinceLine = T("vd_tg_province_line");
        public static readonly Toggle FrontLine = T("vd_tg_front_line");
        public static readonly Toggle FillHoles = T("vd_tg_fill_holes");
        public static readonly Knob Warp = K("vd_t_warp", 3, 0, 3.3f, 0.1f, Tiles);
        public static readonly Knob FlipSeconds = K("vd_t_flip_seconds", 0.32f, 0.1f, 1.5f, 0.02f, Seconds);
        public static readonly Knob LabelSplit = K("vd_t_label_split", 8, 3, 20, 0.5f, Pct);

        // ---------- 性能 ----------
        public static readonly Toggle Perf = Legacy(Settings.GroupPerf, "vd_perf_enabled");
        public static readonly Toggle Throttle = T("vd_tg_throttle");
        public static readonly Toggle HistoryCap = T("vd_tg_history_cap");
    }

    // 设置窗口的排法：左栏分区和页，每页一个总开关（可无）、若干子开关和几组数值
    public static class Panel
    {
        public sealed class Row
        {
            public string name;
            public bool desc;
            public Knob[] knobs;
            public string[] labels;   // 分档数值每一档的标签 key
        }

        public sealed class Group
        {
            public string name;
            public Row[] rows;
        }

        public sealed class Page
        {
            public string id, icon;
            public Toggle master;
            public Toggle[] switches;
            public Group[] groups;
        }

        public sealed class Section
        {
            public string name, icon;
            public Page[] pages;
        }

        static Row R(Knob pKnob, bool pDesc = false) => new Row { name = pKnob.id, desc = pDesc, knobs = new[] { pKnob } };
        static Row R(string pName, bool pDesc, Knob[] pKnobs, params string[] pLabels) =>
            new Row { name = pName, desc = pDesc, knobs = pKnobs, labels = pLabels };
        static Group G(string pName, params Row[] pRows) => new Group { name = pName, rows = pRows };

        const string IconDiplomacy = "ui/Icons/iconDiplomacy", IconCrown = "ui/Icons/iconCrown", IconWar = "ui/Icons/iconWar",
            IconMoney = "ui/Icons/iconMoney", IconKingdom = "ui/Icons/iconKingdom", IconClock = "ui/Icons/iconClock";

        public static readonly Section[] Sections =
        {
            new Section { name = "vd_settings_diplomacy", icon = IconDiplomacy, pages = new[]
            {
                new Page { id = "vd_page_vassal", icon = IconDiplomacy, master = Tune.Feudal,
                    switches = new[] { Tune.RebelGrant, Tune.ConquestGrant, Tune.Appanage, Tune.Tribute, Tune.Independence, Tune.Province },
                    groups = new[]
                    {
                        G("vd_page_vassal", R(Tune.ProvinceAt, true), R(Tune.VassalMaxCities, true), R(Tune.ConquestGrantChance),
                            R(Tune.TributeRatio, true), R(Tune.MinJoinChance, true))
                    } },
                new Page { id = "vd_page_peace", icon = IconDiplomacy, master = Tune.Peace,
                    switches = new[] { Tune.Cession, Tune.Submission },
                    groups = new[]
                    {
                        G("vd_page_peace", R(Tune.PeaceMinYears, true),
                            R("vd_t_peace_tiers", true, new[] { Tune.TierReparations, Tune.TierCession, Tune.TierSubmission },
                                "vd_peace_tier_reparations", "vd_peace_tier_cession", "vd_peace_tier_submission"),
                            R(Tune.ReparationRate, true))
                    } }
            } },
            new Section { name = "vd_settings_domestic", icon = IconCrown, pages = new[]
            {
                new Page { id = "vd_page_parliament", icon = IconCrown, master = Tune.Parliament,
                    switches = new[] { Tune.AiDraft, Tune.Dissent, Tune.Assimilation, Tune.Blocs },
                    groups = new[]
                    {
                        G("vd_group_parl_session", R("vd_t_parl_interval", true, new[] { Tune.ParlMin, Tune.ParlMax }, "vd_label_min", "vd_label_max"),
                            R(Tune.FormThreshold, true)),
                        G("vd_group_parl_policies",
                            R("vd_pol_tax", true, Tune.TaxRates, "vd_pol_tax_0", "vd_pol_tax_1", "vd_pol_tax_2"),
                            R("vd_pol_vassal_tax", true, Tune.VassalTaxRates, "vd_pol_vassal_tax_0", "vd_pol_vassal_tax_1", "vd_pol_vassal_tax_2", "vd_pol_vassal_tax_3"),
                            R("vd_pol_army", true, Tune.GuardRates, "vd_pol_army_0", "vd_pol_army_1", "vd_pol_army_2", "vd_pol_army_3"))
                    } },
                new Page { id = "vd_page_cycle", icon = IconCrown, master = Tune.Cycle,
                    switches = new[] { Tune.CycleDamage, Tune.RiseClans, Tune.RiseCities, Tune.RiseVassals },
                    groups = new[]
                    {
                        G("vd_group_cycle_marks", R(Tune.EmpireCities, true), R(Tune.PrimeAt), R(Tune.DeclineBelow), R(Tune.RebellionBelow)),
                        G("vd_group_cycle_war", R(Tune.WarWon), R(Tune.WarLost), R(Tune.CapitalLost))
                    } },
                new Page { id = "vd_page_government", icon = IconCrown,
                    switches = new[] { Tune.GovAuto, Tune.NewRepublic, Tune.ExtinctRepublic, Tune.Coup, Tune.Inherit },
                    groups = new[] { G("vd_page_government", R(Tune.TermYears), R(Tune.CoupChance, true)) } },
                new Page { id = "vd_page_situations", icon = IconCrown,
                    switches = new[] { Tune.Mutiny, Tune.Regency, Tune.Coronation, Tune.Vacancy, Tune.Strife },
                    groups = new[]
                    {
                        G("vd_group_sit_time", R(Tune.MutinyMonths), R(Tune.RegencyYears), R(Tune.CoronationYears), R(Tune.VacancyYears), R(Tune.StrifeYears))
                    } }
            } },
            new Section { name = "vd_settings_military_economy", icon = IconWar, pages = new[]
            {
                new Page { id = "vd_page_army", icon = IconWar, master = Tune.Military,
                    switches = new[] { Tune.Armory, Tune.BoxCommand, Tune.Transport },
                    groups = new[]
                    {
                        G("vd_page_army", R(Tune.GroupCap), R(Tune.BrokenShare, true), R(Tune.Overwhelm, true)),
                        G("vd_group_armory", R("vd_t_weapon_damage", false, Tune.WeaponDamage,
                            "vd_arms_tier_0", "vd_arms_tier_1", "vd_arms_tier_2", "vd_arms_tier_3", "vd_arms_tier_4", "vd_arms_tier_5"))
                    } },
                new Page { id = "vd_page_economy", icon = IconMoney,
                    switches = new[] { Tune.BuildingBoost, Tune.Works, Tune.Arrears },
                    groups = new[]
                    {
                        G("vd_group_treasury", R(Tune.PayPerWarrior, true), R(Tune.KingShare, true), R(Tune.ReserveYears, true)),
                        G("vd_group_buildings", R(Tune.MarketShare), R(Tune.TempleLoyalty), R(Tune.BarracksArmy), R(Tune.MaxPerType, true), R(Tune.WorksPerYear))
                    } }
            } },
            new Section { name = "vd_settings_display_perf", icon = IconKingdom, pages = new[]
            {
                new Page { id = "vd_page_display", icon = IconKingdom,
                    switches = new[] { Tune.GovName, Tune.RulerTitles, Tune.PolicyLog, Tune.Borders, Tune.MapLabels, Tune.LabelTiers, Tune.Flip, Tune.SiegeLine, Tune.ProvinceLine, Tune.FrontLine, Tune.FillHoles },
                    groups = new[] { G("vd_group_borders", R(Tune.Warp, true), R(Tune.FlipSeconds), R(Tune.LabelSplit, true)) } },
                new Page { id = "vd_page_perf", icon = IconClock, master = Tune.Perf,
                    switches = new[] { Tune.Throttle, Tune.HistoryCap },
                    groups = new Group[0] }
            } }
        };
    }
}
