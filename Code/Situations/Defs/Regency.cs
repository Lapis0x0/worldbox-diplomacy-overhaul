using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Regency
    {
        const float SteadyPerYear = -0.04f;
        const float AmbitionPressure = 0.3f;
        const float CadetLean = 1f, MartialLean = 0.3f;
        // 新生儿继位时附加的触发概率，随年龄线性降至成年时的 0
        const float YouthChance = 0.5f;
        internal const string RoleRegent = "regent", RoleKing = "king";
        // 落幕后保留供起因说明读取，下次开局覆盖
        internal const string KeyRoyal = "vd_sit_regency_royal";
        const string KeyMinor = "vd_sit_regency_minor";
        const string KeyNewKing = "vd_regency_new_king";

        public static readonly SituationDef Def = new SituationDef
        {
            id = "vd_sit_regency",
            icon = "ui/Icons/iconClanList",
            leftIcon = "ui/Icons/iconKings",
            rightIcon = "ui/Icons/iconKingdomList",
            axis = PolicyAxis.Radical,
            load = 1f,
            lean = Lean,
            initiator = FindInitiator,
            outsider = true,
            againstCrown = true,
            enabled = () => Tune.Regency.On,
            actors = new[] { RoleRegent, RoleKing },
            desc = k => "vd_sit_regency_desc" + (KingWasMinor(k) ? "_minor" : "") + (RegentIsRoyal(k) ? "_royal" : ""),
            format = (k, text) => text.Replace("$regent$", Situations.ActorName(k, Def, RoleRegent)).Replace("$king$", Situations.ActorName(k, Def, RoleKing)),
            moot = (k, by) => Government.IsRepublic(k) || Ruler(k) == null,
            fail = (k, by) => Regent(k) == null,
            leftOutcomes = new[]
            {
                new SituationOutcome { id = "vd_sit_regency_return", score = (k, by, t) => 1f - Weakness(k.king), apply = Return },
                new SituationOutcome { id = "vd_sit_regency_dismiss", score = (k, by, t) => Situations.OpposeShare(t), apply = Dismiss }
            },
            rightOutcomes = new[]
            {
                new SituationOutcome { id = "vd_sit_regency_usurp", score = (k, by, t) => RegentIsRoyal(k) ? 1f : 0f, apply = Usurp },
                new SituationOutcome { id = "vd_sit_regency_crown", score = (k, by, t) => RegentIsRoyal(k) ? 0f : 1f, apply = Crown }
            },
            pressures =
            {
                new SituationPressure { id = "vd_sit_regency_ambition", value = (k, years) => RegentIsRoyal(k) && Regent(k) is Actor r && Regime.Ambitious(r) ? AmbitionPressure : 0f },
                new SituationPressure { id = "vd_sit_regency_steady", value = (k, years) => SteadyPerYear * years },
                new SituationPressure { id = Situations.OverlordId, value = (k, years) => Situations.OverlordForCrown(k) }
            },
            stages = new[]
            {
                new[]
                {
                    new SituationPick { id = "vd_sit_regency_many_masters", loyalty = -10 },
                    new SituationPick { id = "vd_sit_regency_wait", damage = -3 },
                    new SituationPick { id = "vd_sit_regency_accord", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_regency_cronies", loyalty = -20 },
                    new SituationPick { id = "vd_sit_regency_lockdown", damage = 5 },
                    new SituationPick { id = "vd_sit_regency_learns", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_regency_regalia", loyalty = -30 },
                    new SituationPick { id = "vd_sit_regency_private_guard", damage = 8 },
                    new SituationPick { id = "vd_sit_regency_old_guard", loyalty = 15, turn = true }
                }
            }
        };

        static float Lean(Kingdom pKingdom, ParliamentClan pClan)
        {
            float lean = Parliament.Personality(pClan.voice) == "militarist" ? MartialLean : 0f;
            if (pClan.cadet && !RegentIsRoyal(pKingdom)) lean -= CadetLean;
            return lean;
        }

        internal static float Weakness(Actor pRuler)
        {
            if (pRuler == null || !pRuler.isAlive()) return 0f;
            return Mathf.Clamp01((Cycle.RulerMid - pRuler.stewardship - pRuler.intelligence) / Cycle.RulerMid);
        }

        static float Youth(Actor pRuler)
        {
            if (pRuler == null || !pRuler.isAlive() || pRuler.isAdult() || !pRuler.hasSubspecies() || pRuler.subspecies.age_adult <= 0f) return 0f;
            return Mathf.Clamp01(1f - pRuler.getAge() / pRuler.subspecies.age_adult);
        }

        internal static float Chance(Actor pRuler) => Mathf.Clamp01(Weakness(pRuler) + YouthChance * Youth(pRuler));

        // 仅在原版继位时记录，排除建国与模组立君（Regime.Installing）
        internal static void OnAccession(Kingdom pKingdom, Actor pKing)
        {
            if (pKing == null || pKingdom?.data == null || pKingdom.data.total_kings <= 1 || Government.IsRepublic(pKingdom) || Regime.Installing) return;
            pKingdom.data.set(KeyNewKing, pKing.data.id);
        }

        internal static bool TryOpen(Kingdom pKingdom, bool pForce = false)
        {
            pKingdom.data.get(KeyNewKing, out long id, -1L);
            if (id >= 0) pKingdom.data.removeLong(KeyNewKing);
            if (!pForce && (id < 0 || !pKingdom.hasKing() || pKingdom.king.data.id != id)) return false;
            if (Government.IsRepublic(pKingdom) || !pKingdom.hasKing() || !Situations.Available(Def) || Situations.IsActive(pKingdom, Def)) return false;
            if (!pForce && !Randy.randomChance(Chance(pKingdom.king))) return false;
            return Situations.Start(pKingdom, Def, (k, clans) =>
            {
                Actor regent = PickRegent(k, clans);
                if (regent == null) return false;
                Situations.SetActor(k, Def, RoleRegent, regent);
                Situations.SetActor(k, Def, RoleKing, k.king);
                k.data.set(KeyRoyal, clans.Exists(c => c.cadet && c.voice == regent));
                k.data.set(KeyMinor, !k.king.isAdult());
                return true;
            }, (k, by) => Log(KingWasMinor(k)
                ? RegentIsRoyal(k) ? WorldLogs.RegencyRegentMinor : WorldLogs.RegencyMinisterMinor
                : RegentIsRoyal(k) ? WorldLogs.RegencyRegent : WorldLogs.RegencyMinister, k, Regent(k)));
        }

        internal static Actor PickRegent(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            Actor king = pKingdom.king;
            ParliamentClan cadet = null, outsider = null;
            foreach (ParliamentClan pc in pClans)
            {
                if (pc.ruling || pc.voice == null || !pc.voice.isAlive() || !pc.voice.isAdult() || pc.voice == king) continue;
                if (pc.cadet) { if (cadet == null || pc.seats > cadet.seats) cadet = pc; }
                else if (outsider == null || pc.seats > outsider.seats) outsider = pc;
            }
            Actor regent = cadet?.voice, minister = outsider?.voice;
            if (regent == null) return minister;
            if (minister == null) return regent;
            return minister.renown > regent.renown ? minister : regent;
        }

        // 宗室分支与王室共用原版 Clan，须跳过掌权支系
        static ParliamentClan FindInitiator(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            Actor regent = Regent(pKingdom);
            if (regent == null || !regent.hasClan()) return null;
            return pClans.Find(c => !c.ruling && c.clan == regent.clan) ?? Parliament.Outsider(pKingdom, regent.clan, pClans);
        }

        internal static Actor Regent(Kingdom pKingdom) => Situations.ActorOf(pKingdom, Def, RoleRegent);

        static Actor Ruler(Kingdom pKingdom)
        {
            Actor king = Situations.ActorOf(pKingdom, Def, RoleKing);
            return king != null && pKingdom.king == king ? king : null;
        }

        internal static bool RegentIsRoyal(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyRoyal, out bool royal, false);
            return royal;
        }

        static bool KingWasMinor(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyMinor, out bool minor, false);
            return minor;
        }

        static void Result(Kingdom pKingdom, string pKey) =>
            Situations.SetResult(pKingdom, Def, pKey,
                "$regent$", Situations.ActorName(pKingdom, Def, RoleRegent), "$king$", Situations.ActorName(pKingdom, Def, RoleKing));

        static void Return(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor regent = Regent(pKingdom);
            if (regent == null)
            {
                Result(pKingdom, "vd_sit_regency_gone_result");
                return;
            }
            Log(WorldLogs.RegencyReturned, pKingdom, regent);
            Result(pKingdom, "vd_sit_regency_return_result");
        }

        static void Dismiss(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor regent = Regent(pKingdom);
            if (pBy != null && !pBy.ruling)
            {
                ParliamentClan royal = Parliament.Clans(pKingdom).Find(c => c.ruling);
                if (royal != null) Relations.Resent(pBy, royal, 1f);
            }
            if (regent == null)
            {
                Result(pKingdom, "vd_sit_regency_gone_result");
                return;
            }
            Log(WorldLogs.RegencyDismissed, pKingdom, regent);
            Result(pKingdom, "vd_sit_regency_dismiss_result");
        }

        static void Usurp(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor regent = Regent(pKingdom);
            if (regent == null) return;
            Actor ruler = pKingdom.king;
            LogDeposed(WorldLogs.RegencyUsurped, pKingdom, regent, ruler);
            Result(pKingdom, "vd_sit_regency_usurp_result");
            Regime.Install(pKingdom, regent, GovForm.Monarchy);
        }

        static void Crown(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor regent = Regent(pKingdom);
            if (regent == null) return;
            Actor ruler = pKingdom.king;
            LogDeposed(WorldLogs.RegencyCrowned, pKingdom, regent, ruler);
            Result(pKingdom, "vd_sit_regency_crown_result");
            Regime.Install(pKingdom, regent, GovForm.Monarchy);
        }

        static void Log(string pId, Kingdom pKingdom, Actor pRegent) =>
            WorldLogs.Add(pId, Regime.Location(pKingdom), pRegent, new[] { pRegent.getName(), pKingdom.data.name }, new[] { pKingdom, pKingdom });

        static void LogDeposed(string pId, Kingdom pKingdom, Actor pRegent, Actor pRuler) =>
            WorldLogs.Add(pId, Regime.Location(pKingdom), pRegent,
                new[] { pRegent.getName(), pKingdom.data.name, pRuler != null ? pRuler.getName() : "" }, new[] { pKingdom, pKingdom, pKingdom });
    }
}
