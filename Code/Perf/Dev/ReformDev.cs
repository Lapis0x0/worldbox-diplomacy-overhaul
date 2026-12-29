using System.Linq;
using System.Text;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    // 开发命令 reform：查看与操作改革状态
    static class ReformDev
    {
        public static void Run(string[] a)
        {
            string op = a.Length > 1 ? a[1] : "show";
            Kingdom k = a.Length > 2 ? Dev.FindKingdom(a[2]) : null;
            switch (op)
            {
                case "show": Show(k); break;
                case "start":
                    Reforms.Start(k, int.Parse(a[3]), int.Parse(a[4]), int.Parse(a[5]));
                    Show(k);
                    break;
                case "tick":
                    for (int i = 0, n = a.Length > 3 ? int.Parse(a[3]) : 1; i < n; i++) Reforms.Update(k);
                    Show(k);
                    break;
                case "ui": ReformWindow.Open(k); Dev.Log("@reform ui " + k.data.name); break;
                case "select":
                    ReformWindow.Open(k);
                    ReformWindow.Select(int.Parse(a[3]), int.Parse(a[4]), int.Parse(a[5]));
                    global::Tooltip.hideTooltip();
                    break;
                case "hover":
                {
                    // reform hover <国家> <城名|off> [live]：固定城市条与地图所示的城，live 时同时提亮方格
                    City c = a[3] == "off" ? null : System.Linq.Enumerable.FirstOrDefault(k.getCities(), x => x.name == a[3]);
                    if (c == null && a[3] != "off") { Dev.Log("! no city " + a[3]); break; }
                    if (c == null) ReformWindow.DevFreeze = false;
                    else ReformWindow.DevHover(c, a.Length > 4 && a[4] == "live");
                    global::Tooltip.hideTooltip();
                    break;
                }
                case "enact": Reforms.Enact(k); Show(k); break;
                case "wane":
                    for (int i = a.Length > 3 ? int.Parse(a[3]) : 1; i > 0; i--) Reforms.Wane(k);
                    Show(k);
                    break;
                case "halt": Reforms.Halt(k); Show(k); break;
                case "abolish":
                    Reforms.Abolish(k, int.Parse(a[3]), int.Parse(a[4]), int.Parse(a[5]));
                    Show(k);
                    break;
                case "set":
                {
                    int d = int.Parse(a[3]), s = int.Parse(a[4]);
                    float v = float.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture);
                    Reforms.DevSet(k, d, s, v);
                    Show(k);
                    break;
                }
                case "cities":
                {
                    // reform cities <国家> <领域> <支> <值> <城数>：按人口从多到少设置前若干城的采纳度
                    int d = int.Parse(a[3]), s = int.Parse(a[4]), n = int.Parse(a[6]);
                    float v = float.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture);
                    var list = new System.Collections.Generic.List<City>(k.getCities());
                    list.Sort((x, y) => y.getPopulationPeople().CompareTo(x.getPopulationPeople()));
                    for (int i = 0; i < n && i < list.Count; i++) list[i].data.set("vd_rf_" + d + s, Mathf.Clamp(v, 0f, 3f));
                    Show(k);
                    break;
                }
                case "fx":
                {
                    Dev.Log($"@reform fx {k.data.name} eff={Efficiency.Value(k):F0} shift={Reforms.EfficiencyShift(k)} overreach={Reforms.Overreach(k)} maxCities={k.getMaxCities()} treasury={Reforms.TreasuryFactor(k)} works={Reforms.WorksCostFactor(k)} guardDmg={Reforms.DamageFactor(k, true):F2} localDmg={Reforms.DamageFactor(k, false):F2} dissent={Reforms.DissentFactor(k)} rulerPen={Reforms.RulerPenaltyFactor(k)} tribute={k.getTaxRateTribute():F2} grant={Policies.FeudalChance(k):F2} reclaim={Policies.ReclaimFactor(k):F2}");
                    foreach (City c in k.getCities())
                        Dev.Log($"  {c.name} cap={c.isCapitalCity()} max={c.getMaxWarriors()} quota={Guard.Quota(c)} armyF={Reforms.ArmyMaxFactor(c):F2} income={Reforms.CityIncomeFactor(c)} tribShift={Reforms.TributeShift(c)} loyalty={Reforms.CityLoyalty(c)} foreign={Reforms.ForeignPenaltyFactor(c)} speed={Reforms.SpeedFactor(k):F2} parlDissent={Parliament.CityLoyalty(c)}");
                    break;
                }
                case "settle":
                {
                    // reform settle <国家>：无主区块与本国地块中，原版与改革后可居住、可营建的数量
                    Subspecies sub = (k.king ?? k.units.FirstOrDefault())?.subspecies;
                    int zones = 0, vanilla = 0, now = 0;
                    foreach (TileZone z in World.world.zone_calculator.zones)
                    {
                        if (z.hasCity() || z.tiles_with_ground == 0) continue;
                        zones++;
                        if (z.checkCanSettleInThisBiomes(sub)) vanilla++;
                        if (Reforms.CanSettle(z, sub, k.king)) now++;
                    }
                    Dev.Log($"@reform settle {k.data.name} open={Reforms.OpensHarshLand(k)} free={zones} vanilla={vanilla} now={now}");
                    foreach (City c in k.getCities())
                    {
                        Subspecies main = c.getMainSubspecies();
                        int locked = 0, build = 0, claim = 0;
                        var built = new System.Collections.Generic.HashSet<Building>();
                        foreach (TileZone z in c.zones)
                            foreach (WorldTile t in z.tiles)
                            {
                                string tag = t.Type.only_allowed_to_build_with_tag;
                                if (string.IsNullOrEmpty(tag) || main == null || main.hasMetaTag(tag)) continue;
                                locked++;
                                if (t.building != null && t.building.asset.city_building) built.Add(t.building);
                                if (Reforms.CanBuild(main, tag, c)) build++;
                            }
                        foreach (TileZone z in c.neighbour_zones) if (z.canBeClaimedByCity(c)) claim++;
                        Dev.Log($"  {c.name} lockedTiles={locked} buildable={build} built={built.Count} claimable={claim}/{c.neighbour_zones.Count}");
                    }
                    break;
                }
                case "pick":
                {
                    int code = Reforms.Pick(k, false, out float score);
                    Dev.Log($"@reform pick {k.data.name} code={code} score={score:F2} decay={Cycle.DecayOf(k):F1}");
                    var pclans = Parliament.Clans(k);
                    foreach (Bloc b in Blocs.Of(k, pclans))
                    {
                        Actor head = b.leader?.voice;
                        Bloc led = head != null ? Blocs.LedBy(head, out _) : null;
                        float seats = (float)b.seats / Mathf.Max(1, Parliament.TotalSeats(pclans)), bw = 0f;
                        int bc = led != null ? Reforms.Pick(k, led, seats, out bw) : -1;
                        Dev.Log($"  {Blocs.Name(b)} x={b.x:F2} y={b.y:F2} seats={seats:P0} head={head?.getName()} lv={head?.level} led={led != null} code={bc} score={bw:F2} possible={(head != null && Reforms.plot_reform.checkIsPossible(head))}");
                    }
                    Actor king = k.king;
                    if (king != null) Dev.Log($"  possible={Reforms.plot_reform.checkIsPossible(king)} money={king.hasEnoughMoney(Reforms.plot_reform.money_cost)} running={Motives.IsPlotRunning(Reforms.plot_reform, k)} kingPlot={king.plot?.getAsset()?.id}");
                    Dev.Log($"  king={(king != null ? king.getName() + " lv" + king.level + $" stew={king.stewardship} war={king.warfare} dip={king.diplomacy} int={king.intelligence}" : "none")} cool=" + string.Join(",", new[] { 0, 1, 2, 3 }.Select(d => Reforms.CoolUntil(k, d, 0) + "/" + Reforms.CoolUntil(k, d, 1))) + $" year={Date.getCurrentYear()}");
                    break;
                }
                case "sim":
                {
                    // reform sim <国家> [年数=300]：只推演该国改革年结，世界不推进；国库视为充足，立场固定为当前值
                    int years = a.Length > 3 ? int.Parse(a[3]) : 300, begun = 0;
                    var sb = new StringBuilder($"@reform sim {k.data.name}");
                    for (int y = 1; y <= years; y++)
                    {
                        if (Reforms.Agenda(k) < 0)
                        {
                            int code = Reforms.Pick(k, true, out _);
                            if (code >= 0)
                            {
                                Reforms.Decode(code, out int d, out int s, out int lv);
                                Reforms.Start(k, d, s, lv);
                                begun++;
                            }
                        }
                        if (Treasury.Get(k) < 1000) Treasury.Add(k, 1000);
                        Reforms.Update(k);
                        if (y % 50 == 0) sb.Append($" {y}y=").Append(string.Join("/", Enumerable.Range(0, Reforms.QuadCount).Select(q => Reforms.QuadLevels(k, q)))).Append($"({begun})");
                    }
                    Dev.Log(sb.ToString());
                    break;
                }
                case "stance":
                    // reform stance <国家>：各势力坐标、对掌权家族的好感，以及所辖城市对四象限改革的赞成程度
                    Stance(k);
                    break;
                case "all":
                    foreach (Kingdom kk in World.world.kingdoms)
                        if (kk.isAlive() && kk.isCiv() && kk.countCities() > 0) Line(kk);
                    break;
                default: Dev.Log("! reform show|start|enact|halt|abolish|set|pick|stance|sim|all"); break;
            }
        }

        static void Stance(Kingdom k)
        {
            var clans = Parliament.Clans(k);
            var stances = Reforms.Stances(k, out var who);
            ParliamentClan ruling = clans.Find(c => c.ruling);
            Dev.Log($"@reform stance {k.data.name} opp={string.Join("/", Enumerable.Range(0, Reforms.QuadCount).Select(q => Mathf.RoundToInt(Reforms.Opposition(k, q) * 100f)))}");
            foreach (ParliamentClan pc in clans)
            {
                City c = pc.cities.FirstOrDefault();
                string toward = c == null ? "" : string.Join("/", stances[c].toward.Select(v => v.ToString("F2")));
                Dev.Log($"  {pc.clan.name}{(pc.ruling ? "*" : "")}{(pc.cadet ? "+" : "")} x={pc.x:F2} y={pc.y:F2} favor={Parliament.Favor(pc, ruling):F2} pop={pc.cities.Sum(Reforms.Population)} toward={toward} who={(c != null ? who[c] : "")}");
            }
        }

        static void Line(Kingdom k)
        {
            var sb = new StringBuilder();
            sb.Append($"@reform {k.data.name} cities={k.countCities()} agenda={Reforms.Agenda(k)} lv=");
            for (int d = 0; d < Reforms.DomainCount; d++) sb.Append(Reforms.Level(k, d, 0)).Append('/').Append(Reforms.Level(k, d, 1)).Append(' ');
            sb.Append($"eff={Efficiency.Value(k):F0} decay={Cycle.DecayOf(k):F1} scar={Cycle.Scar(k):F1} mandate={Cycle.Mandate(k):F1} treasury={Treasury.Get(k)} tax={Ledger.ThisYear(k, Ledger.Flow.Tax)}/{Ledger.LastYear(k, Ledger.Flow.Tax)} reformPaid={Ledger.LastYear(k, Ledger.Flow.Reform)}");
            k.data.get("vd_rf_agenda_short", out int sh, 0);
            sb.Append(" opp=").Append(string.Join("/", Enumerable.Range(0, Reforms.QuadCount).Select(q => Mathf.RoundToInt(Reforms.Opposition(k, q) * 100f))));
            sb.Append(" subdue=").Append(string.Join("/", new[] { 0, 1, 2, 3 }.Select(d => Mathf.RoundToInt(Reforms.Subdue(k, d) * 100f))));
            int fl = Reforms.Level(k, 0, 1) + 1;
            if (fl <= 3) sb.Append(" forecast=").Append(Reforms.ForecastYears(k, 0, 1, fl));
            sb.Append(" short=").Append(sh).Append(" phase=").Append(Cycle.Get(k)).Append(" eligible=").Append(Reforms.Eligible(k)).Append(" off=").Append(Reforms.Suspended(k));
            sb.Append(" by=").Append(Reforms.Agenda(k) < 0 ? "-" : Reforms.Sponsor(k) ?? "ruler").Append(" blocs=").Append(Blocs.Of(k, Parliament.Clans(k)).Count);
            Cycle.Governance g = Cycle.Govern(k);
            sb.Append($" gov={g.Total:F1} cities={g.Cities:F1} ruler={g.Ruler:F1} vassals={g.Vassals:F1} people={g.People:F1} small={g.SmallLord:F1} admin={g.Admin:F1}");
            Dev.Log(sb.ToString());
        }

        static void Show(Kingdom k)
        {
            Line(k);
            int agenda = Reforms.Agenda(k);
            if (agenda >= 0)
            {
                Reforms.Decode(agenda, out int d, out int s, out int lv);
                Dev.Log($"@reform agenda {d}{s}{lv} since={Reforms.AgendaYear(k)} cov={Reforms.Coverage(k, d, s, lv):P0} forecast={Reforms.ForecastYears(k, d, s, lv)} momentum={Reforms.Momentum(k, d, s, lv):F2} eff={Reforms.EfficiencyFactor(k):F2} treasury={Treasury.Get(k)}");
                var stances = Reforms.Stances(k, out var who);
                var reach = Reforms.Reachable(k, d, s, lv);
                foreach (City c in k.getCities())
                {
                    float st = Reforms.StanceOf(stances, c, Reforms.QuadOf(d, s));
                    Dev.Log($"  {c.name} pop={Reforms.Population(c)} a={Reforms.Adoption(c, d, s):F2} reach={reach.Contains(c)} stance={st:F2} rate={Reforms.Rate(k, Reforms.Pace(k, d, s, lv)):F3} who={(who.TryGetValue(c, out string w) ? w : "")} reform_loyalty={Reforms.CityLoyalty(c)} resist={Reforms.ResistLoyaltyOf(c)}");
                }
            }
            for (int d = 0; d < Reforms.DomainCount; d++)
                for (int s = 0; s < 2; s++)
                    for (int l = 1; l <= 3; l++)
                    {
                        float cov = Reforms.Coverage(k, d, s, l);
                        if (cov <= 0f && Reforms.Level(k, d, s) < l) continue;
                        Dev.Log($"  {d}{s}{l} {LM(d, s, l)} {Reforms.State(k, d, s, l)} cov={cov:P0}" + (Reforms.Level(k, d, s) == l && Reforms.Erosion(k, d, s) > 0f ? $" lost={Reforms.Erosion(k, d, s):P0}" : ""));
                    }
        }

        static string LM(int d, int s, int l) => NeoModLoader.General.LM.Get(Reforms.Level(d, s, l).Name);
    }
}
