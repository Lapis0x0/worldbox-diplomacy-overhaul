using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class WorldLogs
    {
        public const string Feudal = "vd_log_feudal";
        public const string Capitulated = "vd_log_capitulated";
        public const string Ceded = "vd_log_ceded";
        public const string PeaceWhite = "vd_log_peace_white";
        public const string PeaceReparations = "vd_log_peace_reparations";
        public const string PeaceCession = "vd_log_peace_cession";
        public const string Tribute = "vd_log_tribute";
        public const string Province = "vd_log_province";
        public const string ProvinceLost = "vd_log_province_lost";
        public const string HereditaryProvince = "vd_log_hereditary_province";
        public const string HereditaryLost = "vd_log_hereditary_lost";
        public const string Appanage = "vd_log_appanage";
        public const string DirectRule = "vd_log_direct_rule";
        public const string DirectRulePart = "vd_log_direct_rule_part";
        public const string Restored = "vd_log_restored";
        public const string Elected = "vd_log_elected";
        public const string Reelected = "vd_log_reelected";
        public const string Inherited = "vd_log_inherited";
        public const string InheritedEmpire = "vd_log_inherited_empire";
        public const string RepublicFounded = "vd_log_republic_founded";
        public const string Crowned = "vd_log_crowned";
        public const string Usurped = "vd_log_usurped";
        public const string Junta = "vd_log_junta";
        public const string MutinyBegan = "vd_log_mutiny_began";
        public const string MutinyUnrest = "vd_log_mutiny_unrest";
        public const string MutinyCalmed = "vd_log_mutiny_calmed";
        public const string MutinyCrushed = "vd_log_mutiny_crushed";
        public const string MutinyScattered = "vd_log_mutiny_scattered";
        public const string MutinyDeposed = "vd_log_mutiny_deposed";
        public const string MutinyLooted = "vd_log_mutiny_looted";
        public const string RegencyRegent = "vd_log_regency_regent";
        public const string RegencyMinister = "vd_log_regency_minister";
        public const string RegencyRegentMinor = "vd_log_regency_regent_minor";
        public const string RegencyMinisterMinor = "vd_log_regency_minister_minor";
        public const string RegencyReturned = "vd_log_regency_returned";
        public const string RegencyDismissed = "vd_log_regency_dismissed";
        public const string RegencyUsurped = "vd_log_regency_usurped";
        public const string RegencyCrowned = "vd_log_regency_crowned";
        public const string CrownBegan = "vd_log_crown_began";
        public const string CrownFailed = "vd_log_crown_failed";
        public const string VacancyBegan = "vd_log_vacancy_began";
        public const string Enthroned = "vd_log_enthroned";
        public const string PolicyEnacted = "vd_log_policy";
        public const string Charter = "vd_log_charter";
        public const string CapitalMoved = "vd_log_capital_moved";
        public const string GreatRebellion = "vd_log_great_rebellion";
        public const string VassalRevolt = "vd_log_vassal_revolt";
        public const string VassalBroke = "vd_log_vassal_broke";
        public const string VassalsBroke = "vd_log_vassals_broke";
        public const string VassalFreed = "vd_log_vassal_freed";
        public const string VassalCrushed = "vd_log_vassal_crushed";
        public const string CivilLoyal = "vd_log_civil_loyal";
        public const string CivilLoyalMany = "vd_log_civil_loyal_many";
        public const string CivilRebel = "vd_log_civil_rebel";
        public const string CivilRebelMany = "vd_log_civil_rebel_many";
        public const string Works = "vd_log_works";
        public const string StrifeBegan = "vd_log_strife_began";
        public const string StrifeSettled = "vd_log_strife_settled";
        public const string StrifeDominant = "vd_log_strife_dominant";
        public const string Dissolved = "vd_log_dissolved";
        public const string CivilWar = "vd_log_civil_war";
        public const string Reconvened = "vd_log_reconvened";
        public const string BlocFormed = "vd_log_bloc_formed";
        public const string BlocDissolved = "vd_log_bloc_dissolved";
        public const string BlocMerged = "vd_log_bloc_merged";
        public const string SafetyOff = "vd_log_safety_off";
        public const string Isolation = "vd_log_isolation";
        public const string IsolationMod = "vd_log_isolation_mod";
        public const string IsolationSpecies = "vd_log_isolation_species";
        public const string ReformBegan = "vd_log_reform_began";
        public const string ReformDone = "vd_log_reform_done";
        public const string ReformFailed = "vd_log_reform_failed";
        public const string ReformWaned = "vd_log_reform_waned";
        public const string ReformConceded = "vd_log_reform_conceded";

        public static void Init()
        {
            Register(Feudal, "ui/Icons/vd_power_release_city", Toolbox.color_log_neutral, "$lord$", "$city$", "$ruler$");
            Register(ReformBegan, Reforms.Icon, Toolbox.color_log_neutral, "$ruler$", "$kingdom$", "$reform$");
            Register(ReformDone, Reforms.Icon, Toolbox.color_log_good, "$kingdom$", "$reform$");
            Register(ReformFailed, Reforms.Icon, Toolbox.color_log_warning, "$kingdom$", "$reform$");
            Register(ReformWaned, Reforms.Icon, Toolbox.color_log_warning, "$kingdom$", "$reform$");
            Register(ReformConceded, Reforms.Icon, Toolbox.color_log_neutral, "$kingdom$", "$reform$");
            Register(Capitulated, "ui/Icons/iconWar", Toolbox.color_log_warning, "$vassal$", "$lord$");
            Register(Ceded, "ui/Icons/vd_power_make_vassal", Toolbox.color_log_neutral, "$vassal$", "$lord$");
            Register(PeaceWhite, "ui/Icons/iconWar", Toolbox.color_log_neutral, "$attacker$", "$defender$");
            Register(PeaceReparations, "ui/Icons/iconWar", Toolbox.color_log_neutral, "$loser$", "$winner$");
            Register(PeaceCession, "ui/Icons/iconWar", Toolbox.color_log_warning, "$loser$", "$winner$");
            Register(Tribute, "ui/Icons/vd_power_make_vassal", Toolbox.color_log_neutral, "$vassal$", "$lord$");
            Register(Province, "ui/Icons/vd_gov_province", Toolbox.color_log_neutral, "$vassal$", "$lord$");
            Register(HereditaryProvince, "ui/Icons/vd_gov_province", Toolbox.color_log_neutral, "$vassal$", "$lord$");
            Register(HereditaryLost, "ui/Icons/vd_gov_province", Toolbox.color_log_warning, "$vassal$", "$lord$");
            Register(ProvinceLost, "ui/Icons/vd_gov_dominion", Toolbox.color_log_warning, "$vassal$", "$lord$");
            Register(Appanage, "ui/Icons/vd_power_release_city", Toolbox.color_log_neutral, "$lord$", "$city$", "$ruler$");
            Register(DirectRule, "ui/Icons/vd_power_annex", Toolbox.color_log_neutral, "$lord$", "$vassal$");
            Register(DirectRulePart, "ui/Icons/vd_power_annex", Toolbox.color_log_neutral, "$lord$", "$vassal$", "$count$");
            Register(Restored, "ui/Icons/vd_cycle_prime", Toolbox.color_log_good, "$ruler$", "$kingdom$");
            Register(Elected, "ui/Icons/vd_gov_republic", Toolbox.color_log_neutral, "$ruler$", "$kingdom$", "$title$");
            Register(Reelected, "ui/Icons/vd_gov_republic", Toolbox.color_log_neutral, "$ruler$", "$kingdom$", "$title$");
            Register(Inherited, "ui/Icons/iconKings", Toolbox.color_log_neutral, "$ruler$", "$kingdom$", "$vassal$");
            Register(InheritedEmpire, "ui/Icons/iconKings", Toolbox.color_log_neutral, "$ruler$", "$kingdom$", "$vassal$");
            Register(RepublicFounded, "ui/Icons/vd_gov_republic", Toolbox.color_log_neutral, "$kingdom$", "$ruler$");
            Register(Crowned, "ui/Icons/iconKingdomList", Toolbox.color_log_warning, "$ruler$", "$kingdom$");
            Register(Usurped, "ui/Icons/vd_cycle_renewal", Toolbox.color_log_warning, "$ruler$", "$kingdom$");
            Register(Junta, "ui/Icons/vd_gov_military_republic", Toolbox.color_log_warning, "$kingdom$", "$ruler$");
            Register(MutinyBegan, Situations.IconPath, Toolbox.color_log_warning, "$ruler$", "$kingdom$");
            Register(MutinyUnrest, Situations.IconPath, Toolbox.color_log_warning, "$ruler$", "$kingdom$");
            Register(MutinyCalmed, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(MutinyCrushed, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(MutinyScattered, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(MutinyDeposed, "ui/Icons/iconKings", Toolbox.color_log_warning, "$ruler$", "$kingdom$", "$king$");
            Register(MutinyLooted, Situations.IconPath, Toolbox.color_log_warning, "$ruler$", "$kingdom$");
            Register(RegencyRegent, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(RegencyMinister, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(RegencyRegentMinor, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(RegencyMinisterMinor, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(RegencyReturned, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(RegencyDismissed, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(RegencyUsurped, "ui/Icons/iconKings", Toolbox.color_log_warning, "$ruler$", "$kingdom$", "$king$");
            Register(RegencyCrowned, "ui/Icons/vd_cycle_renewal", Toolbox.color_log_warning, "$ruler$", "$kingdom$", "$king$");
            Register(CrownBegan, Situations.IconPath, Toolbox.color_log_warning, "$ruler$", "$kingdom$");
            Register(CrownFailed, Situations.IconPath, Toolbox.color_log_neutral, "$ruler$", "$kingdom$");
            Register(VacancyBegan, Situations.IconPath, Toolbox.color_log_warning, "$kingdom$", "$ruler$");
            Register(Enthroned, "ui/Icons/iconKings", Toolbox.color_log_good, "$ruler$", "$kingdom$");
            Register(PolicyEnacted, ParliamentWindow.IconPath, Toolbox.color_log_neutral, "$kingdom$", "$policy$");
            Register(Charter, ParliamentWindow.IconPath, Toolbox.color_log_good, "$kingdom$", "$policy$");
            Register(GreatRebellion, "ui/Icons/iconFireSkull", Toolbox.color_log_warning, "$kingdom$");
            Register(VassalRevolt, "ui/Icons/vd_power_incite_independence", Toolbox.color_log_warning, "$vassal$", "$lord$");
            Register(VassalBroke, "ui/Icons/vd_power_incite_independence", Toolbox.color_log_warning, "$vassal$", "$lord$");
            Register(VassalsBroke, "ui/Icons/vd_power_incite_independence", Toolbox.color_log_warning, "$lord$", "$count$");
            Register(VassalFreed, "ui/Icons/vd_power_incite_independence", Toolbox.color_log_good, "$vassal$", "$lord$");
            Register(VassalCrushed, "ui/Icons/vd_power_make_vassal", Toolbox.color_log_neutral, "$vassal$", "$lord$");
            Register(CivilLoyal, "ui/Icons/vd_power_make_vassal", Toolbox.color_log_neutral, "$vassal$", "$lord$");
            Register(CivilLoyalMany, "ui/Icons/vd_power_make_vassal", Toolbox.color_log_neutral, "$lord$", "$count$");
            Register(CivilRebel, "ui/Icons/vd_power_incite_independence", Toolbox.color_log_warning, "$vassal$", "$lord$", "$rebel$");
            Register(CivilRebelMany, "ui/Icons/vd_power_incite_independence", Toolbox.color_log_warning, "$lord$", "$count$", "$rebel$");
            Register(CapitalMoved, "ui/Icons/vd_power_move_capital", Toolbox.color_log_neutral, "$kingdom$", "$city$");
            Register(Works, "ui/Icons/iconMoney", Toolbox.color_log_neutral, "$kingdom$", "$city$", "$building$");
            Register(StrifeBegan, Situations.IconPath, Toolbox.color_log_warning, "$bloc$", "$partner$", "$kingdom$");
            Register(StrifeSettled, Situations.IconPath, Toolbox.color_log_neutral, "$kingdom$", "$bloc$", "$partner$");
            Register(StrifeDominant, Situations.IconPath, Toolbox.color_log_neutral, "$bloc$", "$kingdom$", "$partner$");
            Register(Dissolved, ParliamentWindow.IconPath, Toolbox.color_log_warning, "$ruler$", "$kingdom$");
            Register(CivilWar, "ui/Icons/iconWar", Toolbox.color_log_warning, "$bloc$", "$kingdom$");
            Register(Reconvened, ParliamentWindow.IconPath, Toolbox.color_log_neutral, "$kingdom$");
            Register(BlocFormed, ParliamentWindow.IconPath, Toolbox.color_log_neutral, "$clan$", "$partner$", "$bloc$");
            Register(BlocDissolved, ParliamentWindow.IconPath, Toolbox.color_log_neutral, "$bloc$");
            Register(BlocMerged, ParliamentWindow.IconPath, Toolbox.color_log_neutral, "$partner$", "$bloc$");
            Register(SafetyOff, "ui/Icons/iconShield", Toolbox.color_log_warning, "$system$");
            Register(Isolation, "ui/Icons/iconShield", Toolbox.color_log_warning);
            Register(IsolationMod, "ui/Icons/iconShield", Toolbox.color_log_warning, "$mod$");
            Register(IsolationSpecies, "ui/Icons/iconShield", Toolbox.color_log_warning, "$id$");
            Retitle("king_new", "$kingdom$", "$king$");
            Retitle("king_left", "$kingdom$", "$king$");
            Retitle("king_dead", "$kingdom$", "$king$");
            Retitle("king_killed", "$kingdom$", "$king$", "$name$");
        }

        // 替换原版写死「国王」称谓的君主日志；全量替换委托以保证热重载幂等
        static void Retitle(string pId, params string[] pKeys)
        {
            WorldLogAsset asset = AssetManager.world_log_library.get(pId);
            if (asset == null) return;
            asset.locale_id = "vd_log_" + pId;
            asset.text_replacer = (WorldLogMessage pMessage, ref string pText) =>
            {
                for (int i = 0; i < pKeys.Length; i++) pText = pText.Replace(pKeys[i], pMessage.getSpecial(i + 1));
                Kingdom k = pMessage.kingdom;
                pText = pText.Replace("$title$", k != null && k.isAlive() && !k.isNeutral() ? Government.RulerTitle(k) : LM.Get("vd_ruler_king"));
            };
        }

        static void Register(string pId, string pIcon, Color pColor, params string[] pKeys)
        {
            Core.Upsert(AssetManager.world_log_library, new WorldLogAsset
            {
                id = pId,
                group = "kingdoms",
                path_icon = pIcon,
                color = pColor,
                text_replacer = (WorldLogMessage pMessage, ref string pText) =>
                {
                    for (int i = 0; i < pKeys.Length; i++)
                    {
                        // getSpecial 会附加颜色富文本标签，语言 key 需读取原始字段
                        string value = pKeys[i] == "$title$" ? LM.Get(Raw(pMessage, i + 1) ?? "vd_ruler_consul") : pMessage.getSpecial(i + 1);
                        pText = pText.Replace(pKeys[i], value);
                    }
                }
            });
        }

        static string Raw(WorldLogMessage pMessage, int pIndex)
        {
            string value = pIndex == 1 ? pMessage.special1 : pIndex == 2 ? pMessage.special2 : pMessage.special3;
            return string.IsNullOrEmpty(value) ? null : value;
        }

        public static void Add(string pId, Vector2 pLocation, Actor pUnit, string[] pTexts, Kingdom[] pColors, bool pPopup = true)
        {
            var message = new WorldLogMessage(AssetManager.world_log_library.get(pId),
                pTexts.Length > 0 ? pTexts[0] : null, pTexts.Length > 1 ? pTexts[1] : null, pTexts.Length > 2 ? pTexts[2] : null)
            {
                kingdom = pColors[0],
                unit = pUnit,
                location = pLocation
            };
            if (pColors.Length > 0) message.color_special1 = pColors[0].getColor().getColorText();
            if (pColors.Length > 1) message.color_special2 = pColors[1].getColor().getColorText();
            if (pColors.Length > 2) message.color_special3 = pColors[2].getColor().getColorText();
            if (pPopup) message.add();
            else db.DBInserter.insertLog(message);
        }

        public static void Notice(string pId, string pText = null)
        {
            var message = new WorldLogMessage(AssetManager.world_log_library.get(pId), pText) { color_special1 = Color.white };
            HistoryHud.instance?.newHistory(message);
        }
    }
}
