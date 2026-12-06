using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // AI 自己发生的事记进左上角的世界日志，和原版的建国、开战消息放在一起，不占屏幕正中
    public static class WorldLogs
    {
        public const string Feudal = "vd_log_feudal";           // $lord$ 将 $city$ 分封给了 $ruler$
        public const string Capitulated = "vd_log_capitulated"; // $vassal$ 投降，成为 $lord$ 的附庸
        public const string Ceded = "vd_log_ceded";             // $vassal$ 归附 $lord$
        public const string PeaceWhite = "vd_log_peace_white";             // $attacker$ 与 $defender$ 议和
        public const string PeaceReparations = "vd_log_peace_reparations"; // $loser$ 向 $winner$ 赔款求和
        public const string PeaceCession = "vd_log_peace_cession";         // $loser$ 赔款并让出附庸，与 $winner$ 议和
        public const string Tribute = "vd_log_tribute";         // $vassal$ 向 $lord$ 称臣
        public const string Province = "vd_log_province";            // $vassal$ 成为 $lord$ 的行省
        public const string ProvinceLost = "vd_log_province_lost";   // $vassal$ 不再是 $lord$ 的行省
        public const string HereditaryProvince = "vd_log_hereditary_province"; // $vassal$ 成为 $lord$ 的世袭行省
        public const string HereditaryLost = "vd_log_hereditary_lost";         // $vassal$ 不再世袭，改为 $lord$ 的行省
        public const string Appanage = "vd_log_appanage";             // $lord$ 将 $city$ 封给宗室 $ruler$
        public const string DirectRule = "vd_log_direct_rule";            // $lord$ 将 $vassal$ 收归直辖
        public const string DirectRulePart = "vd_log_direct_rule_part";   // $lord$ 将 $vassal$ 的 $count$ 座城收归直辖
        public const string Restored = "vd_log_restored";             // $ruler$ 中兴 $kingdom$
        public const string Elected = "vd_log_elected";                  // $ruler$ 当选 $kingdom$ $title$
        public const string Reelected = "vd_log_reelected";              // $ruler$ 连任 $kingdom$ $title$
        public const string Inherited = "vd_log_inherited";              // $ruler$ 继承 $kingdom$ 的王位，$vassal$ 并入 $kingdom$
        public const string InheritedEmpire = "vd_log_inherited_empire"; // $ruler$ 继承 $kingdom$ 的皇位，$vassal$ 并入 $kingdom$
        public const string RepublicFounded = "vd_log_republic_founded"; // $kingdom$ 王室绝嗣，$ruler$ 被推举执政，改制为共和国
        public const string Crowned = "vd_log_crowned";                  // $ruler$ 在 $kingdom$ 称帝
        public const string Usurped = "vd_log_usurped";                  // $ruler$ 篡夺 $kingdom$ 王位，建立新王朝
        public const string Junta = "vd_log_junta";                      // $kingdom$ 的将领们夺取政权，$ruler$ 执政
        public const string MutinyBegan = "vd_log_mutiny_began";         // $ruler$ 在 $kingdom$ 拥兵自重
        public const string MutinyUnrest = "vd_log_mutiny_unrest";       // $kingdom$ 禁军欠饷，$ruler$ 聚众鼓噪
        public const string MutinyCalmed = "vd_log_mutiny_calmed";       // $kingdom$ 军心复定，$ruler$ 收兵
        public const string MutinyCrushed = "vd_log_mutiny_crushed";     // $kingdom$ 先发制人，处死了 $ruler$
        public const string MutinyScattered = "vd_log_mutiny_scattered"; // $ruler$ 的兵马在 $kingdom$ 一哄而散
        public const string MutinyDeposed = "vd_log_mutiny_deposed";     // $ruler$ 举兵废黜了 $kingdom$ 的 $king$
        public const string MutinyLooted = "vd_log_mutiny_looted";       // $ruler$ 举兵洗劫了 $kingdom$ 的都城
        public const string RegencyRegent = "vd_log_regency_regent";       // $kingdom$ 新君庸弱，宗室 $ruler$ 摄政
        public const string RegencyMinister = "vd_log_regency_minister";   // $kingdom$ 新君庸弱，$ruler$ 大权独揽
        public const string RegencyReturned = "vd_log_regency_returned";   // $ruler$ 还政于 $kingdom$ 的君主
        public const string RegencyDismissed = "vd_log_regency_dismissed"; // $kingdom$ 的君主罢黜了 $ruler$
        public const string RegencyUsurped = "vd_log_regency_usurped";     // $ruler$ 废黜 $king$，自立为 $kingdom$ 之主
        public const string RegencyCrowned = "vd_log_regency_crowned";     // $ruler$ 取代 $king$，在 $kingdom$ 开创新王朝
        public const string CrownBegan = "vd_log_crown_began";           // $ruler$ 权势日盛，$kingdom$ 帝制之议渐起
        public const string CrownFailed = "vd_log_crown_failed";         // $kingdom$ 保住了共和，$ruler$ 称帝未成
        public const string VacancyBegan = "vd_log_vacancy_began";       // $kingdom$ 王室绝嗣，$ruler$ 觊觎王位
        public const string Enthroned = "vd_log_enthroned";             // $ruler$ 登基，在 $kingdom$ 开创新王朝
        public const string PolicyEnacted = "vd_log_policy";             // $kingdom$ 推行$policy$
        public const string Charter = "vd_log_charter";                  // $kingdom$ 将$policy$写入宪章
        public const string Works = "vd_log_works";                      // $kingdom$ 在 $city$ 营建了一座$building$
        public const string StrifeBegan = "vd_log_strife_began";         // $bloc$与$partner$在 $kingdom$ 议会中陷入党争
        public const string StrifeSettled = "vd_log_strife_settled";     // $kingdom$ 的$bloc$与$partner$达成妥协
        public const string StrifeDominant = "vd_log_strife_dominant";   // $bloc$在 $kingdom$ 议会中压倒$partner$
        public const string Dissolved = "vd_log_dissolved";              // $ruler$ 解散了 $kingdom$ 的议会
        public const string CivilWar = "vd_log_civil_war";               // $bloc$在 $kingdom$ 起兵，引发内战
        public const string Reconvened = "vd_log_reconvened";            // $kingdom$ 重新召开议会
        public const string BlocFormed = "vd_log_bloc_formed";           // $clan$与$partner$结成$bloc$
        public const string BlocDissolved = "vd_log_bloc_dissolved";     // $bloc$瓦解
        public const string BlocMerged = "vd_log_bloc_merged";           // $partner$并入$bloc$
        public const string SafetyOff = "vd_log_safety_off";               // $system$功能出错，本局已暂停
        public const string Isolation = "vd_log_isolation";                 // 异常保护已起效，一处出错已拦下，请把游戏日志发给作者

        public static void Init()
        {
            Register(Feudal, "ui/Icons/vd_power_release_city", Toolbox.color_log_neutral, "$lord$", "$city$", "$ruler$");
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
            Retitle("king_new", "$kingdom$", "$king$");
            Retitle("king_left", "$kingdom$", "$king$");
            Retitle("king_dead", "$kingdom$", "$king$");
            Retitle("king_killed", "$kingdom$", "$king$", "$name$");
        }

        // 原版新君即位、出走、逝世、被杀的日志写死了「国王」：换成模组的文案，$title$ 按日志所属国家的领袖称呼。
        // 占位符照原版的顺序对应 special1~3；重复执行时整个替换，不会层层包起来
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

        // 文案里的占位符依次对应消息的 special1~3。$title$ 存的是领袖称呼的语言 key，显示时再翻译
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
                        // getSpecial 会套上颜色标签，语言 key 要读原始的值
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

        // pTexts 与 pColors 一一对应，名字按所属国家的颜色显示；pUnit 存活时点消息镜头跟着它。
        // pPopup 为 false 时只记进世界历史，不在左上角弹出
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

        // 只在左上角弹出，不记进世界历史：这是给玩家的提示，不是世界里发生的事
        public static void Notice(string pId, string pText = null)
        {
            var message = new WorldLogMessage(AssetManager.world_log_library.get(pId), pText) { color_special1 = Color.white };
            HistoryHud.instance?.newHistory(message);
        }
    }
}
