using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 王朝衰落：特殊的局势，不走推力公式。进度条画天命，从 70（左头，涨回来就中兴）到 20（右头大叛乱），
    // 阶段按天命分：式微 70–40、动荡 40–30、危亡 30–20，在进度条上占一半、四分之一、四分之一，每段内按天命均匀画；
    // 大势是应得天命的各项组成，抽中的候选另加在应得天命上；没有各方，议会的态度只决定大叛乱时谁起兵。
    // 阶段由天命决定，王朝周期照旧推进天命，这里每年跟着同步进度、抽候选，进入鼎盛或崩溃时落幕
    public static class Decline
    {
        public static float Bottom => Cycle.RebellionBelow;
        // 各阶段交界的天命和它在进度条上的位置
        // 默认是 70 / 40 / 30 / 20；两头随设置里的鼎盛线、大叛乱线走，中间两条按原来的比例落在两头之间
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
            // 候选的力度是应得天命：坏事 -2/-3/-4，转机反过来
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

        // 天命在进度条上的位置：70 是 0，20 是 100，阶段交界处对齐
        public static float Position(float pMandate)
        {
            if (pMandate >= Marks[0]) return 0f;
            int k = Segment(pMandate);
            if (pMandate <= Marks[k + 1]) return 100f;
            return Edges[k] + (Marks[k] - pMandate) / (Marks[k] - Marks[k + 1]) * (Edges[k + 1] - Edges[k]);
        }

        // 眼下所在的那一段里，天命每降一点，进度条往右头走多少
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

        // 每年在王朝周期之后：衰落期开局或同步进度；离开衰落时，进入鼎盛是中兴、进入崩溃是大叛乱，其余（不再是大国、关掉周期）不记结局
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
            // 中兴：记下在位的君主（执政）
            Actor ruler = pKingdom.king;
            if (phase == CyclePhase.Prime && ruler != null && ruler.isAlive())
                Situations.SetResult(pKingdom, Def, "vd_sit_decline_left_result", "$ruler$", ruler.getName());
        }

        // 抽中的候选对应得天命的影响：坏事往下压，转机往上抬
        public static float PickValue(SituationPick pPick, int pStage) => pPick.turn ? Def.pushes[pStage] : -Def.pushes[pStage];

        // 衰落期在应得天命之外再加的：抽中的候选。不进治理，不改积弊增速
        public static float Extra(Kingdom pKingdom) => Situations.Available(Def) ? Picks(pKingdom, null) : 0f;

        // 抽中的候选对应得天命的影响之和；给了 pTally 时逐条记进去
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

        // 大势：应得天命的各项组成（基准不列），和王国提示里天命的明细同名
        static readonly SituationPressure DecayRow = new SituationPressure { id = "vd_mandate_decay" }, ScarRow = new SituationPressure { id = "vd_mandate_scar" },
            CitiesRow = new SituationPressure { id = "vd_mandate_cities" }, RulerRow = new SituationPressure { id = "vd_mandate_ruler" },
            VassalsRow = new SituationPressure { id = "vd_mandate_vassals" }, PeopleRow = new SituationPressure { id = "vd_mandate_people" },
            SmallLordRow = new SituationPressure { id = "vd_mandate_small_lord" }, AdminRow = new SituationPressure { id = "vd_mandate_admin" };

        // 和普通局势同形的明细（窗口、开发命令用）：大势是应得天命的组成，候选是衰落期另加的应得天命，
        // total 是天命这一年的变化（Cycle.Change，和每年结算同一个公式），往大叛乱走为负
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
