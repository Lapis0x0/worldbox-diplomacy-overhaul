using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 支系：一个氏族在一个国家里的那一支（君主国的宗室单算一支），是政治上有记忆的主体。
    // 攒下的立场、占主导的人、恩怨都在支系上；国家、氏族、是不是宗室只是它此刻的处境，变了支系还是那个支系
    public class Branch
    {
        public long id;
        public Clan clan;
        // 所在国；支系的 id 只在这一国里被引用（集团、议案、局势、恩怨）
        public long kingdom;
        public bool cadet;
        // 从哪个支系分出来，-1 是没有
        public long parent = -1;
        // 从哪一年起没有城，-1 是现在有
        public int dormant = -1;
        // 休眠时城归了哪个支系，-1 是没有
        public long into = -1;
        // 有城时占的城数
        public int size;
        // 占主导的人、他带来的那部分意识形态（几代人攒下来的）、从哪一年起占主导
        public long voice = -1;
        public float x, y;
        public int voiceSince = -1;
        // 恩怨：对方支系 id → 恩情、积怨和记下的年份
        public readonly Dictionary<long, Relations.Memory> memories = new Dictionary<long, Relations.Memory>();

        public bool Active => dormant < 0;
        internal int Seq => (int)(id >> Branches.SeqShift);
    }

    // 支系的认定：把每个氏族眼下的各股势力和已有的支系对应起来（BranchMatch），国家分裂、合并、城市易手，
    // 宗室成形、归并，都是对应的结果。每月对一遍，议会里出现没认过的势力时当场对一遍
    public static class Branches
    {
        // clan.data：「下一个序号|支系|支系…」；每个支系的恩怨单独一个键
        const string KeyList = "vd_branches", KeyMemories = "vd_rel_";
        // city.data：这座城上次归哪个支系
        const string KeyCity = "vd_branch";
        // 支系 id = 诞生的氏族 id + 序号 << 40。旧存档里王室和地方家族用氏族 id、宗室加 1 << 40，正好是序号 0 和 1
        internal const int SeqShift = 40;
        const int FirstSeq = 2;
        // 没了城的支系留这么多年：城主空缺、王位空悬、拉锯的城、近畿和边远来回变，都不至于断了记忆
        internal const int Grace = 10;

        class Record
        {
            public ClanData data;
            public int next = FirstSeq;
            // 没有存过支系：序号 0、1 留给第一个支系和第一个宗室，接上旧存档的数据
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

        static readonly Dictionary<long, Record> _records = new Dictionary<long, Record>();
        static readonly Dictionary<long, Branch> _byId = new Dictionary<long, Branch>();
        static bool _loaded, _settling;

        public static void ResetSession()
        {
            _records.Clear();
            _byId.Clear();
            _loaded = false;
        }

        // ---------- 查 ----------

        public static Branch Find(long pId)
        {
            if (pId < 0) return null;
            if (!_loaded) LoadAll();
            return _byId.TryGetValue(pId, out Branch b) && ParliamentClan.Live(b.clan) ? b : null;
        }

        // 一个氏族在一个国家里有城的那一支；没认过的当场认一遍。出错或停用时是空，势力照样有议席，只是没有记忆
        public static Branch Of(Clan pClan, Kingdom pKingdom, bool pCadet)
        {
            Branch b = Slot(Load(pClan), pKingdom.id, pCadet);
            if (b != null || _settling || !Safety.On(Sys.Parliament)) return b;
            Settle(false);
            return Slot(Load(pClan), pKingdom.id, pCadet);
        }

        // 没有议席的氏族在一个国家里的那一支；没有就立一个没有城的
        public static Branch Ensure(Clan pClan, Kingdom pKingdom)
        {
            LoadAll();
            Record rec = Load(pClan);
            Branch found = Slot(rec, pKingdom.id, false);
            if (found != null) return found;
            foreach (Branch b in rec.list)
                if (b.kingdom == pKingdom.id && !b.cadet) return b;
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

        // ---------- 认定 ----------

        // pFull：每月那一遍，顺带合并、清理休眠到期的支系。议会里临时认的不做，免得调用的人手里的支系被并掉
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
            // 旧存档里同族在各国共用一个 id：集团、议案、局势里记着的换成本国这一支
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

        // 绝大多数氏族每个月都没有变化：各股势力都有支系、城都记着它、没有多出来的支系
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
            // 新支系的编号按国家、王室在前定
            pGroups.Sort((a, b) =>
            {
                int c = a.kingdom.id.CompareTo(b.kingdom.id);
                return c != 0 ? c : a.match.cadet.CompareTo(b.match.cadet);
            });
            // 重叠按议席算，只有要对应的氏族才数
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
                // 已经休眠的也记：国亡以后城空着，过一阵才有同族的人接手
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

        // 城上看不出从哪个支系分出来：先看城原来所在国的同族支系（封到别家城里的王子），再看族长那一支，再看城最多的一支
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

        // 这一国的同族支系：有城的优先，再是王室、地方家族，宗室在后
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
            }
            if (pRecord.fresh) Legacy.Adopt(made, pKingdom);
            pRecord.list.Add(made);
            pRecord.dirty = true;
            _byId[made.id] = made;
            return made;
        }

        // 新分出来的支系抄一份母支的恩怨，只抄同一国里的：对方也是刚分出来的，按它的母支查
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

        // ---------- 休眠到期 ----------

        static void Expire()
        {
            int year = Date.getCurrentYear();
            foreach (var pair in new List<KeyValuePair<long, Record>>(_records))
            {
                Record rec = pair.Value;
                Clan clan = rec.list.Count > 0 ? rec.list[0].clan : null;
                if (clan == null) continue;
                // 氏族灭了：原版会释放它
                if (!ParliamentClan.Live(clan) || clan.data != rec.data)
                {
                    foreach (Branch b in rec.list) _byId.Remove(b.id);
                    _records.Remove(pair.Key);
                    continue;
                }
                foreach (Branch b in new List<Branch>(rec.list))
                {
                    if (b.Active) continue;
                    Kingdom home = World.world.kingdoms.get(b.kingdom);
                    bool gone = home == null || home.data == null || !home.isAlive();
                    Branch into = Find(b.into);
                    if (into != null && (!into.Active || into == b)) into = null;
                    // 国家没了、城都归了同族的另一支：不等期限
                    if (!(gone && into != null) && year - b.dormant < Grace) continue;
                    // 国家没了的，跟着占主导的人走
                    Actor voice = gone && b.voice >= 0 ? World.world.units.get(b.voice) : null;
                    Branch heir = !gone ? Kin(rec, b.kingdom) : voice != null && voice.isAlive() && voice.kingdom != null ? Kin(rec, voice.kingdom.id) : null;
                    if (heir == null || heir == b || !heir.Active) heir = null;
                    if (heir != null) Merge(rec, b, heir);
                    else if (!gone && Parliament.HasMember(clan, home))
                    {
                        // 族人还在，只是没有城：恩怨留着，集团不再留位子
                        b.dormant = year;
                        rec.dirty = true;
                        Blocs.Drop(home, b.id);
                    }
                    else if (into != null) Merge(rec, b, into);
                    else Remove(rec, b);
                }
            }
        }

        // pGone 并进 pKeep：立场按城数加权，恩怨按对象取较深的，本国里的引用改成 pKeep
        static void Merge(Record pRecord, Branch pGone, Branch pKeep)
        {
            if (pGone.voice >= 0 && pKeep.voice >= 0)
            {
                float w = (float)Mathf.Max(1, pGone.size) / (Mathf.Max(1, pGone.size) + Mathf.Max(1, pKeep.size));
                pKeep.x = Mathf.Lerp(pKeep.x, pGone.x, w);
                pKeep.y = Mathf.Lerp(pKeep.y, pGone.y, w);
            }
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
            // 最后一个支系也没了：只剩序号
            if (pRecord.list.Count == 0) pRecord.data.set(KeyList, pRecord.next.ToString());
        }

        static void Deepen(Branch pBranch, long pTo, Relations.Memory pMemory)
        {
            pBranch.memories[pTo] = pBranch.memories.TryGetValue(pTo, out Relations.Memory own) ? Relations.Deeper(own, pMemory) : pMemory;
        }

        // 一国里对 pOld 的引用都改成 pNew：集团、议案、局势、同国支系的恩怨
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

        // ---------- 存取 ----------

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
            if (f.Length < 11) return null;
            try
            {
                return new Branch
                {
                    id = long.Parse(f[0]), clan = pClan, kingdom = long.Parse(f[1]), cadet = f[2] == "1", parent = long.Parse(f[3]),
                    dormant = int.Parse(f[4]), into = long.Parse(f[5]), size = int.Parse(f[6]), voice = long.Parse(f[7]),
                    x = float.Parse(f[8], CultureInfo.InvariantCulture), y = float.Parse(f[9], CultureInfo.InvariantCulture),
                    voiceSince = int.Parse(f[10])
                };
            }
            catch (FormatException) { return null; }
        }

        static void Save(Clan pClan, Record pRecord)
        {
            var parts = new List<string> { pRecord.next.ToString() };
            foreach (Branch b in pRecord.list)
                parts.Add(string.Join(",", b.id, b.kingdom, b.cadet ? "1" : "0", b.parent, b.dormant, b.into, b.size, b.voice,
                    b.x.ToString("F4", CultureInfo.InvariantCulture), b.y.ToString("F4", CultureInfo.InvariantCulture), b.voiceSince));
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
            if (!ParliamentClan.Live(pBranch.clan)) return;
            string raw = Relations.Write(pBranch.memories);
            if (raw.Length > 0) pBranch.clan.data.set(KeyMemories + pBranch.Seq, raw);
            else pBranch.clan.data.removeString(KeyMemories + pBranch.Seq);
        }

        // 换了占主导的人之后记下
        public static void SaveVoice(Branch pBranch)
        {
            if (ParliamentClan.Live(pBranch.clan)) Save(pBranch.clan, Load(pBranch.clan));
        }

        // ---------- 旧存档 ----------

        // 支系之前，立场和恩怨直接记在氏族上：王室和地方家族一份、宗室一份，族长住在别国的那一支按国家另记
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

            // 各国的支系都接上以后，旧键不再用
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

        // ---------- 开发用 ----------

        internal static IEnumerable<Branch> All()
        {
            LoadAll();
            foreach (Branch b in _byId.Values)
                if (ParliamentClan.Live(b.clan)) yield return b;
        }

        // 自查：同一位置最多一支；每股势力都有支系、城都记着它；打乱输入对应结果不变；没有指向别国或不存在支系的引用。返回问题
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
