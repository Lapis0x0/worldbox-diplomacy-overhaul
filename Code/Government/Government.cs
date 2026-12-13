using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;

namespace DiplomacyOverhaul
{
    public enum GovForm
    {
        Monarchy = 0,
        Republic = 1
    }

    public static class Government
    {
        public const string GroupId = "vd_government";
        public const string Kingdom = "vd_gov_kingdom";
        public const string Empire = "vd_gov_empire";
        public const string Republic = "vd_gov_republic";
        public const string MerchantRepublic = "vd_gov_merchant_republic";
        public const string MilitaryRepublic = "vd_gov_military_republic";
        public const string Duchy = "vd_gov_duchy";
        public const string Dominion = "vd_gov_dominion";
        public const string Province = "vd_gov_province";
        public const string HereditaryProvince = "vd_gov_hereditary_province";
        // 已废弃的旧版城邦特质，仅用于清理旧存档与热重载残留
        const string LegacyCityState = "vd_gov_city_state";

        const string KeyAuto = "vd_gov_auto";
        const string KeyLocked = "vd_gov_locked";
        const string KeyForm = "vd_gov_form";
        const string KeyMilitary = "vd_gov_military";

        const float RepublicChanceStrong = 0.5f;
        const float RepublicChanceMild = 0.25f;
        const float RepublicChanceBase = 0.1f;

        static readonly string[] Ids = { Kingdom, Empire, Republic, MerchantRepublic, MilitaryRepublic, Duchy, Dominion, Province, HereditaryProvince };
        static readonly HashSet<string> IdSet = new HashSet<string>(Ids);
        static readonly HashSet<string> RepublicIds = new HashSet<string> { Republic, MerchantRepublic, MilitaryRepublic };

        public static void Init()
        {
            KingdomTrait legacy = AssetManager.kingdoms_traits.dict.TryGetValue(LegacyCityState, out KingdomTrait l) ? l : null;
            if (legacy != null)
            {
                AssetManager.kingdoms_traits.list.Remove(legacy);
                AssetManager.kingdoms_traits.dict.Remove(LegacyCityState);
            }
            AddTraitGroup(GroupId, "#FFD27F", Ids,
                new[] { "ui/Icons/iconKingdom", "ui/Icons/iconKingdomList", "ui/Icons/vd_gov_republic", "ui/Icons/vd_gov_merchant_republic",
                        "ui/Icons/vd_gov_military_republic", "ui/Icons/vd_gov_duchy", "ui/Icons/vd_gov_dominion", "ui/Icons/vd_gov_province",
                        "ui/Icons/vd_gov_province" });
            Core.Upsert(AssetManager.loyalty_library, new LoyaltyAsset
            {
                id = "loyalty_vd_republic",
                translation_key = "loyalty_vd_republic",
                translation_key_negative = "loyalty_vd_republic",
                calc = Safety.Loyalty(Sys.Government, "共和忠诚", CityLoyalty)
            });
        }

        public static void AddTraitGroup(string pGroupId, string pColor, string[] pIds, string[] pIcons)
        {
            Core.Upsert(AssetManager.kingdoms_traits_groups, new KingdomTraitGroupAsset
            {
                id = pGroupId,
                name = "trait_group_" + pGroupId,
                color = pColor
            });

            for (int i = 0; i < pIds.Length; i++)
            {
                KingdomTrait trait = Core.Upsert(AssetManager.kingdoms_traits, new KingdomTrait
                {
                    id = pIds[i],
                    group_id = pGroupId,
                    path_icon = pIcons[i],
                    spawn_random_trait_allowed = false,
                    needs_to_be_explored = false,
                    has_description_2 = false,
                    rarity = Rarity.R0_Normal
                });
                // 清空缓存以防热重载后残留旧图标
                trait.cached_sprite = null;
            }

            // 原版特质库在模组加载前已完成 link，需手动建立互斥引用；热重载时组员可能变更，整组重建
            var traits = new List<KingdomTrait>();
            foreach (string id in pIds) traits.Add(AssetManager.kingdoms_traits.get(id));
            foreach (KingdomTrait t in traits)
            {
                t.opposite_list = new List<string>();
                t.opposite_traits = new HashSet<KingdomTrait>();
                foreach (KingdomTrait other in traits)
                {
                    if (other == t) continue;
                    t.addOpposite(other.id);
                    t.opposite_traits.Add(other);
                }
            }
        }

        public static KingdomTrait Current(Kingdom pKingdom)
        {
            foreach (KingdomTrait t in pKingdom.getTraits())
            {
                if (IdSet.Contains(t.id)) return t;
            }
            return null;
        }

        public const string VanillaTitleKey = "kingdom";
        public const string CustomTitlePrefix = "vd_kingdom_title_";

        public static string DisplayName(Kingdom pKingdom)
        {
            KingdomTrait gov = Settings.GovernmentNameEnabled ? Current(pKingdom) : null;
            if (gov == null) return pKingdom.name;
            return LM.Get("vd_kingdom_display_name").Replace("$name$", pKingdom.name).Replace("$gov$", LM.Get(gov.getLocaleID()));
        }

        // 原版 UI 会按 key 刷新文本，动态拼接的标题需写入当前语言表以防被覆盖
        public static string TitleKey(Kingdom pKingdom)
        {
            string key = Current(pKingdom)?.getLocaleID() ?? VanillaTitleKey;
            string suffix = Cycle.Label(pKingdom);
            Kingdom lord = Vassals.GetOverlord(pKingdom);
            if (lord != null)
            {
                string color = UnityEngine.ColorUtility.ToHtmlStringRGB(lord.getColor().getColorText());
                suffix = $"<color=#{color}>{lord.data.name}</color>";
            }
            if (suffix == null) return key;
            string customKey = CustomTitlePrefix + pKingdom.id;
            LM.AddToCurrentLocale(customKey, $"{LM.Get(key)} · {suffix}");
            return customKey;
        }

        public static string RulerKey(Kingdom pKingdom) => RegimeNames.RulerKey(pKingdom, BaseRulerKey(pKingdom));

        static string BaseRulerKey(Kingdom pKingdom)
        {
            switch (Current(pKingdom)?.id)
            {
                case Kingdom: return "vd_ruler_king";
                case Empire: return "vd_ruler_emperor";
                case MilitaryRepublic: return "vd_ruler_protector";
                case Duchy: return "vd_ruler_duke";
                case HereditaryProvince: return "vd_ruler_prince";
                case Province: return "vd_ruler_governor";
                case Republic:
                case MerchantRepublic:
                case Dominion: return "vd_ruler_consul";
                default: return IsRepublic(pKingdom) ? "vd_ruler_consul" : "vd_ruler_king";
            }
        }

        public static string RulerTitle(Kingdom pKingdom) => LM.Get(RulerKey(pKingdom));

        public static string TitledKey(Kingdom pKingdom, string pTemplate)
        {
            string ruler = RulerKey(pKingdom);
            string key = pTemplate + "_" + ruler;
            LM.AddToCurrentLocale(key, LM.Get(pTemplate).Replace("$title$", LM.Get(ruler)));
            return key;
        }

        public static GovForm Form(Kingdom pKingdom)
        {
            EnsureForm(pKingdom);
            pKingdom.data.get(KeyForm, out int form, 0);
            return (GovForm)form;
        }

        // 仅读取已记录值而不触发随机判定，供建国初期文化尚未确定时使用
        public static bool IsRepublic(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyForm, out int form, -1);
            return form == (int)GovForm.Republic;
        }

        public static bool IsMilitary(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyMilitary, out bool military, false);
            return military;
        }

        public static void SetForm(Kingdom pKingdom, GovForm pForm, bool pMilitary = false)
        {
            pKingdom.data.set(KeyForm, (int)pForm);
            if (pForm == GovForm.Republic && pMilitary) pKingdom.data.set(KeyMilitary, true);
            else pKingdom.data.removeBool(KeyMilitary);
            if (pForm == GovForm.Republic) pKingdom.data.royal_clan_id = -1L;
        }

        static void EnsureForm(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyForm, out int form, -1);
            if (form >= 0) return;
            string current = Current(pKingdom)?.id;
            GovForm? known = FormOf(current);
            if (known != null) SetForm(pKingdom, known.Value, current == MilitaryRepublic);
            else SetForm(pKingdom, Tune.NewRepublic.On && Randy.randomChance(RepublicChance(pKingdom.culture)) ? GovForm.Republic : GovForm.Monarchy);
        }

        static GovForm? FormOf(string pGov)
        {
            if (pGov == null) return null;
            if (RepublicIds.Contains(pGov) || pGov == Dominion || pGov == Province) return GovForm.Republic;
            if (pGov == Kingdom || pGov == Empire || pGov == Duchy || pGov == HereditaryProvince) return GovForm.Monarchy;
            return null;
        }

        static float RepublicChance(Culture pCulture)
        {
            if (pCulture == null) return RepublicChanceBase;
            if (pCulture.hasTrait("diplomatic_ascension") || pCulture.hasTrait("golden_rule")) return RepublicChanceStrong;
            if (pCulture.hasTrait("fames_crown")) return RepublicChanceMild;
            return RepublicChanceBase;
        }

        public static int WarTimeout(Kingdom pKingdom)
        {
            int years;
            switch (Current(pKingdom)?.id)
            {
                case Republic: years = 10; break;
                case MerchantRepublic: years = 15; break;
                case MilitaryRepublic: years = 2; break;
                default: years = SimGlobals.m.diplomacy_years_war_timeout; break;
            }
            return UnityEngine.Mathf.RoundToInt(years * Policies.WarTimeoutFactor(pKingdom));
        }

        public static float WarStrengthRatio(Kingdom pKingdom)
        {
            float ratio;
            switch (Current(pKingdom)?.id)
            {
                case MerchantRepublic: ratio = 0.5f; break;
                case MilitaryRepublic: ratio = 1.25f; break;
                default: ratio = 1f; break;
            }
            return ratio * Policies.WarStrengthFactor(pKingdom);
        }

        public const int RepublicLoyalty = 5;

        public static int CityLoyalty(City pCity)
        {
            Kingdom k = pCity.kingdom;
            if (k == null || !IsRepublic(k) || IsMilitary(k)) return 0;
            return RepublicLoyalty;
        }

        static string Desired(Kingdom pKingdom)
        {
            int cities = pKingdom.countCities();
            if (cities <= 0) return null;
            bool republic = Form(pKingdom) == GovForm.Republic;
            if (Vassals.IsVassal(pKingdom))
            {
                if (Integration.IsProvince(pKingdom)) return Integration.IsHereditary(pKingdom) ? HereditaryProvince : Province;
                return republic ? Dominion : Duchy;
            }
            if (!republic) return Vassals.BlocCities(pKingdom) >= Cycle.EmpireCities ? Empire : Kingdom;
            if (IsMilitary(pKingdom)) return MilitaryRepublic;
            if (pKingdom.culture != null && pKingdom.culture.hasTrait("golden_rule")) return MerchantRepublic;
            return Republic;
        }

        public static void Update(Kingdom pKingdom)
        {
            if (!pKingdom.isAlive() || !pKingdom.isCiv()) return;
            KingdomData data = pKingdom.data;
            EnsureForm(pKingdom);
            RemoveLegacy(pKingdom);
            string current = Current(pKingdom)?.id;
            data.get(KeyAuto, out string last, null);
            // 清理旧存档遗留的锁定标记
            data.removeBool(KeyLocked);

            // 检测到与上次自动写入值不一致时，视为玩家在特质编辑器中手动修改
            if (last != null && current != null && current != last && last != LegacyCityState)
                ApplyManual(pKingdom, current);

            string desired = Desired(pKingdom);
            if (desired == null || desired == current) return;
            pKingdom.addTrait(desired, true);
            data.set(KeyAuto, desired);
        }

        static void ApplyManual(Kingdom pKingdom, string pGov)
        {
            pKingdom.data.set(KeyAuto, pGov);
            GovForm? form = FormOf(pGov);
            if (form != null) SetForm(pKingdom, form.Value, pGov == MilitaryRepublic);
            Integration.ApplyTitle(pKingdom, pGov);
        }

        // 该资产已从库中移除，需遍历实例按 id 移除
        static void RemoveLegacy(Kingdom pKingdom)
        {
            foreach (KingdomTrait t in pKingdom.getTraits())
            {
                if (t.id != LegacyCityState) continue;
                pKingdom.removeTrait(t);
                return;
            }
        }

        public static void UpdateAll()
        {
            foreach (Kingdom k in Clock.Settling())
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                if (Settings.GovernmentAutoEnabled) Update(k);
                else EnsureForm(k);
            }
        }
    }
}
