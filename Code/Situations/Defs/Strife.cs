using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 党争：议会里两个大集团互相敌视。两党各家按对另一党的恶感往失控推，国家越大、王朝越弱推得越凶；
    // 不在两党里的王室、王朝鼎盛、旷日持久的内斗往平息拉，其余家族观望。
    // 两党是开局时的两个集团（按集团编号记），发起方是第一个集团眼下的领袖；任一个集团瓦解或两党合流，局势作废。
    // 党争期间对方党提的议案一律多一分反对（Oppose），议案越容易被否决，输的一方越记仇，两党越敌视
    public static class Strife
    {
        // 两个集团都要过这么多议席、互相恶感过这么多才开局（分属两个集团的门户之见就有 15）
        const float SeatShare = 0.3f;
        const float StartHostility = 15f;
        // 恶感到这么多时两党各家出全力
        const float FullHostility = 40f;
        // 小的一方议席不到大的一方的这么多，就是一党独大
        const float Lopsided = 0.25f;
        // 臃肿的巨人：多于这么多座城后每座城往失控推这么多，封顶
        const int GiantFrom = 5;
        const float GiantPerCity = 0.02f, GiantMax = 0.3f;
        const float DeclinePush = 0.1f, CollapsePush = 0.2f, PrimePull = -0.2f;
        // 疲于内斗：每年往平息拉这么多，不封顶。只在派系对立时全额，相互倾轧时剩三分之一，彻底决裂时没有
        static readonly float[] FatiguePerYear = { -0.03f, -0.01f, 0f };
        // 彻底决裂时每年至少往失控走这么多：到了这一步再也拉不回来
        const float RuptureFloor = 0.3f;
        // 对立投票：对方党提的议案，本党各家表决时得失多扣这么多（惯性是 0.1）
        internal const float OpposePenalty = 0.15f;
        // 军事政变的分数：将领的兵占全国兵力的比例 × 它
        const float CoupWeight = 2f;
        // 解散议会：反对党各家对掌权家族记满积怨，其余各家记一笔
        const float OppositionGrudge = -60f, BystanderGrudge = -20f;

        // 党争收场后这么多年里，两党照样锁着（不能脱离、挖角、合流），免得一散了之
        const int GraceYears = 10;

        const string KeyA = "vd_sit_strife_a", KeyB = "vd_sit_strife_b";
        // 开局时两党的名字：某一党中途瓦解后，起因说明和落幕记录照样写得出是谁和谁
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
            // 解散议会和内战按政体只有一种有分，军事政变和它按分数比例抽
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

        // ---------- 两党 ----------

        // 开局时记下的两个集团，按存档里的名单认：成员一时不在场（休眠、暂时没议席），集团照样算数，只是议席少了。
        // 某一个已经从名单上消失时它是空。同一帧里算过就直接用
        internal static (Bloc a, Bloc b) Parties(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            pKingdom.data.get(KeyA, out int a, -1);
            pKingdom.data.get(KeyB, out int b, -1);
            if (Cached(pKingdom, a, b)) return _cache;
            _cache = (Blocs.Party(pKingdom, pClans, a), a != b ? Blocs.Party(pKingdom, pClans, b) : null);
            _cacheKey = (pKingdom.id, Time.frameCount, a, b);
            return _cache;
        }

        // 不在每年推进的那一轮里时用：同一帧里没算过才重建议会
        static (Bloc a, Bloc b) PartiesNow(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyA, out int a, -1);
            pKingdom.data.get(KeyB, out int b, -1);
            return Cached(pKingdom, a, b) ? _cache : Parties(pKingdom, Parliament.Clans(pKingdom));
        }

        static (long kingdom, int frame, int a, int b) _cacheKey = (-1, -1, -1, -1);
        static (Bloc a, Bloc b) _cache;

        static bool Cached(Kingdom pKingdom, int pA, int pB) => _cacheKey == (pKingdom.id, Time.frameCount, pA, pB);

        // 发起方：第一个集团眼下议席最多的成员。两个集团都已经不在时是空（局势作废）；
        // 一党的成员一个都不在场时随便认一个在场的势力，这一年照常判定
        static ParliamentClan Leader(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            var (a, b) = Parties(pKingdom, pClans);
            if (a == null && b == null) return null;
            return a?.leader ?? b?.leader ?? pClans.Find(c => c.ruling) ?? (pClans.Count > 0 ? pClans[0] : null);
        }

        // 一党输了：一个集团已经从名单上消失（党争期间不能脱离，只剩成员灭绝、丢光议席这一种），
        // 或者在场的议席不到另一党的四分之一
        static bool Lost(Kingdom pKingdom)
        {
            var (a, b) = PartiesNow(pKingdom);
            return a == null || b == null || Mathf.Min(a.seats, b.seats) < Lopsided * Mathf.Max(a.seats, b.seats);
        }

        // 两党的集团眼下锁不锁：党争期间和收场后 GraceYears 年里，成员不能脱离、不能被挖走，两党都不能合流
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

        // pFrom 对另一个集团的恶感：对它各成员的负好感按议席加权平均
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

        // 两个集团之间的恶感：双方各家的恶感按议席加权平均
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

        // 两党各家按对另一党的恶感推；不在两党里的王室往平息拉；其余观望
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

        // ---------- 开局 ----------

        // 每年：议会里两个集团各过三成议席、互相恶感够深，取最敌视的一对开局。解散期间不开局。
        // 自己开局并记世界日志，返回 false 让每年的检查不再重复开
        static bool TryOpen(Kingdom pKingdom)
        {
            // 先看存档里有没有两个集团，没有就不重建议会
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

        // 开发统计：开局的场数、各结局的场数（sit strife 读）
        internal static int DevStarted;
        internal static readonly Dictionary<string, int> DevEnded = new Dictionary<string, int>();

        static void Count(string pOutcome) => DevEnded[pOutcome] = DevEnded.TryGetValue(pOutcome, out int n) ? n + 1 : 1;

        // ---------- 对立投票 ----------

        // 党争期间，一党提出的议案，另一党各家表决时得失多扣一点，更倾向反对。
        // 返回哪几家要扣（按 pClans 的下标）；不在党争里、提案人不在两党里时是空。起草时一个提案人算一次，各选项共用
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

        // ---------- 左头 ----------

        static void Compromise(Kingdom pKingdom, ParliamentClan pBy)
        {
            Count("compromise");
            var (a, b) = PartiesNow(pKingdom);
            if (a == null || b == null) return;
            WorldLogs.Add(WorldLogs.StrifeSettled, Regime.Location(pKingdom), null,
                new[] { pKingdom.data.name, Blocs.Name(a), Blocs.Name(b) }, new[] { pKingdom, pKingdom, pKingdom });
            Situations.SetResult(pKingdom, Def, "vd_sit_strife_compromise_result", "$a$", Blocs.Name(a), "$b$", Blocs.Name(b));
        }

        static void Dominance(Kingdom pKingdom, ParliamentClan pBy)
        {
            Count("dominance");
            var (a, b) = PartiesNow(pKingdom);
            if (a == null && b == null) return;
            // 一党已经散了：它散的时候记过集团瓦解的日志，这里不再记；落幕记录里败方用开局时存下的名字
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

        // ---------- 右头 ----------

        // 解散得了：君主国、军事共和国，掌权家族在其中一党里
        static bool CanDissolve(Kingdom pKingdom)
        {
            if (Government.IsRepublic(pKingdom) && !Government.IsMilitary(pKingdom)) return false;
            List<ParliamentClan> clans = Parliament.Clans(pKingdom);
            var (a, b) = Parties(pKingdom, clans);
            ParliamentClan crown = clans.Find(c => c.ruling);
            return a != null && b != null && crown != null && (a.Has(crown) || b.Has(crown));
        }

        // 起兵的一党：共和国由在野党起兵；掌权家族不在两党里时，对它更不满的一党起兵。两党不全时是空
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

        // 起得了兵：起兵的一党有领袖，手里有本国首都以外、有人的城（同 GreatRebellion.RiseParty 挑城的条件）
        static bool CanRise(Kingdom pKingdom)
        {
            Bloc rebels = Rebels(pKingdom, Parliament.Clans(pKingdom));
            if (rebels?.leader == null) return false;
            foreach (ParliamentClan pc in rebels.members)
                if (pc.cities.Exists(c => c.kingdom == pKingdom && !c.isCapitalCity() && c.units.Count > 0)) return true;
            return false;
        }

        // 内战：起兵的一党带着它的城自立。原版「叛乱」世界法则关掉时不起兵
        static void CivilWar(Kingdom pKingdom, ParliamentClan pBy)
        {
            Count("civil_war");
            if (!GreatRebellion.LawOn) return;
            Bloc rebels = Rebels(pKingdom, Parliament.Clans(pKingdom));
            if (rebels == null) return;
            string name = Blocs.Name(rebels);
            if (rebels.leader != null && GreatRebellion.RiseParty(pKingdom, rebels) > 0)
            {
                WorldLogs.Add(WorldLogs.CivilWar, Regime.Location(pKingdom), rebels.leader.voice, new[] { name, pKingdom.data.name }, new[] { pKingdom, pKingdom });
                Situations.SetResult(pKingdom, Def, "vd_sit_strife_civil_war_result", "$bloc$", name);
            }
        }

        // 一个集团对掌权家族的好感，按议席加权平均
        static float Favor(Bloc pBloc, ParliamentClan pTo)
        {
            float sum = 0f;
            foreach (ParliamentClan m in pBloc.members) sum += m.seats * Relations.Value(m, pTo);
            return pBloc.seats > 0 ? sum / pBloc.seats : 0f;
        }

        // 解散议会：反对党各家对掌权家族记满积怨，其余各家（同党的盟友、散户）记一笔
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
            Actor ruler = pKingdom.king;
            WorldLogs.Add(WorldLogs.Dissolved, Regime.Location(pKingdom), ruler,
                new[] { ruler != null ? ruler.getName() : "", pKingdom.data.name }, new[] { pKingdom, pKingdom });
            Situations.SetResult(pKingdom, Def, "vd_sit_strife_dissolve_result", "$ruler$", ruler != null ? ruler.getName() : "", "$opposition$", oppositionName);
        }

        // 军事政变：全国战功最高、手里有军队的队长夺取政权，同乱世夺权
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
