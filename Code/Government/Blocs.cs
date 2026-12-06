using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 一个集团：议会里几股势力结成的同盟。魁首是议席最多的成员；集团名在结成时取当时魁首的城，之后不再改
    public class Bloc
    {
        public int id;
        // 集团名里的城名，结成时定下，存在 vd_bloc_names
        public string city;
        // 玩家起的名字，存在 vd_bloc_custom；有它时原样显示，不再按城名拼
        public string custom;
        public readonly List<ParliamentClan> members = new List<ParliamentClan>();
        // 成员在建这个集团时那份议会列表里的下标，和 members 一一对应
        public readonly List<int> at = new List<int>();
        public ParliamentClan leader;
        public int seats;
        // 集团的立场：成员的意识形态按议席加权取平均
        public float x, y;
        public Faction faction;

        // 议会窗口里选中集团用的 key，和势力的 Key 分开
        public const long KeyBase = 1L << 60;
        public long Key => KeyBase + id;

        public bool Has(ParliamentClan pClan)
        {
            foreach (ParliamentClan m in members)
                if (m.Key == pClan.Key) return true;
            return false;
        }
    }

    // 集团：一群互相抱团的家族，对外一致行动，各家靠对集团的好感留在里面。
    // 对集团的好感是对其他成员好感的议席加权平均。进集团靠拉拢（见 Blocs.Plots），出集团靠脱离集团的密谋；
    // 表决时集团按成员合计的得失表态，成员都跟着投，被裹挟吃了亏的对魁首记积怨
    public static partial class Blocs
    {
        const string KeyList = "vd_blocs";
        const string KeyNext = "vd_bloc_next";
        const string KeyNames = "vd_bloc_names";
        const string KeyCustom = "vd_bloc_custom";

        // 对集团（或对发起人）的好感过了这条线才肯入伙；跌破退出线就想走；跳槽要比现在的集团高出这么多
        public const int JoinLine = 40, LeaveLine = 0, SwitchMargin = 15;
        // 一个议会里最多这么多个集团：满了以后不在集团里的家族不再结新集团，只能被拉进现有的
        public const int MaxBlocs = 3;
        // 对面坐大的威胁：入伙线按威胁往下降，威胁 0.4（对面占四成议席）时降 20
        const float ThreatPull = 50f;

        // 威胁：议会里最大的另一个集团（不是 pOwn）的议席占比；自己还没有集团时是最大的集团
        public static float Threat(List<Bloc> pBlocs, Bloc pOwn, int pTotal)
        {
            int most = 0;
            foreach (Bloc b in pBlocs)
                if (b != pOwn && b.seats > most) most = b.seats;
            return pTotal > 0 ? (float)most / pTotal : 0f;
        }

        // 对面越大，越容易拉人入伙
        public static float JoinLineUnder(float pThreat) => JoinLine - ThreatPull * pThreat;

        // 门户之见：两股势力分属同一个议会里的两个集团。按存档里的成员名单查，名单变了才重建
        static readonly Dictionary<long, (string raw, Dictionary<long, int> ids)> _membership = new Dictionary<long, (string, Dictionary<long, int>)>();

        public static bool Rivals(ParliamentClan pA, ParliamentClan pB) => Relation(pA, pB) < 0;

        // 两股势力在集团上的关系：同一个集团是 1，分属两个集团是 -1，其余是 0
        public static int Relation(ParliamentClan pA, ParliamentClan pB)
        {
            if (!Tune.Blocs.On || pA.cities.Count == 0 || pB.cities.Count == 0) return 0;
            Kingdom k = pA.cities[0].kingdom;
            if (k == null || pB.cities[0].kingdom != k) return 0;
            string raw = Raw(k);
            if (raw.Length == 0) return 0;
            if (!_membership.TryGetValue(k.id, out var m) || !ReferenceEquals(m.raw, raw))
            {
                var ids = new Dictionary<long, int>();
                foreach (var (id, keys) in Load(k))
                    if (keys.Count >= 2)
                        foreach (long key in keys) ids[key] = id;
                m = (raw, ids);
                _membership[k.id] = m;
            }
            if (!m.ids.TryGetValue(pA.Key, out int a) || !m.ids.TryGetValue(pB.Key, out int b)) return 0;
            return a == b ? 1 : -1;
        }

        // ---------- 存取 ----------

        // kingdom.data 里存成「编号:成员,成员;…」，成员是支系 id
        static List<(int id, List<long> keys)> Load(Kingdom pKingdom)
        {
            var list = new List<(int, List<long>)>();
            pKingdom.data.get(KeyList, out string raw, null);
            if (string.IsNullOrEmpty(raw)) return list;
            foreach (string item in raw.Split(';'))
            {
                int colon = item.IndexOf(':');
                if (colon <= 0 || !int.TryParse(item.Substring(0, colon), out int id)) continue;
                var keys = new List<long>();
                foreach (string s in item.Substring(colon + 1).Split(','))
                    if (long.TryParse(s, out long key) && !keys.Contains(key)) keys.Add(key);
                list.Add((id, keys));
            }
            return list;
        }

        // 只剩一家的集团不存
        static void Save(Kingdom pKingdom, List<(int id, List<long> keys)> pList)
        {
            var parts = new List<string>();
            foreach (var (id, keys) in pList)
                if (keys.Count >= 2) parts.Add(id + ":" + string.Join(",", keys));
            if (parts.Count > 0) pKingdom.data.set(KeyList, string.Join(";", parts));
            else pKingdom.data.removeString(KeyList);
            SaveNames(pKingdom, LoadNames(pKingdom), pList);
            SaveNames(pKingdom, LoadNames(pKingdom, KeyCustom), pList, KeyCustom);
        }

        // 集团名：kingdom.data 里存成「编号=城名|编号=城名」，解散的集团顺手删掉；玩家起的名字同样格式存在另一个键里
        static Dictionary<int, string> LoadNames(Kingdom pKingdom, string pKey = KeyNames)
        {
            var names = new Dictionary<int, string>();
            pKingdom.data.get(pKey, out string raw, null);
            if (string.IsNullOrEmpty(raw)) return names;
            foreach (string item in raw.Split('|'))
            {
                int eq = item.IndexOf('=');
                if (eq > 0 && int.TryParse(item.Substring(0, eq), out int id)) names[id] = item.Substring(eq + 1);
            }
            return names;
        }

        static void SaveNames(Kingdom pKingdom, Dictionary<int, string> pNames, List<(int id, List<long> keys)> pList, string pKey = KeyNames)
        {
            var parts = new List<string>();
            foreach (var (id, keys) in pList)
                if (keys.Count >= 2 && pNames.TryGetValue(id, out string name)) parts.Add(id + "=" + name.Replace("|", "").Replace("=", ""));
            if (parts.Count > 0) pKingdom.data.set(pKey, string.Join("|", parts));
            else pKingdom.data.removeString(pKey);
        }

        // 玩家给集团起名；空字符串恢复按城名起的名字
        public static void SetName(Kingdom pKingdom, Bloc pBloc, string pName)
        {
            string name = string.IsNullOrWhiteSpace(pName) ? null : pName.Trim().Replace("|", "").Replace("=", "");
            Dictionary<int, string> customs = LoadNames(pKingdom, KeyCustom);
            if (name == null) customs.Remove(pBloc.id);
            else customs[pBloc.id] = name;
            SaveNames(pKingdom, customs, Load(pKingdom), KeyCustom);
            pBloc.custom = name;
        }

        // 结成时的魁首（议席多的那家）的城。这个城名已经被同国的集团用了，就按议席换魁首的另一座城，
        // 再换其他成员的城；都用过了才用魁首的家族名
        static string FoundingCity(Dictionary<int, string> pTaken, ParliamentClan pLeader, IEnumerable<ParliamentClan> pOthers)
        {
            var order = new List<ParliamentClan> { pLeader };
            foreach (ParliamentClan o in pOthers)
                if (o != pLeader) order.Add(o);
            foreach (ParliamentClan pc in order)
            {
                var cities = new List<City>(pc.cities);
                City home = Home(pc);
                cities.Sort((a, b) => a == home ? -1 : b == home ? 1 : Parliament.CitySeats(b).CompareTo(Parliament.CitySeats(a)));
                foreach (City c in cities)
                    if (!pTaken.ContainsValue(c.data.name)) return c.data.name;
            }
            return pLeader.clan.name;
        }

        // 设置里关掉「议会集团」时当作没有集团：不合票、不显示，存着的集团保留，重新打开时接着用
        public static bool Any(Kingdom pKingdom) => Tune.Blocs.On && !string.IsNullOrEmpty(Raw(pKingdom));

        // 存档里记着几个集团：只数分号，不重建议会
        public static int Count(Kingdom pKingdom)
        {
            if (!Any(pKingdom)) return 0;
            string raw = Raw(pKingdom);
            int n = 1;
            foreach (char c in raw) if (c == ';') n++;
            return n;
        }

        // 存档里的原样字符串：界面拿它当数据指纹
        public static string Raw(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyList, out string raw, null);
            return raw ?? "";
        }

        // 存档里的成员换成这一刻议会里的势力；不在议会里的成员不算，凑不满两家的集团不算
        public static List<Bloc> Of(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            var result = new List<Bloc>();
            if (!Any(pKingdom)) return result;
            Dictionary<int, string> names = LoadNames(pKingdom);
            Dictionary<int, string> customs = LoadNames(pKingdom, KeyCustom);
            bool named = false;
            var list = Load(pKingdom);
            foreach (var (id, keys) in list)
            {
                var b = new Bloc { id = id };
                foreach (long key in keys)
                {
                    ParliamentClan pc = pClans.Find(c => c.Key == key);
                    if (pc != null) b.members.Add(pc);
                }
                if (b.members.Count < 2) continue;
                Finish(b);
                // 旧存档里没记名字的集团，按眼下的魁首定一次
                if (!names.TryGetValue(id, out b.city))
                {
                    b.city = names[id] = FoundingCity(names, b.leader, b.members);
                    named = true;
                }
                customs.TryGetValue(id, out b.custom);
                foreach (ParliamentClan m in b.members) b.at.Add(pClans.IndexOf(m));
                result.Add(b);
            }
            if (named) SaveNames(pKingdom, names, list);
            return result;
        }

        // 按存档里的名单取一个集团，眼下在议会里的成员有几家算几家（休眠、暂时没议席的不算议席，也可能一家都不在）；
        // 存档里已经没有这个集团时是空。党争用它认两党：成员一时不在场，集团照样算数
        public static Bloc Party(Kingdom pKingdom, List<ParliamentClan> pClans, int pId)
        {
            if (!Any(pKingdom)) return null;
            foreach (var (id, keys) in Load(pKingdom))
            {
                if (id != pId || keys.Count < 2) continue;
                var b = new Bloc { id = id };
                foreach (long key in keys)
                {
                    ParliamentClan pc = pClans.Find(c => c.Key == key);
                    if (pc != null) b.members.Add(pc);
                }
                Finish(b);
                LoadNames(pKingdom).TryGetValue(id, out b.city);
                LoadNames(pKingdom, KeyCustom).TryGetValue(id, out b.custom);
                foreach (ParliamentClan m in b.members) b.at.Add(pClans.IndexOf(m));
                return b;
            }
            return null;
        }

        static void Finish(Bloc pBloc)
        {
            float x = 0f, y = 0f;
            foreach (ParliamentClan m in pBloc.members)
            {
                pBloc.seats += m.seats;
                x += m.seats * m.x;
                y += m.seats * m.y;
                if (pBloc.leader == null || m.seats > pBloc.leader.seats) pBloc.leader = m;
            }
            if (pBloc.seats > 0)
            {
                pBloc.x = x / pBloc.seats;
                pBloc.y = y / pBloc.seats;
            }
            pBloc.faction = Parliament.FactionOf(pBloc.x, pBloc.y);
            // 集团里按派系从激进到保守、同派系按议席排：半圆和列表里同派系的成员坐在一起
            pBloc.members.Sort((a, b) =>
            {
                int fa = Parliament.FactionOrder(a.faction), fb = Parliament.FactionOrder(b.faction);
                return fa != fb ? fa.CompareTo(fb) : b.seats.CompareTo(a.seats);
            });
        }

        public static Bloc Find(List<Bloc> pBlocs, ParliamentClan pClan)
        {
            if (pClan == null) return null;
            foreach (Bloc b in pBlocs)
                if (b.Has(pClan)) return b;
            return null;
        }

        // 魁首的城：王室按首都，其他按议席最多的那座城
        public static City Home(ParliamentClan pClan)
        {
            City best = null;
            foreach (City c in pClan.cities)
            {
                if (pClan.ruling && c.isCapitalCity()) return c;
                if (best == null || Parliament.CitySeats(c) > Parliament.CitySeats(best)) best = c;
            }
            return best;
        }

        public static string Name(Bloc pBloc) => pBloc.custom ?? LM.Get("vd_bloc_name").Replace("$city$", pBloc.city ?? (pBloc.leader != null ? Home(pBloc.leader)?.data.name ?? pBloc.leader.clan.name : ""));

        // 对集团的好感：对其他成员的好感按议席加权取平均
        public static float Affinity(ParliamentClan pClan, Bloc pBloc)
        {
            float sum = 0f;
            int seats = 0;
            foreach (ParliamentClan m in pBloc.members)
            {
                if (m.Key == pClan.Key) continue;
                sum += m.seats * Relations.Value(pClan, m);
                seats += m.seats;
            }
            return seats > 0 ? sum / seats : 0f;
        }

        // ---------- 成员变动 ----------

        static void Remove(List<(int id, List<long> keys)> pList, long pKey)
        {
            foreach (var (_, keys) in pList) keys.Remove(pKey);
        }

        // 两家结成新集团；对方原来在别的集团就从那里出来
        public static int Found(Kingdom pKingdom, ParliamentClan pFounder, ParliamentClan pPartner)
        {
            var list = Load(pKingdom);
            Remove(list, pFounder.Key);
            Remove(list, pPartner.Key);
            pKingdom.data.get(KeyNext, out int id, 1);
            pKingdom.data.set(KeyNext, id + 1);
            list.Add((id, new List<long> { pFounder.Key, pPartner.Key }));
            Dictionary<int, string> names = LoadNames(pKingdom);
            // 只和还在的集团比：解散的集团名字已经空出来了
            var taken = new Dictionary<int, string>();
            foreach (var (bid, keys) in list)
                if (bid != id && keys.Count >= 2 && names.TryGetValue(bid, out string n)) taken[bid] = n;
            ParliamentClan leader = pFounder.seats >= pPartner.seats ? pFounder : pPartner;
            names[id] = FoundingCity(taken, leader, new[] { pFounder, pPartner });
            Save(pKingdom, list);
            SaveNames(pKingdom, names, list);
            return id;
        }

        public static void Join(Kingdom pKingdom, Bloc pBloc, ParliamentClan pClan)
        {
            var list = Load(pKingdom);
            Remove(list, pClan.Key);
            foreach (var (id, keys) in list)
                if (id == pBloc.id) keys.Add(pClan.Key);
            Save(pKingdom, list);
        }

        public static void Leave(Kingdom pKingdom, ParliamentClan pClan)
        {
            var list = Load(pKingdom);
            Remove(list, pClan.Key);
            Save(pKingdom, list);
        }

        internal static IEnumerable<long> Keys(Kingdom pKingdom)
        {
            foreach (var (_, keys) in Load(pKingdom))
                foreach (long key in keys) yield return key;
        }

        // 支系合并：成员换成并入的那一支；那一支自己已经在集团里时留它的
        internal static void Rename(Kingdom pKingdom, long pOld, long pNew)
        {
            _snapshots.Remove(pKingdom.id);
            var list = Load(pKingdom);
            bool has = list.Exists(b => b.keys.Contains(pNew)), changed = false;
            foreach (var (_, keys) in list)
            {
                int at = keys.IndexOf(pOld);
                if (at < 0) continue;
                changed = true;
                if (has) keys.RemoveAt(at);
                else keys[at] = pNew;
            }
            if (changed) Save(pKingdom, list);
        }

        internal static void Drop(Kingdom pKingdom, long pKey)
        {
            var list = Load(pKingdom);
            if (!list.Exists(b => b.keys.Contains(pKey))) return;
            Remove(list, pKey);
            Save(pKingdom, list);
        }

        // 每年顺手清掉已经不在议会里的成员，凑不满两家的集团就此解散。
        // 支系暂时没有城（城主空缺、宗室并回近畿），还在休眠期里的留着位子
        public static void Clean(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            if (!Any(pKingdom)) return;
            var list = Load(pKingdom);
            foreach (var (_, keys) in list) keys.RemoveAll(key =>
            {
                if (pClans.Find(c => c.Key == key) != null) return false;
                Branch b = Branches.Find(key);
                return b == null || b.kingdom != pKingdom.id || b.Active || Date.getCurrentYear() - b.dormant >= Branches.Grace;
            });
            Save(pKingdom, list);
        }

        // ---------- 表决 ----------

        // 各股势力先按自己的分数（得失加上对提案人的好感）表态；集团按成员议席加权的分数合计表态，成员都跟着投。
        // 提案人所在的集团全体赞成。pBlocs 要按 pClans 建（见 Of）
        public static bool[] Decide(List<ParliamentClan> pClans, List<Bloc> pBlocs, float[] pScores, ParliamentClan pProposer, float pInertia)
        {
            float[] merged = Merged(pClans, pBlocs, pScores, pProposer);
            var yes = new bool[pClans.Count];
            for (int i = 0; i < pClans.Count; i++) yes[i] = merged[i] > pInertia;
            return yes;
        }

        // 集团合并后的分数：成员都取集团按议席加权的平均分，提案人所在的集团是 1
        public static float[] Merged(List<ParliamentClan> pClans, List<Bloc> pBlocs, float[] pScores, ParliamentClan pProposer)
        {
            var merged = new float[pClans.Count];
            for (int i = 0; i < pClans.Count; i++) merged[i] = pScores[i];
            foreach (Bloc b in pBlocs)
            {
                float score = 1f;
                if (pProposer == null || !b.Has(pProposer))
                {
                    float sum = 0f;
                    for (int k = 0; k < b.members.Count; k++) sum += b.members[k].seats * pScores[b.at[k]];
                    score = b.seats > 0 ? sum / b.seats : 0f;
                }
                foreach (int i in b.at) merged[i] = score;
            }
            return merged;
        }

        // 被裹挟：最低也算吃了这么多亏
        const float MinDragged = 0.05f;

        // 表决之后：集团这一边赢了时，自己本来不想这么投的成员按吃的亏对魁首记积怨，本来就想这么投的按得的好处记恩情。
        // 魁首自己提的议案照提案人的规则记（见 Relations.AfterVote），这里不重复
        public static void AfterVote(List<ParliamentClan> pClans, List<Bloc> pBlocs, ParliamentClan pProposer, float[] pGains,
            bool[] pOwn, bool[] pFinal, bool pPassed)
        {
            foreach (Bloc b in pBlocs)
            {
                if (pProposer != null && b.leader.Key == pProposer.Key) continue;
                bool by = pFinal[pClans.IndexOf(b.leader)];
                if (by != pPassed) continue;
                foreach (ParliamentClan m in b.members)
                {
                    if (m == b.leader) continue;
                    int i = pClans.IndexOf(m);
                    // 议案通过，得失就是这一档带来的；被否决，得失反过来
                    float benefit = pPassed ? pGains[i] : -pGains[i];
                    if (pOwn[i] != by) Relations.Resent(m, b.leader, Mathf.Max(MinDragged, -benefit));
                    else if (benefit > 0f) Relations.Thank(m, b.leader, benefit);
                }
            }
            // 集团对集团：投了相反票的两个集团，输的那个（议案通过时反对的、被否决时赞成的）每一家对赢的那个每一家记仇，
            // 按输的集团吃的亏（成员的得失按议席加权）；输了却没吃亏的不记
            for (int a = 0; a < pBlocs.Count; a++)
                for (int b = a + 1; b < pBlocs.Count; b++)
                {
                    bool va = pFinal[pClans.IndexOf(pBlocs[a].leader)], vb = pFinal[pClans.IndexOf(pBlocs[b].leader)];
                    if (va == vb) continue;
                    Bloc loser = va != pPassed ? pBlocs[a] : pBlocs[b], winner = loser == pBlocs[a] ? pBlocs[b] : pBlocs[a];
                    float loss = 0f;
                    foreach (ParliamentClan m in loser.members)
                    {
                        int i = pClans.IndexOf(m);
                        loss += m.seats * (pPassed ? -pGains[i] : pGains[i]);
                    }
                    loss /= Mathf.Max(1, loser.seats);
                    if (loss <= 0f) continue;
                    foreach (ParliamentClan m in loser.members)
                        foreach (ParliamentClan w in winner.members) Relations.Rival(m, w, loss);
                }
        }
    }
}
