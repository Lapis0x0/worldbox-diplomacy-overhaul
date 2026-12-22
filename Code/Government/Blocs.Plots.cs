using System;
using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static partial class Blocs
    {
        public static PlotAsset plot_court, plot_leave, plot_merge;

        public static void Init()
        {
            plot_court = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_court",
                is_basic_plot = true,
                path_icon = "plots/icons/plot_alliance_create",
                group_id = "diplomacy",
                money_cost = CourtCost,
                can_be_done_by_king = true,
                can_be_done_by_leader = true,
                can_be_done_by_clan_member = true,
                check_target_actor = true,
                check_is_possible = Guarded("拉拢的条件", pActor => Tune.Blocs.On && !Parliament.Dissolved(pActor.kingdom) && PlanOf(pActor) != null),
                check_can_be_forced = Guarded("拉拢的条件", pActor => PlanOf(pActor) != null),
                try_to_start_advanced = (pActor, pAsset, pForced) => Guarded("发起拉拢", a =>
                {
                    Plan plan = PlanOf(a);
                    if (plan == null) return false;
                    Plot plot = World.world.plots.newPlot(a, pAsset, pForced);
                    plot.target_actor = plan.target.voice;
                    DevCourt(a.kingdom).started++;
                    return true;
                })(pActor),
                check_should_continue = Guarded("拉拢是否继续", CourtGoing),
                action = new PlotAction(Guarded("拉拢", Court))
            });
            plot_court.get_formatted_description = pPlot => LM.Get("plot_vd_court_info")
                .Replace("$initiator_actor$", pPlot.getAuthor()?.name ?? "").Replace("$target_actor$", pPlot.target_actor?.name ?? "");
            Motives.Register(plot_court, Sys.Parliament, CourtMotive);

            plot_leave = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_leave_bloc",
                is_basic_plot = true,
                path_icon = "plots/icons/plot_alliance_destroy",
                group_id = "diplomacy",
                money_cost = 0,
                can_be_done_by_king = true,
                can_be_done_by_leader = true,
                can_be_done_by_clan_member = true,
                check_is_possible = Guarded("脱离集团的条件", pActor => Tune.Blocs.On && !Parliament.Dissolved(pActor.kingdom) && Discontent(pActor, 0f) > 0f && !InLockedBloc(pActor)),
                check_can_be_forced = Guarded("脱离集团的条件", pActor => Member(pActor).index >= 0),
                try_to_start_advanced = (pActor, pAsset, pForced) =>
                {
                    World.world.plots.newPlot(pActor, pAsset, pForced);
                    return true;
                },
                check_should_continue = Guarded("脱离集团是否继续", pActor => Discontent(pActor, KeepMargin) > 0f && !InLockedBloc(pActor)),
                action = new PlotAction(Guarded("脱离集团", LeaveBloc))
            });
            plot_leave.get_formatted_description = pPlot => LM.Get("plot_vd_leave_bloc_info").Replace("$initiator_actor$", pPlot.getAuthor()?.name ?? "");
            Motives.Register(plot_leave, Sys.Parliament, LeaveMotive);

            plot_merge = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_bloc_merge",
                is_basic_plot = true,
                path_icon = "plots/icons/plot_alliance_create",
                group_id = "diplomacy",
                money_cost = 0,
                can_be_done_by_king = true,
                can_be_done_by_leader = true,
                can_be_done_by_clan_member = true,
                check_target_actor = true,
                check_is_possible = Guarded("合流的条件", pActor => Tune.Blocs.On && !Parliament.Dissolved(pActor.kingdom) && MergePlanOf(pActor) != null),
                check_can_be_forced = Guarded("合流的条件", pActor => MergePlanOf(pActor) != null),
                try_to_start_advanced = (pActor, pAsset, pForced) => Guarded("发起合流", a =>
                {
                    MergePlan plan = MergePlanOf(a);
                    if (plan == null) return false;
                    Plot plot = World.world.plots.newPlot(a, pAsset, pForced);
                    plot.target_actor = plan.other.leader.voice;
                    DevCourt(a.kingdom).mergeStarted++;
                    return true;
                })(pActor),
                check_should_continue = Guarded("合流是否继续", MergeGoing),
                action = new PlotAction(Guarded("合流", Merge))
            });
            plot_merge.get_formatted_description = pPlot => LM.Get("plot_vd_bloc_merge_info")
                .Replace("$initiator_actor$", pPlot.getAuthor()?.name ?? "").Replace("$target_actor$", pPlot.target_actor?.name ?? "");
            Motives.Register(plot_merge, Sys.Parliament, MergeMotive);

            foreach (PlotAsset p in new[] { plot_court, plot_leave, plot_merge })
                if (!AssetManager.plots_library.basic_plots.Contains(p)) AssetManager.plots_library.basic_plots.Add(p);
        }

        // 密谋回调在原版单位 AI 中执行，异常时交由熔断机制处理并返回 false
        static PlotCheckerDelegate Guarded(string pWhere, Func<Actor, bool> pCheck) => pActor =>
        {
            if (!Safety.On(Sys.Parliament)) return false;
            try { return pCheck(pActor); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Parliament, pWhere, e);
                return false;
            }
        };

        // 单位 AI 高频轮询密谋条件，按国按年缓存快照以分摊开销；实际执行时重新拉取实时议会数据
        class Snapshot
        {
            public int year;
            public string raw;
            public List<ParliamentClan> clans;
            public List<Bloc> blocs;
            public int[,] opinions;
            public int total;

            public float Affinity(int pIndex, Bloc pBloc)
            {
                float sum = 0f;
                int seats = 0;
                for (int k = 0; k < pBloc.members.Count; k++)
                {
                    int j = pBloc.at[k];
                    if (j == pIndex) continue;
                    sum += pBloc.members[k].seats * opinions[pIndex, j];
                    seats += pBloc.members[k].seats;
                }
                return seats > 0 ? sum / seats : 0f;
            }
        }

        static readonly Dictionary<long, Snapshot> _snapshots = WorldCache.Map<long, Snapshot>();

        static bool Stale(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            for (int i = 0; i < pClans.Count; i++)
            {
                if (pClans[i].Gone) return true;
                foreach (City city in pClans[i].cities)
                    if (city.isRekt() || city.kingdom != pKingdom) return true;
            }
            return false;
        }

        static Snapshot SnapshotOf(Kingdom pKingdom)
        {
            int year = Date.getCurrentYear();
            if (!_snapshots.TryGetValue(pKingdom.id, out Snapshot s) || s.year != year || Stale(pKingdom, s.clans))
            {
                List<ParliamentClan> clans = Parliament.Clans(pKingdom);
                s = new Snapshot { year = year, clans = clans, opinions = Relations.Matrix(clans), total = Parliament.TotalSeats(clans) };
                _snapshots[pKingdom.id] = s;
            }
            string raw = Raw(pKingdom);
            if (s.raw != raw)
            {
                s.raw = raw;
                s.blocs = Blocs.Of(pKingdom, s.clans);
            }
            return s;
        }

        static bool MayVoice(Actor pActor) =>
            Settings.ParliamentEnabled && pActor != null && pActor.isAlive() && pActor.hasClan() && pActor.kingdom != null && pActor.kingdom.isCiv()
            && (pActor.isKing() || pActor.isCityLeader() || pActor.clan.getChief() == pActor);

        static ParliamentClan VoiceOf(List<ParliamentClan> pClans, Actor pActor) => pActor == null ? null : pClans.Find(c => c.voice == pActor);

        const int CourtCost = 5;
        const float KeepMargin = 10f;
        const float Reach = 40f;
        const int Courtable = 5;
        const int NewVoiceYears = 5;
        const float SoreGrudge = -20f;

        class Plan
        {
            public ParliamentClan from, target;
            public float score;
            public bool poach;
        }

        static Plan PlanOf(Actor pActor) => MayVoice(pActor) ? MakePlan(pActor) : null;

        static Plan MakePlan(Actor pActor)
        {
            Snapshot snap = SnapshotOf(pActor.kingdom);
            List<ParliamentClan> clans = snap.clans;
            int i = clans.FindIndex(c => c.voice == pActor);
            if (i < 0 || clans.Count < 2) return null;
            ParliamentClan from = clans[i];
            Bloc own = Find(snap.blocs, from);
            if (own != null && own.leader != from) return null;
            if (own == null && snap.blocs.Count >= MaxBlocs) return null;
            float threat = Threat(snap.blocs, own, snap.total);
            float joinLine = JoinLineUnder(threat);
            float mean = (float)snap.total / clans.Count;
            Plan best = null;
            for (int j = 0; j < clans.Count; j++)
            {
                ParliamentClan t = clans[j];
                if (j == i || t.voice == null || !t.voice.isAlive()) continue;
                Bloc theirs = Find(snap.blocs, t);
                if (theirs != null && theirs != own && Strife.Locked(pActor.kingdom, theirs)) continue;
                float closeness;
                if (own != null && theirs == own)
                {
                    closeness = Mathf.Clamp01((LeaveLine + KeepMargin - snap.Affinity(j, own)) / KeepMargin);
                }
                else
                {
                    if (snap.opinions[i, j] < Courtable) continue;
                    float a = own != null ? snap.Affinity(j, own) : snap.opinions[j, i];
                    float line = theirs != null ? Mathf.Max(joinLine, snap.Affinity(j, theirs) + SwitchMargin) : joinLine;
                    closeness = Mathf.Clamp01(1f - (line - a) / Reach);
                }
                if (closeness <= 0f) continue;
                float chance = 1f + threat;
                if (Relations.WorstGrudge(t) <= SoreGrudge) chance += 0.5f;
                if (Parliament.VoiceYears(t) <= NewVoiceYears) chance += 0.5f;
                if (t.cities.Exists(Treasury.Unpaid)) chance += 0.5f;
                float score = closeness * chance * Mathf.Clamp(t.seats / mean, 0.5f, 2f);
                if (own == null) score *= 1f - (float)from.seats / snap.total;
                if (best == null || score > best.score)
                    best = new Plan { from = from, target = t, score = Mathf.Min(score, 2f), poach = theirs != null && theirs != own };
            }
            return best;
        }

        static float CourtMotive(Actor pActor)
        {
            Plan plan = PlanOf(pActor);
            if (plan == null) return 0f;
            float m = plan.score * Motives.Personality(pActor, Motives.Stat(pActor, Motives.Diplomacy), true);
            if (plan.poach && pActor.hasTrait("deceitful")) m *= 1.5f;
            return m;
        }

        static bool CourtGoing(Actor pActor)
        {
            if (!MayVoice(pActor)) return false;
            Snapshot snap = SnapshotOf(pActor.kingdom);
            ParliamentClan from = VoiceOf(snap.clans, pActor);
            if (from == null || VoiceOf(snap.clans, pActor.plot?.target_actor) == null) return false;
            Bloc own = Find(snap.blocs, from);
            return own == null || own.leader == from;
        }

        const float GiftShare = 0.2f;
        const float CharmPerDiplomacy = 1f, MaxCharm = 10f, GoldFavor = 40f;

        static bool Court(Actor pActor) => CourtTo(pActor, pActor.plot?.target_actor);

        internal static bool CourtTo(Actor pActor, Actor pTarget)
        {
            Kingdom k = pActor.kingdom;
            List<ParliamentClan> clans = Parliament.Clans(k);
            ParliamentClan from = VoiceOf(clans, pActor), target = VoiceOf(clans, pTarget);
            if (from == null || target == null || from == target) return false;

            int gift = Mathf.RoundToInt(Wealth(from) * GiftShare);
            int theirs = Wealth(target);
            gift = Take(from, gift);
            if (gift > 0) target.voice.addMoney(gift);
            float favor = Mathf.Min(MaxCharm, CharmPerDiplomacy * pActor.stats["diplomacy"]) + GoldFavor * gift / (gift + theirs + 20f);
            if (target.voice.hasTrait("greedy")) favor *= 2f;
            if (target.voice.hasTrait("honest")) favor *= 0.5f;
            Relations.Owe(target, from, favor);

            List<Bloc> blocs = Blocs.Of(k, clans);
            Bloc own = Find(blocs, from), old = Find(blocs, target);
            CourtStat stat = DevCourt(k);
            stat.done++;
            if (own != null && own == old) { stat.keep++; return true; }
            if (own == null && blocs.Count >= MaxBlocs) { stat.capped++; return true; }
            float a = own != null ? Affinity(target, own) : Relations.Value(target, from);
            float line = JoinLineUnder(Threat(blocs, own, Parliament.TotalSeats(clans)));
            if (a < line) { stat.belowLine++; stat.gap += line - a; return true; }
            if (old != null && a < Affinity(target, old) + SwitchMargin) { stat.switchFail++; return true; }
            if (old != null && Strife.Locked(k, old)) { stat.switchFail++; return true; }
            if (old != null) { stat.poached++; Dissolving(k, old, target); }
            if (own != null)
            {
                stat.joined++;
                Join(k, own, target);
                return true;
            }
            stat.founded++;
            Found(k, from, target);
            Bloc made = Find(Blocs.Of(k, clans), from);
            if (made != null)
                WorldLogs.Add(WorldLogs.BlocFormed, Home(from)?.last_city_center ?? Vector2.zero, pActor,
                    new[] { from.clan.name, target.clan.name, Name(made) }, new[] { k, k, k }, Settings.PolicyLogEnabled);
            return true;
        }

        static int Wealth(ParliamentClan pClan)
        {
            int sum = 0;
            bool voiceCounted = false;
            foreach (City c in pClan.cities)
            {
                Actor l = c.leader;
                if (l != null && l.isAlive())
                {
                    sum += l.money;
                    if (l == pClan.voice) voiceCounted = true;
                }
                sum += Spare(c);
            }
            if (!voiceCounted && pClan.voice != null && pClan.voice.isAlive()) sum += pClan.voice.money;
            return sum;
        }

        static int Spare(City pCity)
        {
            int reserve = Military.On ? Mathf.CeilToInt(Guard.CountLocal(pCity) * Treasury.PayPerWarrior) : 0;
            return Mathf.Max(0, pCity.getResourcesAmount("gold") - reserve);
        }

        static int Take(ParliamentClan pClan, int pAmount)
        {
            int left = pAmount;
            var payers = new List<Actor>();
            if (pClan.voice != null && pClan.voice.isAlive()) payers.Add(pClan.voice);
            foreach (City c in pClan.cities)
                if (c.leader != null && c.leader.isAlive() && !payers.Contains(c.leader)) payers.Add(c.leader);
            foreach (Actor a in payers)
            {
                int pay = Mathf.Min(left, a.money);
                if (pay <= 0) continue;
                a.spendMoney(pay);
                left -= pay;
            }
            foreach (City c in pClan.cities)
            {
                int pay = Mathf.Min(left, Spare(c));
                if (pay <= 0) continue;
                c.takeResource("gold", pay);
                left -= pay;
            }
            return pAmount - left;
        }

        internal class CourtStat
        {
            public int started, done, keep, capped, belowLine, switchFail, poached, joined, founded, mergeStarted, merged;
            public float gap;
        }

        internal static readonly Dictionary<long, CourtStat> DevCourts = new Dictionary<long, CourtStat>();

        static CourtStat DevCourt(Kingdom pKingdom)
        {
            if (!DevCourts.TryGetValue(pKingdom.id, out CourtStat s)) DevCourts[pKingdom.id] = s = new CourtStat();
            return s;
        }

        class MergePlan
        {
            public Bloc own, other;
            public float score;
        }

        static float BlocFavor(Bloc pFrom, Bloc pTo, Func<int, ParliamentClan, Bloc, float> pAffinity)
        {
            float sum = 0f;
            int seats = 0;
            for (int k = 0; k < pFrom.members.Count; k++)
            {
                sum += pFrom.members[k].seats * pAffinity(pFrom.at[k], pFrom.members[k], pTo);
                seats += pFrom.members[k].seats;
            }
            return seats > 0 ? sum / seats : 0f;
        }

        static float MergeScore(List<Bloc> pBlocs, int pTotal, Bloc pA, Bloc pB, Func<int, ParliamentClan, Bloc, float> pAffinity)
        {
            Bloc rival = null;
            foreach (Bloc b in pBlocs)
                if (b != pA && b != pB && (rival == null || b.seats > rival.seats)) rival = b;
            if (rival == null || rival.seats <= pA.seats || rival.seats <= pB.seats || pTotal <= 0) return 0f;
            float ab = BlocFavor(pA, pB, pAffinity) - BlocFavor(pA, rival, pAffinity);
            float ba = BlocFavor(pB, pA, pAffinity) - BlocFavor(pB, rival, pAffinity);
            float margin = Mathf.Min(ab, ba);
            if (margin <= 0f) return 0f;
            return Mathf.Min(2f, 2f * rival.seats / pTotal * (1f + margin / 20f));
        }

        static MergePlan MergePlanOf(Actor pActor)
        {
            if (!MayVoice(pActor)) return null;
            Snapshot snap = SnapshotOf(pActor.kingdom);
            if (snap.blocs.Count < 3) return null;
            ParliamentClan from = VoiceOf(snap.clans, pActor);
            Bloc own = Find(snap.blocs, from);
            if (own == null || own.leader != from || Strife.Locked(pActor.kingdom, own)) return null;
            MergePlan best = null;
            foreach (Bloc other in snap.blocs)
            {
                if (other == own || other.leader.voice == null || !other.leader.voice.isAlive() || Strife.Locked(pActor.kingdom, other)) continue;
                float score = MergeScore(snap.blocs, snap.total, own, other, (i, _, b) => snap.Affinity(i, b));
                if (score > 0f && (best == null || score > best.score)) best = new MergePlan { own = own, other = other, score = score };
            }
            return best;
        }

        static float MergeMotive(Actor pActor)
        {
            MergePlan plan = MergePlanOf(pActor);
            return plan == null ? 0f : plan.score * Motives.Personality(pActor, Motives.Stat(pActor, Motives.Diplomacy), true);
        }

        static bool MergeGoing(Actor pActor)
        {
            if (!MayVoice(pActor)) return false;
            Snapshot snap = SnapshotOf(pActor.kingdom);
            ParliamentClan from = VoiceOf(snap.clans, pActor), target = VoiceOf(snap.clans, pActor.plot?.target_actor);
            Bloc own = Find(snap.blocs, from), other = Find(snap.blocs, target);
            if (own == null || other == null || own == other || own.leader != from || other.leader != target) return false;
            return MergeScore(snap.blocs, snap.total, own, other, (i, _, b) => snap.Affinity(i, b)) > 0f;
        }

        static bool Merge(Actor pActor)
        {
            Kingdom k = pActor.kingdom;
            List<ParliamentClan> clans = Parliament.Clans(k);
            ParliamentClan from = VoiceOf(clans, pActor), target = VoiceOf(clans, pActor.plot?.target_actor);
            List<Bloc> blocs = Blocs.Of(k, clans);
            Bloc own = Find(blocs, from), other = Find(blocs, target);
            if (own == null || other == null || own == other || own.leader != from || other.leader != target) return true;
            if (Strife.Locked(k, own) || Strife.Locked(k, other)) return true;
            if (MergeScore(blocs, Parliament.TotalSeats(clans), own, other, (_, pc, b) => Affinity(pc, b)) <= 0f) return true;
            Bloc keep = own.seats >= other.seats ? own : other, gone = keep == own ? other : own;
            string keepName = Name(keep), goneName = Name(gone);
            foreach (ParliamentClan m in gone.members) Join(k, keep, m);
            DevCourt(k).merged++;
            WorldLogs.Add(WorldLogs.BlocMerged, Home(keep.leader)?.last_city_center ?? Vector2.zero, pActor,
                new[] { goneName, keepName }, new[] { k, k }, Settings.PolicyLogEnabled);
            return true;
        }

        static bool InLockedBloc(Actor pActor)
        {
            var (i, b, _) = Member(pActor);
            return i >= 0 && Strife.Locked(pActor.kingdom, b);
        }

        static (int index, Bloc bloc, Snapshot snap) Member(Actor pActor)
        {
            if (!MayVoice(pActor)) return (-1, null, null);
            Snapshot snap = SnapshotOf(pActor.kingdom);
            int i = snap.clans.FindIndex(c => c.voice == pActor);
            Bloc b = i >= 0 ? Find(snap.blocs, snap.clans[i]) : null;
            return b != null && b.leader != snap.clans[i] ? (i, b, snap) : (-1, null, null);
        }

        static float Discontent(Actor pActor, float pMargin)
        {
            var (i, b, snap) = Member(pActor);
            if (i < 0 || Protected(pActor.kingdom, snap.clans[i].Key)) return 0f;
            return Mathf.Max(0f, LeaveLine + pMargin - snap.Affinity(i, b));
        }

        static float LeaveMotive(Actor pActor)
        {
            float m = Mathf.Min(2f, Discontent(pActor, 0f) / 20f) * Motives.Personality(pActor, Motives.Stat(pActor, Motives.Aggression), true);
            if (pActor.hasTrait("hotheaded")) m *= 1.5f;
            return m;
        }

        internal static string DevPlan(Actor pActor)
        {
            _snapshots.Remove(pActor.kingdom.id);
            Plan plan = PlanOf(pActor);
            return plan == null ? "无" : $"{plan.target.clan.name} 机会 {plan.score:0.00} 动机 {CourtMotive(pActor):0.00}{(plan.poach ? " 挖角" : "")}";
        }

        internal static string DevMerge(Actor pActor)
        {
            MergePlan plan = MergePlanOf(pActor);
            return plan == null ? "无" : $"{Name(plan.other)} 机会 {plan.score:0.00} 动机 {MergeMotive(pActor):0.00}";
        }

        internal static string DevLeave(Actor pActor) => $"不满 {Discontent(pActor, 0f):0.0} 动机 {LeaveMotive(pActor):0.00}";

        internal static bool LeaveBloc(Actor pActor)
        {
            Kingdom k = pActor.kingdom;
            List<ParliamentClan> clans = Parliament.Clans(k);
            ParliamentClan pc = VoiceOf(clans, pActor);
            Bloc b = Find(Blocs.Of(k, clans), pc);
            if (b == null || b.leader == pc || Strife.Locked(k, b)) return false;
            Dissolving(k, b, pc);
            Leave(k, pc);
            return true;
        }

        static void Dissolving(Kingdom pKingdom, Bloc pBloc, ParliamentClan pClan)
        {
            if (pBloc.members.Count > 2) return;
            WorldLogs.Add(WorldLogs.BlocDissolved, Home(pBloc.leader)?.last_city_center ?? Vector2.zero, pClan.voice,
                new[] { Name(pBloc) }, new[] { pKingdom }, false);
        }
    }
}
