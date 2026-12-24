using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    public static class CityActions
    {
        public static string TransferCity(City pCity, Kingdom pTarget)
        {
            if (pCity == null || pCity.isRekt() || pTarget == null || pTarget.isRekt() || pTarget.isNeutral()) return "vd_tip_invalid";
            if (pCity.kingdom == pTarget) return "vd_tip_same_kingdom";
            Kingdom from = pCity.kingdom;
            // 失去最后一座城即亡国，按整国吞并处理以保留其附庸
            if (from.countCities() <= 1) return Annex(pTarget, from);
            pCity.joinAnotherKingdom(pTarget);
            AfterChange(from, pTarget);
            return null;
        }

        public static string Annex(Kingdom pSurvivor, Kingdom pAbsorbed)
        {
            if (pSurvivor == null || pAbsorbed == null || pSurvivor == pAbsorbed) return "vd_tip_invalid";
            if (pSurvivor.isRekt() || pAbsorbed.isRekt() || pSurvivor.isNeutral() || pAbsorbed.isNeutral()) return "vd_tip_invalid";

            // 被吞并方灭亡时会释放其附庸，需先暂存再移交
            List<Kingdom> vassals = Vassals.GetVassals(pAbsorbed);
            Guard.MergeKingdom(pAbsorbed, pSurvivor, () =>
            {
                foreach (City city in new List<City>(pAbsorbed.getCities())) city.joinAnotherKingdom(pSurvivor);
            });
            foreach (Kingdom v in vassals)
            {
                if (v == pSurvivor || !v.isAlive()) continue;
                if (Vassals.IsVassal(pSurvivor)) Vassals.Release(v);
                else Vassals.MakeVassal(pSurvivor, v, Integration.Get(v));
            }
            AfterChange(pAbsorbed, pSurvivor);
            return null;
        }

        // 原版仅在首都丢失时另选，指定的首都不会被改回；君主随迁，新都城主留任
        public static string MoveCapital(City pCity)
        {
            if (pCity == null || pCity.isRekt() || pCity.kingdom == null || pCity.kingdom.isRekt() || pCity.kingdom.isNeutral()) return "vd_tip_invalid";
            Kingdom k = pCity.kingdom;
            if (pCity.isCapitalCity()) return "vd_tip_already_capital";
            k.setCapital(pCity);
            if (k.hasKing() && k.king.isAlive() && k.king.city != pCity) k.king.joinCity(pCity);
            Parliament.Forget(k);
            foreach (City c in k.getCities()) c.getLoyalty(true);
            WorldLogs.Add(WorldLogs.CapitalMoved, pCity.last_city_center, k.king, new[] { k.data.name, pCity.data.name }, new[] { k, k });
            return null;
        }

        static void AfterChange(Kingdom pFrom, Kingdom pTo)
        {
            if (Settings.GovernmentAutoEnabled)
            {
                if (pFrom.isAlive()) Government.Update(pFrom);
                Government.Update(pTo);
            }
            Vassals.Refresh();
        }
    }
}
