using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public enum Faction
    {
        Royalist,
        Aristocrats,
        Reformist,
        Republican
    }

    public class ParliamentClan
    {
        public Clan clan;
        public Branch branch;
        public int seats;
        public bool ruling;
        public bool cadet;
        public float weight = 1f;
        public readonly List<City> cities = new List<City>();
        public Actor voice;
        public float x, y;
        public Faction faction;
        public float coast, foreign, far, promoted;

        // 无支系时退化为高位临时键，仅用于当次议会内区分，不参与持久化
        public long Key => branch != null ? branch.id : (1L << 59) + clan.id * 2 + (cadet ? 1 : 0);
        // 原版氏族消亡后会释放并将 data 置空，使用前需校验存活状态
        public bool Gone => !Live(clan);
        public static bool Live(Clan pClan) => pClan != null && pClan.data != null && pClan.isAlive();
        public bool Local => !ruling;
    }

    public class Bill
    {
        public Policy policy;
        public int option;
        public bool player;
        public long proposer = -1;
    }

    public class VoteResult
    {
        public int yes, no;
        public readonly Dictionary<long, bool> votes = new Dictionary<long, bool>();
        public float[] gains;
        public bool[] own, final;
        public List<Bloc> blocs;
        public int Total => yes + no;
    }

    public static partial class Parliament
    {
        const string KeyNext = "vd_parl_next";
        const string KeyBillPolicy = "vd_bill_policy";
        const string KeyBillOption = "vd_bill_option";
        const string KeyBillPlayer = "vd_bill_player";
        const string KeyBillProposer = "vd_bill_proposer";
        const string KeyRejected = "vd_bill_rejected";
        const string KeyLockPrefix = "vd_policy_lock_";
        const int RejectedYears = 15;

        static int MinInterval => Tune.ParlMin.Int;
        static int MaxInterval => Mathf.Max(Tune.ParlMin.Int, Tune.ParlMax.Int);
        internal const float Inertia = 0.1f;

        static Vector2 Location(Kingdom pKingdom) => pKingdom.hasCapital() ? pKingdom.capital.last_city_center : Vector2.zero;

        public static void Init()
        {
            Tune.Dissent.changed = () => _modifiers.Clear();
            Core.Upsert(AssetManager.loyalty_library, new LoyaltyAsset
            {
                id = "loyalty_vd_dissent",
                translation_key = "loyalty_vd_dissent_content",
                translation_key_negative = "loyalty_vd_dissent",
                calc = Safety.Loyalty(Sys.Parliament, "政见忠诚", CityLoyalty)
            });
            Core.Upsert(AssetManager.loyalty_library, new LoyaltyAsset
            {
                id = "loyalty_vd_grievance",
                translation_key = "loyalty_vd_grievance",
                translation_key_negative = "loyalty_vd_grievance",
                calc = Safety.Loyalty(Sys.Parliament, "积怨忠诚", GrievanceLoyalty)
            });
        }

        public static int CitySeats(City pCity) => Mathf.RoundToInt(2f * Mathf.Sqrt(pCity.getPopulationPeople()));

        internal static void Holdings(Kingdom pKingdom, List<(City city, Clan clan, bool cadet)> pResult)
        {
            Actor king = pKingdom.hasKing() && pKingdom.king.isAlive() ? pKingdom.king : null;
            Clan rulingClan = RulingClan(pKingdom);
            bool monarchy = !Government.IsRepublic(pKingdom);
            City capital = pKingdom.hasCapital() ? pKingdom.capital : null;
            float farthest = 0f;
            if (capital != null && monarchy && rulingClan != null)
                foreach (City city in pKingdom.getCities()) farthest = Mathf.Max(farthest, Vector2.Distance(city.last_city_center, capital.last_city_center));
            foreach (City city in pKingdom.getCities())
            {
                Actor owner = city.isCapitalCity() && king != null ? king : city.leader;
                if (owner == null || !owner.isAlive() || !ParliamentClan.Live(owner.clan)) continue;
                pResult.Add((city, owner.clan, monarchy && owner.clan == rulingClan && Frontier(city, capital, farthest)));
            }
        }

        public static List<ParliamentClan> Clans(Kingdom pKingdom)
        {
            var map = new Dictionary<(long, bool), ParliamentClan>();
            Clan rulingClan = RulingClan(pKingdom);
            var holdings = new List<(City city, Clan clan, bool cadet)>();
            Holdings(pKingdom, holdings);
            foreach (var (city, clan, cadet) in holdings)
            {
                int seats = CitySeats(city);
                if (seats <= 0) continue;
                if (!map.TryGetValue((clan.id, cadet), out ParliamentClan pc))
                {
                    pc = new ParliamentClan { clan = clan, branch = Branches.Of(clan, pKingdom, cadet), cadet = cadet, ruling = clan == rulingClan && !cadet };
                    map[(clan.id, cadet)] = pc;
                }
                pc.seats += seats;
                pc.cities.Add(city);
            }
            var list = new List<ParliamentClan>(map.Values);
            Weigh(list);
            var context = new StanceContext(pKingdom, list);
            foreach (ParliamentClan pc in list) Situation(pKingdom, pc, context);
            context.Ages(list);
            foreach (ParliamentClan pc in list) Stance(pc, context);
            list.Sort((a, b) =>
            {
                int fa = FactionOrder(a.faction), fb = FactionOrder(b.faction);
                return fa != fb ? fa.CompareTo(fb) : b.seats.CompareTo(a.seats);
            });
            return list;
        }

        public static ParliamentClan Outsider(Kingdom pKingdom, Clan pClan, List<ParliamentClan> pClans)
        {
            if (!ParliamentClan.Live(pClan) || !HasMember(pClan, pKingdom)) return null;
            var pc = new ParliamentClan { clan = pClan, branch = Branches.Ensure(pClan, pKingdom), ruling = pClan == RulingClan(pKingdom) };
            var context = new StanceContext(pKingdom, pClans);
            context.Ages(pClans);
            Situation(pKingdom, pc, context);
            Stance(pc, context);
            return pc;
        }

        // 原版新建氏族的 units 列表延后一轮刷新，需额外检查族长
        internal static bool HasMember(Clan pClan, Kingdom pKingdom)
        {
            Actor chief = pClan.getChief();
            if (chief != null && chief.isAlive() && chief.kingdom == pKingdom) return true;
            foreach (Actor a in pClan.units)
                if (a != null && a.isAlive() && a.kingdom == pKingdom) return true;
            return false;
        }

        const float FrontierDistance = 0.5f;

        static bool Frontier(City pCity, City pCapital, float pFarthest)
        {
            if (pCapital == null || pCity == pCapital || pCapital.neighbours_cities_kingdom.Contains(pCity)) return false;
            return pFarthest > 0f && Vector2.Distance(pCity.last_city_center, pCapital.last_city_center) >= FrontierDistance * pFarthest;
        }

        const float MinWeight = 0.25f, MaxWeight = 3f;

        static void Weigh(List<ParliamentClan> pClans)
        {
            int seats = 0, n = 0;
            foreach (ParliamentClan pc in pClans)
            {
                if (!pc.Local) continue;
                seats += pc.seats;
                n++;
            }
            if (n == 0) return;
            float mean = (float)seats / n;
            foreach (ParliamentClan pc in pClans)
                pc.weight = pc.Local ? Mathf.Clamp(pc.seats / mean, MinWeight, MaxWeight) : 1f;
        }

        public static int FactionOrder(Faction pFaction)
        {
            switch (pFaction)
            {
                case Faction.Reformist: return 0;
                case Faction.Republican: return 1;
                case Faction.Aristocrats: return 2;
                default: return 3;
            }
        }

        public static int TotalSeats(List<ParliamentClan> pClans)
        {
            int total = 0;
            foreach (ParliamentClan pc in pClans) total += pc.seats;
            return total;
        }

        public static float Care(Actor pVoice)
        {
            if (pVoice == null || !pVoice.isAlive()) return 1f;
            float care = 1f;
            if (pVoice.hasTrait("greedy")) care += 1f;
            if (pVoice.hasTrait("content")) care -= 0.5f;
            return care;
        }

        public static float Salience(ParliamentClan pClan) => pClan.weight * Care(pClan.voice);

        public static float Ideal(Kingdom pKingdom, ParliamentClan pClan, Issue pIssue)
        {
            if (_memo != null && _memo.ideals.TryGetValue((pClan, pIssue), out float cached)) return cached;
            float stance = pIssue.axis == PolicyAxis.Radical ? pClan.x : pClan.y;
            float ideal = pIssue.load * stance + (pIssue.lean != null ? pIssue.lean(pKingdom, pClan) : 0f);
            if (_memo != null) _memo.ideals[(pClan, pIssue)] = ideal;
            return ideal;
        }

        // 起草阶段政策状态不变，缓存理想位置、当前政策、新增档是否开放与各势力对现行政策的不满，
        // 动荡风险评估换算某项政策时只重算该项
        class DraftMemo
        {
            public readonly Dictionary<(ParliamentClan, Issue), float> ideals = new Dictionary<(ParliamentClan, Issue), float>();
            public readonly Dictionary<(Kingdom, Policy), bool> shown = new Dictionary<(Kingdom, Policy), bool>();
            public readonly Dictionary<(Kingdom, Policy), int> current = new Dictionary<(Kingdom, Policy), int>();
            public readonly Dictionary<(Kingdom, Policy), int> open = new Dictionary<(Kingdom, Policy), int>();
            // 下标与 Policies.All 一致
            public readonly Dictionary<ParliamentClan, Regret[]> regrets = new Dictionary<ParliamentClan, Regret[]>();
        }

        static DraftMemo _memo;

        // 一项政策现行档位与该势力最中意档位的差距
        struct Regret
        {
            public bool counted, crown;
            public float value;
        }

        static bool Shown(Kingdom pKingdom, Policy pPolicy)
        {
            if (_memo == null) return pPolicy.shown(pKingdom);
            if (!_memo.shown.TryGetValue((pKingdom, pPolicy), out bool shown))
            {
                shown = pPolicy.shown(pKingdom);
                _memo.shown[(pKingdom, pPolicy)] = shown;
            }
            return shown;
        }

        static int Current(Kingdom pKingdom, Policy pPolicy)
        {
            if (_memo == null) return pPolicy.Raw(pKingdom);
            if (!_memo.current.TryGetValue((pKingdom, pPolicy), out int current))
            {
                current = pPolicy.Raw(pKingdom);
                _memo.current[(pKingdom, pPolicy)] = current;
            }
            return current;
        }

        // 可选档位，按位表示
        static int OpenMask(Kingdom pKingdom, Policy pPolicy)
        {
            int mask;
            if (_memo != null && _memo.open.TryGetValue((pKingdom, pPolicy), out mask)) return mask;
            mask = 0;
            for (int o = 0; o < pPolicy.Span; o++)
                if (o < pPolicy.count || pPolicy.OptionOpen(pKingdom, o)) mask |= 1 << o;
            if (_memo != null) _memo.open[(pKingdom, pPolicy)] = mask;
            return mask;
        }

        public static float Gain(Kingdom pKingdom, List<ParliamentClan> pClans, ParliamentClan pClan, Policy pPolicy, int pFrom, int pTo,
            RiskMemo pRisks = null)
        {
            float gain = StanceGain(pKingdom, pClan, pPolicy, pFrom, pTo);
            if (pClan.ruling) gain -= pRisks != null ? pRisks.Get(pKingdom, pClans, pPolicy, pTo) : UnrestRisk(pKingdom, pClans, pPolicy, pTo);
            return gain;
        }

        public static float StanceGain(Kingdom pKingdom, ParliamentClan pClan, Issue pIssue, int pFrom, int pTo)
        {
            float ideal = Ideal(pKingdom, pClan, pIssue);
            return Mathf.Abs(pIssue.Center(pFrom) - ideal) - Mathf.Abs(pIssue.Center(pTo) - ideal);
        }

        public static float Favor(ParliamentClan pClan, ParliamentClan pProposer) =>
            pProposer != null && pProposer != pClan ? Relations.VoteWeight * Relations.Value(pClan, pProposer) / 100f : 0f;

        public class RiskMemo
        {
            readonly Dictionary<(Policy, int), float> _risks = new Dictionary<(Policy, int), float>();

            public float Get(Kingdom pKingdom, List<ParliamentClan> pClans, Policy pPolicy, int pOption)
            {
                if (!_risks.TryGetValue((pPolicy, pOption), out float risk))
                {
                    risk = UnrestRisk(pKingdom, pClans, pPolicy, pOption);
                    _risks[(pPolicy, pOption)] = risk;
                }
                return risk;
            }
        }

        public static VoteResult Vote(Kingdom pKingdom, Bill pBill, List<ParliamentClan> pClans, RiskMemo pRisks = null)
        {
            var result = new VoteResult { gains = new float[pClans.Count], blocs = Blocs.Of(pKingdom, pClans) };
            int current = pBill.policy.Raw(pKingdom);
            ParliamentClan proposer = Proposer(pClans, pBill);
            var scores = new float[pClans.Count];
            for (int i = 0; i < pClans.Count; i++)
            {
                ParliamentClan pc = pClans[i];
                float gain = Gain(pKingdom, pClans, pc, pBill.policy, current, pBill.option, pRisks);
                result.gains[i] = gain;
                scores[i] = gain + Favor(pc, proposer);
            }
            Strife.Oppose(Strife.Opposed(pKingdom, result.blocs, pClans, proposer), scores);
            result.own = Blocs.Decide(pClans, new List<Bloc>(), scores, proposer, Inertia);
            result.final = Blocs.Decide(pClans, result.blocs, scores, proposer, Inertia);
            for (int i = 0; i < pClans.Count; i++)
            {
                ParliamentClan pc = pClans[i];
                result.votes[pc.Key] = result.final[i];
                if (result.final[i]) result.yes += pc.seats;
                else result.no += pc.seats;
            }
            return result;
        }

        public static ParliamentClan Proposer(List<ParliamentClan> pClans, Bill pBill) =>
            pBill.player || pBill.proposer < 0 ? null : pClans.Find(c => c.Key == pBill.proposer);

        const int SafeLoyalty = 50;
        const float UnrestWeight = 15f;

        internal static float UnrestRisk(Kingdom pKingdom, List<ParliamentClan> pClans, Policy pPolicy, int pOption)
        {
            int total = TotalSeats(pClans);
            if (total <= 0) return 0f;
            float before = 0f, risk = 0f;
            foreach (ParliamentClan pc in pClans)
            {
                if (!pc.Local) continue;
                var after = Loyalty(pKingdom, pc, pPolicy, pOption);
                foreach (City c in pc.cities)
                {
                    if (c.isCapitalCity()) continue;
                    var now = CityModifiers(c);
                    int loyalty = c.getCachedLoyalty();
                    int seats = CitySeats(c);
                    before += Mathf.Max(0, SafeLoyalty - loyalty) * seats;
                    risk += Mathf.Max(0, SafeLoyalty - (loyalty - now.dissent - now.grievance + after.dissent + after.grievance)) * seats;
                }
            }
            return UnrestWeight * (risk - before) / 100f / total;
        }

        public static bool Passes(Kingdom pKingdom, Bill pBill, VoteResult pResult) =>
            pResult.Total > 0 && pResult.yes > pResult.Total * Threshold(pKingdom, pBill.policy);

        public static float Threshold(Kingdom pKingdom, Policy pPolicy) => pPolicy.threshold + Situations.ThresholdShift(pKingdom);

        public static Bill GetBill(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyBillPolicy, out string id, null);
            Policy policy = id != null ? Policies.Get(id) : null;
            if (policy == null) return null;
            pKingdom.data.get(KeyBillOption, out int option, -1);
            pKingdom.data.get(KeyBillPlayer, out bool player, false);
            pKingdom.data.get(KeyBillProposer, out long proposer, -1L);
            var bill = new Bill { policy = policy, option = option, player = player, proposer = proposer };
            return Valid(pKingdom, bill) ? bill : null;
        }

        static bool Valid(Kingdom pKingdom, Bill pBill) =>
            pBill.policy.OptionOpen(pKingdom, pBill.option) && pBill.policy.CanPropose(pKingdom)
            && pBill.policy.Raw(pKingdom) != pBill.option && (pBill.player || !Locked(pKingdom, pBill.policy));

        public static bool Locked(Kingdom pKingdom, Policy pPolicy)
        {
            pKingdom.data.get(KeyLockPrefix + pPolicy.id, out bool locked, false);
            return locked;
        }

        public static void SetLocked(Kingdom pKingdom, Policy pPolicy, bool pLocked)
        {
            if (!pLocked)
            {
                pKingdom.data.removeBool(KeyLockPrefix + pPolicy.id);
                return;
            }
            if (Locked(pKingdom, pPolicy)) return;
            pKingdom.data.set(KeyLockPrefix + pPolicy.id, true);
            WorldLogs.Add(WorldLogs.Charter, Location(pKingdom), pKingdom.king,
                new[] { pKingdom.data.name, LM.Get(pPolicy.OptionName(pKingdom, pPolicy.Raw(pKingdom))) }, new[] { pKingdom, pKingdom },
                Settings.PolicyLogEnabled);
        }

        internal static void RenameProposer(Kingdom pKingdom, long pOld, long pNew)
        {
            pKingdom.data.get(KeyBillProposer, out long proposer, -1L);
            if (proposer == pOld) pKingdom.data.set(KeyBillProposer, pNew);
        }

        public static void SetBill(Kingdom pKingdom, Bill pBill)
        {
            if (pBill == null)
            {
                ClearBill(pKingdom);
                return;
            }
            pKingdom.data.set(KeyBillPolicy, pBill.policy.id);
            pKingdom.data.set(KeyBillOption, pBill.option);
            if (pBill.player) pKingdom.data.set(KeyBillPlayer, true);
            else pKingdom.data.removeBool(KeyBillPlayer);
            if (pBill.proposer >= 0) pKingdom.data.set(KeyBillProposer, pBill.proposer);
            else pKingdom.data.removeLong(KeyBillProposer);
        }

        public static void ClearBill(Kingdom pKingdom)
        {
            pKingdom.data.removeString(KeyBillPolicy);
            pKingdom.data.removeInt(KeyBillOption);
            pKingdom.data.removeBool(KeyBillPlayer);
            pKingdom.data.removeLong(KeyBillProposer);
        }

        public static int NextSession(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyNext, out int next, -1);
            return next;
        }

        public static (float politics, float crown) Discontent(Kingdom pKingdom, ParliamentClan pClan, Policy pChanged = null, int pOption = -1)
        {
            float politics = 0f, crown = 0f;
            Regret[] known = null;
            if (_memo != null && !_memo.regrets.TryGetValue(pClan, out known))
            {
                known = new Regret[Policies.All.Count];
                for (int i = 0; i < known.Length; i++) known[i] = RegretOf(pKingdom, pClan, Policies.All[i], -1);
                _memo.regrets[pClan] = known;
            }
            for (int i = 0; i < Policies.All.Count; i++)
            {
                Policy p = Policies.All[i];
                Regret r = p == pChanged ? RegretOf(pKingdom, pClan, p, pOption) : known != null ? known[i] : RegretOf(pKingdom, pClan, p, -1);
                if (!r.counted) continue;
                if (r.crown) crown += r.value;
                else politics += r.value;
            }
            float salience = Salience(pClan);
            return (politics * salience, crown * salience);
        }

        // pOption 为 −1 时按现行档位计算
        static Regret RegretOf(Kingdom pKingdom, ParliamentClan pClan, Policy pPolicy, int pOption)
        {
            if (!pPolicy.active || !Shown(pKingdom, pPolicy)) return default;
            float ideal = Ideal(pKingdom, pClan, pPolicy);
            int current = pOption >= 0 ? pOption : Current(pKingdom, pPolicy);
            int open = OpenMask(pKingdom, pPolicy);
            float best = float.MaxValue;
            int bestOption = current;
            for (int o = 0; o < pPolicy.Span; o++)
            {
                if (o != current && (open & 1 << o) == 0) continue;
                float d = Mathf.Abs(pPolicy.Center(o) - ideal);
                if (d < best) { best = d; bestOption = o; }
            }
            return new Regret
            {
                counted = true,
                crown = pPolicy.crown && pPolicy.Center(current) > pPolicy.Center(bestOption),
                value = Mathf.Abs(pPolicy.Center(current) - ideal) - best
            };
        }

        const float ContentDiscontent = 0.15f;
        const int ContentLoyalty = 10;
        const float DissentPerUnit = 12f;
        const int WorstLoyalty = -100;
        internal static float GrievancePerUnit = 60f;

        public static (int dissent, int grievance) Loyalty(Kingdom pKingdom, ParliamentClan pClan, Policy pChanged = null, int pOption = -1)
        {
            if (!pClan.Local || !Tune.Dissent.On) return (0, 0);
            var (politics, crown) = Discontent(pKingdom, pClan, pChanged, pOption);
            int dissent = politics <= ContentDiscontent ? ContentLoyalty : Mathf.Max(WorstLoyalty, -Mathf.RoundToInt(DissentPerUnit * (politics - ContentDiscontent)));
            int grievance = Mathf.Max(WorstLoyalty, -Mathf.RoundToInt(GrievancePerUnit * crown));
            return (dissent, grievance);
        }

        static readonly Dictionary<long, (int year, Dictionary<long, (int dissent, int grievance)> cities)> _modifiers =
            new Dictionary<long, (int, Dictionary<long, (int, int)>)>();

        // 缓存以实体 id 与年份为键，切换世界或读档时必须清空以防跨存档键碰撞
        public static void ResetSession()
        {
            _modifiers.Clear();
            _foreign.Clear();
        }

        public static int CityLoyalty(City pCity)
        {
            int v = CityModifiers(pCity).dissent;
            return v < 0 ? Mathf.RoundToInt(v * Reforms.DissentFactor(pCity.kingdom)) : v;
        }

        // 改革等级变化后忠诚修正需重算
        public static void Forget(Kingdom pKingdom) => _modifiers.Remove(pKingdom.id);

        static int GrievanceLoyalty(City pCity) => CityModifiers(pCity).grievance;

        static (int dissent, int grievance) CityModifiers(City pCity)
        {
            Kingdom k = pCity.kingdom;
            if (k == null || !k.isCiv() || pCity.isCapitalCity() || !Settings.ParliamentEnabled) return (0, 0);
            int year = Date.getCurrentYear();
            if (!_modifiers.TryGetValue(k.id, out var entry) || entry.year != year)
            {
                // 先写入空表占位，防止后续忠诚计算回查 CityModifiers 引发重入
                entry = (year, new Dictionary<long, (int, int)>());
                _modifiers[k.id] = entry;
                foreach (ParliamentClan pc in Clans(k))
                {
                    if (!pc.Local) continue;
                    var value = Loyalty(k, pc);
                    foreach (City c in pc.cities) entry.cities[c.id] = value;
                }
            }
            return entry.cities.TryGetValue(pCity.id, out var result) ? result : (0, 0);
        }

        public static void Enact(Kingdom pKingdom, Bill pBill)
        {
            pBill.policy.Set(pKingdom, pBill.option);
            SetLocked(pKingdom, pBill.policy, false);
            ClearBill(pKingdom);
            _modifiers.Remove(pKingdom.id);
            WorldLogs.Add(WorldLogs.PolicyEnacted, Location(pKingdom), pKingdom.king,
                new[] { pKingdom.data.name, LM.Get(pBill.policy.OptionName(pKingdom, pBill.option)) }, new[] { pKingdom, pKingdom },
                Settings.PolicyLogEnabled);
        }

        public static bool VoteNow(Kingdom pKingdom, Bill pBill)
        {
            bool passed = Decide(pKingdom, pBill, Clans(pKingdom));
            ClearBill(pKingdom);
            return passed;
        }

        internal static int DevBills, DevPassed;

        static bool Decide(Kingdom pKingdom, Bill pBill, List<ParliamentClan> pClans)
        {
            VoteResult result = Vote(pKingdom, pBill, pClans);
            bool passed = Passes(pKingdom, pBill, result);
            ParliamentClan proposer = Proposer(pClans, pBill);
            Relations.AfterVote(pClans, proposer, result.gains, result, passed, Inertia);
            Blocs.AfterVote(pClans, result.blocs, proposer, result.gains, result.own, result.final, passed);
            if (passed) Enact(pKingdom, pBill);
            else Reject(pKingdom, pBill);
            if (!pBill.player)
            {
                DevBills++;
                if (passed) DevPassed++;
            }
            return passed;
        }

        public static void UpdateAll()
        {
            int year = Date.getCurrentYear();
            bool enabled = Settings.ParliamentEnabled;
            foreach (Kingdom k in Clock.Settling())
            {
                if (!k.isAlive() || !k.isCiv() || !k.hasCities()) continue;
                if (!enabled)
                {
                    Policies.RestoreTribute(k);
                    continue;
                }
                Policies.ConvertTribute(k);
                List<ParliamentClan> clans = Clans(k);
                RecordVoices(k, clans);
                if (Blocs.Any(k)) Blocs.Clean(k, clans);
                if (Dissolved(k))
                {
                    if (year < DissolvedYear(k) + DissolveYears)
                    {
                        Strife.YearlyRevolt(k, clans);
                        continue;
                    }
                    Reconvene(k, year);
                    continue;
                }
                int next = NextSession(k);
                if (next < 0 || next > year + MaxInterval)
                {
                    k.data.set(KeyNext, year + Randy.randomInt(1, MaxInterval + 1));
                    if (GetBill(k) == null) SetBill(k, Draft(k, clans));
                    continue;
                }
                if (year < next) continue;
                Session(k);
                k.data.set(KeyNext, year + Randy.randomInt(MinInterval, MaxInterval + 1));
            }
        }

        public static void OnToggle(bool pEnabled)
        {
            _modifiers.Clear();
            Policies.ShowTributeTraits(!pEnabled);
            if (World.world?.kingdoms == null) return;
            int year = Date.getCurrentYear();
            foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                if (pEnabled)
                {
                    Policies.ConvertTribute(k);
                    k.data.set(KeyNext, year + Randy.randomInt(1, MaxInterval + 1));
                }
                else Policies.RestoreTribute(k);
                foreach (Actor a in k.units) a.setStatsDirty();
            }
            ParliamentWindow.OnToggle(pEnabled);
            if (World.world.isAnyPowerSelected()) PowerButtonSelector.instance.unselectAll();
            ModTab.Build();
        }

        public static void Session(Kingdom pKingdom)
        {
            List<ParliamentClan> clans = Clans(pKingdom);
            Bill bill = GetBill(pKingdom) ?? Draft(pKingdom, clans);
            if (bill != null) Decide(pKingdom, bill, clans);
            ClearBill(pKingdom);
            SetBill(pKingdom, Draft(pKingdom, Clans(pKingdom)));
        }

        public const int DissolveYears = 30;
        const string KeyDissolved = "vd_parl_dissolved";

        public static bool Dissolved(Kingdom pKingdom) => pKingdom != null && DissolvedYear(pKingdom) >= 0;

        static int DissolvedYear(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyDissolved, out int year, -1);
            return year;
        }

        public static int ReconveneIn(Kingdom pKingdom) => Mathf.Max(0, DissolvedYear(pKingdom) + DissolveYears - Date.getCurrentYear());

        public static void Dissolve(Kingdom pKingdom)
        {
            pKingdom.data.set(KeyDissolved, Date.getCurrentYear());
            ClearBill(pKingdom);
        }

        static void Reconvene(Kingdom pKingdom, int pYear)
        {
            pKingdom.data.removeInt(KeyDissolved);
            Strife.Pacify(pKingdom);
            pKingdom.data.set(KeyNext, pYear + Randy.randomInt(1, MaxInterval + 1));
            WorldLogs.Add(WorldLogs.Reconvened, Regime.Location(pKingdom), null, new[] { pKingdom.data.name }, new[] { pKingdom }, false);
        }

        public static Clan RulingClan(Kingdom pKingdom) =>
            pKingdom.hasKing() && pKingdom.king.isAlive() && pKingdom.king.hasClan() ? pKingdom.king.clan : null;
    }
}
