using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    static class BenchDev
    {
        public static void Run(string[] a)
        {
            string mode = a.Length > 1 ? a[1] : "run";
            if (mode == "stress") Stress(a.Length > 2 ? int.Parse(a[2]) : 6);
            else if (mode == "run") Bench();
            else if (mode == "arrow") Arrow(a.Length > 2 ? a[2] : null);
            else if (mode == "realms") Realms(a.Length > 2 ? int.Parse(a[2]) : 4);
            else if (mode == "battle") BattleDev.Battle(a.Length > 2 ? int.Parse(a[2]) : 500);
            else Dev.Log("! 用法：bench stress <附庸数> | bench run | bench realms <国家数> | bench battle <每边人数>");
        }

        static Actor _shooter;
        static Kingdom _shooterKingdom;

        static void Arrow(string pVariant)
        {
            if (pVariant == "restore")
            {
                if (_shooter != null) _shooter.kingdom = _shooterKingdom;
                _shooter = null;
                return;
            }
            Actor shooter = World.world.units.FirstOrDefault(u => u.isAlive() && u.kingdom != null && u.kingdom.isCiv());
            if (shooter == null) { Dev.Log("! 没有可用的单位"); return; }
            Vector3 from = shooter.current_position;
            Projectile p = World.world.projectiles.spawn(shooter, null, "arrow", from, from + new Vector3(30f, 30f, 0f));
            if (p == null) { Dev.Log("! 没射出去"); return; }
            var dead = new Kingdom();
            p.kingdom = pVariant == "null" ? null : dead;
            if (pVariant == "stale")
            {
                _shooter = shooter;
                _shooterKingdom = shooter.kingdom;
                shooter.kingdom = dead;
            }
            Dev.Log($"  arrow from {shooter.name}, projectile kingdom={(p.kingdom == null ? "null" : p.kingdom.asset == null ? "destroyed" : "alive")}, shooter kingdom dead={shooter.kingdom.asset == null}");
        }

        static Kingdom Biggest() =>
            World.world.kingdoms.Where(k => k.isAlive() && k.isCiv() && !Vassals.IsVassal(k)).OrderByDescending(k => k.countCities()).FirstOrDefault();

        static void Stress(int pVassals)
        {
            Kingdom lord = Biggest();
            var others = World.world.kingdoms
                .Where(k => k != lord && k.isAlive() && k.isCiv())
                .OrderBy(k => k.countCities()).ThenBy(k => k.id).ToList();
            int vassals = 0, absorbed = 0;
            foreach (Kingdom k in others)
            {
                if (vassals < pVassals && Vassals.MakeVassal(lord, k) == null)
                {
                    vassals++;
                    continue;
                }
                foreach (City c in k.getCities().ToList())
                {
                    c.joinAnotherKingdom(lord);
                    absorbed++;
                }
            }
            Dev.Log($"  {lord.data.name}: absorbed {absorbed} cities, vassals {Vassals.GetVassals(lord).Count}");
        }

        static void Realms(int pCount)
        {
            WorldLawLibrary.world_law_rebellions.toggle(false);
            WorldLawLibrary.world_law_diplomacy.toggle(false);
            World.world.wars.stopAllWars();
            List<Kingdom> civ = World.world.kingdoms.Where(k => k.isAlive() && k.isCiv() && k.countCities() > 0).ToList();
            List<Kingdom> seeds = civ.OrderByDescending(k => k.countCities()).ThenBy(k => k.id).Take(pCount).ToList();
            Vector2 Center(Kingdom k) => k.hasCapital() ? k.capital.city_center : k.getCities().First().city_center;
            foreach (Kingdom k in civ)
            {
                if (seeds.Contains(k)) continue;
                Vector2 at = Center(k);
                Kingdom to = seeds.OrderBy(s => Vector2.Distance(Center(s), at)).First();
                foreach (City c in k.getCities().ToList()) c.joinAnotherKingdom(to);
            }
            foreach (Kingdom k in seeds) Dev.Log($"  {k.data.name}: {k.countCities()} 城, {Parliament.Clans(k).Count} 家");
        }

        static readonly Stopwatch _sw = new Stopwatch();

        static double Time(Action pAction)
        {
            _sw.Restart();
            pAction();
            return _sw.Elapsed.TotalMilliseconds;
        }

        // 无副作用基准取 3 次最小耗时，排除首次 JIT 编译与偶发 GC 干扰
        static double Best(Action pAction)
        {
            double best = double.MaxValue;
            for (int i = 0; i < 3; i++) best = Math.Min(best, Time(pAction));
            return best;
        }

        static void Report(string pName, double pMs) => Dev.Log($"@bench {pName} {pMs:F2}");

        static void Bench()
        {
            Kingdom k = Biggest();
            List<ParliamentClan> clans = Parliament.Clans(k);
            var kingdoms = World.world.kingdoms.Where(x => x.isAlive() && x.isCiv()).ToList();
            Dev.Log($"@scale kingdoms={kingdoms.Count} cities={k.countCities()} clans={clans.Count} vassals={Vassals.GetVassals(k).Count} units={World.world.units.Count} armies={World.world.armies.Count}");

            Report("parl.clans", Best(() => Parliament.Clans(k)));
            Report("parl.draft", Best(() => Parliament.Draft(k, clans)));
            Report("parl.relations", Best(() => Relations.Matrix(clans)));
            double vote = 0;
            foreach (Policy p in Policies.All)
            {
                if (!p.CanPropose(k)) continue;
                var bill = new Bill { policy = p, option = (p.Get(k) + 1) % p.count };
                vote = Math.Max(vote, Best(() => Parliament.Vote(k, bill, clans)));
            }
            Report("parl.vote_max", vote);
            var modifiers = (System.Collections.IDictionary)AccessTools.Field(typeof(Parliament), "_modifiers").GetValue(null);
            Report("parl.loyalty", Best(() =>
            {
                modifiers.Remove(k.id);
                foreach (City c in k.getCities()) Parliament.CityLoyalty(c);
            }));

            // 清除按帧缓存以测得真实计算耗时
            var tribute = (System.Collections.IDictionary)AccessTools.Field(typeof(Treasury), "_tributeRisk").GetValue(null);
            Report("treasury.tribute_best", Best(() =>
            {
                tribute.Clear();
                Treasury.TributeBest(k, k.king);
            }));

            Report("opinion.all_pairs", Best(() =>
            {
                foreach (Kingdom x in kingdoms)
                    foreach (Kingdom y in kingdoms)
                        if (x != y) World.world.diplomacy.getOpinion(x, y);
            }));

            int year = Date.getCurrentYear();
            foreach (Kingdom x in kingdoms) x.data.set("vd_parl_next", year);
            Dev.Timings.Clear();
            Dev.Worst.Clear();
            double yearly = Time(() => Clock.Each(Clock.YearEnd));
            double monthly = Time(Clock.Monthly);
            foreach (var kv in Dev.Timings.OrderBy(kv => kv.Key)) Report(kv.Key, kv.Value);
            foreach (var kv in Dev.Worst.OrderBy(kv => kv.Key))
            {
                Report(kv.Key + ".worst", kv.Value.ms);
                Dev.Log($"  {kv.Key}.worst = {kv.Value.kingdom}");
            }
            Report("clock.year_total", yearly);
            Report("clock.month_total", monthly);
            Report("guard.tick", Time(Guard.Tick));

            Kingdom other = kingdoms.FirstOrDefault(x => x != k);
            if (other != null) ParliamentWindow.Open(other);
            Report("ui.parliament_open", Time(() => ParliamentWindow.Open(k)));
            var shell = (KingdomTabWindow)AccessTools.Field(typeof(ParliamentWindow), "_shell").GetValue(null);
            shell?.window?.clickHide();
        }
    }
}
