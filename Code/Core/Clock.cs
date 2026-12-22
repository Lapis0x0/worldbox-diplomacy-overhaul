using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DiplomacyOverhaul
{
    public static class Clock
    {
        public const double YearLength = 60.0;
        public const double MonthLength = 5.0;

        // 读档或切换世界后世界时间可能回退，回退时视为到期
        public static bool Due(ref double pLast, double pInterval)
        {
            double now = World.world.getCurWorldTime();
            if (pLast >= 0 && now >= pLast && now - pLast < pInterval) return false;
            pLast = now;
            return true;
        }

        // 年结算按王国 ID 分摊到 12 个月；非分批触发时 Settling() 返回全部王国
        const string KeySettled = "vd_year_settled";
        static List<Kingdom> _batch;

        internal static List<Kingdom> Settling() =>
            _batch != null ? new List<Kingdom>(_batch) : new List<Kingdom>(World.world.kingdoms);

        static int SettleMonth(Kingdom pKingdom) => (int)(pKingdom.id % 12) + 1;

        static void SettleDue()
        {
            int year = Date.getCurrentYear(), month = Date.getCurrentMonth();
            var due = new List<Kingdom>();
            try
            {
                foreach (Kingdom k in World.world.kingdoms)
                {
                    if (k?.data == null || !k.isAlive()) continue;
                    k.data.get(KeySettled, out int done, year - 1);
                    if (done >= year || (month < SettleMonth(k) && done >= year - 1)) continue;
                    due.Add(k);
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError("[外交大修] 年结算排期出错：" + e);
                return;
            }
            if (due.Count == 0) return;
            _batch = due;
            try { Yearly(); }
            finally { _batch = null; }
            foreach (Kingdom k in due)
                if (k.data != null) k.data.set(KeySettled, year);
        }

        static Kingdom _settling;

        internal static void Yearly()
        {
            List<Kingdom> all = Settling();
            List<Kingdom> saved = _batch;
            try
            {
                foreach (Kingdom k in all)
                {
                    if (k?.data == null || !k.isAlive()) continue;
                    _batch = new List<Kingdom> { k };
                    _settling = k;
                    Run(Sys.Government, "Regime", Regime.UpdateAll);
                    Run(Sys.Government, "Government", Government.UpdateAll);
                    Run(Sys.Cycle, "Cycle", Cycle.UpdateAll);
                    Run(Sys.Vassal, "Integration", Integration.UpdateAll);
                    Run(Sys.Vassal, "CivilWars", CivilWars.UpdateAll);
                    Run(Sys.Vassal, "Territory", Territory.UpdateAll);
                    Run(Sys.Vassal, "Assimilation", Assimilation.UpdateAll);
                    Run(Sys.Economy, "Tribute", Treasury.CollectAll);
                    Run(Sys.Economy, "Treasury", Treasury.UpdateAll);
                    // 发完军饷后拨付改革经费，计入本年账目
                    Run(Sys.Reform, "Reforms", Reforms.UpdateAll);
                    Run(Sys.Economy, "Migration", Migration.UpdateAll);
                    // 军饷结算后封账，使本年账目包含军饷支出
                    Run(Sys.Economy, "Ledger", Ledger.CloseYear);
                    Run(Sys.Military, "Armory", Armory.UpdateAll);
                    Run(Sys.Economy, "Buildings", Buildings.UpdateAll);
                    // 军械优先支出，营建使用剩余预算
                    Run(Sys.Economy, "Works", Works.UpdateAll);
                    Run(Sys.Parliament, "Parliament", Parliament.UpdateAll);
                    Run(Sys.Situation, "Situations", Situations.UpdateAll);
                }
            }
            finally
            {
                _batch = saved;
                _settling = null;
            }
        }

        internal static void Monthly()
        {
            Run(Sys.Parliament, "Branches", () => Branches.Settle(true));
            Run(Sys.Vassal, "Vassals", Vassals.SyncAllWars);
            Run(Sys.Military, "Guard", Guard.Rebalance);
            Run(Sys.Military, "GuardAI", GuardAI.UpdateAll);
            Run(Sys.Military, "ArmoryCities", Armory.UpdateCities);
            Run(Sys.Situation, "Situations", Situations.MonthlyAll);
        }

        static void Run(Sys pSys, string pName, Action pUpdate)
        {
            if (!Safety.On(pSys)) return;
            long start = Perf.Dev.Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            try { pUpdate(); }
            catch (Exception e) { Safety.Fail(pSys, $"定期更新 {pName}", e); }
            if (Perf.Dev.Enabled) Perf.Dev.Timed("clock." + pName, start, _settling);
        }

        [SafeBy("Run 逐个系统兜住")]
        [HarmonyPatch(typeof(WarManager), nameof(WarManager.update))]
        static class Patch_Month
        {
            static double _last = -1;

            static void Postfix()
            {
                if (!Due(ref _last, MonthLength)) return;
                Monthly();
                SettleDue();
            }
        }
    }
}
