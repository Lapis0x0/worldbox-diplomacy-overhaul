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

        // 年结算按王国 ID 分摊到 12 个月
        const string KeySettled = "vd_year_settled";

        // 顺序即依赖：改革经费在军饷后拨付并计入本年账目，封账前须结清军饷，军械优先于营建支出
        static readonly (Sys sys, string name, Action<Kingdom> settle)[] YearSteps =
        {
            (Sys.Government, "Regime", Regime.YearEnd),
            (Sys.Government, "Government", Government.YearEnd),
            (Sys.Cycle, "Cycle", Cycle.YearEnd),
            (Sys.Vassal, "Integration", Integration.YearEnd),
            (Sys.Vassal, "CivilWars", CivilWars.YearEnd),
            (Sys.Vassal, "Territory", Territory.YearEnd),
            (Sys.Vassal, "Assimilation", Assimilation.YearEnd),
            (Sys.Economy, "Tribute", Treasury.CollectTribute),
            (Sys.Economy, "Treasury", Treasury.YearEnd),
            (Sys.Reform, "Reforms", Reforms.YearEnd),
            (Sys.Economy, "Migration", k => Migration.Update(k)),
            (Sys.Economy, "Ledger", Ledger.CloseYear),
            (Sys.Military, "Training", Training.YearEnd),
            (Sys.Military, "Armory", Armory.YearEnd),
            (Sys.Economy, "Buildings", Buildings.YearEnd),
            (Sys.Economy, "Works", Works.YearEnd),
            (Sys.Parliament, "Parliament", Parliament.YearEnd),
            (Sys.Situation, "Situations", Situations.YearEnd)
        };

        static int SettleMonth(Kingdom pKingdom) => (int)(pKingdom.id % 12) + 1;

        static void SettleDue()
        {
            int year = Date.getCurrentYear(), month = Date.getCurrentMonth();
            Each(k =>
            {
                k.data.get(KeySettled, out int done, year - 1);
                if (done >= year || (month < SettleMonth(k) && done >= year - 1)) return;
                YearEnd(k);
                k.data?.set(KeySettled, year);
            });
        }

        // 结算途中可能立国或亡国，遍历名单副本并逐国核对存活
        internal static void Each(Action<Kingdom> pAction)
        {
            foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
                if (Active(k)) pAction(k);
        }

        static bool Active(Kingdom k) => k?.data != null && k.isAlive() && k.isCiv();

        internal static void YearEnd(Kingdom pKingdom)
        {
            foreach (var (sys, name, settle) in YearSteps)
            {
                if (!Active(pKingdom)) return;
                Run(sys, name, () => settle(pKingdom), pKingdom);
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

        static void Run(Sys pSys, string pName, Action pUpdate, Kingdom pKingdom = null)
        {
            if (!Safety.On(pSys)) return;
            long start = Perf.Dev.Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            try { pUpdate(); }
            catch (Exception e) { Safety.Fail(pSys, $"定期更新 {pName}", e); }
            if (Perf.Dev.Enabled) Perf.Dev.Timed("clock." + pName, start, pKingdom);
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
