using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Ledger
    {
        // Tax 记录城主上缴全额（含国王分成与 Lost 损耗）
        public enum Flow
        {
            Tax,
            Tribute,
            Reparations,
            King,
            Overlord,
            Guard,
            Arms,
            Plots,
            ReparationsPaid,
            Works,
            Lost,
            Reform,
            Migration,
            Training
        }

        static readonly int Count = System.Enum.GetValues(typeof(Flow)).Length;
        const string KeyThis = "vd_ledger_";
        const string KeyLast = "vd_ledger_last_";
        const string KeyClosed = "vd_ledger_closed";
        const string KeyCityThis = "vd_ledger_tax";
        const string KeyCityLast = "vd_ledger_tax_last";
        const string KeyLog = "vd_ledger_log";
        const int LogMax = 20;

        public static void Record(Kingdom pKingdom, Flow pFlow, int pAmount)
        {
            if (pAmount == 0 || pKingdom?.data == null) return;
            string key = KeyThis + (int)pFlow;
            pKingdom.data.get(key, out int v, 0);
            pKingdom.data.set(key, v + pAmount);
        }

        public static void RecordTax(City pCity, int pAmount)
        {
            if (pAmount <= 0 || pCity?.data == null) return;
            Record(pCity.kingdom, Flow.Tax, pAmount);
            pCity.data.get(KeyCityThis, out int v, 0);
            pCity.data.set(KeyCityThis, v + pAmount);
        }

        public static bool HasLastYear(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyClosed, out bool closed, false);
            return closed;
        }

        public static int LastYear(Kingdom pKingdom, Flow pFlow)
        {
            pKingdom.data.get(KeyLast + (int)pFlow, out int v, 0);
            return Mathf.Max(0, v);
        }

        public static int ThisYear(Kingdom pKingdom, Flow pFlow)
        {
            pKingdom.data.get(KeyThis + (int)pFlow, out int v, 0);
            return v;
        }

        public static int LastYear(City pCity)
        {
            pCity.data.get(KeyCityLast, out int v, 0);
            return v;
        }

        const string KeyIncome = "vd_income_avg", KeyIncomeYears = "vd_income_years";
        const float IncomeWeight = 0.2f;

        // 常年净收入：赔款与一次性开支不计。头几年按已有年数平均，避免首年数值长期主导
        static void AverageIncome(Kingdom k)
        {
            int net = ThisYear(k, Flow.Tax) + ThisYear(k, Flow.Tribute) - ThisYear(k, Flow.King) - ThisYear(k, Flow.Lost)
                      - ThisYear(k, Flow.Overlord) - ThisYear(k, Flow.Reform) - ThisYear(k, Flow.Migration);
            k.data.get(KeyIncome, out float avg, 0f);
            int years = IncomeYears(k) + 1;
            k.data.set(KeyIncome, Mathf.Lerp(avg, net, Mathf.Max(IncomeWeight, 1f / years)));
            k.data.set(KeyIncomeYears, years);
        }

        public static int IncomeYears(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyIncomeYears, out int years, 0);
            return years;
        }

        public static float AverageNet(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyIncome, out float v, 0f);
            return Mathf.Max(0f, v);
        }

        public static void CloseYear(Kingdom k)
        {
            AverageIncome(k);
            for (int i = 0; i < Count; i++)
            {
                k.data.get(KeyThis + i, out int v, 0);
                if (v != 0) k.data.set(KeyLast + i, v);
                else k.data.removeInt(KeyLast + i);
                k.data.removeInt(KeyThis + i);
            }
            k.data.set(KeyClosed, true);
            foreach (City c in k.getCities())
            {
                if (c?.data == null) continue;
                c.data.get(KeyCityThis, out int v, 0);
                if (v != 0) c.data.set(KeyCityLast, v);
                else c.data.removeInt(KeyCityLast);
                c.data.removeInt(KeyCityThis);
            }
        }

        public struct Entry
        {
            public int year;
            public string key;
            public string name;
            public int amount;
        }

        // 开发命令模拟议会期间屏蔽账簿写入
        internal static bool Muted;

        public static void Log(Kingdom pKingdom, string pKey, string pName = "", int pAmount = 0)
        {
            if (Muted || pKingdom?.data == null) return;
            pKingdom.data.get(KeyLog, out string log, "");
            string line = Date.getCurrentYear() + "\t" + pKey + "\t" + (pName ?? "").Replace("\t", " ").Replace("\n", " ") + "\t" + pAmount;
            var lines = new List<string> { line };
            if (!string.IsNullOrEmpty(log)) lines.AddRange(log.Split('\n'));
            if (lines.Count > LogMax) lines.RemoveRange(LogMax, lines.Count - LogMax);
            pKingdom.data.set(KeyLog, string.Join("\n", lines));
        }

        public static List<Entry> Entries(Kingdom pKingdom)
        {
            var list = new List<Entry>();
            pKingdom.data.get(KeyLog, out string log, "");
            if (string.IsNullOrEmpty(log)) return list;
            foreach (string line in log.Split('\n'))
            {
                string[] p = line.Split('\t');
                if (p.Length < 4 || !int.TryParse(p[0], out int year) || !int.TryParse(p[3], out int amount)) continue;
                list.Add(new Entry { year = year, key = p[1], name = p[2], amount = amount });
            }
            return list;
        }

        public static void GuardPayChanged(Kingdom pKingdom, bool pWasUnpaid, bool pUnpaid)
        {
            if (pWasUnpaid == pUnpaid) return;
            Log(pKingdom, pUnpaid ? "vd_ledger_guard_unpaid" : "vd_ledger_guard_paid");
        }

        public static void VassalJoined(Kingdom pLord, Kingdom pVassal)
        {
            Log(pLord, "vd_ledger_vassal_joined", pVassal.data.name);
            Log(pVassal, "vd_ledger_became_vassal", pLord.data.name);
        }

        public static void VassalLeft(Kingdom pLord, Kingdom pVassal)
        {
            if (pLord == null || !pLord.isAlive() || pVassal == null || !pVassal.isAlive()) return;
            Log(pLord, "vd_ledger_vassal_left", pVassal.data.name);
            Log(pVassal, "vd_ledger_left_lord", pLord.data.name);
        }
    }
}
