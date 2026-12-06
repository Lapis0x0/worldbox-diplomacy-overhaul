using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 家族好感：议会里一股势力对另一股的看法，有向。照原版王国好感的做法，由几项来源加起来：
    // 政见远近、占主导的人是不是挚友、有没有联姻、两家的城挨不挨着、是不是分属两个集团当场算；议会里欠下的恩情和积怨记在支系上，随年份淡化
    public static class Relations
    {
        // 政见：两家意识形态的距离 d，20 × (1 − d)，限制在 ±20
        const float Ideology = 20f;
        const int Friend = 25, Marriage = 20, Neighbor = 10;
        // 门户之见：分属两个集团的家族互相看不顺眼；同一集团：同一个集团的成员互相亲近
        const int Rivalry = -15, Allied = 15;
        const float MaxFavor = 60f, MaxGrudge = 60f;
        // 恩情忘得快，积怨记得久
        const float FavorHalfLife = 10f, GrudgeHalfLife = 25f;
        // 换了占主导的人，记着的恩怨留下这么多
        const float Inherit = 2f / 3f;
        // 折算后不到这么多的条目写入时删掉
        const float Forget = 1f;
        // 好感折进表决：好感 100 抵这么多得失
        public const float VoteWeight = 0.15f;

        // 表决后的恩怨
        const float Favor = 20f, Opposed = 10f;
        const float GratitudePerGain = 20f, MaxGratitude = 20f;
        const float ResentPerLoss = 40f, MaxResent = 30f;
        // 集团对集团的积怨：和对提案人记仇一样重
        const float RivalPerLoss = 40f, MaxRival = 30f;

        public struct Memory
        {
            public float favor, grudge;
            public int year;
        }

        public struct Opinion
        {
            public int ideology, friend, marriage, neighbor, rivalry, allied, favor, grudge;
            public int Total => Mathf.Clamp(ideology + friend + marriage + neighbor + rivalry + allied + favor + grudge, -100, 100);
        }

        public static Opinion Of(ParliamentClan pFrom, ParliamentClan pTo)
        {
            var o = new Opinion();
            if (pFrom == null || pTo == null || pFrom.Key == pTo.Key) return o;
            float dx = pFrom.x - pTo.x, dy = pFrom.y - pTo.y;
            o.ideology = Mathf.RoundToInt(Mathf.Clamp(Ideology * (1f - Mathf.Sqrt(dx * dx + dy * dy)), -Ideology, Ideology));
            Actor a = pFrom.voice, b = pTo.voice;
            if (a != null && b != null && a.isAlive() && b.isAlive())
            {
                if (a.data.best_friend_id == b.data.id) o.friend = Friend;
                Actor lover = a.lover;
                if (lover != null && lover.isAlive() && lover.hasClan() && lover.clan == pTo.clan && pTo.clan != pFrom.clan) o.marriage = Marriage;
            }
            if (Neighbors(pFrom, pTo)) o.neighbor = Neighbor;
            switch (Blocs.Relation(pFrom, pTo))
            {
                case 1: o.allied = Allied; break;
                case -1: o.rivalry = Rivalry; break;
            }
            if (pFrom.branch != null && pFrom.branch.memories.TryGetValue(pTo.Key, out Memory m))
            {
                int years = Date.getCurrentYear() - m.year;
                o.favor = Mathf.RoundToInt(Decay(m.favor, years, FavorHalfLife));
                o.grudge = Mathf.RoundToInt(Decay(m.grudge, years, GrudgeHalfLife));
            }
            return o;
        }

        public static int Value(ParliamentClan pFrom, ParliamentClan pTo) => Of(pFrom, pTo).Total;

        // 邻里：两家有城接壤
        static bool Neighbors(ParliamentClan pA, ParliamentClan pB)
        {
            foreach (City a in pA.cities)
                foreach (City b in pB.cities)
                    if (a.neighbours_cities_kingdom.Contains(b)) return true;
            return false;
        }

        // 各股势力两两之间的好感，[对谁有看法, 看谁]，按 pClans 的下标
        public static int[,] Matrix(List<ParliamentClan> pClans)
        {
            int n = pClans.Count;
            var m = new int[n, n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (i != j) m[i, j] = Value(pClans[i], pClans[j]);
            return m;
        }

        static float Decay(float pValue, int pYears, float pHalfLife) =>
            pYears <= 0 ? pValue : pValue * Mathf.Pow(0.5f, pYears / pHalfLife);

        // ---------- 恩怨 ----------

        // 表决之后：提案人记下谁帮了忙、谁拆了台；议案通过时，得了好处的记提案人的情，吃了亏的记仇。
        // pGains 是各股势力自己的得失（不含好感），按 pClans 的下标
        public static void AfterVote(List<ParliamentClan> pClans, ParliamentClan pProposer, float[] pGains, VoteResult pResult,
            bool pPassed, float pInertia)
        {
            if (pProposer == null) return;
            for (int i = 0; i < pClans.Count; i++)
            {
                ParliamentClan x = pClans[i];
                if (x.Key == pProposer.Key) continue;
                float g = pGains[i];
                // 本来就赞成的不算帮忙；投反对的，议案没过才记恨
                bool yes = pResult.votes.TryGetValue(x.Key, out bool v) && v;
                if (yes && g <= pInertia) Add(pProposer, x, Favor, 0f);
                else if (!yes && !pPassed) Add(pProposer, x, 0f, -Opposed);
                if (!pPassed) continue;
                if (g > 0f) Add(x, pProposer, Mathf.Min(MaxGratitude, GratitudePerGain * g), 0f);
                else if (g < 0f) Add(x, pProposer, 0f, Mathf.Max(-MaxResent, ResentPerLoss * g));
            }
        }

        // 营建修在 pFrom 的城里：它欠出钱的掌权家族一份人情
        public const float WorksFavor = 10f;

        public static void Owe(ParliamentClan pFrom, ParliamentClan pTo, float pFavor)
        {
            if (pFrom == null || pTo == null || pFrom.Key == pTo.Key) return;
            Add(pFrom, pTo, pFavor, 0f);
        }

        // 跟着集团投票：吃了亏的对魁首记仇，得了好处的记情，和对提案人的算法一样
        public static void Resent(ParliamentClan pFrom, ParliamentClan pTo, float pLoss) =>
            Add(pFrom, pTo, 0f, Mathf.Max(-MaxResent, -ResentPerLoss * pLoss));

        // 集团对集团：表决里输了的集团的每一家，对赢了的集团的每一家记仇，按输的集团吃的亏
        public static void Rival(ParliamentClan pFrom, ParliamentClan pTo, float pLoss) =>
            Add(pFrom, pTo, 0f, Mathf.Max(-MaxRival, -RivalPerLoss * pLoss));

        // 直接记一笔积怨（负数），和其余积怨一样封顶、淡化
        public static void Grudge(ParliamentClan pFrom, ParliamentClan pTo, float pAmount) => Add(pFrom, pTo, 0f, pAmount);

        public static void Thank(ParliamentClan pFrom, ParliamentClan pTo, float pGain) =>
            Add(pFrom, pTo, Mathf.Min(MaxGratitude, GratitudePerGain * pGain), 0f);

        // 这股势力记着的最深的积怨（折算到今年，0 或负数）
        public static float WorstGrudge(ParliamentClan pClan)
        {
            int year = Date.getCurrentYear();
            float worst = 0f;
            if (pClan.branch == null) return worst;
            foreach (Memory m in pClan.branch.memories.Values) worst = Mathf.Min(worst, Decay(m.grudge, year - m.year, GrudgeHalfLife));
            return worst;
        }

        static void Add(ParliamentClan pFrom, ParliamentClan pTo, float pFavor, float pGrudge)
        {
            // 支系没认出来（认定出错、停用）就不记：没有身份的恩怨以后对不上人
            if (pFrom.branch == null || pTo.branch == null) return;
            Dictionary<long, Memory> memories = pFrom.branch.memories;
            int year = Date.getCurrentYear();
            memories.TryGetValue(pTo.Key, out Memory m);
            m = At(m, year);
            m.favor = Mathf.Min(MaxFavor, m.favor + pFavor);
            m.grudge = Mathf.Max(-MaxGrudge, m.grudge + pGrudge);
            memories[pTo.Key] = m;
            Branches.SaveMemories(pFrom.branch);
        }

        // 折算到这一年
        static Memory At(Memory pMemory, int pYear)
        {
            int years = pYear - pMemory.year;
            return new Memory { favor = Decay(pMemory.favor, years, FavorHalfLife), grudge = Decay(pMemory.grudge, years, GrudgeHalfLife), year = pYear };
        }

        // 两支并成一支：对同一家的恩怨取较深的
        public static Memory Deeper(Memory pA, Memory pB)
        {
            int year = Date.getCurrentYear();
            Memory a = At(pA, year), b = At(pB, year);
            return new Memory { favor = Mathf.Max(a.favor, b.favor), grudge = Mathf.Min(a.grudge, b.grudge), year = year };
        }

        // 占主导的人换了：父辈的恩怨大致还在，新人有和解的余地
        public static void NewVoice(Branch pBranch)
        {
            Dictionary<long, Memory> memories = pBranch.memories;
            if (memories.Count == 0) return;
            foreach (long key in new List<long>(memories.Keys))
            {
                Memory m = memories[key];
                m.favor *= Inherit;
                m.grudge *= Inherit;
                memories[key] = m;
            }
            Branches.SaveMemories(pBranch);
        }

        // ---------- 存取 ----------

        // 存成「对方支系 id:恩情:积怨@年份」，分号隔开
        public static void Parse(string pRaw, Dictionary<long, Memory> pMemories)
        {
            if (string.IsNullOrEmpty(pRaw)) return;
            foreach (string item in pRaw.Split(';'))
            {
                int at = item.LastIndexOf('@');
                string[] parts = at > 0 ? item.Substring(0, at).Split(':') : null;
                if (parts == null || parts.Length != 3
                    || !long.TryParse(parts[0], out long other)
                    || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float favor)
                    || !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float grudge)
                    || !int.TryParse(item.Substring(at + 1), out int year)) continue;
                pMemories[other] = new Memory { favor = favor, grudge = grudge, year = year };
            }
        }

        // 已经淡得看不见的顺手删掉
        public static string Write(Dictionary<long, Memory> pMemories)
        {
            int year = Date.getCurrentYear();
            var parts = new List<string>();
            foreach (long key in new List<long>(pMemories.Keys))
            {
                Memory m = pMemories[key], now = At(m, year);
                if (Mathf.Abs(now.favor) < Forget && Mathf.Abs(now.grudge) < Forget)
                {
                    pMemories.Remove(key);
                    continue;
                }
                parts.Add(key + ":" + m.favor.ToString("F1", CultureInfo.InvariantCulture) + ":" + m.grudge.ToString("F1", CultureInfo.InvariantCulture) + "@" + m.year);
            }
            return string.Join(";", parts);
        }
    }
}
