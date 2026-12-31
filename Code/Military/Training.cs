using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 军事训练政策：每年以军费储备外的余款训练禁军，经费换为经验；士兵伤害随等级提高
    public static class Training
    {
        const int MaxLevel = 10;
        const float CostPerExperience = 0.005f;
        const float DamagePerLevel = 0.05f;
        // 精锐程度第 2 至第 5 档所需的平均等级
        static readonly float[] QualityLevels = { 1.5f, 3f, 5f, 8f };
        static readonly int[] YearlyExperience = { 0, 10, 25, 50 };

        public static int Experience(int pOption) => YearlyExperience[pOption];
        // 每名禁军每年的训练经费
        public static float Cost(int pOption) => YearlyExperience[pOption] * CostPerExperience;

        // 原版每级仅提高生命，此处按同一幅度提高士兵伤害。在并行任务中调用，仅读取字段
        public static float DamageFactor(Actor pActor) => 1f + DamagePerLevel * (pActor.data.level - 1);

        // 交战或受强邻威胁，掌权氏族据此决定是否支持加强训练
        public static bool Pressed(Kingdom pKingdom) => World.world.wars.hasWars(pKingdom) || Treasury.Threatened(pKingdom);

        public static void YearEnd(Kingdom pKingdom)
        {
            if (!Military.On) return;
            int option = Policies.Value(pKingdom, Policies.Training);
            if (Experience(option) == 0) return;
            List<Actor> trainees = Guard.Members(pKingdom);
            trainees.RemoveAll(a => a.data.level >= MaxLevel);
            int spare = Treasury.Get(pKingdom) - Treasury.Reserve(pKingdom);
            if (trainees.Count == 0 || spare <= 0) return;

            float need = trainees.Count * Cost(option), share = Mathf.Min(1f, spare / need);
            Ledger.Record(pKingdom, Ledger.Flow.Training, Treasury.Take(pKingdom, Round(need * share)));
            foreach (Actor a in trainees) a.addExperience(Round(Experience(option) * share));
        }

        // 小数部分按概率进位，保证长期总量准确
        static int Round(float pValue)
        {
            int whole = Mathf.FloorToInt(pValue);
            return Randy.randomChance(pValue - whole) ? whole + 1 : whole;
        }

        // 军队精锐程度，0 至 4 档
        internal static int Quality(Army pArmy)
        {
            float level = AverageLevel(pArmy);
            int tier = 0;
            while (tier < QualityLevels.Length && level >= QualityLevels[tier]) tier++;
            return tier;
        }

        static float AverageLevel(Army pArmy)
        {
            int sum = 0, n = 0;
            foreach (Actor a in pArmy.units)
            {
                if (a == null || !a.isAlive()) continue;
                sum += a.data.level;
                n++;
            }
            return n > 0 ? (float)sum / n : 0f;
        }
    }
}
