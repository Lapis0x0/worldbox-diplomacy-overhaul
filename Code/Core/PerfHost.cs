namespace DiplomacyOverhaul.Perf
{
    // 性能优化模块的宿主接口；独立优化包在 packages/performance-overhaul/Code/PerfHost.cs 中提供对应实现
    public static class PerfHost
    {
        public const string Name = "外交大修";

        public static bool Enabled => Settings.PerfEnabled;

        public static bool Allowed(string pOpt) =>
            pOpt == nameof(Opt.visual_throttle) ? Tune.Throttle.On : pOpt == nameof(Opt.history_hud_cap) ? Tune.HistoryCap.On : true;

        public static void Log(string pLine) => Dev.Log(pLine);
    }
}
