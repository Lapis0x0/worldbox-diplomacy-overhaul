using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    public static class Coronation
    {
        const float BecomeRoyal = 1f;
        internal const float PrimePressure = 0.12f; const float FadePressure = -0.2f;
        const float DoubtPerYear = 0.035f;

        public static readonly SituationDef Def = new SituationDef
        {
            id = "vd_sit_crown",
            icon = "ui/Icons/vd_gov_republic",
            leftIcon = "ui/Icons/vd_gov_republic",
            rightIcon = "ui/Icons/iconKingdomList",
            axis = PolicyAxis.Radical,
            load = -1f,
            lean = (k, pc) => pc.ruling ? BecomeRoyal : 0f,
            initiator = (k, clans) => clans.Find(c => c.ruling),
            enabled = () => Tune.Coronation.On,
            moot = (k, by) => !Government.IsRepublic(k) || Vassals.IsVassal(k),
            hold = k => !k.hasKing() || !k.king.isAlive(),
            fail = (k, by) => !by.ruling,
            onLeft = Fail,
            onRight = Crown,
            pressures =
            {
                new SituationPressure { id = "vd_sit_crown_prime", value = (k, years) => Cycle.Get(k) == CyclePhase.Prime ? PrimePressure : 0f },
                new SituationPressure { id = "vd_sit_crown_fade", value = (k, years) => Cycle.Get(k) == CyclePhase.Prime ? 0f : FadePressure },
                new SituationPressure { id = "vd_sit_crown_doubt", value = (k, years) => -DoubtPerYear * years }
            },
            stages = new[]
            {
                new[]
                {
                    new SituationPick { id = "vd_sit_crown_undercurrent", loyalty = -10 },
                    new SituationPick { id = "vd_sit_crown_waiting", damage = -3 },
                    new SituationPick { id = "vd_sit_crown_voice", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_crown_acclaim", damage = 5 },
                    new SituationPick { id = "vd_sit_crown_factions", loyalty = -20 },
                    new SituationPick { id = "vd_sit_crown_check", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_crown_robe", loyalty = -20 },
                    new SituationPick { id = "vd_sit_crown_guards", damage = 8 },
                    new SituationPick { id = "vd_sit_crown_embers", loyalty = 15, turn = true }
                }
            }
        };

        public static bool TryOpen(Kingdom pKingdom) => Situations.Start(pKingdom, Def, null, (k, by) =>
        {
            Actor ruler = k.king;
            if (ruler != null && ruler.isAlive()) Log(WorldLogs.CrownBegan, k, ruler);
        });

        // hold 与 fail 保证此时执政在位且隶属发起氏族
        static void Crown(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor ruler = pKingdom.king;
            Regime.Crown(pKingdom, ruler);
            Situations.SetResult(pKingdom, Def, "vd_sit_crown_right_result", "$ruler$", ruler.getName(), "$clan$", pBy?.clan.name ?? "");
        }

        static void Fail(Kingdom pKingdom, ParliamentClan pBy)
        {
            Actor chief = pBy?.voice;
            if (chief == null || !chief.isAlive()) return;
            Log(WorldLogs.CrownFailed, pKingdom, chief);
            Situations.SetResult(pKingdom, Def, "vd_sit_crown_left_result", "$ruler$", chief.getName());
        }

        static void Log(string pId, Kingdom pKingdom, Actor pActor) =>
            WorldLogs.Add(pId, Regime.Location(pKingdom), pActor, new[] { pActor.getName(), pKingdom.data.name }, new[] { pKingdom, pKingdom });
    }
}
