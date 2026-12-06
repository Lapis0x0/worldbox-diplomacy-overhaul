using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 议会：起草议案、抽提案人
    public static partial class Parliament
    {
        public class Option
        {
            public Bill bill;
            public float gain;    // 通过后离提案人的理想位置近了多少
            public float margin;  // 按眼下的立场表决，赞成的席位比例减去通过线
        }

        // 一项能提的改动上各股势力自己的得失（按 pClans 的下标）。和谁提案无关，一次起草只算一遍
        class Ballot
        {
            public Policy policy;
            public int option;
            public float[] gains;
        }

        static List<Ballot> Ballots(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            var list = new List<Ballot>();
            var risks = new RiskMemo();
            bool own = _memo == null;
            if (own) _memo = new DraftMemo();
            try
            {
                foreach (Policy p in Policies.All)
                {
                    if (!p.CanPropose(pKingdom) || Locked(pKingdom, p)) continue;
                    int current = p.Get(pKingdom);
                    for (int o = 0; o < p.count; o++)
                    {
                        if (o == current) continue;
                        var gains = new float[pClans.Count];
                        for (int i = 0; i < pClans.Count; i++) gains[i] = Gain(pKingdom, pClans, pClans[i], p, current, o, risks);
                        list.Add(new Ballot { policy = p, option = o, gains = gains });
                    }
                }
            }
            finally
            {
                if (own) _memo = null;
            }
            return list;
        }

        // 提案人能提的每一项改动：各股势力按自己的得失加上对提案人的好感表态，集团的成员跟着集团投。
        // 提案人在集团里时，收益按集团成员议席加权的得失算：魁首替整个集团提案
        static List<Option> Options(Kingdom pKingdom, List<ParliamentClan> pClans, List<Ballot> pBallots, int pProposer, int[,] pOpinions, List<Bloc> pBlocs)
        {
            var list = new List<Option>();
            int total = TotalSeats(pClans);
            ParliamentClan proposer = pClans[pProposer];
            Bloc own = Blocs.Find(pBlocs, proposer);
            var scores = new float[pClans.Count];
            bool[] opposed = Strife.Opposed(pKingdom, pBlocs, pClans, proposer);
            foreach (Ballot b in pBallots)
            {
                for (int i = 0; i < pClans.Count; i++)
                    scores[i] = b.gains[i] + (i != pProposer ? Relations.VoteWeight * pOpinions[i, pProposer] / 100f : 0f);
                Strife.Oppose(opposed, scores);
                bool[] votes = Blocs.Decide(pClans, pBlocs, scores, proposer, Inertia);
                int yes = 0;
                for (int i = 0; i < pClans.Count; i++)
                    if (votes[i]) yes += pClans[i].seats;
                list.Add(new Option
                {
                    bill = new Bill { policy = b.policy, option = b.option, proposer = proposer.Key },
                    gain = own != null ? BlocGain(pClans, own, b.gains) : b.gains[pProposer],
                    margin = total > 0 ? (float)yes / total - Threshold(pKingdom, b.policy) : 0f
                });
            }
            return list;
        }

        static float BlocGain(List<ParliamentClan> pClans, Bloc pBloc, float[] pGains)
        {
            float sum = 0f;
            for (int k = 0; k < pBloc.members.Count; k++) sum += pBloc.members[k].seats * pGains[pBloc.at[k]];
            return pBloc.seats > 0 ? sum / pBloc.seats : 0f;
        }

        public static List<Option> Options(Kingdom pKingdom, List<ParliamentClan> pClans, ParliamentClan pProposer) =>
            Options(pKingdom, pClans, Ballots(pKingdom, pClans), pClans.FindIndex(c => c.Key == pProposer.Key), Relations.Matrix(pClans), Blocs.Of(pKingdom, pClans));

        // 一股势力最想提的议案和它的分量：只看收益，最想改什么就提什么，能不能过交给表决
        static (Bill bill, float score) Best(Kingdom pKingdom, List<ParliamentClan> pClans, List<Ballot> pBallots, int pProposer, int[,] pOpinions,
            List<Bloc> pBlocs, Dictionary<string, int> pRejected, int pYear)
        {
            var best = new List<Bill>();
            float bestScore = 0f;
            foreach (Option opt in Options(pKingdom, pClans, pBallots, pProposer, pOpinions, pBlocs))
            {
                if (opt.gain <= Inertia) continue;
                if (opt.margin <= 0f && pRejected.TryGetValue(RejectedKey(opt.bill), out int when) && pYear - when < RejectedYears) continue;
                float score = opt.gain;
                if (score < bestScore - 0.001f) continue;
                if (score > bestScore + 0.001f)
                {
                    best.Clear();
                    bestScore = score;
                }
                best.Add(opt.bill);
            }
            return best.Count > 0 ? (best[Randy.randomInt(0, best.Count)], bestScore) : (null, 0f);
        }

        // 起草：越不满、越有势力的越容易成为提案人（议席 × 在意程度 × 它最想提的议案的分量）；谁都没什么想改的，这一期没有议案。
        // 集团只由魁首起草，议席按整个集团算
        // 设置里关掉「议会自主提案」时各家不起草，只表决玩家提的议案
        public static Bill Draft(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            if (!Tune.AiDraft.On) return null;
            Dictionary<string, int> rejected = Rejected(pKingdom);
            int year = Date.getCurrentYear();
            var drafts = new List<(Bill bill, float weight)>();
            List<Ballot> ballots = Ballots(pKingdom, pClans);
            int[,] opinions = Relations.Matrix(pClans);
            List<Bloc> blocs = Blocs.Of(pKingdom, pClans);
            float total = 0f;
            for (int i = 0; i < pClans.Count; i++)
            {
                ParliamentClan pc = pClans[i];
                Bloc bloc = Blocs.Find(blocs, pc);
                if (bloc != null && bloc.leader != pc) continue;
                var (bill, score) = Best(pKingdom, pClans, ballots, i, opinions, blocs, rejected, year);
                if (bill == null) continue;
                float w = (bloc != null ? bloc.seats : pc.seats) * Salience(pc) * score;
                drafts.Add((bill, w));
                total += w;
            }
            if (drafts.Count == 0) return null;
            float pick = Randy.randomFloat(0f, total);
            foreach (var d in drafts)
            {
                if (pick < d.weight) return d.bill;
                pick -= d.weight;
            }
            return drafts[drafts.Count - 1].bill;
        }

        public static Bill DraftBy(Kingdom pKingdom, List<ParliamentClan> pClans, ParliamentClan pProposer) =>
            Best(pKingdom, pClans, Ballots(pKingdom, pClans), pClans.FindIndex(c => c.Key == pProposer.Key), Relations.Matrix(pClans),
                Blocs.Of(pKingdom, pClans), Rejected(pKingdom), Date.getCurrentYear()).bill;

        static string RejectedKey(Bill pBill) => pBill.policy.id + "=" + pBill.option;

        // 近年被否决的议案和否决的年份，存成「政策=选项@年份;…」
        static Dictionary<string, int> Rejected(Kingdom pKingdom)
        {
            var result = new Dictionary<string, int>();
            pKingdom.data.get(KeyRejected, out string raw, null);
            if (string.IsNullOrEmpty(raw)) return result;
            foreach (string item in raw.Split(';'))
            {
                int at = item.LastIndexOf('@');
                if (at > 0 && int.TryParse(item.Substring(at + 1), out int y)) result[item.Substring(0, at)] = y;
            }
            return result;
        }

        static void Reject(Kingdom pKingdom, Bill pBill)
        {
            Dictionary<string, int> rejected = Rejected(pKingdom);
            int year = Date.getCurrentYear();
            rejected[RejectedKey(pBill)] = year;
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> pair in rejected)
                if (year - pair.Value < RejectedYears) parts.Add(pair.Key + "@" + pair.Value);
            pKingdom.data.set(KeyRejected, string.Join(";", parts));
        }
    }
}
