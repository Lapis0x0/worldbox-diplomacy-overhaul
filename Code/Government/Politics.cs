using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Politics
    {
        public const string GroupId = "vd_politics";
        public const string Conservative = "vd_conservative", Radical = "vd_radical";
        public const string Central = "vd_central", Local = "vd_local";

        // 0.5 足以使氏族在三档政策中偏向己方对应档位，而非仅反对对立档
        const float Floor = 0.5f;

        public static void Init()
        {
            Core.Upsert(AssetManager.clan_trait_groups, new ClanTraitGroupAsset
            {
                id = GroupId,
                name = "trait_group_" + GroupId,
                color = "#FFD27F"
            });
            Add(Conservative, "ui/Icons/iconBooks", 4);
            Add(Radical, "ui/Icons/iconFire", 3);
            Add(Central, "ui/Icons/iconKingdom", 2);
            Add(Local, "ui/Icons/iconVillages", 1);
            // 原版特质库在模组加载前已完成 link，需手动建立互斥引用
            Oppose(Conservative, Radical);
            Oppose(Central, Local);
        }

        static void Add(string pId, string pIcon, int pPriority)
        {
            ClanTrait trait = Core.Upsert(AssetManager.clan_traits, new ClanTrait
            {
                id = pId,
                group_id = GroupId,
                path_icon = pIcon,
                priority = pPriority,
                spawn_random_trait_allowed = false,
                needs_to_be_explored = false,
                has_description_2 = false,
                rarity = Rarity.R0_Normal
            });
            // 清空缓存以防热重载后残留旧图标
            trait.cached_sprite = null;
        }

        static void Oppose(string pA, string pB)
        {
            ClanTrait a = AssetManager.clan_traits.get(pA), b = AssetManager.clan_traits.get(pB);
            a.opposite_list = new List<string> { pB };
            a.opposite_traits = new HashSet<ClanTrait> { b };
            b.opposite_list = new List<string> { pA };
            b.opposite_traits = new HashSet<ClanTrait> { a };
        }

        internal static void Apply(Clan pClan, ref float pX, ref float pY)
        {
            if (pClan.hasTrait(Conservative)) pX = Mathf.Min(pX, -Floor);
            else if (pClan.hasTrait(Radical)) pX = Mathf.Max(pX, Floor);
            if (pClan.hasTrait(Central)) pY = Mathf.Max(pY, Floor);
            else if (pClan.hasTrait(Local)) pY = Mathf.Min(pY, -Floor);
        }
    }
}
