using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    public static class Vacancy
    {
        const float RegencyPerYear = 0.03f;

        public static readonly SituationDef Def = new SituationDef
        {
            id = "vd_sit_vacancy",
            start = 50f,
            stageEdges = new[] { 0f, 60f, 80f, 100f },
            icon = "ui/Icons/iconClanList",
            leftIcon = "ui/Icons/vd_gov_republic",
            rightIcon = "ui/Icons/iconKings",
            axis = PolicyAxis.Radical,
            load = -1f,
            lean = (k, pc) => -Policies.Get(Policies.Form).lean(k, pc),
            initiator = Largest,
            enabled = () => Tune.Vacancy.On,
            moot = (k, by) => k.countCities() <= 1 || (k.hasKing() && k.king.isAlive()),
            fail = (k, by) => Government.IsRepublic(k) || by.voice == null || !by.voice.isAlive() || by.voice.kingdom != k,
            onLeft = Republic,
            onRight = Enthrone,
            pressures =
            {
                new SituationPressure { id = "vd_sit_vacancy_regency", value = (k, years) => -RegencyPerYear * (years + 1) },
                new SituationPressure { id = Situations.OverlordId, value = (k, years) => Situations.OverlordForForm(k) }
            },
            stages = new[]
            {
                new[]
                {
                    new SituationPick { id = "vd_sit_vacancy_panic", loyalty = -10 },
                    new SituationPick { id = "vd_sit_vacancy_borders", damage = -3 },
                    new SituationPick { id = "vd_sit_vacancy_calm", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_vacancy_rivalry", loyalty = -20 },
                    new SituationPick { id = "vd_sit_vacancy_guards", damage = -5 },
                    new SituationPick { id = "vd_sit_vacancy_consensus", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_vacancy_order", loyalty = -30 },
                    new SituationPick { id = "vd_sit_vacancy_arms", damage = -8 },
                    new SituationPick { id = "vd_sit_vacancy_hope", loyalty = 15, turn = true }
                }
            }
        };

        static ParliamentClan Largest(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            ParliamentClan best = null;
            foreach (ParliamentClan pc in pClans)
            {
                if (pc.voice == null || !pc.voice.isAlive()) continue;
                if (best == null || pc.seats > best.seats) best = pc;
            }
            return best;
        }

        public static bool TryOpen(Kingdom pKingdom)
        {
            if (pKingdom.countCities() <= 1) return false;
            return Situations.Start(pKingdom, Def, null, (k, by) =>
            {
                Actor voice = by?.voice;
                if (voice != null) WorldLogs.Add(WorldLogs.VacancyBegan, Regime.Location(k), voice,
                    new[] { k.data.name, voice.getName() }, new[] { k, k });
            });
        }

        static void Republic(Kingdom pKingdom, ParliamentClan pBy)
        {
            // 议会已先改制为共和，等待原版国王检查触发执政选举
            if (Government.IsRepublic(pKingdom)) return;
            if (!Regime.FoundRepublic(pKingdom)) return;
            Actor ruler = pKingdom.king;
            if (ruler != null && ruler.isAlive()) Situations.SetResult(pKingdom, Def, "vd_sit_vacancy_left_result", "$ruler$", ruler.getName());
        }

        // fail 保证此时 pBy.voice 存活且位于本国
        static void Enthrone(Kingdom pKingdom, ParliamentClan pBy)
        {
            Regime.Enthrone(pKingdom, pBy.voice);
            Situations.SetResult(pKingdom, Def, "vd_sit_vacancy_right_result", "$ruler$", pBy.voice.getName(), "$clan$", pBy.clan.name);
        }
    }
}
