using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Strife
    {
        const float SeatShare = 0.3f;
        const float StartHostility = 15f;
        const float FullHostility = 40f;
        const float Lopsided = 0.25f;
        const int GiantFrom = 5;
        const float GiantPerCity = 0.02f, GiantMax = 0.3f;
        const float DeclinePush = 0.1f, CollapsePush = 0.2f, PrimePull = -0.2f;
        static readonly float[] FatiguePerYear = { -0.03f, -0.01f, 0f };
        const float RuptureFloor = 0.3f;
        internal const float OpposePenalty = 0.15f;
        const float CoupWeight = 2f;
        const float OppositionGrudge = -60f, BystanderGrudge = -20f;

        // 解散议会后反对党起兵：动机 = 系数 × 实力比² × 积怨 × 领袖性格 × 王室处境，概率为 m / (m + 1)；隐忍期间每年按 YearlyShare 折算
        const float RevoltMotive = 3f, RevoltRatioMax = 2f, YearlyShare = 0.1f;
        const float VassalBacking = 0.5f;
        const float WarDistress = 0.5f, DeclineDistress = 0.5f, CollapseDistress = 1f;
        const string KeyOpposition = "vd_parl_opposition";

        const int GraceYears = 10;

        const string KeyA = "vd_sit_strife_a", KeyB = "vd_sit_strife_b";
        // 名称快照：集团中途瓦解后仍供起因与落幕文案使用
        const string KeyNameA = "vd_sit_strife_a_name", KeyNameB = "vd_sit_strife_b_name";

        public static readonly SituationDef Def = new SituationDef
        {
            id = "vd_sit_strife",
            icon = ParliamentWindow.IconPath,
            leftIcon = "ui/Icons/iconDiplomacy",
            rightIcon = "ui/Icons/iconWar",
            enabled = () => Tune.Strife.On,
            years = 9f,
            floors = new[] { float.MinValue, float.MinValue, RuptureFloor },
            trigger = TryOpen,
            initiator = Leader,
            current = Leader,
            attitude = Attitude,
            settle = false,
            format = Format,
            fail = (k, by) => Lost(k),
            leftOutcomes = new[]
            {
                new SituationOutcome { id = "vd_sit_strife_compromise", score = (k, by, t) => Lost(k) ? 0f : 1f, apply = Compromise },
                new SituationOutcome { id = "vd_sit_strife_dominance", score = (k, by, t) => Lost(k) ? 1f : 0f, apply = Dominance }
            },
            rightOutcomes = new[]
            {
                new SituationOutcome { id = "vd_sit_strife_civil_war", score = (k, by, t) => !CanDissolve(k) && GreatRebellion.LawOn && CanRise(k) ? 1f : 0f, apply = CivilWar },
                new SituationOutcome { id = "vd_sit_strife_dissolve", score = (k, by, t) => CanDissolve(k) ? 1f : 0f, apply = DissolveParliament },
                new SituationOutcome { id = "vd_sit_strife_coup", score = (k, by, t) => CoupWeight * Mutiny.ArmyShare(Mutiny.Strongman(k), k), apply = Coup }
            },
            pressures =
            {
                new SituationPressure { id = "vd_sit_strife_giant", value = (k, years) => Mathf.Clamp((k.countCities() - GiantFrom) * GiantPerCity, 0f, GiantMax) },
                new SituationPressure { id = "vd_sit_strife_decline", value = (k, years) => Cycle.Get(k) == CyclePhase.Decline ? DeclinePush : 0f },
                new SituationPressure { id = "vd_sit_strife_collapse", value = (k, years) => Cycle.Get(k) == CyclePhase.Collapse ? CollapsePush : 0f },
                new SituationPressure { id = "vd_sit_strife_prime", value = (k, years) => Cycle.Get(k) == CyclePhase.Prime ? PrimePull : 0f },
                new SituationPressure { id = "vd_sit_strife_fatigue", value = (k, years) => FatiguePerYear[Situations.StageOf(Def, Situations.Progress(k, Def))] * years }
            },
            stages = new[]
            {
                new[]
                {
                    new SituationPick { id = "vd_sit_strife_deadlock", threshold = 10 },
                    new SituationPick { id = "vd_sit_strife_cronyism", efficiency = -5 },
                    new SituationPick { id = "vd_sit_strife_oversight", efficiency = 5, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_strife_obstruct", efficiency = -10 },
                    new SituationPick { id = "vd_sit_strife_drift", loyalty = -10 },
                    new SituationPick { id = "vd_sit_strife_compete", efficiency = 5, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_strife_paralysis", threshold = 20 },
                    new SituationPick { id = "vd_sit_strife_neglect", efficiency = -20 },
                    new SituationPick { id = "vd_sit_strife_truce", threshold = -10, turn = true }
                }
            }
        };

        // 按同帧缓存；基于存档名单识别，成员暂时休眠或无议席时集团仍有效
        internal static (Bloc a, Bloc b) Parties(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            pKingdom.data.get(KeyA, out int a, -1);
            pKingdom.data.get(KeyB, out int b, -1);
            if (Cached(pKingdom, a, b)) return _cache;
            _cache = (Blocs.Party(pKingdom, pClans, a), a != b ? Blocs.Party(pKingdom, pClans, b) : null);
            _cacheKey = (pKingdom.id, Time.frameCount, a, b);
            return _cache;
        }

        static (Bloc a, Bloc b) PartiesNow(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyA, out int a, -1);
            pKingdom.data.get(KeyB, out int b, -1);
            return Cached(pKingdom, a, b) ? _cache : Parties(pKingdom, Parliament.Clans(pKingdom));
        }

        static (long kingdom, int frame, int a, int b) _cacheKey = (-1, -1, -1, -1);
        static (Bloc a, Bloc b) _cache;

        static bool Cached(Kingdom pKingdom, int pA, int pB) => _cacheKey == (pKingdom.id, Time.frameCount, pA, pB);

        // 仅当两党均彻底消失时返回 null（局势作废）；单方全员缺席时任选在场势力以保证本轮正常判定
        static ParliamentClan Leader(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            var (a, b) = Parties(pKingdom, pClans);
            if (a == null && b == null) return null;
            return a?.leader ?? b?.leader ?? pClans.Find(c => c.ruling) ?? (pClans.Count > 0 ? pClans[0] : null);
        }

        static bool Lost(Kingdom pKingdom)
        {
            var (a, b) = PartiesNow(pKingdom);
            return a == null || b == null || Mathf.Min(a.seats, b.seats) < Lopsided * Mathf.Max(a.seats, b.seats);
        }

        internal static bool Locked(Kingdom pKingdom, Bloc pBloc)
        {
            if (pKingdom == null || pBloc == null) return false;
            bool on = Situations.IsActive(pKingdom, Def);
            if (!on)
            {
                SituationEnded end = Situations.Ended(pKingdom, Def);
                on = end != null && Date.getCurrentYear() - end.year < GraceYears;
            }
            if (!on) return false;
            pKingdom.data.get(KeyA, out int a, -1);
            pKingdom.data.get(KeyB, out int b, -1);
            return pBloc.id == a || pBloc.id == b;
        }

        static float Hostility(ParliamentClan pFrom, Bloc pTo)
        {
            float sum = 0f;
            int seats = 0;
            foreach (ParliamentClan m in pTo.members)
            {
                sum += m.seats * Mathf.Max(0, -Relations.Value(pFrom, m));
                seats += m.seats;
            }
            return seats > 0 ? sum / seats : 0f;
        }

        static float Mutual(Bloc pA, Bloc pB)
        {
            float sum = 0f;
            int seats = 0;
            foreach (ParliamentClan m in pA.members)
            {
                sum += m.seats * Hostility(m, pB);
                seats += m.seats;
            }
            foreach (ParliamentClan m in pB.members)
            {
                sum += m.seats * Hostility(m, pA);
                seats += m.seats;
            }
            return seats > 0 ? sum / seats : 0f;
        }

        static float Attitude(Kingdom pKingdom, ParliamentClan pClan, List<ParliamentClan> pClans)
        {
            var (a, b) = Parties(pKingdom, pClans);
            if (a == null || b == null) return 0f;
            if (a.Has(pClan)) return Hostility(pClan, b) / FullHostility;
            if (b.Has(pClan)) return Hostility(pClan, a) / FullHostility;
            return pClan.ruling ? -1f : 0f;
        }

        static string Format(Kingdom pKingdom, string pText)
        {
            var (a, b) = PartiesNow(pKingdom);
            pKingdom.data.get(KeyNameA, out string nameA, "");
            pKingdom.data.get(KeyNameB, out string nameB, "");
            return pText.Replace("$a$", a != null ? Blocs.Name(a) : nameA).Replace("$b$", b != null ? Blocs.Name(b) : nameB);
        }

        // 内部直接调用 Situations.Start，固定返回 false 防止外层 Tick 重复开局
        static bool TryOpen(Kingdom pKingdom)
        {
            if (Parliament.Dissolved(pKingdom) || Blocs.Count(pKingdom) < 2) return false;
            List<ParliamentClan> clans = Parliament.Clans(pKingdom);
            List<Bloc> blocs = Blocs.Of(pKingdom, clans);
            if (blocs.Count < 2) return false;
            float line = SeatShare * Parliament.TotalSeats(clans);
            Bloc bestA = null, bestB = null;
            float best = StartHostility;
            for (int i = 0; i < blocs.Count; i++)
                for (int j = i + 1; j < blocs.Count; j++)
                {
                    if (blocs[i].seats < line || blocs[j].seats < line) continue;
                    float h = Mutual(blocs[i], blocs[j]);
                    if (h < best) continue;
                    best = h;
                    (bestA, bestB) = blocs[i].seats >= blocs[j].seats ? (blocs[i], blocs[j]) : (blocs[j], blocs[i]);
                }
            if (bestA == null) return false;
            if (Situations.Start(pKingdom, Def, (k, c) =>
            {
                k.data.set(KeyA, bestA.id);
                k.data.set(KeyB, bestB.id);
                k.data.set(KeyNameA, Blocs.Name(bestA));
                k.data.set(KeyNameB, Blocs.Name(bestB));
                return true;
            }, (k, by) => WorldLogs.Add(WorldLogs.StrifeBegan, Regime.Location(k), null,
                new[] { Blocs.Name(bestA), Blocs.Name(bestB), k.data.name }, new[] { k, k, k }))) DevStarted++;
            return false;
        }

        internal static int DevStarted;
        internal static readonly Dictionary<string, int> DevEnded = new Dictionary<string, int>();

        static void Count(string pOutcome) => DevEnded[pOutcome] = DevEnded.TryGetValue(pOutcome, out int n) ? n + 1 : 1;

        internal static bool[] Opposed(Kingdom pKingdom, List<Bloc> pBlocs, List<ParliamentClan> pClans, ParliamentClan pProposer)
        {
            if (pProposer == null || !Situations.IsActive(pKingdom, Def)) return null;
            var (a, b) = Parties(pKingdom, pClans);
            if (a == null || b == null) return null;
            Bloc other = a.Has(pProposer) ? b : b.Has(pProposer) ? a : null;
            if (other == null) return null;
            var mask = new bool[pClans.Count];
            for (int i = 0; i < pClans.Count; i++) mask[i] = other.Has(pClans[i]);
            return mask;
        }

        internal static void Oppose(bool[] pMask, float[] pScores)
        {
            if (pMask == null) return;
            for (int i = 0; i < pMask.Length; i++)
                if (pMask[i]) pScores[i] -= OpposePenalty;
        }

        static void Compromise(Kingdom pKingdom, ParliamentClan pBy)
        {
            Count("compromise");
            var (a, b) = PartiesNow(pKingdom);
            if (a == null || b == null) return;
            WorldLogs.Add(WorldLogs.StrifeSettled, Regime.Location(pKingdom), null,
                new[] { pKingdom.data.name, Blocs.Name(a), Blocs.Name(b) }, new[] { pKingdom, pKingdom, pKingdom });
            List<ReformLevel> gone = Reforms.Concede(pKingdom, a, b);
            string key = gone.Count == 0 ? "vd_sit_strife_compromise_result" : gone.Count == 1 ? "vd_sit_strife_concede_result" : "vd_sit_strife_concede_both_result";
            Situations.SetResult(pKingdom, Def, key, "$a$", Blocs.Name(a), "$b$", Blocs.Name(b),
                "$reform$", gone.Count > 0 ? LM.Get(gone[0].Name) : "", "$other$", gone.Count > 1 ? LM.Get(gone[1].Name) : "");
        }

        static void Dominance(Kingdom pKingdom, ParliamentClan pBy)
        {
            Count("dominance");
            var (a, b) = PartiesNow(pKingdom);
            if (a == null && b == null) return;
            // 已瓦解的一方在瓦解时已记录日志，此处不再重复记录
            if (a == null || b == null)
            {
                pKingdom.data.get(a == null ? KeyNameA : KeyNameB, out string gone, "");
                Situations.SetResult(pKingdom, Def, "vd_sit_strife_dominance_result", "$winner$", Blocs.Name(a ?? b), "$loser$", gone);
                return;
            }
            Bloc winner = a.seats >= b.seats ? a : b, loser = winner == a ? b : a;
            WorldLogs.Add(WorldLogs.StrifeDominant, Regime.Location(pKingdom), null,
                new[] { Blocs.Name(winner), pKingdom.data.name, Blocs.Name(loser) }, new[] { pKingdom, pKingdom, pKingdom });
            Situations.SetResult(pKingdom, Def, "vd_sit_strife_dominance_result", "$winner$", Blocs.Name(winner), "$loser$", Blocs.Name(loser));
        }

        static bool CanDissolve(Kingdom pKingdom)
        {
            if (Government.IsRepublic(pKingdom) && !Government.IsMilitary(pKingdom)) return false;
            List<ParliamentClan> clans = Parliament.Clans(pKingdom);
            var (a, b) = Parties(pKingdom, clans);
            ParliamentClan crown = clans.Find(c => c.ruling);
            return a != null && b != null && crown != null && (a.Has(crown) || b.Has(crown));
        }

        static Bloc Rebels(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            var (a, b) = Parties(pKingdom, pClans);
            if (a == null || b == null) return null;
            ParliamentClan crown = pClans.Find(c => c.ruling);
            if (crown == null) return a.seats <= b.seats ? a : b;
            if (a.Has(crown)) return b;
            if (b.Has(crown)) return a;
            return Favor(a, crown) <= Favor(b, crown) ? a : b;
        }

        static bool CanRise(Kingdom pKingdom)
        {
            Bloc rebels = Rebels(pKingdom, Parliament.Clans(pKingdom));
            if (rebels?.leader == null) return false;
            foreach (ParliamentClan pc in rebels.members)
                if (pc.cities.Exists(c => c.kingdom == pKingdom && !c.isCapitalCity() && c.units.Count > 0)) return true;
            return false;
        }

        static void CivilWar(Kingdom pKingdom, ParliamentClan pBy)
        {
            Count("civil_war");
            if (!GreatRebellion.LawOn) return;
            Bloc rebels = Rebels(pKingdom, Parliament.Clans(pKingdom));
            if (rebels == null) return;
            string name = Blocs.Name(rebels);
            if (Rise(pKingdom, rebels, name)) Situations.SetResult(pKingdom, Def, "vd_sit_strife_civil_war_result", "$bloc$", name);
        }

        static bool Rise(Kingdom pKingdom, Bloc pRebels, string pName)
        {
            if (pRebels.leader == null) return false;
            Kingdom rebel;
            CivilWars.Begin(pKingdom);
            try { if (GreatRebellion.RiseParty(pKingdom, pRebels, out rebel) == 0) return false; }
            finally { CivilWars.Cancel(); }
            WorldLogs.Add(WorldLogs.CivilWar, Regime.Location(pKingdom), pRebels.leader.voice, new[] { pName, pKingdom.data.name }, new[] { pKingdom, pKingdom });
            CivilWars.Open(pKingdom, rebel);
            return true;
        }

        internal struct Revolt
        {
            public Bloc bloc;
            public float ratio, grievance, personality, distress;
            public float Motive => RevoltMotive * ratio * ratio * grievance * personality * distress;
            public float Now => Motive / (Motive + 1f);
            public float Yearly => Now * YearlyShare;
        }

        // 反对党已瓦解、掌权氏族已属该党或无城可起时，bloc 为 null
        internal static Revolt Weigh(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            var r = new Revolt();
            pKingdom.data.get(KeyOpposition, out int id, -1);
            if (id < 0 || !GreatRebellion.LawOn) return r;
            Bloc bloc = Blocs.Party(pKingdom, pClans, id);
            ParliamentClan crown = pClans.Find(c => c.ruling);
            if (bloc?.leader == null || crown == null || bloc.Has(crown)) return r;
            int own = 0;
            foreach (ParliamentClan pc in bloc.members)
                foreach (City c in pc.cities)
                    if (c.kingdom == pKingdom && !c.isCapitalCity() && c.units.Count > 0) own += c.countWarriors() * 2 + 5;
            if (own == 0) return r;
            r.bloc = bloc;
            float crownPower = Vassals.Power(pKingdom) - own;
            foreach (Kingdom v in Vassals.GetVassals(pKingdom)) crownPower += Vassals.Power(v) * Integration.Get(v) / 100f * VassalBacking;
            r.ratio = Mathf.Min(RevoltRatioMax, own / Mathf.Max(1f, crownPower));
            r.grievance = Mathf.Clamp01(-Favor(bloc, crown) / 100f);
            Actor leader = bloc.leader.voice;
            r.personality = leader != null && leader.isAlive() ? Motives.Personality(leader, Motives.Stat(leader, Motives.Aggression), true) : 0.5f;
            CyclePhase phase = Cycle.Get(pKingdom);
            r.distress = 1f + (pKingdom.hasEnemies() ? WarDistress : 0f) + Guard.Disarray(pKingdom)
                         + (phase == CyclePhase.Decline ? DeclineDistress : phase == CyclePhase.Collapse ? CollapseDistress : 0f);
            return r;
        }

        // 议会关闭期间每年调用一次
        internal static void YearlyRevolt(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            pKingdom.data.get(KeyOpposition, out int id, -1);
            if (id < 0 || !Tune.Strife.On) return;
            Revolt r = Weigh(pKingdom, pClans);
            if (r.bloc == null || !Randy.randomChance(r.Yearly)) return;
            if (!Rise(pKingdom, r.bloc, Blocs.Name(r.bloc))) return;
            Count("late_revolt");
            Pacify(pKingdom);
        }

        internal static void Pacify(Kingdom pKingdom) => pKingdom.data.removeInt(KeyOpposition);

        static float Favor(Bloc pBloc, ParliamentClan pTo)
        {
            float sum = 0f;
            foreach (ParliamentClan m in pBloc.members) sum += m.seats * Relations.Value(m, pTo);
            return pBloc.seats > 0 ? sum / pBloc.seats : 0f;
        }

        static void DissolveParliament(Kingdom pKingdom, ParliamentClan pBy)
        {
            Count("dissolve");
            if (!CanDissolve(pKingdom)) return;
            List<ParliamentClan> clans = Parliament.Clans(pKingdom);
            var (a, b) = Parties(pKingdom, clans);
            ParliamentClan crown = clans.Find(c => c.ruling);
            Bloc opposition = a.Has(crown) ? b : a;
            foreach (ParliamentClan pc in clans)
                if (pc.Key != crown.Key) Relations.Grudge(pc, crown, opposition.Has(pc) ? OppositionGrudge : BystanderGrudge);
            string oppositionName = Blocs.Name(opposition);
            Parliament.Dissolve(pKingdom);
            pKingdom.data.set(KeyOpposition, opposition.id);
            Actor ruler = pKingdom.king;
            WorldLogs.Add(WorldLogs.Dissolved, Regime.Location(pKingdom), ruler,
                new[] { ruler != null ? ruler.getName() : "", pKingdom.data.name }, new[] { pKingdom, pKingdom });
            string rulerName = ruler != null ? ruler.getName() : "";
            Revolt r = Weigh(pKingdom, clans);
            bool rises = r.bloc != null && Randy.randomChance(r.Now) && Rise(pKingdom, r.bloc, oppositionName);
            if (rises)
            {
                Count("dissolve_revolt");
                Pacify(pKingdom);
            }
            Situations.SetResult(pKingdom, Def, rises ? "vd_sit_strife_dissolve_war_result" : "vd_sit_strife_dissolve_result", "$ruler$", rulerName, "$opposition$", oppositionName);
        }

        static void Coup(Kingdom pKingdom, ParliamentClan pBy)
        {
            Count("coup");
            Actor general = Mutiny.Strongman(pKingdom);
            if (general == null) return;
            string name = general.getName();
            bool crowned = Regime.Usurp(pKingdom, general);
            Situations.SetResult(pKingdom, Def, crowned ? "vd_sit_strife_coup_result" : "vd_sit_strife_coup_junta_result", "$leader$", name);
        }
    }
}
