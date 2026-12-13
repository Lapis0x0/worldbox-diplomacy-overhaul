using System;
using HarmonyLib;

namespace DiplomacyOverhaul.Perf
{
    // 原版每次新消息会重置滑出中条目的计时导致积压，此处限制滑出队列上限并直接回收超额条目
    [HarmonyPatch(typeof(HistoryHud), "newText")]
    static class HistoryHudCap
    {
        const int Visible = 10;
        const int Leaving = 3;

        static void Prefix(HistoryHud __instance)
        {
            if (!Opt.history_hud_cap) return;
            try
            {
                var items = __instance._history_items;
                while (items.Count >= Visible + Leaving) __instance.makeInactive(items[0]);
            }
            catch (Exception e) { Perf.Fail(nameof(Opt.history_hud_cap), e); }
        }
    }
}
