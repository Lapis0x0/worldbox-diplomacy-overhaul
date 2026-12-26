using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public class Branch
    {
        public long id;
        public Clan clan;
        public long kingdom;
        public bool cadet;
        public long parent = -1;
        public int dormant = -1;
        public long into = -1;
        public int size;
        public long voice = -1;
        public float x, y;
        public int voiceSince = -1;
        // 神意：玩家在政治页签拖动写入的立场偏移，叠加在自然立场之上
        public float gx, gy;
        public readonly Dictionary<long, Relations.Memory> memories = new Dictionary<long, Relations.Memory>();

        public bool Active => dormant < 0;
        // 氏族消亡后实例可能被新氏族复用，须比对 id
        public bool Live => ParliamentClan.Live(clan) && clan.id == (id & ((1L << Branches.SeqShift) - 1));
        internal int Seq => (int)(id >> Branches.SeqShift);
    }

    public static class Branches
    {
        const string KeyList = "vd_branches", KeyMemories = "vd_rel_";
        const string KeyCity = "vd_branch";
        // 支系 id 编码：clan.id + (seq << 40)；序号 0、1 预留以兼容旧存档中按氏族 id 与 1 << 40 区分的主支与宗室
        internal const int SeqShift = 40;
        const int FirstSeq = 2;
        internal const int Grace = 10;

        class Record
        {
            public ClanData data;
            public int next = FirstSeq;
            public bool fresh, dirty;
            public readonly List<Branch> list = new List<Branch>();
        }

        class Group
        {
            public Clan clan;
            public Kingdom kingdom;
            public readonly BranchMatch.Group match = new BranchMatch.Group();
            public readonly List<City> cities = new List<City>();
            public Branch branch;
        }

        static readonly Dictionary<long, Record> _records = WorldCache.Map<long, Record>();
        static readonly Dictionary<long, Branch> _byId = WorldCache.Map<long, Branch>();
        static bool _loaded, _settling;

        static Branches() => WorldCache.OnClear(() => _loaded = false);

        // 丢弃内存状态并从存档数据重新读取，供开发命令校验持久化
        internal static void Reload()
        {
            _records.Clear();
            _byId.Clear();
            _loaded = false;
        }

        public static Branch Find(long pId)
        {
            if (pId < 0) return null;
            if (!_loaded) LoadAll();
            return _byId.TryGetValue(pId, out Branch b) && b.Live ? b : null;
        }

        public static Branch Of(Clan pClan, Kingdom pKingdom, bool pCadet)
        {
            Branch b = Slot(Load(pClan), pKingdom.id, pCadet);
            if (b != null || _settling || !Safety.On(Sys.Parliament)) return b;
            Settle(false);
            return Slot(Load(pClan), pKingdom.id, pCadet);
        }

        public static Branch Ensure(Clan pClan, Kingdom pKingdom)
        {
            LoadAll();
            Record rec = Load(pClan);
            Branch found = Slot(rec, pKingdom.id, false);
            if (found != null) return found;
            foreach (Branch b in rec.list)
                if (b.kingdom == pKingdom.id && !b.cadet) return b;
            Prune();
            found = Create(rec, pClan, pKingdom, false, Main(rec, pClan, null));
            found.dormant = Date.getCurrentYear();
            Seed(new List<Branch> { found });
            Save(pClan, rec);
            return found;
        }

        static Branch Slot(Record pRecord, long pKingdom, bool pCadet)
        {
            foreach (Branch b in pRecord.list)
                if (b.Active && b.kingdom == pKingdom && b.cadet == pCadet) return b;
            return null;
        }

        // pFull=true 仅在月度结算执行合并与过期清理；议会按需补认时跳过，防止调用方持有的支系引用失效
        public static void Settle(bool pFull)
        {
            if (_settling || World.world?.kingdoms == null) return;
            _settling = true;
            try { Run(pFull); }
            catch (Exception e) { Safety.Fail(Sys.Parliament, "支系认定", e); }
            finally { _settling = false; }
        }

        static void Run(bool pFull)
        {
            LoadAll();
            Prune();
            Dictionary<long, List<Group>> groups = Groups();
            var created = new List<Branch>();
            foreach (Clan clan in World.world.clans)
            {
                if (!ParliamentClan.Live(clan)) continue;
                Record rec = Load(clan);
                groups.TryGetValue(clan.id, out List<Group> own);
                if (own == null && rec.list.Count == 0) continue;
                if (!Unchanged(rec, own)) SettleClan(clan, rec, own ?? new List<Group>(), created);
            }
            Seed(created);
            // 兼容旧存档中同氏族跨国共用 id 的数据，将历史引用迁移至本国新建支系
            foreach (Branch b in created)
            {
                long old = b.clan.id + (b.cadet ? 1L << SeqShift : 0L);
                if (old == b.id) continue;
                Branch first = Find(old);
                if (first == null || first.kingdom != b.kingdom) RenameRefs(b.kingdom, old, b.id);
            }
            if (pFull) Expire();
            foreach (Record rec in _records.Values)
                if (rec.dirty && rec.list.Count > 0) Save(rec.list[0].clan, rec);
        }

        static Dictionary<long, List<Group>> Groups()
        {
            var all = new Dictionary<long, List<Group>>();
            var holdings = new List<(City city, Clan clan, bool cadet)>();
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (k?.data == null || !k.isAlive()) continue;
                holdings.Clear();
                Parliament.Holdings(k, holdings);
                foreach (var (city, clan, cadet) in holdings)
                {
                    if (!all.TryGetValue(clan.id, out List<Group> list)) all[clan.id] = list = new List<Group>();
                    Group g = null;
                    foreach (Group x in list)
                        if (x.kingdom == k && x.match.cadet == cadet) { g = x; break; }
                    if (g == null)
                    {
                        g = new Group { clan = clan, kingdom = k };
                        g.match.kingdom = k.id;
                        g.match.cadet = cadet;
                        list.Add(g);
                    }
                    g.cities.Add(city);
                    g.match.cities.Add((Stamp(city), 1));
                }
            }
            return all;
        }

        static long Stamp(City pCity)
        {
            pCity.data.get(KeyCity, out long id, -1L);
            return id;
        }

        // 快速路径：多数月份各氏族无变动，跳过 BranchMatch 匹配与城市重计
        static bool Unchanged(Record pRecord, List<Group> pGroups)
        {
            int active = 0;
            foreach (Branch b in pRecord.list)
                if (b.Active) active++;
            if (active != (pGroups?.Count ?? 0)) return false;
            if (pGroups == null) return true;
            foreach (Group g in pGroups)
            {
                Branch b = Slot(pRecord, g.kingdom.id, g.match.cadet);
                if (b == null) return false;
                foreach (var (stamp, _) in g.match.cities)
                    if (stamp != b.id) return false;
                b.size = g.cities.Count;
            }
            return true;
        }

        static void SettleClan(Clan pClan, Record pRecord, List<Group> pGroups, List<Branch> pCreated)
        {
            pGroups.Sort((a, b) =>
            {
                int c = a.kingdom.id.CompareTo(b.kingdom.id);
                return c != 0 ? c : a.match.cadet.CompareTo(b.match.cadet);
            });
            foreach (Group g in pGroups)
                for (int i = 0; i < g.cities.Count; i++) g.match.cities[i] = (g.match.cities[i].stamp, Parliament.CitySeats(g.cities[i]));
            BranchMatch.Result r = BranchMatch.Run(pGroups.ConvertAll(g => g.match), Nodes(pRecord));
            var before = new List<Branch>(pRecord.list);
            for (int i = 0; i < pGroups.Count; i++)
            {
                Group g = pGroups[i];
                Branch b;
                if (r.node[i] >= 0)
                {
                    b = before[r.node[i]];
                    b.kingdom = g.kingdom.id;
                    b.cadet = g.match.cadet;
                }
                else
                {
                    Branch source = r.source[i] >= 0 ? before[r.source[i]] : Main(pRecord, pClan, g);
                    b = Create(pRecord, pClan, g.kingdom, g.match.cadet, source);
                    pCreated.Add(b);
                }
                b.dormant = -1;
                b.into = -1;
                b.size = g.cities.Count;
                g.branch = b;
            }
            int year = Date.getCurrentYear();
            for (int j = 0; j < before.Count; j++)
            {
                Branch b = before[j];
                if (Array.IndexOf(r.node, j) >= 0) continue;
                if (b.Active)
                {
                    b.dormant = year;
                    b.into = -1;
                }
                // 已休眠支系仍需更新 into，覆盖亡国后城市空窗再被同族接管的情形
                if (r.into[j] >= 0) b.into = pGroups[r.into[j]].branch.id;
            }
            foreach (Group g in pGroups)
                for (int i = 0; i < g.cities.Count; i++)
                    if (g.match.cities[i].stamp != g.branch.id) g.cities[i].data.set(KeyCity, g.branch.id);
            if (pRecord.fresh) Legacy.Clear(pClan.data);
            pRecord.fresh = false;
            pRecord.dirty = true;
        }

        static List<BranchMatch.Node> Nodes(Record pRecord) => pRecord.list.ConvertAll(b =>
            new BranchMatch.Node { id = b.id, kingdom = b.kingdom, cadet = b.cadet, active = b.Active });

        static Branch Main(Record pRecord, Clan pClan, Group pGroup)
        {
            if (pRecord.list.Count == 0) return null;
            if (pGroup != null)
                foreach (var (stamp, _) in pGroup.match.cities)
                {
                    Branch old = Find(stamp);
                    Branch kin = old != null ? Kin(pRecord, old.kingdom) : null;
                    if (kin != null) return kin;
                }
            Actor chief = pClan.getChief();
            Branch lead = chief != null && chief.isAlive() && chief.kingdom != null ? Kin(pRecord, chief.kingdom.id) : null;
            if (lead != null) return lead;
            foreach (Branch b in pRecord.list)
                if (lead == null || b.size > lead.size) lead = b;
            return lead;
        }

        static Branch Kin(Record pRecord, long pKingdom)
        {
            Branch best = null;
            foreach (Branch b in pRecord.list)
            {
                if (b.kingdom != pKingdom) continue;
                if (best == null || (b.Active && !best.Active) || (b.Active == best.Active && best.cadet && !b.cadet)) best = b;
            }
            return best;
        }

        static Branch Create(Record pRecord, Clan pClan, Kingdom pKingdom, bool pCadet, Branch pSource)
        {
            int seq = -1;
            if (pRecord.fresh && !pRecord.list.Exists(b => b.Seq == (pCadet ? 1 : 0))) seq = pCadet ? 1 : 0;
            if (seq < 0) seq = pRecord.next++;
            var made = new Branch { id = pClan.id + ((long)seq << SeqShift), clan = pClan, kingdom = pKingdom.id, cadet = pCadet };
            if (pSource != null)
            {
                made.parent = pSource.id;
                made.voice = pSource.voice;
                made.x = pSource.x;
                made.y = pSource.y;
                made.voiceSince = pSource.voiceSince;
                made.gx = pSource.gx;
                made.gy = pSource.gy;
            }
            if (pRecord.fresh) Legacy.Adopt(made, pKingdom);
            pRecord.list.Add(made);
            pRecord.dirty = true;
            _byId[made.id] = made;
            return made;
        }

        static void Seed(List<Branch> pCreated)
        {
            if (pCreated.Count == 0) return;
            var fresh = new HashSet<Branch>(pCreated);
            var kingdoms = new HashSet<long>();
            foreach (Branch b in pCreated) kingdoms.Add(b.kingdom);
            var peers = new Dictionary<long, List<Branch>>();
            foreach (Branch b in _byId.Values)
            {
                if (!kingdoms.Contains(b.kingdom)) continue;
                if (!peers.TryGetValue(b.kingdom, out List<Branch> list)) peers[b.kingdom] = list = new List<Branch>();
                list.Add(b);
            }
            Branch Source(Branch b)
            {
                while (fresh.Contains(b) && Find(b.parent) is Branch p) b = p;
                return b;
            }
            void Copy(Branch pFrom, Branch pTo)
            {
                Branch from = Source(pFrom), to = Source(pTo);
                if (from == to || pFrom.memories.ContainsKey(pTo.id)) return;
                if (!from.memories.TryGetValue(to.id, out Relations.Memory m)) return;
                pFrom.memories[pTo.id] = m;
                Dirty(pFrom, true);
            }
            foreach (Branch b in pCreated)
                foreach (Branch o in peers[b.kingdom])
                {
                    if (o == b) continue;
                    Copy(b, o);
                    Copy(o, b);
                }
        }

        // 原版消亡氏族会被释放并清空 data，读取 clan.id 即抛空引用；须先于一切遍历 _byId 的步骤执行
        static void Prune()
        {
            List<long> dead = null;
            foreach (var pair in _records)
            {
                Clan clan = pair.Value.list.Count > 0 ? pair.Value.list[0].clan : null;
                if (clan == null || (ParliamentClan.Live(clan) && clan.data == pair.Value.data)) continue;
                (dead ??= new List<long>()).Add(pair.Key);
            }
            if (dead == null) return;
            foreach (long id in dead)
            {
                foreach (Branch b in _records[id].list) _byId.Remove(b.id);
                _records.Remove(id);
            }
        }

        static void Expire()
        {
            int year = Date.getCurrentYear();
            foreach (var pair in new List<KeyValuePair<long, Record>>(_records))
            {
                Record rec = pair.Value;
                Clan clan = rec.list.Count > 0 ? rec.list[0].clan : null;
                if (clan == null) continue;
                foreach (Branch b in new List<Branch>(rec.list))
                {
                    if (b.Active) continue;
                    Kingdom home = World.world.kingdoms.get(b.kingdom);
                    bool gone = home == null || home.data == null || !home.isAlive();
                    Branch into = Find(b.into);
                    if (into != null && (!into.Active || into == b)) into = null;
                    if (!(gone && into != null) && year - b.dormant < Grace) continue;
                    Actor voice = gone && b.voice >= 0 ? World.world.units.get(b.voice) : null;
                    Branch heir = !gone ? Kin(rec, b.kingdom) : voice != null && voice.isAlive() && voice.kingdom != null ? Kin(rec, voice.kingdom.id) : null;
                    if (heir == null || heir == b || !heir.Active) heir = null;
                    if (heir != null) Merge(rec, b, heir);
                    else if (!gone && Parliament.HasMember(clan, home))
                    {
                        b.dormant = year;
                        rec.dirty = true;
                        Blocs.Drop(home, b.id);
                    }
                    else if (into != null) Merge(rec, b, into);
                    else Remove(rec, b);
                }
            }
        }

        static void Merge(Record pRecord, Branch pGone, Branch pKeep)
        {
            float w = (float)Mathf.Max(1, pGone.size) / (Mathf.Max(1, pGone.size) + Mathf.Max(1, pKeep.size));
            if (pGone.voice >= 0 && pKeep.voice >= 0)
            {
                pKeep.x = Mathf.Lerp(pKeep.x, pGone.x, w);
                pKeep.y = Mathf.Lerp(pKeep.y, pGone.y, w);
            }
            pKeep.gx = Mathf.Lerp(pKeep.gx, pGone.gx, w);
            pKeep.gy = Mathf.Lerp(pKeep.gy, pGone.gy, w);
            foreach (var m in pGone.memories)
                if (m.Key != pKeep.id) Deepen(pKeep, m.Key, m.Value);
            pKeep.memories.Remove(pGone.id);
            foreach (Branch b in pRecord.list)
                if (b.parent == pGone.id) b.parent = b == pKeep ? pGone.parent : pKeep.id;
            Dirty(pKeep, true);
            Rename(pKeep.kingdom, pGone.id, pKeep.id);
            Remove(pRecord, pGone);
        }

        static void Remove(Record pRecord, Branch pBranch)
        {
            pRecord.list.Remove(pBranch);
            _byId.Remove(pBranch.id);
            pRecord.data.removeString(KeyMemories + pBranch.Seq);
            pRecord.dirty = true;
            // 支系列表清空后仍保留 next 序号，防止后续新建支系复用已分配 id
            if (pRecord.list.Count == 0) pRecord.data.set(KeyList, pRecord.next.ToString());
        }

        static void Deepen(Branch pBranch, long pTo, Relations.Memory pMemory)
        {
            pBranch.memories[pTo] = pBranch.memories.TryGetValue(pTo, out Relations.Memory own) ? Relations.Deeper(own, pMemory) : pMemory;
        }

        static void Rename(long pKingdom, long pOld, long pNew)
        {
            foreach (Branch b in _byId.Values)
            {
                if (b.kingdom != pKingdom || b.id == pNew || !b.memories.TryGetValue(pOld, out Relations.Memory m)) continue;
                b.memories.Remove(pOld);
                Deepen(b, pNew, m);
                Dirty(b, true);
            }
            RenameRefs(pKingdom, pOld, pNew);
        }

        static void RenameRefs(long pKingdom, long pOld, long pNew)
        {
            Kingdom k = World.world.kingdoms.get(pKingdom);
            if (k == null || k.data == null || !k.isAlive()) return;
            Blocs.Rename(k, pOld, pNew);
            Parliament.RenameProposer(k, pOld, pNew);
            Situations.RenameInitiator(k, pOld, pNew);
        }

        static void LoadAll()
        {
            if (_loaded) return;
            _loaded = true;
            foreach (Clan clan in World.world.clans)
                if (ParliamentClan.Live(clan)) Load(clan);
        }

        static Record Load(Clan pClan)
        {
            if (_records.TryGetValue(pClan.id, out Record rec) && rec.data == pClan.data) return rec;
            rec = new Record { data = pClan.data };
            rec.data.get(KeyList, out string raw, null);
            rec.fresh = string.IsNullOrEmpty(raw);
            if (!rec.fresh)
            {
                string[] parts = raw.Split('|');
                int.TryParse(parts[0], out rec.next);
                rec.next = Mathf.Max(FirstSeq, rec.next);
                for (int i = 1; i < parts.Length; i++)
                {
                    Branch b = Parse(parts[i], pClan);
                    if (b == null) continue;
                    rec.data.get(KeyMemories + b.Seq, out string memories, null);
                    Relations.Parse(memories, b.memories);
                    rec.list.Add(b);
                }
            }
            _records[pClan.id] = rec;
            foreach (Branch b in rec.list) _byId[b.id] = b;
            return rec;
        }

        static Branch Parse(string pRaw, Clan pClan)
        {
            string[] f = pRaw.Split(',');
            if (f.Length < 11) return Unreadable(pRaw, pClan);
            try
            {
                var b = new Branch
                {
                    id = long.Parse(f[0]), clan = pClan, kingdom = long.Parse(f[1]), cadet = f[2] == "1", parent = long.Parse(f[3]),
                    dormant = int.Parse(f[4]), into = long.Parse(f[5]), size = int.Parse(f[6]), voice = long.Parse(f[7]),
                    x = float.Parse(f[8], CultureInfo.InvariantCulture), y = float.Parse(f[9], CultureInfo.InvariantCulture),
                    voiceSince = int.Parse(f[10])
                };
                if (f.Length >= 13)
                {
                    b.gx = float.Parse(f[11], CultureInfo.InvariantCulture);
                    b.gy = float.Parse(f[12], CultureInfo.InvariantCulture);
                }
                return b;
            }
            catch (FormatException) { return Unreadable(pRaw, pClan); }
        }

        // 无法解析的支系不进入记录，该氏族下次写入存档时即永久丢失，须留下原文
        static Branch Unreadable(string pRaw, Clan pClan)
        {
            Debug.LogWarning($"[外交大修] 氏族 {pClan.data?.name}（{pClan.id}）的支系数据无法解析，已忽略：{pRaw}");
            return null;
        }

        static void Save(Clan pClan, Record pRecord)
        {
            var parts = new List<string> { pRecord.next.ToString() };
            foreach (Branch b in pRecord.list)
                parts.Add(string.Join(",", b.id, b.kingdom, b.cadet ? "1" : "0", b.parent, b.dormant, b.into, b.size, b.voice,
                    b.x.ToString("F4", CultureInfo.InvariantCulture), b.y.ToString("F4", CultureInfo.InvariantCulture), b.voiceSince)
                    + (b.gx != 0f || b.gy != 0f ? "," + b.gx.ToString("F4", CultureInfo.InvariantCulture) + "," + b.gy.ToString("F4", CultureInfo.InvariantCulture) : ""));
            pRecord.data.set(KeyList, string.Join("|", parts));
            pRecord.fresh = false;
            pRecord.dirty = false;
        }

        static void Dirty(Branch pBranch, bool pMemories)
        {
            if (!_records.TryGetValue(pBranch.clan.id, out Record rec) || !rec.list.Contains(pBranch)) return;
            rec.dirty = true;
            if (pMemories) SaveMemories(pBranch);
        }

        public static void SaveMemories(Branch pBranch)
        {
            if (!pBranch.Live) return;
            string raw = Relations.Write(pBranch.memories);
            if (raw.Length > 0) pBranch.clan.data.set(KeyMemories + pBranch.Seq, raw);
            else pBranch.clan.data.removeString(KeyMemories + pBranch.Seq);
        }

        // 含休眠支系
        public static List<Branch> Where(Predicate<Branch> pMatch)
        {
            LoadAll();
            var list = new List<Branch>();
            foreach (Branch b in _byId.Values)
                if (b.Live && pMatch(b)) list.Add(b);
            return list;
        }

        public static void SaveVoice(Branch pBranch)
        {
            Reforms.ForgetStances(pBranch.kingdom);
            if (pBranch.Live) Save(pBranch.clan, Load(pBranch.clan));
        }

        static class Legacy
        {
            public static void Adopt(Branch pBranch, Kingdom pKingdom)
            {
                ClanData data = pBranch.clan.data;
                string set = pBranch.cadet ? "vd_cadet" : "vd_chief";
                Actor chief = pBranch.clan.getChief();
                bool ruling = pBranch.clan == Parliament.RulingClan(pKingdom);
                string suffix = !pBranch.cadet && !ruling && chief != null && chief.isAlive() && chief.kingdom != pKingdom ? "_" + pKingdom.id : "";
                bool first = pBranch.Seq == (pBranch.cadet ? 1 : 0);
                data.get(set + "_id" + suffix, out long voice, -1L);
                if (voice >= 0)
                {
                    pBranch.voice = voice;
                    data.get(set + "_x" + suffix, out pBranch.x, 0f);
                    data.get(set + "_y" + suffix, out pBranch.y, 0f);
                    data.get(set + "_since" + suffix, out pBranch.voiceSince, -1);
                }
                if (!first) return;
                string rel = pBranch.cadet ? "vd_rel_cadet" : "vd_rel";
                data.get(rel, out string raw, null);
                if (string.IsNullOrEmpty(raw)) return;
                Relations.Parse(raw, pBranch.memories);
                SaveMemories(pBranch);
            }

            public static void Clear(ClanData pData)
            {
                Remove(pData.custom_data_long, pData.removeLong);
                Remove(pData.custom_data_float, pData.removeFloat);
                Remove(pData.custom_data_int, pData.removeInt);
                pData.removeString("vd_rel");
                pData.removeString("vd_rel_cadet");
            }

            static void Remove<T>(CustomDataContainer<T> pContainer, Action<string> pRemove)
            {
                if (pContainer == null) return;
                foreach (string key in new List<string>(pContainer.dict.Keys))
                    if (key.StartsWith("vd_chief_") || key.StartsWith("vd_cadet_")) pRemove(key);
            }
        }

        internal static IEnumerable<Branch> All()
        {
            LoadAll();
            foreach (Branch b in _byId.Values)
                if (ParliamentClan.Live(b.clan)) yield return b;
        }

        internal static List<string> Check(int pShuffles, System.Random pRandom)
        {
            LoadAll();
            var bad = new List<string>();
            foreach (var pair in Groups())
            {
                Clan clan = pair.Value[0].clan;
                Record rec = Load(clan);
                foreach (Group g in pair.Value)
                {
                    int slots = rec.list.FindAll(b => b.Active && b.kingdom == g.kingdom.id && b.cadet == g.match.cadet).Count;
                    if (slots != 1) bad.Add($"{clan.name} 在 {g.kingdom.data.name} 有 {slots} 个支系");
                    Branch own = Slot(rec, g.kingdom.id, g.match.cadet);
                    foreach (var (stamp, _) in g.match.cities)
                        if (own != null && stamp != own.id) bad.Add($"{clan.name} 在 {g.kingdom.data.name} 的城记着 {stamp}，应是 {own.id}");
                }
                List<BranchMatch.Node> nodes = Nodes(rec);
                List<BranchMatch.Group> match = pair.Value.ConvertAll(g => g.match);
                string expect = Outcome(match, nodes);
                for (int i = 0; i < pShuffles; i++)
                {
                    Shuffle(match, pRandom);
                    Shuffle(nodes, pRandom);
                    if (Outcome(match, nodes) != expect) { bad.Add($"{clan.name} 的对应结果随顺序变化"); break; }
                }
            }
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (k?.data == null || !k.isAlive()) continue;
                foreach (long id in Blocs.Keys(k))
                {
                    Branch b = Find(id);
                    if (b == null || b.kingdom != k.id) bad.Add($"{k.data.name} 的集团引用 {id}（{(b == null ? "不存在" : "在别国")}）");
                }
            }
            return bad;
        }

        internal static string Outcome(List<BranchMatch.Group> pGroups, List<BranchMatch.Node> pNodes)
        {
            BranchMatch.Result r = BranchMatch.Run(pGroups, pNodes);
            var lines = new List<string>();
            for (int i = 0; i < pGroups.Count; i++)
                lines.Add($"{pGroups[i].kingdom}/{pGroups[i].cadet}→{(r.node[i] >= 0 ? pNodes[r.node[i]].id : -1)}←{(r.source[i] >= 0 ? pNodes[r.source[i]].id : -1)}");
            for (int j = 0; j < pNodes.Count; j++)
                if (r.into[j] >= 0) lines.Add($"{pNodes[j].id}⇒{pGroups[r.into[j]].kingdom}/{pGroups[r.into[j]].cadet}");
            lines.Sort(StringComparer.Ordinal);
            return string.Join(" ", lines);
        }

        internal static void Shuffle<T>(List<T> pList, System.Random pRandom)
        {
            for (int i = pList.Count - 1; i > 0; i--)
            {
                int j = pRandom.Next(i + 1);
                (pList[i], pList[j]) = (pList[j], pList[i]);
            }
        }
    }
}
