using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace DiplomacyOverhaul.Perf
{
    // 开发命令 branch：查看支系、自查、造分裂和合并的局面
    static class BranchDev
    {
        public static void Run(string[] a)
        {
            string op = a.Length > 1 ? a[1] : "stats";
            Kingdom k = a.Length > 2 && op != "check" && op != "clan" ? Dev.FindKingdom(a[2]) : null;
            switch (op)
            {
                case "stats": Stats(); break;
                case "list":
                    foreach (Branch b in Branches.All().Where(b => k == null || b.kingdom == k.id).OrderBy(b => b.clan.id).ThenBy(b => b.id)) Print(b);
                    break;
                case "clan":
                    // branch clan <氏族名的一部分>
                    foreach (Branch b in Branches.All().Where(b => b.clan.name.Contains(a[2])).OrderBy(b => b.id)) Print(b);
                    break;
                case "split":
                {
                    // branch split <国家> <氏族名的一部分> [城数]：这一家带着城自立，不写城数是全部带走（首都不算）
                    var pc = Parliament.Clans(k).Where(c => !c.ruling && c.clan.name.Contains(a[3])).OrderByDescending(c => c.cities.Count).FirstOrDefault();
                    if (pc == null) { Dev.Log("! 没有这一家"); break; }
                    int n = a.Length > 4 ? int.Parse(a[4]) : pc.cities.Count;
                    List<City> cities = pc.cities.Where(c => !c.isCapitalCity() && c.leader != null).Take(n).ToList();
                    Actor leader = cities[0].leader;
                    cities[0].removeLeader();
                    Kingdom made = cities[0].makeOwnKingdom(leader, true);
                    leader.joinCity(cities[0]);
                    foreach (City c in cities.Skip(1)) c.joinAnotherKingdom(made, false, true);
                    Dev.Log($"  {pc.clan.name}{(pc.cadet ? "[宗室]" : "")} 带 {cities.Count} 城自立为 {made.data.name} id={made.id}");
                    break;
                }
                case "annex":
                    // branch annex <国家> <被并国家>
                    Dev.Log("  " + (CityActions.Annex(k, Dev.FindKingdom(a[3])) ?? "并入"));
                    break;
                default: Dev.Log("! 没有 branch " + op); break;
                case "settle":
                    Branches.Settle(true);
                    break;
                case "bench":
                {
                    var sw = Stopwatch.StartNew();
                    for (int i = 0; i < 20; i++) Branches.Settle(true);
                    Dev.Log($"@bench branch.settle {sw.Elapsed.TotalMilliseconds / 20:F3}");
                    break;
                }
                case "check":
                {
                    Branches.Settle(true);
                    string before = Dump();
                    Branches.Settle(true);
                    Branches.Settle(false);
                    List<string> bad = Branches.Check(a.Length > 2 ? int.Parse(a[2]) : 20, new System.Random(1));
                    if (Dump() != before) bad.Add("连着认两次，结果不一样");
                    // 重新从存档数据读一遍，应当和内存里一样
                    Branches.ResetSession();
                    string[] x = before.Split('\n'), y = Dump().Split('\n');
                    foreach (string s in x.Except(y).Concat(y.Except(x))) bad.Add("重新读取后不一样：" + s);
                    Dev.Log($"@branch check {(bad.Count == 0 ? "ok" : "✗ " + bad.Count)}");
                    foreach (string s in bad.Take(20)) Dev.Log("  ✗ " + s);
                    break;
                }
            }
        }

        static string Dump() => string.Join("\n", Branches.All().OrderBy(b => b.id).Select(b =>
            $"{b.id} {b.kingdom} {b.cadet} {b.parent} {b.dormant} {b.voice} {b.x:F2} {b.y:F2} {b.voiceSince} {b.memories.Count}"));

        static void Stats()
        {
            List<Branch> all = Branches.All().ToList();
            int clans = all.Select(b => b.clan).Distinct().Count();
            int multi = all.Where(b => b.Active).GroupBy(b => b.clan).Count(g => g.Select(b => b.kingdom).Distinct().Count() > 1);
            int gone = all.Count(b => !(World.world.kingdoms.get(b.kingdom)?.isAlive() ?? false));
            Dev.Log($"@branch year={Date.getCurrentYear()} clans={World.world.clans.Count} 有支系={clans} 支系={all.Count} 有城={all.Count(b => b.Active)} 休眠={all.Count(b => !b.Active)} 宗室={all.Count(b => b.cadet)} 跨国氏族={multi} 国已亡={gone} 恩怨={all.Sum(b => b.memories.Count)} 最大序号={(all.Count > 0 ? all.Max(b => b.Seq) : 0)}");
        }

        static void Print(Branch b)
        {
            Kingdom k = World.world.kingdoms.get(b.kingdom);
            Dev.Log($"  {b.clan.name}#{b.Seq}{(b.cadet ? "[宗室]" : "")} id={b.id} 在 {k?.data?.name ?? "亡国 " + b.kingdom} {(b.Active ? b.size + " 城" : "休眠自 " + b.dormant)} 母支={b.parent} 占主导={World.world.units.get(b.voice)?.getName()} 立场=({b.x:F2},{b.y:F2}) 自 {b.voiceSince} 恩怨={b.memories.Count}");
        }
    }
}
