using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    // 一个氏族的支系和它眼下的各股势力怎么对应。只看传进来的数，不碰世界：输入顺序打乱结果不变，对应完再跑一次没有变化
    public static class BranchMatch
    {
        // 眼下的一股势力：一个氏族在一个国家里的城，宗室单算
        public class Group
        {
            public long kingdom;
            public bool cadet;
            // 每座城上次归哪个支系、分量多大
            public readonly List<(long stamp, int weight)> cities = new List<(long, int)>();
        }

        // 已有的支系
        public class Node
        {
            public long id, kingdom;
            public bool cadet, active;
        }

        public class Result
        {
            // 每股势力对应哪个支系；-1 是要分出新的支系
            public int[] node;
            // 要分出新支系的势力从哪个支系分出来；-1 是城上看不出来
            public int[] source;
            // 没有对应的支系，城到了哪股势力手里；-1 是没有
            public int[] into;
        }

        // 由强到弱：还在原来的位置；休眠过、城和位置都对得上；还在原来的国家；带着城到了别国；休眠过、只有位置对得上
        static int Tier(Group pGroup, Node pNode, int pOverlap)
        {
            bool home = pGroup.kingdom == pNode.kingdom, same = home && pGroup.cadet == pNode.cadet;
            if (same && pNode.active) return 5;
            if (same && pOverlap > 0) return 4;
            if (home && pOverlap > 0) return 3;
            if (pOverlap > 0) return 2;
            return same ? 1 : 0;
        }

        static int Overlap(Group pGroup, long pId)
        {
            int sum = 0;
            foreach (var (stamp, weight) in pGroup.cities)
                if (stamp == pId) sum += weight;
            return sum;
        }

        public static Result Run(List<Group> pGroups, List<Node> pNodes)
        {
            int g = pGroups.Count, n = pNodes.Count;
            var result = new Result { node = new int[g], source = new int[g], into = new int[n] };
            for (int i = 0; i < g; i++) result.node[i] = result.source[i] = -1;
            for (int j = 0; j < n; j++) result.into[j] = -1;
            var pairs = new List<(int tier, int overlap, int group, int node)>();
            for (int i = 0; i < g; i++)
                for (int j = 0; j < n; j++)
                {
                    int overlap = Overlap(pGroups[i], pNodes[j].id);
                    int tier = Tier(pGroups[i], pNodes[j], overlap);
                    if (tier > 0) pairs.Add((tier, overlap, i, j));
                }
            // 平手时按支系 id、国家、是不是宗室排，和传进来的顺序无关
            pairs.Sort((a, b) =>
            {
                int c = b.tier.CompareTo(a.tier);
                if (c == 0) c = b.overlap.CompareTo(a.overlap);
                if (c == 0) c = pNodes[a.node].id.CompareTo(pNodes[b.node].id);
                if (c == 0) c = pGroups[a.group].kingdom.CompareTo(pGroups[b.group].kingdom);
                return c != 0 ? c : pGroups[a.group].cadet.CompareTo(pGroups[b.group].cadet);
            });
            var taken = new bool[n];
            foreach (var (_, _, i, j) in pairs)
            {
                if (result.node[i] >= 0 || taken[j]) continue;
                result.node[i] = j;
                taken[j] = true;
            }
            // 没对应上的：各自找重叠最多的
            foreach (var (_, overlap, i, j) in pairs)
            {
                if (overlap <= 0) continue;
                if (result.node[i] < 0 && (result.source[i] < 0 || overlap > Overlap(pGroups[i], pNodes[result.source[i]].id))) result.source[i] = j;
                if (!taken[j] && (result.into[j] < 0 || overlap > Overlap(pGroups[result.into[j]], pNodes[j].id))) result.into[j] = i;
            }
            return result;
        }
    }
}
