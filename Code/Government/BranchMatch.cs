using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    // 支系与现存势力的纯函数匹配：顺序无关且幂等
    public static class BranchMatch
    {
        public class Group
        {
            public long kingdom;
            public bool cadet;
            public readonly List<(long stamp, int weight)> cities = new List<(long, int)>();
        }

        public class Node
        {
            public long id, kingdom;
            public bool cadet, active;
        }

        public class Result
        {
            public int[] node;
            public int[] source;
            public int[] into;
        }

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
            // 平手时按确定性键排序，确保结果与输入顺序无关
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
