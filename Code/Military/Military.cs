using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    // 关闭军队大修时清理禁军、驻扎与欠饷状态，但保留国库供上缴、密谋与赔款使用
    public static class Military
    {
        public static bool On => Settings.MilitaryEnabled;

        public static void Init()
        {
            foreach (Knob k in Tune.WeaponDamage) k.changed = RefreshStats;
            Tune.Armory.changed = RefreshStats;
            Tune.Arrears.changed = RefreshStats;
        }

        static void RefreshStats()
        {
            if (World.world?.kingdoms == null) return;
            foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
                if (k.isAlive()) foreach (Actor a in k.units) a.setStatsDirty();
        }

        public static void OnToggle(bool pEnabled)
        {
            if (!pEnabled && World.world?.armies != null)
            {
                Orders.ClearAll();
                Guard.DisbandAll();
                Treasury.ClearArrears();
                BoxCommand.Clear();
                if (World.world.isAnyPowerSelected()) PowerButtonSelector.instance.unselectAll();
            }
            ModTab.Build();
            RefreshStats();
        }
    }
}
