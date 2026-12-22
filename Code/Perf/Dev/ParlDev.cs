using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    static class ParlDev
    {
        public static void Run(string[] a)
        {
            switch (a.Length > 1 ? a[1] : "list")
            {
                case "open": Open(a); break;
                case "tribute": Tribute(a); break;
                case "lock": Lock(a); break;
                case "trait": Trait(a); break;
                case "rel": Rel(a); break;
                case "election": OpenElection(a); break;
                case "vote": Vote(a); break;
                case "renown": Renown(a); break;
                case "bill": TestBill(a); break;
                case "grievance": Grievance(a); break;
                case "loyalty": Loyalty(a); break;
                case "set": SetPolicy(a); break;
                case "boats": Boats(a); break;
                case "regime": Regimes(a); break;
                case "stats": Stats(a); break;
                case "sim": Sim(a); break;
                case "draft": Draft(a); break;
                case "session": Session(a, true); break;
                case "show": Session(a, false); break;
                case "blocs": BlocList(a); break;
                case "bloc":
                    {
                        Kingdom kb = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
                        var bs = Blocs.Of(kb, Parliament.Clans(kb)).OrderByDescending(x => x.seats).ToList();
                        int n = a.Length > 3 && int.TryParse(a[3], out int i) ? i - 1 : 0;
                        if (n < 0 || n >= bs.Count) throw new System.Exception($"{kb.data.name} 只有 {bs.Count} 个集团");
                        BlocWindow.Open(kb, bs[n].Key);
                        Dev.Log($"@bloc {kb.data.name} {Blocs.Name(bs[n])} 议席={bs[n].seats} 家={bs[n].members.Count}");
                        break;
                    }
                case "tally":
                    Dev.Log($"@tally year={Date.getCurrentYear()} bills={Parliament.DevBills} passed={Parliament.DevPassed}");
                    if (a.Length > 2 && a[2] == "reset") Parliament.DevBills = Parliament.DevPassed = 0;
                    break;
                case "found": Found(a); break;
                case "court": Court(a); break;
                case "courts":
                    if (a.Length > 2 && a[2] == "reset") { Blocs.DevCourts.Clear(); break; }
                    foreach (Kingdom kk in World.world.kingdoms.Where(x => x.isAlive() && x.isCiv()).OrderByDescending(x => x.countCities()))
                    {
                        if (!Blocs.DevCourts.TryGetValue(kk.id, out var c)) continue;
                        int voices = Parliament.Clans(kk).Count;
                        Dev.Log($"  {kk.data.name} ({voices}家) 发起={c.started} 完成={c.done} 维系={c.keep} 入伙={c.joined} 结党={c.founded} 挖角={c.poached} | 差入伙线={c.belowLine}(平均差 {(c.belowLine > 0 ? c.gap / c.belowLine : 0):0.0}) 差跳槽={c.switchFail} 已满={c.capped} | 合流发起={c.mergeStarted} 合流={c.merged}");
                    }
                    break;
                case "leave": LeaveBloc(a); break;
                case "place": Place(a); break;
                case "join": JoinBloc(a); break;
                default: List(a); break;
            }
        }

        static void Open(string[] a)
        {
            Kingdom target = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            SelectedMetas.selected_kingdom = target;
            if (a.Length > 4) ParliamentWindow._open = a[4];
            if (a.Length > 3) ParliamentWindow.Open(target, (PolicyTab)System.Enum.Parse(typeof(PolicyTab), a[3], true));
            else ParliamentWindow.Open(target);
        }

        static void Tribute(string[] a)
        {
            foreach (Kingdom k in World.world.kingdoms.Where(k => k.isAlive() && k.isCiv()).OrderByDescending(k => k.countCities()))
            {
                k.data.get(Policies.Tax, out int tax, -1);
                k.data.get("vd_tribute_restored", out bool restored, false);
                string trait = k.hasTrait("tax_rate_tribute_low") ? "low" : k.hasTrait("tax_rate_tribute_high") ? "high" : "-";
                int dissent = 0;
                foreach (City c in k.getCities()) dissent += Parliament.CityLoyalty(c);
                Dev.Log($"  {k.data.name}: tax={tax} trait={trait} restored={restored} rate={k.getTaxRateTribute():F2} vassalTax={Policies.VassalTaxRate(k):F2} dissent={dissent}");
            }
        }

        static void Lock(string[] a)
        {
            Kingdom target = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            Policy policy = a.Length > 3 ? Policies.Get(a[3]) : null;
            if (target == null || policy == null) { Dev.Log("! 用法：parl lock <国家> <政策 id>"); return; }
            Parliament.SetLocked(target, policy, !Parliament.Locked(target, policy));
            Dev.Log($"{target.data.name} {policy.id} locked={Parliament.Locked(target, policy)}");
        }

        static void Trait(string[] a)
        {
            if (a.Length == 2)
            {
                var count = new Dictionary<string, int>();
                int total = 0;
                foreach (Kingdom k in World.world.kingdoms.Where(k => k.isAlive() && k.isCiv()))
                    foreach (ParliamentClan c in Parliament.Clans(k))
                    {
                        total++;
                        foreach (ClanTrait t in c.clan.getTraits().Where(t => t.group_id == Politics.GroupId))
                            count[t.id] = (count.TryGetValue(t.id, out int n) ? n : 0) + 1;
                    }
                Dev.Log($"  clans={total} " + string.Join(" ", count.Select(p => $"{p.Key}={p.Value}")));
                return;
            }
            Kingdom target = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            ParliamentClan pc = target != null && a.Length > 3
                ? Parliament.Clans(target).FirstOrDefault(c => c.clan.name.Contains(a[3])) : null;
            if (pc == null) { Dev.Log("! 用法：parl trait <国家> <氏族名> [vd_conservative|vd_radical|vd_central|vd_local|clear]"); return; }
            if (a.Length > 4)
            {
                if (a[4] == "open")
                {
                    SelectedMetas.selected_clan = pc.clan;
                    ScrollWindow.showWindow("clan");
                    return;
                }
                if (a[4] == "clear")
                    foreach (string id in new[] { Politics.Conservative, Politics.Radical, Politics.Central, Politics.Local })
                        pc.clan.removeTrait(id);
                else pc.clan.addTrait(a[4], true);
                pc = Parliament.Clans(target).First(c => c.clan == pc.clan && c.cadet == pc.cadet);
            }
            string traits = string.Join(",", pc.clan.getTraits().Where(t => t.group_id == Politics.GroupId).Select(t => t.id));
            Dev.Log($"  {pc.clan.name} traits=[{traits}] stance=({pc.x:F2},{pc.y:F2}) {pc.faction}");
        }

        static void Rel(string[] a)
        {
            Kingdom target = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (target == null) { Dev.Log("! 用法：parl rel [国家] [open <氏族名>]"); return; }
            var clans = Parliament.Clans(target);
            if (a.Length > 4 && a[3] == "open")
            {
                ParliamentClan pick = clans.FirstOrDefault(c => c.clan.name.Contains(a[4])) ?? clans.First();
                SelectedMetas.selected_clan = pick.clan;
                ScrollWindow.showWindow("clan");
                return;
            }
            Dev.Log($"  {target.data.name} year={Date.getCurrentYear()}");
            foreach (ParliamentClan from in clans)
            {
                Dev.Log($"  {from.clan.name}{(from.ruling ? "[王室]" : from.cadet ? "[宗室]" : "")} ({from.x:F2},{from.y:F2}) voice={from.voice?.getName()}");
                foreach (ParliamentClan to in clans)
                {
                    if (to == from) continue;
                    Relations.Opinion o = Relations.Of(from, to);
                    Dev.Log($"    → {to.clan.name}{(to.cadet ? "[宗室]" : "")}: {o.Total} (政见 {o.ideology} 挚友 {o.friend} 联姻 {o.marriage} 邻里 {o.neighbor} 门户 {o.rivalry} 同集团 {o.allied} 恩情 {o.favor} 积怨 {o.grudge})");
                }
            }
        }

        static ParliamentClan Pick(List<ParliamentClan> pClans, string pName) =>
            pClans.FirstOrDefault(c => c.clan.name.Contains(pName) && !c.cadet) ?? pClans.FirstOrDefault(c => c.clan.name.Contains(pName));

        static float Strife(List<Bloc> pBlocs, int pTotal)
        {
            float sum = 0f;
            for (int i = 0; i < pBlocs.Count; i++)
                for (int j = i + 1; j < pBlocs.Count; j++)
                {
                    float w = 0f, neg = 0f;
                    foreach (ParliamentClan x in pBlocs[i].members)
                        foreach (ParliamentClan y in pBlocs[j].members)
                        {
                            float ww = x.seats * y.seats;
                            w += 2f * ww;
                            neg += ww * (Mathf.Max(0, -Relations.Value(x, y)) + Mathf.Max(0, -Relations.Value(y, x)));
                        }
                    if (w > 0f) sum += neg / w * Mathf.Min(pBlocs[i].seats, pBlocs[j].seats) / Mathf.Max(1, pTotal);
                }
            return sum;
        }

        static void BlocList(string[] a)
        {
            if (a.Length > 2 && a[2] == "all")
            {
                int kingdoms = 0, withBlocs = 0, count = 0, cross = 0;
                float grudge = 0f, hostile = 0f;
                foreach (Kingdom kk in World.world.kingdoms.Where(x => x.isAlive() && x.isCiv()).OrderByDescending(x => x.countCities()))
                {
                    var cs = Parliament.Clans(kk);
                    if (cs.Count < 2) continue;
                    kingdoms++;
                    var bs = Blocs.Of(kk, cs);
                    float wsum = 0f, wneg = 0f;
                    foreach (ParliamentClan x in cs)
                        foreach (ParliamentClan y in cs)
                        {
                            if (x == y) continue;
                            Relations.Opinion o = Relations.Of(x, y);
                            grudge += -o.grudge;
                            float w = x.seats * y.seats;
                            wsum += w;
                            wneg += w * Mathf.Max(0, -o.Total);
                        }
                    if (wsum > 0f) hostile += wneg / wsum;
                    if (bs.Count == 0) continue;
                    withBlocs++;
                    int total = Parliament.TotalSeats(cs);
                    var parts = new List<string>();
                    foreach (Bloc b in bs)
                    {
                        count++;
                        bool mixed = b.members.Any(m => m.faction != b.members[0].faction);
                        if (mixed) cross++;
                        parts.Add($"{Blocs.Name(b)} {b.members.Count}家 {100f * b.seats / Mathf.Max(1, total):0}%{(mixed ? " 跨" : "")}");
                    }
                    Dev.Log($"  {kk.data.name}{(Government.IsRepublic(kk) ? "[共和]" : "")} ({cs.Count}家) 党争={Strife(bs, total):0.0}: {string.Join(" | ", parts)}");
                    for (int i = 0; i < bs.Count; i++)
                        for (int j = i + 1; j < bs.Count; j++)
                        {
                            float w = 0f, fav = 0f, gr = 0f;
                            foreach (ParliamentClan x in bs[i].members)
                                foreach (ParliamentClan y in bs[j].members)
                                {
                                    float ww = x.seats * y.seats;
                                    Relations.Opinion xy = Relations.Of(x, y), yx = Relations.Of(y, x);
                                    w += 2f * ww;
                                    fav += ww * (xy.Total + yx.Total);
                                    gr += ww * (xy.grudge + yx.grudge);
                                }
                            if (w > 0f)
                                Dev.Log($"    @pair {100f * bs[i].seats / Mathf.Max(1, total):0}%×{100f * bs[j].seats / Mathf.Max(1, total):0}% 好感={fav / w:0.0} 积怨={gr / w:0.0}");
                        }
                }
                Dev.Log($"@blocs kingdoms={kingdoms} with={withBlocs} blocs={count} cross={cross} grudge={grudge:0} hostile={hostile:0.0}");
                return;
            }
            Kingdom k = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (k == null) { Dev.Log("parl blocs [国家]"); return; }
            var clans = Parliament.Clans(k);
            var blocs = Blocs.Of(k, clans);
            Dev.Log($"  {k.data.name} raw={Blocs.Raw(k)}");
            foreach (Bloc b in blocs)
            {
                Dev.Log($"  {Blocs.Name(b)} #{b.id} 魁首={Name(b.leader)} seats={b.seats} 立场=({b.x:0.00},{b.y:0.00}) {b.faction}");
                foreach (ParliamentClan m in b.members) Dev.Log($"    {Name(m)} seats={m.seats} {m.faction} 好感={Blocs.Affinity(m, b):0.0}");
            }
            for (int i = 0; i < blocs.Count; i++)
                for (int j = i + 1; j < blocs.Count; j++)
                {
                    float w = 0f, total = 0f, grudge = 0f;
                    foreach (ParliamentClan x in blocs[i].members)
                        foreach (ParliamentClan y in blocs[j].members)
                        {
                            float ww = x.seats * y.seats;
                            Relations.Opinion xy = Relations.Of(x, y), yx = Relations.Of(y, x);
                            w += 2f * ww;
                            total += ww * (xy.Total + yx.Total);
                            grudge += ww * (xy.grudge + yx.grudge);
                        }
                    if (w > 0f) Dev.Log($"  @pair {Blocs.Name(blocs[i])}×{Blocs.Name(blocs[j])} 好感={total / w:0.0} 积怨={grudge / w:0.0}");
                }
            foreach (ParliamentClan pc in clans)
            {
                if (pc.voice == null) continue;
                Dev.Log($"  {Name(pc)} voice={pc.voice.getName()} 拉拢: {Blocs.DevPlan(pc.voice)} · 脱离: {Blocs.DevLeave(pc.voice)} · 合流: {Blocs.DevMerge(pc.voice)}");
            }
        }

        static void Found(string[] a)
        {
            Kingdom k = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (k == null || a.Length < 5) { Dev.Log("! 用法：parl found <国家> <氏族名> <氏族名>"); return; }
            var clans = Parliament.Clans(k);
            ParliamentClan x = Pick(clans, a[3]), y = Pick(clans, a[4]);
            if (x == null || y == null || x == y) { Dev.Log("  ! clan not found"); return; }
            var blocs = Blocs.Of(k, clans);
            Bloc bx = Blocs.Find(blocs, x);
            if (bx != null) Blocs.Join(k, bx, y);
            else Blocs.Found(k, x, y);
            Dev.Log($"  raw={Blocs.Raw(k)}");
        }

        static void Court(string[] a)
        {
            Kingdom k = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (k == null || a.Length < 5) { Dev.Log("! 用法：parl court <国家> <氏族名> <目标氏族名>"); return; }
            var clans = Parliament.Clans(k);
            ParliamentClan x = Pick(clans, a[3]), y = Pick(clans, a[4]);
            if (x?.voice == null || y?.voice == null || x == y) { Dev.Log("  ! clan not found"); return; }
            Dev.Log($"  before: {Name(y)}→{Name(x)} {Relations.Value(y, x)} raw={Blocs.Raw(k)}");
            bool ok = Blocs.CourtTo(x.voice, y.voice);
            clans = Parliament.Clans(k);
            x = Pick(clans, a[3]);
            y = Pick(clans, a[4]);
            Dev.Log($"  after({ok}): {Name(y)}→{Name(x)} {Relations.Value(y, x)} raw={Blocs.Raw(k)}");
        }

        static void LeaveBloc(string[] a)
        {
            Kingdom k = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (k == null || a.Length < 4) { Dev.Log("! 用法：parl leave <国家> <氏族名>"); return; }
            ParliamentClan x = Pick(Parliament.Clans(k), a[3]);
            if (x?.voice == null) { Dev.Log("  ! clan not found"); return; }
            Dev.Log($"  {Blocs.LeaveBloc(x.voice)} raw={Blocs.Raw(k)}");
        }

        // 按坐标图像素（0–130，左上为原点）改写神意，使氏族落在指定位置；不结算集团归属
        static void Place(string[] a)
        {
            Kingdom k = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (k == null || a.Length < 6) { Dev.Log("! 用法：parl place <国家> <氏族名> <图 x> <图 y>"); return; }
            List<ParliamentClan> clans = Parliament.Clans(k);
            ParliamentClan x = Pick(clans, a[3]);
            if (x?.branch == null) { Dev.Log("  ! clan not found"); return; }
            float sx = (65f - float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture)) / 56f, sy = (65f - float.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture)) / 56f;
            Parliament.SetGod(x, Parliament.Breakdown(k, clans, x), sx, sy);
            Dev.Log($"  {x.clan.name} -> ({sx:0.00},{sy:0.00})");
        }

        // 将氏族并入另一氏族所在的集团
        static void JoinBloc(string[] a)
        {
            Kingdom k = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (k == null || a.Length < 5) { Dev.Log("! 用法：parl join <国家> <氏族名> <集团成员氏族名>"); return; }
            List<ParliamentClan> clans = Parliament.Clans(k);
            ParliamentClan x = Pick(clans, a[3]), member = Pick(clans, a[4]);
            Bloc bloc = member == null ? null : Blocs.Find(Blocs.Of(k, clans), member);
            if (x == null || bloc == null) { Dev.Log("  ! clan or bloc not found"); return; }
            Blocs.GodJoin(k, bloc, x);
            Dev.Log($"  {x.clan.name} -> {Blocs.Name(bloc)}");
        }

        static void OpenElection(string[] a)
        {
            Kingdom target = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            SelectedMetas.selected_kingdom = target;
            ElectionWindow.Open(target);
        }

        static void Vote(string[] a)
        {
            Kingdom target = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            Election e = target != null ? Regime.Vote(target) : null;
            if (e == null) { Dev.Log("  ! no candidates"); return; }
            Dev.Log($"  [{target.id}] {target.data.name} republic={Government.IsRepublic(target)} years={Regime.YearsToElection(target)}");
            foreach (Candidate c in e.candidates)
                Dev.Log($"    {(c == e.winner ? "*" : " ")} {c.actor.getName()} ({c.clan.clan.name}) ability={Regime.Ability(c.actor)} renown={c.actor.renown} standing={Regime.Standing(c.actor):F0} incumbent={c.incumbent} votes={c.votes}");
        }

        static void Renown(string[] a)
        {
            var renown = new List<int>();
            var ability = new List<int>();
            foreach (City c in World.world.cities)
            {
                Actor l = c.leader;
                if (l == null || !l.isAlive()) continue;
                renown.Add(l.renown);
                ability.Add((int)(l.stats["diplomacy"] + l.stats["warfare"] + l.stats["stewardship"]));
            }
            foreach (Kingdom k in World.world.kingdoms)
                if (k.isAlive() && k.hasKing()) Dev.Log($"  king {k.data.name}: renown={k.king.renown}");
            renown.Sort(); ability.Sort();
            string Q(List<int> l) => l.Count == 0 ? "-" : $"min={l[0]} p25={l[l.Count / 4]} p50={l[l.Count / 2]} p75={l[l.Count * 3 / 4]} max={l[l.Count - 1]} n={l.Count}";
            Dev.Log("  leaders renown " + Q(renown));
            Dev.Log("  leaders ability " + Q(ability));
        }

        static void TestBill(string[] a)
        {
            Kingdom target = Dev.FindKingdom(a[2]);
            Policy policy = Policies.Get(a[3]);
            if (target == null || policy == null) { Dev.Log("  ! kingdom or policy not found"); return; }
            var bill = new Bill { policy = policy, option = int.Parse(a[4]) };
            var clans = Parliament.Clans(target);
            VoteResult r = Parliament.Vote(target, bill, clans);
            Dev.Log($"  {target.data.name} {policy.id} {policy.Get(target)} -> {bill.option} yes={r.yes} no={r.no} passes={Parliament.Passes(target, bill, r)}");
            int cur = policy.Get(target);
            foreach (ParliamentClan pc in clans)
                Dev.Log($"    {(r.votes[pc.Key] ? "yes" : "no ")} {Name(pc)} seats={pc.seats} ideal={Parliament.Ideal(target, pc, policy):0.00} gain={Parliament.Gain(target, clans, pc, policy, cur, bill.option):0.00}");
        }

        static void Grievance(string[] a)
        {
            Parliament.GrievancePerUnit = float.Parse(a[2]);
            Dev.Log($"  grievance per unit = {Parliament.GrievancePerUnit}");
        }

        static void Loyalty(string[] a)
        {
            int kingdoms = 0, cities = 0, localCities = 0, negative = 0, negativeLocal = 0;
            float grievance = 0f, dissent = 0f;
            var dist = Policies.All.ToDictionary(p => p.id, p => new int[p.count]);
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive() || !k.isCiv() || !k.hasCities()) continue;
                kingdoms++;
                foreach (Policy p in Policies.All) if (p.active && p.shown(k)) dist[p.id][p.Get(k)]++;
                var ruling = Parliament.RulingClan(k);
                foreach (City c in k.getCities())
                {
                    cities++;
                    bool neg = c.getCachedLoyalty() < 0;
                    if (neg) negative++;
                    if (c.isCapitalCity() || !c.hasLeader() || !c.leader.hasClan() || c.leader.clan == ruling) continue;
                    localCities++;
                    if (neg) negativeLocal++;
                    grievance += AssetManager.loyalty_library.get("loyalty_vd_grievance").calc(c);
                    dissent += Parliament.CityLoyalty(c);
                }
            }
            string tag = a.Length > 2 ? a[2] : "";
            Dev.Log($"@loyalty {tag} year={Date.getCurrentYear()} kingdoms={kingdoms} cities={cities} local={localCities} negative={negative} negativeLocal={negativeLocal}"
                + $" grievance={grievance / UnityEngine.Mathf.Max(1, localCities):F1} dissent={dissent / UnityEngine.Mathf.Max(1, localCities):F1}"
                + $" army={string.Join("/", dist[Policies.Army])} tax={string.Join("/", dist[Policies.Tax])}");
        }

        static void SetPolicy(string[] a)
        {
            Kingdom target = Dev.FindKingdom(a[2]);
            Policy policy = Policies.Get(a[3]);
            if (target == null || policy == null) { Dev.Log("  ! kingdom or policy not found"); return; }
            policy.Set(target, int.Parse(a[4]));
            Dev.Log($"  {target.data.name} {policy.id} = {policy.Get(target)}");
        }

        static void Boats(string[] a)
        {
            foreach (Kingdom k in World.world.kingdoms.OrderByDescending(k => k.countCities()).Take(a.Length > 2 ? int.Parse(a[2]) : 8))
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                var counts = new System.Collections.Generic.List<int>();
                foreach (City city in k.getCities())
                foreach (Building b in city.buildings)
                    if (b.component_docks != null && !b.isRekt()) counts.Add(b.component_docks.countBoatTypes(Policies.TransportBoat));
                var land = k.units.Where(u => u.isAlive() && !u.asset.is_boat).ToList();
                float damage = land.Count > 0 ? land.Average(u => u.stats["damage"]) : 0f;
                Dev.Log($"  {k.data.name} navy={Policies.Value(k, Policies.Navy)} docks={counts.Count} transports=[{string.Join(",", counts)}] landUnits={land.Count} avgDamage={damage:F1}");
            }
        }

        static void Regimes(string[] a)
        {
            var used = new System.Collections.Generic.Dictionary<string, List<string>>();
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive() || !k.isCiv() || !k.hasCities()) continue;
                RegimeNames.Rule r = RegimeNames.Of(k);
                if (r == null) continue;
                string key = RegimeNames.Key(r, Government.IsRepublic(k));
                if (!used.TryGetValue(key, out List<string> list)) used[key] = list = new List<string>();
                list.Add(k.data.name + "（" + Government.RulerTitle(k) + "）");
            }
            foreach (RegimeNames.Rule r in RegimeNames.Rules)
            {
                foreach (bool republic in new[] { false, true })
                {
                    string key = RegimeNames.Key(r, republic);
                    if (!LocalizedTextManager.stringExists(key)) continue;
                    used.TryGetValue(key, out List<string> list);
                    Dev.Log($"  {NeoModLoader.General.LM.Get(key)}（{r.id}）{list?.Count ?? 0}" + (list != null ? "：" + string.Join("、", list) : ""));
                }
            }
        }

        static void Stats(string[] a)
        {
            int n = 0;
            var counts = new System.Collections.Generic.Dictionary<string, int[]>();
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive() || !k.isCiv() || !k.hasCities()) continue;
                n++;
                foreach (Policy p in Policies.All)
                {
                    if (!p.shown(k)) continue;
                    if (!counts.TryGetValue(p.id, out int[] c)) counts[p.id] = c = new int[p.count];
                    c[p.Get(k)]++;
                }
            }
            Dev.Log($"  kingdoms={n} wars={World.world.wars.Count} year={Date.getCurrentYear()}");
            foreach (var pair in counts) Dev.Log($"    {pair.Key}: {string.Join(" / ", pair.Value)}");
        }

        static void Sim(string[] a)
        {
            int rounds = int.Parse(a[2]);
            Ledger.Muted = true;
            int bills = 0, passed = 0, none = 0;
            var moves = new System.Collections.Generic.Dictionary<string, int>();
            var final = Policies.All.ToDictionary(p => p.id, p => new int[p.count]);
            var factionSeats = new System.Collections.Generic.Dictionary<Faction, int>();
            var local = new System.Collections.Generic.List<(int dissent, int grievance, int seats)>();
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive() || !k.isCiv() || !k.hasCities()) continue;
                var clans = Parliament.Clans(k);
                var saved = Policies.All.Select(p => p.Get(k)).ToList();
                for (int r = 0; r < rounds; r++)
                {
                    Bill bill = Parliament.Draft(k, clans);
                    if (bill == null) { none++; continue; }
                    bills++;
                    if (Parliament.Passes(k, bill, Parliament.Vote(k, bill, clans)))
                    {
                        passed++;
                        bill.policy.Set(k, bill.option);
                        if (r >= rounds / 2) { string key = bill.policy.id; moves[key] = moves.TryGetValue(key, out int m) ? m + 1 : 1; }
                    }
                }
                foreach (Policy p in Policies.All) if (p.active && p.shown(k)) final[p.id][p.Get(k)]++;
                foreach (ParliamentClan pc in clans)
                {
                    factionSeats[pc.faction] = (factionSeats.TryGetValue(pc.faction, out int fs) ? fs : 0) + pc.seats;
                    if (pc.Local) { var l = Parliament.Loyalty(k, pc); local.Add((l.dissent, l.grievance, pc.seats)); }
                }
                for (int i = 0; i < Policies.All.Count; i++) if (Policies.All[i].Get(k) != saved[i]) Policies.All[i].Set(k, saved[i]);
            }
            Ledger.Muted = false;
            Dev.Log($"  bills={bills} passed={passed} none={none} passRate={(float)passed / UnityEngine.Mathf.Max(1, bills):F2}");
            Dev.Log("  late moves: " + string.Join(" ", moves.Select(m => m.Key + "=" + m.Value)));
            Dev.Log("  factions: " + string.Join(" ", factionSeats.Select(f => f.Key + "=" + f.Value)));
            foreach (var f in final) if (f.Value.Sum() > 0) Dev.Log($"    {f.Key}: {string.Join(" / ", f.Value)}");
            if (local.Count > 0)
            {
                int ls = UnityEngine.Mathf.Max(1, local.Sum(l => l.seats));
                var g = local.Select(l => l.grievance).OrderBy(v => v).ToList();
                Dev.Log($"  local={local.Count} dissent seatAvg={local.Sum(l => l.dissent * l.seats) / (float)ls:F1} grievance seatAvg={local.Sum(l => l.grievance * l.seats) / (float)ls:F1} min={g[0]} combined<=-50: {local.Count(l => l.grievance + l.dissent <= -50)}");
            }
        }

        static void Draft(string[] a)
        {
            foreach (Kingdom k in World.world.kingdoms.OrderByDescending(k => k.countCities()).Take(a.Length > 2 ? int.Parse(a[2]) : 20))
            {
                if (!k.isAlive() || !k.isCiv() || !k.hasCities()) continue;
                var clans = Parliament.Clans(k);
                Dev.Log($"## {k.data.name} cities={k.countCities()} seats={Parliament.TotalSeats(clans)} foreign={Parliament.KingdomForeign(k):F2} war={World.world.wars.hasWars(k)}");
                foreach (ParliamentClan pc in clans)
                {
                    Actor v = pc.voice;
                    string voice = v != null && v.isAlive()
                        ? $"voice[{Parliament.Personality(v)} {string.Join("/", new[] { "ambitious", "hotheaded", "deceitful", "content", "honest", "paranoid", "greedy" }.Where(v.hasTrait))} age={v.getAge()}]"
                        : "voice[none]";
                    var l = Parliament.Loyalty(k, pc);
                    Dev.Log($"  {Name(pc)} {voice} seats={pc.seats} stance=({pc.x:F2},{pc.y:F2}) coast={pc.coast:F2} foreign={pc.foreign:F2} far={pc.far:F2} promoted={pc.promoted:F2} dissent={l.dissent} grievance={l.grievance}");
                    Dev.Log("      ideal " + string.Join(" ", Policies.All.Where(p => p.active && p.shown(k)).Select(p => $"{p.id.Replace("vd_pol_", "")}={Parliament.Ideal(k, pc, p):F2}/{p.Get(k)}")));
                    foreach (var o in Parliament.Options(k, clans, pc).OrderByDescending(o => o.gain).Where(o => o.gain > 0f).Take(3))
                        Dev.Log($"      {o.bill.policy.id}->{o.bill.option} gain={o.gain:F2} margin={o.margin:F2}");
                }
            }
        }

        static void Session(string[] a, bool pRun)
        {
            Kingdom k = Dev.FindKingdom(a.Length > 2 ? a[2] : null);
            if (k == null) { Dev.Log("  ! kingdom not found"); return; }
            if (pRun)
            {
                Show(k);
                Parliament.Session(k);
                Dev.Log("  -- after session --");
            }
            Show(k);
        }

        static void List(string[] a)
        {
            foreach (Kingdom k in World.world.kingdoms.OrderByDescending(k => k.countCities()).Take(a.Length > 2 ? int.Parse(a[2]) : 8))
            {
                if (!k.isAlive() || !k.isCiv() || !k.hasCities()) continue;
                Show(k);
            }
        }

        static string Name(ParliamentClan pc) => pc.clan.name + (pc.ruling ? "*" : pc.cadet ? "[宗室]" : "");

        static void Show(Kingdom k)
        {
            var clans = Parliament.Clans(k);
            Dev.Log($"  [{k.id}] {k.data.name} cities={k.countCities()} seats={Parliament.TotalSeats(clans)} next={Parliament.NextSession(k)} year={Date.getCurrentYear()} tribute={k.getTaxRateTribute():0.00}");
            k.data.get("vd_gov_auto", out string auto, null);
            Dev.Log($"    gov={Government.Current(k)?.id} auto={auto} form={Government.Form(k)} king={(k.hasKing() ? k.king.getName() + "@" + (k.king.city?.name ?? "-") : "-")} capital={k.capital?.name ?? "-"} royal={k.data.royal_clan_id}");
            foreach (Policy p in Policies.All)
            {
                if (!p.shown(k)) continue;
                Dev.Log($"    {p.id} = {p.Get(k)}{(p.CanPropose(k) ? "" : " (locked)")}");
            }
            foreach (ParliamentClan pc in clans)
                Dev.Log($"    {Name(pc)} seats={pc.seats} cities={pc.cities.Count} stance=({pc.x:0.00},{pc.y:0.00}) {pc.faction} age={Date.getYearsSince(pc.clan.data.created_time)} chiefs={pc.clan.data.past_chiefs?.Count ?? 0}");
            Bill bill = Parliament.GetBill(k);
            if (bill == null) { Dev.Log("    bill: none"); return; }
            VoteResult r = Parliament.Vote(k, bill, clans);
            Dev.Log($"    bill: {bill.policy.id} -> {bill.option} yes={r.yes} no={r.no} passes={Parliament.Passes(k, bill, r)}");
        }
    }
}
