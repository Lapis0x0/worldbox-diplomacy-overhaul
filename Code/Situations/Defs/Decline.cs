using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Decline
    {
        public static float Bottom => Cycle.RebellionBelow;
        static readonly float[] _marks = new float[4];
        static float[] Marks
        {
            get
            {
                float top = Cycle.PrimeAt, bottom = Bottom, span = top - bottom;
                _marks[0] = top;
                _marks[1] = bottom + span * 0.4f;
                _marks[2] = bottom + span * 0.2f;
                _marks[3] = bottom;
                return _marks;
            }
        }
        static readonly float[] Edges = { 0f, 50f, 75f, 100f };

        public static readonly SituationDef Def = new SituationDef
        {
            id = "vd_sit_decline",
            icon = "ui/Icons/vd_cycle_decline",
            leftIcon = "ui/Icons/vd_cycle_prime",
            rightIcon = "ui/Icons/vd_cycle_collapse",
            drive = Drive,
            stageEdges = Edges,
            pushes = new[] { 2f, 3f, 4f },
            stages = new[]
            {
                new[]
                {
                    new SituationPick { id = "vd_sit_decline_unrest", loyalty = -20 },
                    new SituationPick { id = "vd_sit_decline_neglect", damage = -3 },
                    new SituationPick { id = "vd_sit_decline_reform", loyalty = 10, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_decline_discontent", loyalty = -30 },
                    new SituationPick { id = "vd_sit_decline_morale", damage = -5 },
                    new SituationPick { id = "vd_sit_decline_vigil", damage = 5, turn = true }
                },
                new[]
                {
                    new SituationPick { id = "vd_sit_decline_despair", loyalty = -40 },
                    new SituationPick { id = "vd_sit_decline_rout", damage = -8 },
                    new SituationPick { id = "vd_sit_decline_last_stand", damage = 8, turn = true }
                }
            }
        };

        public static float Position(float pMandate)
        {
            if (pMandate >= Marks[0]) return 0f;
            int k = Segment(pMandate);
            if (pMandate <= Marks[k + 1]) return 100f;
            return Edges[k] + (Marks[k] - pMandate) / (Marks[k] - Marks[k + 1]) * (Edges[k + 1] - Edges[k]);
        }

        public static float Slope(float pMandate)
        {
            int k = Segment(pMandate);
            return (Edges[k + 1] - Edges[k]) / (Marks[k] - Marks[k + 1]);
        }

        static int Segment(float pMandate)
        {
            int k = 0;
            while (k < Marks.Length - 2 && pMandate < Marks[k + 1]) k++;
            return k;
        }

        static void Drive(Kingdom pKingdom)
        {
            CyclePhase phase = Cycle.Get(pKingdom);
            if (phase == CyclePhase.Decline)
            {
                Situations.Drive(pKingdom, Def, Position(Cycle.Mandate(pKingdom)));
                return;
            }
            if (!Situations.IsActive(pKingdom, Def)) return;
            Situations.DriveEnd(pKingdom, Def, phase == CyclePhase.Collapse, phase == CyclePhase.Prime || phase == CyclePhase.Collapse);
            Actor ruler = pKingdom.king;
            if (phase == CyclePhase.Prime && ruler != null && ruler.isAlive())
                Situations.SetResult(pKingdom, Def, "vd_sit_decline_left_result", "$ruler$", ruler.getName());
        }

        public static float PickValue(SituationPick pPick, int pStage) => pPick.turn ? Def.pushes[pStage] : -Def.pushes[pStage];

        // 候选修正仅叠加至应得天命，不计入治理项，也不影响积弊增速
        public static float Extra(Kingdom pKingdom) => Situations.Available(Def) ? Picks(pKingdom, null) : 0f;

        static float Picks(Kingdom pKingdom, SituationTally pTally)
        {
            float sum = 0f;
            if (!Situations.IsActive(pKingdom, Def)) return sum;
            for (int s = 0; s < Situations.StageCount; s++)
            {
                SituationPick pick = Situations.Picked(pKingdom, Def, s);
                if (pick == null) continue;
                float v = PickValue(pick, s);
                pTally?.picks.Add((pick, v));
                sum += v;
            }
            return sum;
        }

        static readonly SituationPressure DecayRow = new SituationPressure { id = "vd_mandate_decay" }, ScarRow = new SituationPressure { id = "vd_mandate_scar" },
            CitiesRow = new SituationPressure { id = "vd_mandate_cities" }, RulerRow = new SituationPressure { id = "vd_mandate_ruler" },
            VassalsRow = new SituationPressure { id = "vd_mandate_vassals" }, PeopleRow = new SituationPressure { id = "vd_mandate_people" },
            SmallLordRow = new SituationPressure { id = "vd_mandate_small_lord" }, AdminRow = new SituationPressure { id = "vd_mandate_admin" };

        // 复用 Cycle.Change 计算天命年变化量（趋向崩溃为负，与普通局势符号相反）
        public static SituationTally Tally(Kingdom pKingdom)
        {
            var t = new SituationTally();
            Cycle.Governance g = Cycle.Govern(pKingdom);
            float scar = Cycle.ScarAging(pKingdom);
            t.pressures.Add((DecayRow, scar - Cycle.Aging(pKingdom)));
            t.pressures.Add((ScarRow, -scar));
            t.pressures.Add((CitiesRow, g.Cities));
            t.pressures.Add((RulerRow, g.Ruler));
            t.pressures.Add((VassalsRow, g.Vassals));
            t.pressures.Add((PeopleRow, g.People));
            t.pressures.Add((SmallLordRow, g.SmallLord));
            t.pressures.Add((AdminRow, g.Admin));
            float picks = Picks(pKingdom, t);
            t.total = Cycle.Change(pKingdom, g, Situations.Available(Def) ? picks : 0f);
            return t;
        }
    }
}
