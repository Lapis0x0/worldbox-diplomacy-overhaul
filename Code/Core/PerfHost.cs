namespace DiplomacyOverhaul.Perf
{
    // 性能优化对所在模组的全部依赖。独立的性能优化模组在 packages/performance-overhaul/Code/PerfHost.cs 里有自己的一份
    public static class PerfHost
    {
        public const string Name = "外交大修";

        public static bool Enabled => Settings.PerfEnabled;

        // 单项优化在设置里有没有被关掉（设置面板里画面刷新降频、事件提示上限各有一个开关）
        public static bool Allowed(string pOpt) =>
            pOpt == nameof(Opt.visual_throttle) ? Tune.Throttle.On : pOpt == nameof(Opt.history_hud_cap) ? Tune.HistoryCap.On : true;

        // 对照验证的结果写进开发命令的输出
        public static void Log(string pLine) => Dev.Log(pLine);
    }
}
