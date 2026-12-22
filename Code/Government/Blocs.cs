using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public class Bloc
    {
        public int id;
        public string city;
        public string custom;
        public readonly List<ParliamentClan> members = new List<ParliamentClan>();
        public readonly List<int> at = new List<int>();
        public ParliamentClan leader;
        public int seats;
        public float x, y;
        public Faction faction;

        // 与氏族 Key 分隔高位，供议会 UI 统一区分选中项
        public const long KeyBase = 1L << 60;
        public long Key => KeyBase + id;

        public bool Has(ParliamentClan pClan)
        {
            foreach (ParliamentClan m in members)
                if (m.Key == pClan.Key) return true;
            return false;
        }
    }

    public static partial class Blocs
    {
        const string KeyList = "vd_blocs";
        const string KeyNext = "vd_bloc_next";
        const string KeyNames = "vd_bloc_names";
        const string KeyCustom = "vd_bloc_custom";
        const string KeyProtect = "vd_bloc_protect";
        public const int ProtectYears = 10;

        public const int JoinLine = 40, LeaveLine = 0, SwitchMargin = 15;
        public const int MaxBlocs = 3;
        const float ThreatPull = 50f;

        public static float Threat(List<Bloc> pBlocs, Bloc pOwn, int pTotal)
        {
            int most = 0;
            foreach (Bloc b in pBlocs)
                if (b != pOwn && b.seats > most) most = b.seats;
            return pTotal > 0 ? (float)most / pTotal : 0f;
        }

        public static float JoinLineUnder(float pThreat) => JoinLine - ThreatPull * pThreat;

        // 以原样存储字符串引用作缓存键，名单变更时才重建索引
        static readonly Dictionary<long, (string raw, Dictionary<long, int> ids)> _membership = WorldCache.Map<long, (string, Dictionary<long, int>)>();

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

        public static void SetName(Kingdom pKingdom, Bloc pBloc, string pName)
        {
            string name = string.IsNullOrWhiteSpace(pName) ? null : pName.Trim().Replace("|", "").Replace("=", "");
            Dictionary<int, string> customs = LoadNames(pKingdom, KeyCustom);
            if (name == null) customs.Remove(pBloc.id);
            else customs[pBloc.id] = name;
            SaveNames(pKingdom, customs, Load(pKingdom), KeyCustom);
            pBloc.custom = name;
        }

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

        public static bool Any(Kingdom pKingdom) => Tune.Blocs.On && !string.IsNullOrEmpty(Raw(pKingdom));

        public static int Count(Kingdom pKingdom)
        {
            if (!Any(pKingdom)) return 0;
            string raw = Raw(pKingdom);
            int n = 1;
            foreach (char c in raw) if (c == ';') n++;
            return n;
        }

        public static string Raw(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyList, out string raw, null);
            return raw ?? "";
        }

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

        // 允许返回含暂时离席成员的集团，供党争持续追踪两党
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

        /// <summary>空间有限处使用的简称：自定义名优先，否则为结成时的城名。</summary>
        public static string ShortName(Bloc pBloc) => pBloc.custom ?? pBloc.city;

        public static string Name(Bloc pBloc) => pBloc.custom ?? LM.Get("vd_bloc_name").Replace("$city$", pBloc.city ?? (pBloc.leader != null ? Home(pBloc.leader)?.data.name ?? pBloc.leader.clan.name : ""));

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

        static void Remove(List<(int id, List<long> keys)> pList, long pKey)
        {
            foreach (var (_, keys) in pList) keys.Remove(pKey);
        }

        public static int Found(Kingdom pKingdom, ParliamentClan pFounder, ParliamentClan pPartner)
        {
            var list = Load(pKingdom);
            Remove(list, pFounder.Key);
            Remove(list, pPartner.Key);
            pKingdom.data.get(KeyNext, out int id, 1);
            pKingdom.data.set(KeyNext, id + 1);
            list.Add((id, new List<long> { pFounder.Key, pPartner.Key }));
            Dictionary<int, string> names = LoadNames(pKingdom);
            names[id] = NewCity(list, names, pFounder, pPartner);
            Save(pKingdom, list);
            SaveNames(pKingdom, names, list);
            return id;
        }

        // pList 须已移除两家的旧归属，其原集团因此解散时城名可沿用
        static string NewCity(List<(int id, List<long> keys)> pList, Dictionary<int, string> pNames, ParliamentClan pFounder, ParliamentClan pPartner)
        {
            var taken = new Dictionary<int, string>();
            foreach (var (id, keys) in pList)
                if (keys.Count >= 2 && pNames.TryGetValue(id, out string n)) taken[id] = n;
            return FoundingCity(taken, pFounder.seats >= pPartner.seats ? pFounder : pPartner, new[] { pFounder, pPartner });
        }

        // 两家此时结成集团将取的名称
        public static string FoundName(Kingdom pKingdom, ParliamentClan pFounder, ParliamentClan pPartner)
        {
            var list = Load(pKingdom);
            Remove(list, pFounder.Key);
            Remove(list, pPartner.Key);
            return LM.Get("vd_bloc_name").Replace("$city$", NewCity(list, LoadNames(pKingdom), pFounder, pPartner));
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

        // 玩家拖动促成的入团与结盟：相关支系在 ProtectYears 年内不因好感不足退出
        public static void GodJoin(Kingdom pKingdom, Bloc pBloc, ParliamentClan pClan)
        {
            Join(pKingdom, pBloc, pClan);
            Protect(pKingdom, pClan.Key);
            MembershipMoved(pKingdom);
        }

        public static void GodFound(Kingdom pKingdom, ParliamentClan pClan, ParliamentClan pPartner)
        {
            Found(pKingdom, pClan, pPartner);
            Protect(pKingdom, pClan.Key, pPartner.Key);
            MembershipMoved(pKingdom);
        }

        public static void GodLeave(Kingdom pKingdom, ParliamentClan pClan)
        {
            Leave(pKingdom, pClan);
            MembershipMoved(pKingdom);
        }

        static void MembershipMoved(Kingdom pKingdom)
        {
            _snapshots.Remove(pKingdom.id);
            Reforms.ForgetStances(pKingdom.id);
        }

        static Dictionary<long, int> LoadProtect(Kingdom pKingdom)
        {
            var map = new Dictionary<long, int>();
            pKingdom.data.get(KeyProtect, out string raw, null);
            if (string.IsNullOrEmpty(raw)) return map;
            foreach (string item in raw.Split(';'))
            {
                int colon = item.IndexOf(':');
                if (colon > 0 && long.TryParse(item.Substring(0, colon), out long key) && int.TryParse(item.Substring(colon + 1), out int until)) map[key] = until;
            }
            return map;
        }

        static void Protect(Kingdom pKingdom, params long[] pKeys)
        {
            Dictionary<long, int> map = LoadProtect(pKingdom);
            int year = Date.getCurrentYear();
            foreach (long key in pKeys) map[key] = year + ProtectYears;
            SaveProtect(pKingdom, map);
        }

        static void SaveProtect(Kingdom pKingdom, Dictionary<long, int> pMap)
        {
            int year = Date.getCurrentYear();
            var parts = new List<string>();
            foreach (var pair in pMap)
                if (pair.Value > year) parts.Add(pair.Key + ":" + pair.Value);
            if (parts.Count > 0) pKingdom.data.set(KeyProtect, string.Join(";", parts));
            else pKingdom.data.removeString(KeyProtect);
        }

        // 提前解除入团保护；原本不在保护期内时返回 false
        public static bool Unprotect(Kingdom pKingdom, long pKey)
        {
            if (!Protected(pKingdom, pKey)) return false;
            Dictionary<long, int> map = LoadProtect(pKingdom);
            map.Remove(pKey);
            SaveProtect(pKingdom, map);
            _snapshots.Remove(pKingdom.id);
            return true;
        }

        public static bool Protected(Kingdom pKingdom, long pKey)
        {
            pKingdom.data.get(KeyProtect, out string raw, null);
            return !string.IsNullOrEmpty(raw) && LoadProtect(pKingdom).TryGetValue(pKey, out int until) && Date.getCurrentYear() < until;
        }

        internal static IEnumerable<long> Keys(Kingdom pKingdom)
        {
            foreach (var (_, keys) in Load(pKingdom))
                foreach (long key in keys) yield return key;
        }

        // 支系合并时保留目标支系已有归属，避免重复加入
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
            Dictionary<long, int> protect = LoadProtect(pKingdom);
            if (!protect.TryGetValue(pOld, out int until)) return;
            protect.Remove(pOld);
            protect.TryGetValue(pNew, out int own);
            protect[pNew] = Mathf.Max(own, until);
            SaveProtect(pKingdom, protect);
        }

        internal static void Drop(Kingdom pKingdom, long pKey)
        {
            var list = Load(pKingdom);
            if (!list.Exists(b => b.keys.Contains(pKey))) return;
            Remove(list, pKey);
            Save(pKingdom, list);
        }

        // 清理离席成员时保留尚在休眠宽限期内的支系席位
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

        public static bool[] Decide(List<ParliamentClan> pClans, List<Bloc> pBlocs, float[] pScores, ParliamentClan pProposer, float pInertia)
        {
            float[] merged = Merged(pClans, pBlocs, pScores, pProposer);
            var yes = new bool[pClans.Count];
            for (int i = 0; i < pClans.Count; i++) yes[i] = merged[i] > pInertia;
            return yes;
        }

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

        const float MinDragged = 0.05f;

        // 魁首自主提案的恩怨已在 Relations.AfterVote 中结算，此处跳过避免重复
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
                    float benefit = pPassed ? pGains[i] : -pGains[i];
                    if (pOwn[i] != by) Relations.Resent(m, b.leader, Mathf.Max(MinDragged, -benefit));
                    else if (benefit > 0f) Relations.Thank(m, b.leader, benefit);
                }
            }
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
