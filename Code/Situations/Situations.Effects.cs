namespace DiplomacyOverhaul
{
    // 单位属性在并行任务中重算，不能使用静态缓存，阶段累加效果直接存于 kingdom.data
    public static partial class Situations
    {
        const string KeyLoyalty = "vd_sit_loyalty", KeyDamage = "vd_sit_damage";
        const string KeyEfficiency = "vd_sit_efficiency", KeyThreshold = "vd_sit_threshold";

        public static int EfficiencyShift(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyEfficiency, out int value, 0);
            return value;
        }

        public static float ThresholdShift(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyThreshold, out int value, 0);
            return value / 100f;
        }

        public static int EfficiencyOf(Kingdom pKingdom, SituationDef pDef)
        {
            if (!IsActive(pKingdom, pDef)) return 0;
            int sum = 0;
            for (int s = 0; s < StageCount; s++) sum += Picked(pKingdom, pDef, s)?.efficiency ?? 0;
            return sum;
        }

        public static int Loyalty(City pCity)
        {
            Kingdom k = pCity.kingdom;
            if (k == null) return 0;
            k.data.get(KeyLoyalty, out int loyalty, 0);
            return loyalty;
        }

        public static int DamagePercent(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyDamage, out int damage, 0);
            return damage;
        }

        static void Store(Kingdom pKingdom, string pKey, int pValue)
        {
            if (pValue == 0) pKingdom.data.removeInt(pKey);
            else pKingdom.data.set(pKey, pValue);
        }

        static void Refresh(Kingdom pKingdom)
        {
            int loyalty = 0, damage = 0, efficiency = 0, threshold = 0;
            foreach (SituationDef d in All)
            {
                if (!IsActive(pKingdom, d)) continue;
                for (int s = 0; s < StageCount; s++)
                {
                    SituationPick pick = Picked(pKingdom, d, s);
                    if (pick == null) continue;
                    loyalty += pick.loyalty;
                    damage += pick.damage;
                    efficiency += pick.efficiency;
                    threshold += pick.threshold;
                }
            }
            Store(pKingdom, KeyLoyalty, loyalty);
            Store(pKingdom, KeyEfficiency, efficiency);
            Store(pKingdom, KeyThreshold, threshold);
            if (damage == DamagePercent(pKingdom)) return;
            Store(pKingdom, KeyDamage, damage);
            foreach (Actor a in pKingdom.units) a.setStatsDirty();
        }
    }
}
