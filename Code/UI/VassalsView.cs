using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    public static class VassalsView
    {
        const string RowName = "vd_vassals_row";
        const string TipId = "vd_vassal";
        const float LoyalAt = 50f;
        const string Good = "#43FF43", Bad = "#FB2C21";

        public static void Init()
        {
            Core.Upsert(AssetManager.tooltips, new TooltipAsset { id = TipId, prefab_id = "tooltips/tooltip_kingdom", callback = ShowTip });
        }

        public static void Show(KingdomWindow pWindow, Kingdom pKingdom)
        {
            Transform anchor = pWindow.transform.FindRecursive("content_relations");
            if (anchor == null) return;
            Transform content = anchor.parent;
            Transform old = content.Find(RowName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            List<Kingdom> list = Vassals.GetVassals(pKingdom);
            if (list.Count == 0) return;
            list.Sort((a, b) => Integration.Get(b).CompareTo(Integration.Get(a)));

            GameObject row = ClanRelationsView.Template(content);
            if (row == null) return;
            row.name = RowName;
            row.transform.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
            row.transform.Find("Title Diplomacy")?.GetComponent<LocalizedText>()?.setKeyAndUpdate("vd_row_vassals");
            WindowMetaTabButtonsContainer tabs = pWindow.tabs;
            WindowMetaTab info = tabs != null ? pWindow.transform.Find("Background/Tabs/Info")?.GetComponent<WindowMetaTab>() : null;
            if (info != null)
            {
                // 替换新列表：此方法常在原版切换页签并遍历 tab_elements 期间被调用。
                var elements = new List<Transform>(info.tab_elements);
                elements.RemoveAll(t => t == null);
                elements.Add(row.transform);
                info.tab_elements = elements;
                if (!tabs.isActiveTab(info)) row.SetActive(false);
            }
            Transform war = row.transform.FindRecursive("RelationsWar");
            Transform box = row.transform.FindRecursive("Relations");
            if (box == null) return;
            if (war != null) Object.DestroyImmediate(war.gameObject);
            var boxRect = (RectTransform)box;
            boxRect.anchorMin = new Vector2(0f, boxRect.anchorMin.y);
            boxRect.anchorMax = new Vector2(1f, boxRect.anchorMax.y);
            boxRect.pivot = new Vector2(0.5f, boxRect.pivot.y);
            boxRect.offsetMin = new Vector2(-1f, boxRect.offsetMin.y);
            boxRect.offsetMax = new Vector2(1f, boxRect.offsetMax.y);
            if (box.Find("ContainerBannersAllies") is RectTransform grid)
            {
                grid.anchorMin = new Vector2(0f, grid.anchorMin.y);
                grid.anchorMax = new Vector2(1f, grid.anchorMax.y);
                grid.pivot = new Vector2(0.5f, grid.pivot.y);
                grid.offsetMin = new Vector2(5f, grid.offsetMin.y);
                grid.offsetMax = new Vector2(-5f, grid.offsetMax.y);
            }
            Fill(box, "ContainerBannersAllies", list);
            row.SetActive(true);
        }

        static void Fill(Transform pBox, string pGrid, List<Kingdom> pList)
        {
            pBox.Find("Title")?.gameObject.SetActive(false);
            Transform grid = pBox.Find(pGrid);
            if (grid == null) return;
            var prefab = Resources.Load<KingdomBanner>("ui/PrefabBannerKingdom");
            if (prefab == null) return;
            var scale = new Vector3(0.5f, 0.5f, 1f);
            foreach (Kingdom v in pList)
            {
                KingdomBanner banner = Object.Instantiate(prefab, grid);
                banner.load(v);
                Kingdom target = v;
                if (banner.TryGetComponent(out TipButton tip))
                {
                    tip.setDefaultScale(scale);
                    tip.setHoverAction(() => Tooltip.show(banner, TipId, new TooltipData { kingdom = target }));
                }
                if (banner.TryGetComponent(out UiButtonHoverAnimation hover))
                {
                    hover.enabled = false;
                    hover.scale_size = 1f;
                    hover.default_scale = scale;
                }
                var rt = (RectTransform)banner.transform;
                rt.SetAnchor(AnchorPresets.MiddleCenter);
                rt.localScale = scale;
                rt.anchoredPosition = Vector2.zero;
            }
        }

        static void ShowTip(Tooltip pTooltip, string pType, TooltipData pData)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                Kingdom v = pData?.kingdom;
                Kingdom lord = Vassals.GetOverlord(v);
                if (lord == null) return;
                string color = v.getColor().color_text;
                pTooltip.setSpeciesIcon(v.getSpeciesIcon());
                pTooltip.setTitle(Government.DisplayName(v), Government.TitleKey(v), color);
                foreach (KingdomBanner b in pTooltip.transform.FindAllRecursive<KingdomBanner>()) b.load(v);
                // 原版按提示 ID 独立实例化预制件，隐藏本实例的年龄与特质节点不影响原版王国提示。
                pTooltip.transform.FindRecursive("Stats")?.gameObject.SetActive(true);
                pTooltip.transform.FindRecursive("i_age")?.gameObject.SetActive(false);
                pTooltip.GetComponentInChildren<TooltipKingdomTraitsRow>(true)?.gameObject.SetActive(false);
                Icon(pTooltip, "i_population", v.getPopulationPeople());
                Icon(pTooltip, "i_army", v.countTotalWarriors());

                pTooltip.addLineText(RulerTitles.Key(v, "village_statistics_king"), v.hasKing() ? v.king.getName() : "-", color);
                pTooltip.addLineText("villages", v.cities.Count + "/" + v.getMaxCities());
                pTooltip.addLineBreak();
                pTooltip.addLineText("trait_group_" + Integration.GroupId, LM.Get("kingdom_trait_" + Integration.TraitId(v)), Integration.Get(v) >= LoyalAt ? Good : Bad);
                int opinion = World.world.diplomacy.getOpinion(v, lord).total;
                pTooltip.addLineText("vd_vassal_opinion", opinion > 0 ? "+" + opinion : opinion.ToString(), opinion >= 0 ? Good : Bad);
                if (Ledger.HasLastYear(v)) pTooltip.addLineIntText("vd_vassal_tribute", Ledger.LastYear(v, Ledger.Flow.Overlord));
            }
            catch (System.Exception e)
            {
                Safety.Fail(Sys.Interface, "附庸提示", e);
            }
        }

        static void Icon(Tooltip pTooltip, string pName, int pValue)
        {
            StatsIcon icon = pTooltip.transform.FindRecursive(pName)?.GetComponent<StatsIcon>();
            if (icon == null) return;
            icon.enable_animation = false;
            icon.setValue(pValue);
        }
    }
}
