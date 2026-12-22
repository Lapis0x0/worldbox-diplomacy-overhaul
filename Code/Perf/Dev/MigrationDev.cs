using System;
using System.Linq;

namespace DiplomacyOverhaul.Perf
{
    static class MigrationDev
    {
        public static void Run(string[] a)
        {
            string mode = a.Length > 1 ? a[1] : "show";
            if (mode == "empty")
            {
                City c = World.world.cities.FirstOrDefault(x => x.isAlive() && x.name == a[2]) ?? throw new ArgumentException("没有城市 " + a[2]);
                int keep = int.Parse(a[3]);
                foreach (Actor u in c.units.ToList().Skip(keep))
                    if (!u.isRekt()) u.dieSimpleNone();
                Dev.Log($"@migrate empty {c.name} keep={keep}");
                return;
            }
            Kingdom k = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (mode == "run")
            {
                int gold = Treasury.Get(k);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                int moved = Migration.Update(k);
                Dev.Log($"@migrate run {k.data.name} moved={moved} paid={gold - Treasury.Get(k)} ms={sw.Elapsed.TotalMilliseconds:F1}");
                return;
            }
            Dev.Log($"@migrate {k.data.name} year={Date.getCurrentYear()} policy={Policies.Value(k, Policies.Migration)} treasury={Treasury.Get(k)} last={Ledger.LastYear(k, Ledger.Flow.Migration)} "
                + string.Join(" ", k.getCities().OrderBy(c => c != k.capital).Select(c =>
                    $"{c.name}:{c.getPopulationPeople()}/{Migration.Capacity(c)}({c.units.Count(u => u.current_zone?.city == c)})")));
        }
    }
}
