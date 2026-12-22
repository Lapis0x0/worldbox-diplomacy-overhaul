using System.Collections.Generic;
using NeoModLoader.General;
using NeoModLoader.General.UI.Tab;
using NeoModLoader.utils;
using UnityEngine;
using UnityEngine.UI;

namespace DiplomacyOverhaul
{
    public static class ModTab
    {
        const string TabId = "vd_tab";
        const string SeparatorName = "_line_vd";

        static PowersTab Find()
        {
            PowersTab tab = PowerButtonCreator.GetTab(TabId);
            if (tab != null) return tab;
            foreach (PowersTab t in Resources.FindObjectsOfTypeAll<PowersTab>())
            {
                if (t.name == TabId) return t;
            }
            return null;
        }

        public static void Build()
        {
            PowersTab tab = Find();
            if (tab == null)
            {
                tab = TabManager.CreateTab(TabId, "vd_tab", "vd_tab_description",
                    SpriteTextureLoader.getSprite("ui/Icons/iconKingdom"));
                tab.parentObj = tab.transform.parent.parent.gameObject;
            }
            else
            {
                // 热重载仅移除本模组按钮（vd_ 前缀）与分隔线，保留 NML 复制的原版返回按钮
                foreach (PowerButton button in new List<PowerButton>(tab._power_buttons))
                {
                    if (button == null || !button.name.StartsWith("vd_")) continue;
                    tab._power_buttons.Remove(button);
                    button.gameObject.SetActive(false);
                    Object.Destroy(button.gameObject);
                }
                for (int i = tab.transform.childCount - 1; i >= 0; i--)
                {
                    GameObject child = tab.transform.GetChild(i).gameObject;
                    if (child.name != SeparatorName) continue;
                    child.SetActive(false);
                    Object.Destroy(child);
                }
            }

            PowerButtonCreator.AddButtonToTab(PowerButtonCreator.CreateSimpleButton(
                "vd_settings", () => SettingsWindow.Open(),
                SpriteTextureLoader.getSprite("ui/Icons/iconOptions")), tab);
            AddSeparator(tab);
            AddPower(tab, Powers.MakeVassal, "ui/Icons/vd_power_make_vassal");
            AddPower(tab, Powers.InciteIndependence, "ui/Icons/vd_power_incite_independence");
            AddPower(tab, Powers.GreatRebellion, "ui/Icons/iconFireSkull");
            AddPower(tab, Powers.Mandate, "ui/Icons/vd_power_mandate");
            AddPower(tab, Powers.ReleaseCity, "ui/Icons/vd_power_release_city");
            if (Settings.ParliamentEnabled) AddPower(tab, DivineWill.PowerId, "ui/Icons/actor_traits/iconDivineScar");
            if (Military.On)
            {
                AddSeparator(tab);
                AddPower(tab, Powers.CommandArmy, "ui/Icons/vd_power_command_army");
                AddPower(tab, Powers.ReleaseArmy, "ui/Icons/vd_power_release_army");
            }
            AddSeparator(tab);
            AddPower(tab, Annexation.PowerId, "ui/Icons/vd_power_annex");
            AddPower(tab, Powers.MoveCapital, "ui/Icons/vd_power_move_capital");
            ModePower.BuildDots();

            // 选中框由全部神力共用，停留在本页签时会被重建的按钮盖住
            Transform frame = PowerButtonSelector.instance.buttonSelectionSprite.transform;
            if (frame.parent == tab.transform) frame.SetAsLastSibling();

            // PowersTab 仅在激活子节点数变化时重排；置 -1 强制热重载后重排
            tab._children = -1;
        }

        // PowersTab.sortButtons 将名称以 _line 开头的子节点识别为分隔线
        static void AddSeparator(PowersTab pTab)
        {
            Image prefab = ResourcesFinder.FindResource<GameObject>("_line").GetComponent<Image>();
            Image line = Object.Instantiate(prefab, pTab.transform);
            line.name = SeparatorName;
            line.enabled = true;
            line.gameObject.SetActive(true);
            line.transform.localScale = new Vector3(1f, 48.3f, 1f);
        }

        static void AddPower(PowersTab pTab, string pPowerId, string pIcon)
        {
            PowerButtonCreator.AddButtonToTab(
                PowerButtonCreator.CreateGodPowerButton(pPowerId, SpriteTextureLoader.getSprite(pIcon)), pTab);
        }
    }
}
