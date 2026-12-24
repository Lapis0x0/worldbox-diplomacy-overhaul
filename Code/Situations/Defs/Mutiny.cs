using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Mutiny
    {
        const float MartialLean = 0.3f, FarLean = 0.3f, CrownLean = 1f;
        internal const float ArmyWeight = 1f;
        const float Months = 4f;
        internal const float ChaosPressure = 0.2f;
        const float DragPerMonth = -0.05f;
        internal const string RoleLeader = "leader";
        // 落幕后保留供起因说明读取，下次开局覆盖
        const string KeyUnpaid = "vd_sit_mutiny_unpaid";

        public static readonly SituationDef Def = new SituationDef
        {
            id = "vd_sit_mutiny",
            icon = "ui/Icons/iconArmy",
            leftIcon = "ui/Icons/iconLoyalty",
            rightIcon = "ui/Icons/iconKings",
            axis = PolicyAxis.Central,
            lean = Lean,
            initiator = FindInitiator,
            outsider = true,
            againstCrown = true,
            enabled = () => Tune.Mutiny.On,
            actors = new[] { RoleLeader },
            monthly = true,
            years = Months,
            desc = k => IsUnpaid(k) ? "vd_sit_mutiny_desc_unpaid" : "vd_sit_mutiny_desc",
            format = (k, text) => text.Replace("$leader$", LeaderName(k)),
            fail = (k, by) => Leader(k) == null || Motive(k) <= 0f,
            moot = (k, by) => by != null && (by.ruling || by.cadet),
            leftOutcomes = new[]
            {
                new SituationOutcome { id = "vd_sit_mutiny_calm", score = (k, by, t) => 1f - Guard.Disarray(k), apply = Calm },
                new SituationOutcome { id = "vd_sit_mutiny_crush", score = (k, by, t) => Situations.OpposeShare(t), apply = Crush },
                new SituationOutcome { id = "vd_sit_mutiny_scatter", score = (k, by, t) => Guard.Disarray(k), apply = Scatter }
            },
            rightOutcomes = new[]
            {
                new SituationOutcome { id = "vd_sit_mutiny_seize", score = (k, by, t) => ArmyShare(Leader(k), k) + Chaos(k), apply = Seize },
                new SituationOutcome { id = "vd_sit_mutiny_depose", score = (k, by, t) => CanDepose(k) ? Grievance(t, by) : 0f, apply = Depose },
                new SituationOutcome { id = "vd_sit_mutiny_loot", score = (k, by, t) => Guard.Disarray(k), apply = Loot }
            },
            pressures =
            {
                new SituationPressure { id = "vd_sit_mutiny_army", value = (k, months) => ArmyWeight * ArmyShare(Leader(k), k) * Motive(k) },
                new SituationPressure { id = "vd_sit_mutiny_chaos", value = (k, months) => Chaos(k) },
                new SituationPressure { id = "vd_sit_mutiny_drag", value = (k, months) => DragPerMonth * months },
                new SituationPressure { id = Situations.OverlordId, value = (k, months) => Situations.OverlordForCrown(k) }
            },
            stages = new[]
            {
                new[]
                {
                    new SituationPick { id = "vd_sit_mutiny_private_army", damage = 5 },
                    new SituationPick { id = "vd_sit_mutiny_arrogant", loyalty = -10 },
                    new SituationPick { id = "vd_sit_mutiny_reward", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_mutiny_overbearing", loyalty = -20 },
                    new SituationPick { id = "vd_sit_mutiny_disorder", damage = -5 },
                    new SituationPick { id = "vd_sit_mutiny_edict", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_mutiny_palace", loyalty = -40 },
                    new SituationPick { id = "vd_sit_mutiny_troops", damage = 8 },
                    new SituationPick { id = "vd_sit_mutiny_loyalists", loyalty = 15, turn = true }
                }
            }
        };

        static float Lean(Kingdom pKingdom, ParliamentClan pClan)
        {
            float lean = -FarLean * pClan.far;
            if (Parliament.Personality(pClan.voice) == "militarist") lean += MartialLean;
            if (pClan.ruling || pClan.cadet) lean -= CrownLean;
            return lean;
        }

        static float Chaos(Kingdom pKingdom) => Cycle.Get(pKingdom) == CyclePhase.Collapse ? ChaosPressure : 0f;

        internal static float Motive(Kingdom pKingdom)
        {
            if (Cycle.Get(pKingdom) == CyclePhase.Collapse) return 1f;
            float d = Guard.Disarray(pKingdom);
            return d >= 0.5f ? 1f : d / (1f - d);
        }

        static ParliamentClan FindInitiator(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            Actor leader = Leader(pKingdom);
            if (leader == null || !leader.hasClan()) return null;
            return pClans.Find(c => c.clan == leader.clan) ?? Parliament.Outsider(pKingdom, leader.clan, pClans);
        }

        internal static Actor Strongman(Kingdom pKingdom, bool pGuard = false)
        {
            long royal = pKingdom.data.royal_clan_id;
            Clan ruler = pKingdom.hasKing() ? pKingdom.king.clan : null;
            return Regime.TopGeneral(pKingdom, a => (!pGuard || Guard.Is(a.army))
                && (a.clan == null || (a.clan.id != royal && a.clan != ruler)) && Regime.WillRise(pKingdom, a));
        }

        internal static bool TryUnpaid(Kingdom pKingdom) =>
            Guard.Unpaid(pKingdom) && Situations.Available(Def) && !Situations.IsActive(pKingdom, Def)
            && Randy.randomChance(Guard.Disarray(pKingdom) * Treasury.DesertShare) && TryOpen(pKingdom, true);

        public static bool TryOpen(Kingdom pKingdom, bool pUnpaid) => Situations.Start(pKingdom, Def, (k, clans) =>
        {
            Actor general = Strongman(k, pUnpaid);
            if (general == null) return false;
            Regime.EnsureClan(general);
            Situations.SetActor(k, Def, RoleLeader, general);
            k.data.set(KeyUnpaid, pUnpaid);
            return true;
        }, (k, by) => Log(pUnpaid ? WorldLogs.MutinyUnrest : WorldLogs.MutinyBegan, k, Leader(k)));

        static bool IsUnpaid(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyUnpaid, out bool unpaid, false);
            return unpaid;
        }

        internal static Actor Leader(Kingdom pKingdom) => Situations.ActorOf(pKingdom, Def, RoleLeader);

        // 兵变期间领头将领所领的军队
        internal static Army Troops(Kingdom pKingdom)
        {
            if (!Situations.IsActive(pKingdom, Def)) return null;
            Actor leader = Leader(pKingdom);
            return leader != null && Regime.IsGeneral(leader) ? leader.army : null;
        }

        static string LeaderName(Kingdom pKingdom) => Situations.ActorName(pKingdom, Def, RoleLeader);

        static void Result(Kingdom pKingdom, string pKey, params string[] pPairs)
        {
            var pairs = new List<string> { "$leader$", LeaderName(pKingdom) };
            pairs.AddRange(pPairs);
            Situations.SetResult(pKingdom, Def, pKey, pairs.ToArray());
        }

        static void Gone(Kingdom pKingdom) => Result(pKingdom, "vd_sit_mutiny_gone_result");

        internal static float ArmyShare(Actor pLeader, Kingdom pKingdom)
        {
            if (pLeader == null || !Regime.IsGeneral(pLeader)) return 0f;
            int total = pKingdom.countTotalWarriors();
            return total > 0 ? Mathf.Clamp01((float)pLeader.army.countUnits() / total) : 0f;
        }

        internal static float Grievance(SituationTally pTally, ParliamentClan pBy)
        {
            if (pTally == null) return 0f;
            float sum = 0f;
            int seats = 0;
            foreach (SituationPower p in pTally.powers)
            {
                if (p.push <= 0f || (pBy != null && p.clan.Key == pBy.Key)) continue;
                sum += p.clan.seats * Mathf.Clamp01(-p.favor / 100f);
                seats += p.clan.seats;
            }
            return seats > 0 ? sum / seats : 0f;
        }

        internal static bool CanDepose(Kingdom pKingdom)
        {
            if (!pKingdom.hasKing() || !pKingdom.king.isAlive()) return false;
            return Government.IsRepublic(pKingdom) || SuccessionTool.findNextHeir(pKingdom, pKingdom.king) != null;
        }

        static void Calm(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor leader = Leader(pKingdom);
            if (leader == null)
            {
                Gone(pKingdom);
                return;
            }
            Log(WorldLogs.MutinyCalmed, pKingdom, leader);
            Result(pKingdom, "vd_sit_mutiny_calm_result");
        }

        static void Crush(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor leader = Leader(pKingdom);
            if (pBy != null)
            {
                ParliamentClan royal = Parliament.Clans(pKingdom).Find(c => c.ruling);
                if (royal != null) Relations.Resent(pBy, royal, 1f);
            }
            if (leader == null)
            {
                Gone(pKingdom);
                return;
            }
            Log(WorldLogs.MutinyCrushed, pKingdom, leader);
            Result(pKingdom, "vd_sit_mutiny_crush_result");
            leader.dieSimpleNone();
        }

        static void Scatter(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor leader = Leader(pKingdom);
            if (leader == null)
            {
                Gone(pKingdom);
                return;
            }
            Log(WorldLogs.MutinyScattered, pKingdom, leader);
            Result(pKingdom, "vd_sit_mutiny_scatter_result");
            var units = leader.army != null ? new List<Actor>(leader.army.units) : new List<Actor>();
            units.Remove(leader);
            // 队长须最后解甲：提前离队会导致原版军队立即解散，剩余士兵无法取出
            units.Add(leader);
            Guard.Discharge(pKingdom, units);
        }

        static void Seize(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor general = Leader(pKingdom);
            if (general == null) return;
            string name = general.getName();
            bool crowned = Regime.Usurp(pKingdom, general);
            Result(pKingdom, crowned ? "vd_sit_mutiny_seize_result" : "vd_sit_mutiny_seize_junta_result", "$leader$", name);
        }

        static void Depose(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor leader = Leader(pKingdom);
            if (!pKingdom.hasKing() || !pKingdom.king.isAlive()) return;
            Actor ruler = pKingdom.king;
            if (leader != null) WorldLogs.Add(WorldLogs.MutinyDeposed, Regime.Location(pKingdom), leader,
                new[] { leader.getName(), pKingdom.data.name, ruler.getName() }, new[] { pKingdom, pKingdom, pKingdom });
            Result(pKingdom, "vd_sit_mutiny_depose_result", "$king$", ruler.getName());
            ruler.dieSimpleNone();
        }

        static void Loot(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor leader = Leader(pKingdom);
            int owed = Guard.Arrears(pKingdom);
            if (owed <= 0) return;
            int taken = 0;
            City capital = pKingdom.capital;
            if (capital != null)
            {
                int gold = Mathf.Min(owed, capital.getResourcesAmount("gold"));
                if (gold > 0) capital.takeResource("gold", gold);
                taken += gold;
            }
            Actor ruler = pKingdom.king;
            if (taken < owed && ruler != null && ruler.isAlive())
            {
                int money = Mathf.Min(owed - taken, ruler.money);
                if (money > 0) ruler.spendMoney(money);
                taken += money;
            }
            Guard.Repay(pKingdom, taken);
            if (leader != null) Log(WorldLogs.MutinyLooted, pKingdom, leader);
            Result(pKingdom, "vd_sit_mutiny_loot_result");
        }

        static void Log(string pId, Kingdom pKingdom, Actor pGeneral) =>
            WorldLogs.Add(pId, Regime.Location(pKingdom), pGeneral, new[] { pGeneral.getName(), pKingdom.data.name }, new[] { pKingdom, pKingdom });
    }
}
