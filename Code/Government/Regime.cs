using System;
using System.Collections.Generic;
using ai;
using ai.behaviours;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Regime
    {
        const string KeyTermStart = "vd_gov_term_start";
        const string KeyTermRuler = "vd_gov_term_ruler";

        static int TermYears => Tune.TermYears.Int;
        const int Candidates = 3;
        const float RepublicOnExtinction = 0.4f;
        const float RepublicOnExtinctionLeaning = 0.8f;
        const float EmperorChance = 0.005f;
        static float CoupChance => Tune.CoupChance.Share;

        static readonly string[] AmbitiousTraits = { "ambitious", "bloodlust", "evil", "hotheaded", "paranoid" };
        static readonly string[] MeekTraits = { "content", "honest", "pacifist", "peaceful" };

        internal static Vector2 Location(Kingdom pKingdom) => pKingdom.hasCapital() ? pKingdom.capital.last_city_center : Vector2.zero;

        static bool Has(Culture pCulture, string pTrait) => pCulture != null && pCulture.hasTrait(pTrait);

        internal static bool Ambitious(Actor pActor)
        {
            foreach (string t in AmbitiousTraits)
            {
                if (pActor.hasTrait(t)) return true;
            }
            return false;
        }

        public static int Ability(Actor pActor)
        {
            int n = (int)(pActor.stats["diplomacy"] + pActor.stats["warfare"] + pActor.stats["stewardship"]);
            if (pActor.hasCulture())
            {
                if (pActor.culture.hasTrait("patriarchy") && pActor.isSexMale()) n += 999;
                if (pActor.culture.hasTrait("matriarchy") && pActor.isSexFemale()) n += 999;
            }
            return n;
        }

        const float RenownWeight = 4f;

        // 需先存入局部变量；在 Mono 下合并为单表达式曾导致能力项丢失
        public static float Standing(Actor pActor)
        {
            int ability = Ability(pActor);
            float renown = RenownWeight * Mathf.Sqrt(Mathf.Max(0, pActor.renown));
            return ability + renown;
        }

        public static Election Vote(Kingdom pKingdom)
        {
            var e = new Election { clans = Parliament.Clans(pKingdom) };
            e.blocs = Blocs.Of(pKingdom, e.clans);
            var byClan = new Dictionary<Clan, ParliamentClan>();
            foreach (ParliamentClan pc in e.clans) if (!pc.cadet) byClan[pc.clan] = pc;
            Actor incumbent = pKingdom.hasKing() && pKingdom.king.isAlive() ? pKingdom.king : null;
            if (incumbent != null && incumbent.isAdult() && incumbent.hasClan() && byClan.TryGetValue(incumbent.clan, out ParliamentClan own))
                e.candidates.Add(new Candidate { actor = incumbent, clan = own, incumbent = true, bloc = Blocs.Find(e.blocs, own) });

            // 按城主所占城市归属查找势力，确保君主国改制共和时宗室城主可被其所在集团推举
            var best = new Dictionary<ParliamentClan, Actor>();
            foreach (City city in pKingdom.getCities())
            {
                Actor a = city.leader;
                if (a == null || !a.isAlive() || !a.isAdult() || a == incumbent || !a.hasClan() || !a.isUnitFitToRule()) continue;
                if (e.candidates.Exists(c => c.clan.clan == a.clan)) continue;
                ParliamentClan pc = e.clans.Find(p => p.clan == a.clan && p.cities.Contains(city));
                if (pc == null && !byClan.TryGetValue(a.clan, out pc)) continue;
                if (!best.TryGetValue(pc, out Actor b) || Standing(a) > Standing(b)) best[pc] = a;
            }
            var others = new List<KeyValuePair<ParliamentClan, Actor>>(best);
            others.Sort((x, y) => Standing(y.Value).CompareTo(Standing(x.Value)));
            foreach (Bloc b in e.blocs)
            {
                if (e.candidates.Exists(c => c.bloc == b)) continue;
                int i = others.FindIndex(o => b.Has(o.Key));
                if (i >= 0) e.candidates.Add(new Candidate { actor = others[i].Value, clan = others[i].Key, bloc = b });
            }
            foreach (var (pc, a) in others)
            {
                if (e.candidates.Count >= Candidates) break;
                if (Blocs.Find(e.blocs, pc) != null || e.candidates.Exists(c => c.clan.clan == a.clan)) continue;
                e.candidates.Add(new Candidate { actor = a, clan = pc });
            }
            if (e.candidates.Count == 0) return null;

            foreach (ParliamentClan pc in e.clans)
            {
                Bloc bloc = Blocs.Find(e.blocs, pc);
                Candidate pick = bloc != null ? e.candidates.Find(c => c.bloc == bloc) : null;
                float near = float.MaxValue;
                if (pick == null)
                    foreach (Candidate c in e.candidates)
                    {
                        float dx = pc.x - c.clan.x, dy = pc.y - c.clan.y;
                        float d = dx * dx + dy * dy;
                        if (d < near) { near = d; pick = c; }
                    }
                e.votes[pc] = pick;
                pick.votes += pc.seats;
            }
            foreach (Candidate c in e.candidates)
            {
                if (e.winner == null || c.votes > e.winner.votes) e.winner = c;
            }
            return e;
        }

        // 无合格候选人时取能力最高的城主；仅当城主全部未成年时才取未成年者，避免执政空缺
        static Actor Fallback(Kingdom pKingdom)
        {
            Actor best = null;
            foreach (City city in pKingdom.getCities())
            {
                Actor a = city.leader;
                if (a == null || !a.isAlive() || !a.isUnitFitToRule()) continue;
                if (best == null || (a.isAdult() != best.isAdult() ? a.isAdult() : Ability(a) > Ability(best))) best = a;
            }
            return best;
        }

        public static Actor Elect(Kingdom pKingdom)
        {
            Election e = Vote(pKingdom);
            if (e == null) return Fallback(pKingdom);
            Feud(e);
            return e.winner.actor;
        }

        const float ElectionLoss = 0.5f;

        static void Feud(Election pElection)
        {
            Bloc won = pElection.winner.bloc;
            if (won == null) return;
            foreach (Candidate c in pElection.candidates)
            {
                if (c.bloc == null || c.bloc == won) continue;
                foreach (ParliamentClan m in c.bloc.members)
                    foreach (ParliamentClan w in won.members) Relations.Rival(m, w, ElectionLoss);
            }
        }

        public static int YearsToElection(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyTermStart, out int start, -1);
            if (start < 0) return TermYears;
            return Mathf.Max(0, TermYears - (Date.getCurrentYear() - start));
        }

        public static void Reelect(Kingdom pKingdom)
        {
            Election e = Vote(pKingdom);
            if (e == null) return;
            Feud(e);
            if (e.winner.incumbent)
            {
                StartTerm(pKingdom, e.winner.actor);
                WorldLogs.Add(WorldLogs.Reelected, Location(pKingdom), e.winner.actor,
                    new[] { e.winner.actor.getName(), pKingdom.data.name, Government.RulerKey(pKingdom) }, new[] { pKingdom, pKingdom });
                return;
            }
            Appoint(pKingdom, e.winner.actor);
        }

        public static void Appoint(Kingdom pKingdom, Actor pActor)
        {
            if (pActor == null || !pActor.isAlive()) return;
            if (pKingdom.king == pActor)
            {
                StartTerm(pKingdom, pActor);
                return;
            }
            Install(pKingdom, pActor, GovForm.Republic);
            WorldLogs.Add(WorldLogs.Elected, Location(pKingdom), pActor,
                new[] { pActor.getName(), pKingdom.data.name, Government.RulerKey(pKingdom) }, new[] { pKingdom, pKingdom });
        }

        // 标记模组主动立君期间，供 Regency.OnAccession 区分原版继位
        internal static bool Installing { get; private set; }

        internal static void Install(Kingdom pKingdom, Actor pActor, GovForm pForm, bool pMilitary = false, bool pForced = false)
        {
            long before = RulingClan(pKingdom);
            bool seated = pKingdom.king == pActor;
            if (!seated && pKingdom.hasKing()) pKingdom.removeKing();
            if (Government.Form(pKingdom) != pForm || pMilitary) Government.SetForm(pKingdom, pForm, pMilitary);
            // 原版 try_new_plot 要求发起人归属氏族，因此将领执政也需确保拥有氏族
            if (pForm != GovForm.Republic || pMilitary) EnsureClan(pActor);
            bool dynasty = pForm != GovForm.Republic && pActor.clan.id != before;
            // 先清空 royal_clan_id，使原版 setKing 将新君氏族立为新王室而非触发王室易主逻辑
            if (dynasty) pKingdom.data.royal_clan_id = -1L;
            if (seated) pKingdom.trySetRoyalClan();
            else Seat(pKingdom, pActor);
            if (pForm == GovForm.Republic) StartTerm(pKingdom, pActor);
            else ClearTerm(pKingdom);
            if (dynasty || pForced && pForm == GovForm.Republic)
            {
                Cycle.Takeover(pKingdom, pForced);
                Reforms.OnTakeover(pKingdom);
            }
            AfterChange(pKingdom);
        }

        static long RulingClan(Kingdom pKingdom)
        {
            if (!Government.IsRepublic(pKingdom) && pKingdom.data.royal_clan_id >= 0) return pKingdom.data.royal_clan_id;
            return pKingdom.hasKing() && pKingdom.king.hasClan() ? pKingdom.king.clan.id : -1L;
        }

        static void Seat(Kingdom pKingdom, Actor pActor)
        {
            pKingdom.data.timer_new_king = 0f;
            pKingdom.clearKingData();
            if (pActor.hasCity())
            {
                pActor.stopBeingWarrior();
                if (pActor.isCityLeader()) pActor.city.removeLeader();
            }
            if (pKingdom.hasCapital() && pActor.city != pKingdom.capital) pActor.joinCity(pKingdom.capital);
            Installing = true;
            try { pKingdom.setKing(pActor); }
            finally { Installing = false; }
        }

        static void StartTerm(Kingdom pKingdom, Actor pRuler)
        {
            pKingdom.data.set(KeyTermStart, Date.getCurrentYear());
            pKingdom.data.set(KeyTermRuler, pRuler.data.id);
        }

        static void ClearTerm(Kingdom pKingdom)
        {
            pKingdom.data.removeInt(KeyTermStart);
            pKingdom.data.removeLong(KeyTermRuler);
        }

        internal static bool TryElect(Kingdom pKingdom)
        {
            Actor ruler = Elect(pKingdom);
            if (ruler == null) return false;
            Install(pKingdom, ruler, GovForm.Republic);
            WorldLogs.Add(WorldLogs.Elected, Location(pKingdom), ruler,
                new[] { ruler.getName(), pKingdom.data.name, Government.RulerKey(pKingdom) }, new[] { pKingdom, pKingdom });
            return true;
        }

        internal static bool TryRepublicOnExtinction(Kingdom pKingdom)
        {
            if (Government.IsRepublic(pKingdom)) return TryElect(pKingdom);
            if (!Tune.ExtinctRepublic.On) return false;
            Culture culture = pKingdom.culture;
            bool leaning = Has(culture, "diplomatic_ascension") || Has(culture, "golden_rule");
            if (!Randy.randomChance(leaning ? RepublicOnExtinctionLeaning : RepublicOnExtinction)) return false;
            return FoundRepublic(pKingdom);
        }

        internal static bool FoundRepublic(Kingdom pKingdom)
        {
            Actor ruler = Elect(pKingdom);
            if (ruler == null) return false;
            Install(pKingdom, ruler, GovForm.Republic);
            WorldLogs.Add(WorldLogs.RepublicFounded, Location(pKingdom), ruler,
                new[] { pKingdom.data.name, ruler.getName() }, new[] { pKingdom, pKingdom });
            return true;
        }

        internal static void Enthrone(Kingdom pKingdom, Actor pActor)
        {
            Install(pKingdom, pActor, GovForm.Monarchy);
            WorldLogs.Add(WorldLogs.Enthroned, Location(pKingdom), pActor,
                new[] { pActor.getName(), pKingdom.data.name }, new[] { pKingdom, pKingdom });
        }

        // 原版 newClan 不会立即设置族长，此处显式调用 setChief 以便议会即时识别
        internal static void EnsureClan(Actor pActor)
        {
            if (pActor.hasClan()) return;
            World.world.clans.newClan(pActor, true).setChief(pActor);
        }

        static void AfterChange(Kingdom pKingdom)
        {
            if (Settings.GovernmentAutoEnabled) Government.Update(pKingdom);
        }

        public static void Reform(Kingdom pKingdom, GovForm pForm)
        {
            if (Government.Form(pKingdom) == pForm) return;
            ClearTerm(pKingdom);
            // 先移除君主再变更政体，使历代统治者记录保留原君主称号
            if (pForm == GovForm.Republic && pKingdom.hasKing()) pKingdom.removeKing();
            Government.SetForm(pKingdom, pForm);
            if (pForm != GovForm.Republic && pKingdom.hasKing() && pKingdom.king.isAlive())
            {
                EnsureClan(pKingdom.king);
                pKingdom.trySetRoyalClan();
            }
            AfterChange(pKingdom);
        }

        public static void YearEnd(Kingdom k)
        {
            if (Government.IsRepublic(k)) UpdateTerm(k);
            if (Tune.Coup.On && TryMutiny(k)) return;
            Regency.TryOpen(k);
            if (Tune.Coronation.On) TryCrown(k);
        }

        static void UpdateTerm(Kingdom pKingdom)
        {
            if (!pKingdom.hasKing() || !pKingdom.king.isAlive()) return;
            pKingdom.data.get(KeyTermStart, out int start, -1);
            pKingdom.data.get(KeyTermRuler, out long rulerId, -1L);
            if (start < 0 || rulerId != pKingdom.king.data.id)
            {
                StartTerm(pKingdom, pKingdom.king);
                return;
            }
            if (Date.getCurrentYear() - start < TermYears) return;
            Reelect(pKingdom);
        }

        internal static void TryCrown(Kingdom pKingdom)
        {
            if (!Government.IsRepublic(pKingdom) || !Cycle.IsEmpire(pKingdom) || Situations.IsActive(pKingdom, Coronation.Def)) return;
            if (Cycle.Get(pKingdom) != CyclePhase.Prime) return;
            Actor ruler = pKingdom.king;
            if (ruler == null || !ruler.isAlive()) return;
            if (!Randy.randomChance(EmperorChance * CrownWeight(ruler))) return;
            if (Situations.Available(Coronation.Def) && Coronation.TryOpen(pKingdom)) return;
            Crown(pKingdom, ruler);
        }

        internal static void Crown(Kingdom pKingdom, Actor pRuler)
        {
            Install(pKingdom, pRuler, GovForm.Monarchy);
            WorldLogs.Add(WorldLogs.Crowned, Location(pKingdom), pRuler,
                new[] { pRuler.getName(), pKingdom.data.name }, new[] { pKingdom, pKingdom });
        }

        static int CrownWeight(Actor pRuler)
        {
            foreach (string t in MeekTraits)
            {
                if (pRuler.hasTrait(t)) return 0;
            }
            int w = 1;
            if (pRuler.hasTrait("ambitious")) w += 3;
            if (pRuler.hasTrait("bloodlust")) w += 2;
            if (pRuler.hasTrait("evil")) w += 2;
            if (pRuler.hasTrait("hotheaded")) w += 1;
            if (pRuler.hasTrait("paranoid")) w += 1;
            if (pRuler.hasTrait("kingslayer")) w += 1;
            if (pRuler.hasTrait("veteran")) w += 1;
            return w;
        }

        internal static bool TryMutiny(Kingdom pKingdom)
        {
            if (Situations.IsActive(pKingdom, Mutiny.Def) || Cycle.Get(pKingdom) != CyclePhase.Collapse) return false;
            float chance = CoupChance * (Has(pKingdom.culture, "warriors_ascension") ? 2f : 1f);
            if (!Randy.randomChance(chance)) return false;
            if (Situations.Available(Mutiny.Def)) return Mutiny.TryOpen(pKingdom, false);
            Actor general = Mutiny.Strongman(pKingdom);
            if (general == null) return false;
            Usurp(pKingdom, general);
            return true;
        }

        internal static bool WillRise(Kingdom pKingdom, Actor pGeneral) => Ambitious(pGeneral) || !Government.IsMilitary(pKingdom);

        internal static bool Usurp(Kingdom pKingdom, Actor pGeneral)
        {
            if (Ambitious(pGeneral))
            {
                Install(pKingdom, pGeneral, GovForm.Monarchy, pForced: true);
                WorldLogs.Add(WorldLogs.Usurped, Location(pKingdom), pGeneral,
                    new[] { pGeneral.getName(), pKingdom.data.name }, new[] { pKingdom, pKingdom });
                return true;
            }
            Install(pKingdom, pGeneral, GovForm.Republic, true, true);
            WorldLogs.Add(WorldLogs.Junta, Location(pKingdom), pGeneral,
                new[] { pKingdom.data.name, pGeneral.getName() }, new[] { pKingdom, pKingdom });
            return false;
        }

        internal static bool IsGeneral(Actor pActor) => pActor.isAlive() && !pActor.isKing() && pActor.is_army_captain && pActor.army != null;

        internal static Actor TopGeneral(Kingdom pKingdom, Func<Actor, bool> pWhere = null)
        {
            Actor best = null;
            foreach (City city in pKingdom.getCities())
            {
                foreach (Actor a in city.getUnits())
                {
                    if (!IsGeneral(a) || (best != null && a.data.kills <= best.data.kills)) continue;
                    if (pWhere == null || pWhere(a)) best = a;
                }
            }
            return best;
        }
    }

    public class Candidate
    {
        public Actor actor;
        public ParliamentClan clan;
        public Bloc bloc;
        public bool incumbent;
        public int votes;
    }

    public class Election
    {
        public List<ParliamentClan> clans;
        public List<Bloc> blocs;
        public readonly List<Candidate> candidates = new List<Candidate>();
        public readonly Dictionary<ParliamentClan, Candidate> votes = new Dictionary<ParliamentClan, Candidate>();
        public Candidate winner;
    }

    [HarmonyPatch(typeof(KingdomBehCheckKing), nameof(KingdomBehCheckKing.execute))]
    static class Patch_CheckKing
    {
        static bool Prefix(Kingdom pKingdom, ref BehResult __result)
        {
            if (!Safety.On(Sys.Government)) return true;
            try
            {
                if (pKingdom.data.timer_new_king > 0f) return true;
                if (pKingdom.hasKing() && pKingdom.king.isAlive()) return true;
                if (Situations.Available(Vacancy.Def) && Situations.IsActive(pKingdom, Vacancy.Def))
                {
                    __result = BehResult.Continue;
                    return false;
                }
                if (!Government.IsRepublic(pKingdom) || !Regime.TryElect(pKingdom)) return true;
                __result = BehResult.Continue;
                return false;
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Government, "共和国选举执政", e);
                // 异常回退前若执政已就位，则不再放行原版另立国王逻辑
                if (!pKingdom.hasKing() || !pKingdom.king.isAlive()) return true;
                __result = BehResult.Continue;
                return false;
            }
        }
    }

    [HarmonyPatch(typeof(KingdomBehCheckKing), "checkKingdomChaos")]
    static class Patch_KingdomChaos
    {
        static bool Prefix(Kingdom pMainKingdom)
        {
            if (!Safety.On(Sys.Government)) return true;
            bool republic = Government.IsRepublic(pMainKingdom);
            try
            {
                if (!republic && Situations.Available(Vacancy.Def) && Vacancy.TryOpen(pMainKingdom)) return false;
                return !Regime.TryRepublicOnExtinction(pMainKingdom);
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Government, "绝嗣改共和国", e);
                // 异常回退前若已转为共和制，则不再放行原版分裂国家逻辑
                return republic || !Government.IsRepublic(pMainKingdom);
            }
        }
    }

    [HarmonyPatch(typeof(Kingdom), nameof(Kingdom.trySetRoyalClan))]
    static class Patch_RoyalClan
    {
        static bool Prefix(Kingdom __instance)
        {
            if (!Safety.On(Sys.Government)) return true;
            try { return !Government.IsRepublic(__instance); }
            catch (Exception e) { Safety.Fail(Sys.Government, "共和国不设王室", e); return true; }
        }
    }
}
