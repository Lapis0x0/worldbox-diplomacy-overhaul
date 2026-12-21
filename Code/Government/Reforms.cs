using System;
using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public enum ReformState
    {
        Locked,
        Open,
        Active,
        Done
    }

    // 改革：采纳度记在城市上，国家只记议程、已推行等级与基准覆盖率。规则见 docs/dev/reform.md
    public static partial class Reforms
    {
        const string KeyAgenda = "vd_rf_agenda";
        const string KeyAgendaYear = "vd_rf_agenda_year";
        const string KeyShort = "vd_rf_agenda_short";
        const string KeyResist = "vd_rf_resist";
        const string KeyCut = "vd_rf_cut";
        const string KeyOff = "vd_rf_off";
        const float Eps = 0.0001f;

        public const float Threshold = 0.5f;
        const float BaseRate = 0.25f;
        const float DecayRate = 0.1f;
        const float ShortDecay = 0.1f;
        const int ShortYears = 2, ShortGiveUp = 5;
        const float MinGain = 0.05f;
        const float FundShare = 0.2f;
        static readonly int[] FundFloor = { 60, 90, 120 };
        const float DecayCut = 0.2f;
        const int ResistLoyalty = -5, ResistCap = -30;
        public const int Cooldown = 20, FailCooldown = 10;
        const float StanceBoost = 0.2f, StanceStop = -0.3f;

        static readonly string[,] _cityKey = new string[DomainCount, 2];
        static readonly string[,] _levelKey = new string[DomainCount, 2];
        static readonly string[,] _coolKey = new string[DomainCount, 2];
        static readonly string[,,] _baseKey = new string[DomainCount, 2, 3];
        static readonly string[,,] _doneKey = new string[DomainCount, 2, 3];

        public static bool On => Settings.ParliamentEnabled && Safety.On(Sys.Reform);

        public static void Init()
        {
            Define();
            for (int d = 0; d < DomainCount; d++)
                for (int s = 0; s < 2; s++)
                {
                    _cityKey[d, s] = "vd_rf_" + d + s;
                    _levelKey[d, s] = "vd_rf_lv_" + d + s;
                    _coolKey[d, s] = "vd_rf_cool_" + d + s;
                    for (int l = 0; l < 3; l++)
                    {
                        _baseKey[d, s, l] = "vd_rf_base_" + d + s + (l + 1);
                        _doneKey[d, s, l] = "vd_rf_done_" + d + s + (l + 1);
                    }
                }
            InitEffects();
            InitPlot();
        }

        // ---- 城市 ----

        public static float Adoption(City pCity, int pDom, int pSide)
        {
            if (pCity?.data == null) return 0f;
            pCity.data.get(_cityKey[pDom, pSide], out float v, 0f);
            return v;
        }

        static void SetAdoption(City pCity, int pDom, int pSide, float pValue) =>
            pCity.data.set(_cityKey[pDom, pSide], Mathf.Clamp(pValue, 0f, 3f));

        // 第 pLv 级在该城的进度，0–1
        public static float CityProgress(City pCity, int pDom, int pSide, int pLv) =>
            Mathf.Clamp01(Adoption(pCity, pDom, pSide) - (pLv - 1));

        public static bool CityHas(City pCity, int pDom, int pSide, int pLv) =>
            Adoption(pCity, pDom, pSide) >= pLv - Eps;

        public static int Population(City pCity) => Mathf.Max(0, pCity.getPopulationPeople());

        // 不计王朝周期与局势修正的忠诚（同天命「城市归心」口径）
        public static int CoreLoyalty(City pCity) =>
            pCity.getCachedLoyalty() - Cycle.CityLoyalty(pCity) - Situations.Loyalty(pCity);

        // ---- 国家 ----

        public static float Coverage(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            float sum = 0f;
            int total = 0;
            foreach (City c in pKingdom.getCities())
            {
                int pop = Population(c);
                total += pop;
                sum += pop * CityProgress(c, pDom, pSide, pLv);
            }
            return total > 0 ? sum / total : 0f;
        }

        // 已推行等级：按年结与玩家操作刷新，供高频与并行线程读取
        public static int Level(Kingdom pKingdom, int pDom, int pSide)
        {
            if (pKingdom?.data == null) return 0;
            pKingdom.data.get(_levelKey[pDom, pSide], out int v, 0);
            return v;
        }

        public static bool Has(Kingdom pKingdom, int pDom, int pSide, int pLv) => On && Level(pKingdom, pDom, pSide) >= pLv && !Suspended(pKingdom);

        // 改革门槛同王朝周期：附庸与未成规模的国家不能立项，已有的改革保留进度与等级、效果全部暂停
        public static bool Eligible(Kingdom pKingdom) => Cycle.Established(pKingdom);

        // 暂停状态由 Refresh 写入 kingdom.data，供高频与并行线程读取
        public static bool Suspended(Kingdom pKingdom)
        {
            if (pKingdom?.data == null) return false;
            pKingdom.data.get(KeyOff, out bool v, false);
            return v;
        }

        // 城市级效果：该城已推满且所属国家未暂停
        static bool CityOn(City pCity, int pDom, int pSide, int pLv) => CityHas(pCity, pDom, pSide, pLv) && !Suspended(pCity.kingdom);

        public static int Agenda(Kingdom pKingdom)
        {
            if (pKingdom?.data == null) return -1;
            pKingdom.data.get(KeyAgenda, out int v, -1);
            return v;
        }

        public static int Code(int pDom, int pSide, int pLv) => pDom * 100 + pSide * 10 + pLv;
        public static void Decode(int pCode, out int pDom, out int pSide, out int pLv)
        {
            pDom = pCode / 100;
            pSide = pCode / 10 % 10;
            pLv = pCode % 10;
        }

        public static bool IsAgenda(Kingdom pKingdom, int pDom, int pSide, int pLv) => Agenda(pKingdom) == Code(pDom, pSide, pLv);

        public static int AgendaYear(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyAgendaYear, out int v, Date.getCurrentYear());
            return v;
        }

        public static ReformState State(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            if (IsAgenda(pKingdom, pDom, pSide, pLv)) return ReformState.Active;
            int level = Level(pKingdom, pDom, pSide);
            if (level >= pLv) return ReformState.Done;
            return level == pLv - 1 ? ReformState.Open : ReformState.Locked;
        }

        public static float Base(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            pKingdom.data.get(_baseKey[pDom, pSide, pLv - 1], out float v, 0f);
            return v;
        }

        // 已推行一级离失效的余量：基准时为 1，覆盖率降到 50% 为 0
        public static float Margin(Kingdom pKingdom, int pDom, int pSide, int pLv, float pCoverage)
        {
            float b = Base(pKingdom, pDom, pSide, pLv);
            if (b <= Threshold + Eps) return pCoverage >= Threshold ? 1f : 0f;
            return Mathf.Clamp01((pCoverage - Threshold) / (b - Threshold));
        }

        public static int CoolUntil(Kingdom pKingdom, int pDom, int pSide)
        {
            pKingdom.data.get(_coolKey[pDom, pSide], out int v, -1);
            return v;
        }

        // 倒退的一支：该城采纳度最低且大于 0 的一支，根基最浅的改革先被抛弃
        static bool RegressTarget(City pCity, out int pDom, out int pSide)
        {
            pDom = pSide = -1;
            float min = float.MaxValue;
            for (int d = 0; d < DomainCount; d++)
                for (int s = 0; s < 2; s++)
                {
                    float a = Adoption(pCity, d, s);
                    if (a > Eps && a < min - Eps)
                    {
                        min = a;
                        pDom = d;
                        pSide = s;
                    }
                }
            return pDom >= 0;
        }

        // 倒退中：城市忠诚为负且该支是这座城当年倒退的一支
        public static bool Regressing(City pCity, int pDom, int pSide) =>
            CoreLoyalty(pCity) < 0 && RegressTarget(pCity, out int d, out int s) && d == pDom && s == pSide;

        // 倒退总是先削该支已有的最高一级：只有采纳度落在 (lv − 1, lv] 的城才在这一级倒退
        public static bool RegressesAt(City pCity, int pDom, int pSide, int pLv)
        {
            float a = Adoption(pCity, pDom, pSide);
            return a > pLv - 1 + Eps && a <= pLv + Eps && Regressing(pCity, pDom, pSide);
        }

        public static bool Regressing(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            foreach (City c in pKingdom.getCities())
                if (RegressesAt(c, pDom, pSide, pLv)) return true;
            return false;
        }

        // ---- 立场 ----

        // 各城对集权方向的立场（−1 分权至 +1 集权）：城主所属势力的集权坐标；集团成员取集团按人口加权的平均
        public static Dictionary<City, float> Stances(Kingdom pKingdom, out Dictionary<City, string> pWho, Dictionary<City, ParliamentClan> pOwners = null)
        {
            var result = new Dictionary<City, float>();
            pWho = new Dictionary<City, string>();
            if (!Settings.ParliamentEnabled) return result;
            List<ParliamentClan> clans = Parliament.Clans(pKingdom);
            List<Bloc> blocs = Blocs.Of(pKingdom, clans);
            foreach (ParliamentClan pc in clans)
            {
                Bloc bloc = Blocs.Find(blocs, pc);
                float y = pc.y;
                string who = pc.clan?.data?.name ?? "";
                if (bloc != null)
                {
                    float sum = 0f, w = 0f;
                    foreach (ParliamentClan m in bloc.members)
                    {
                        int pop = 0;
                        foreach (City c in m.cities) pop += Population(c);
                        sum += m.y * pop;
                        w += pop;
                    }
                    if (w > 0f) y = sum / w;
                    who = Blocs.Name(bloc);
                }
                foreach (City c in pc.cities)
                {
                    result[c] = y;
                    pWho[c] = who;
                    if (pOwners != null) pOwners[c] = pc;
                }
            }
            return result;
        }

        public static float StanceToward(float pCentral, int pSide) => pSide == R ? pCentral : -pCentral;

        // 立场系数：赞成加速至多 ×1.2；反对线性减速，低于 −0.3 为 0（抵制）
        public static float StanceFactor(float pStance) =>
            pStance >= 0f ? 1f + StanceBoost * pStance : Mathf.Max(0f, 1f + pStance / -StanceStop);

        public static bool Resists(float pStance) => pStance <= StanceStop;

        // ---- 推进系数 ----

        public static float RulerFactor(Kingdom pKingdom)
        {
            Actor king = pKingdom.king;
            if (king == null || !king.isAlive()) return 0.6f;
            return Mathf.Clamp(1f + 0.03f * (king.stewardship + king.intelligence - Cycle.RulerMid), 0.6f, 1.4f);
        }

        public static float EfficiencyFactor(Kingdom pKingdom) => 0.4f + 0.012f * Efficiency.Value(pKingdom);

        public static float LoyaltyFactor(City pCity) => Mathf.Clamp01(CoreLoyalty(pCity) / 100f);

        // 单城每年进度（采纳度单位，1 = 一级）
        public static float Rate(Kingdom pKingdom, City pCity, int pSide, float pStance, float pRuler, float pEfficiency) =>
            BaseRate * pRuler * pEfficiency * LoyaltyFactor(pCity) * StanceFactor(StanceToward(pStance, pSide)) * SpeedFactor(pKingdom, pCity);

        // ---- 年结 ----

        public static void UpdateAll()
        {
            if (!On) return;
            foreach (Kingdom k in Clock.Settling())
            {
                if (k == null || !k.isAlive() || !k.isCiv() || k.countCities() == 0) continue;
                Update(k);
            }
        }

        internal static void Update(Kingdom pKingdom)
        {
            if (Eligible(pKingdom))
            {
                Regress(pKingdom);
                int agenda = Agenda(pKingdom);
                if (agenda >= 0) Advance(pKingdom, agenda);
            }
            else End(pKingdom, false);
            _clanStance.Remove(pKingdom.id);
            Refresh(pKingdom);
            RefreshDamage(pKingdom);
        }

        // 倒退：忠诚为负的城每年只退一支 0.1
        static void Regress(Kingdom pKingdom)
        {
            foreach (City c in pKingdom.getCities())
            {
                if (CoreLoyalty(c) >= 0 || !RegressTarget(c, out int d, out int s)) continue;
                SetAdoption(c, d, s, Adoption(c, d, s) - DecayRate);
            }
        }

        static void Advance(Kingdom pKingdom, int pAgenda)
        {
            Decode(pAgenda, out int dom, out int side, out int lv);
            if (!Fund(pKingdom, lv))
            {
                pKingdom.data.get(KeyShort, out int shortYears, 0);
                pKingdom.data.set(KeyShort, ++shortYears);
                if (shortYears >= ShortYears)
                    foreach (City c in pKingdom.getCities())
                    {
                        float a = Adoption(c, dom, side);
                        if (a > lv - 1 + Eps && a < lv - Eps) SetAdoption(c, dom, side, Mathf.Max(lv - 1, a - ShortDecay));
                    }
                // 长期断供即放弃议程
                if (shortYears >= ShortGiveUp) End(pKingdom, Coverage(pKingdom, dom, side, lv) < Threshold);
                return;
            }
            pKingdom.data.set(KeyShort, 0);

            Dictionary<City, float> stances = Stances(pKingdom, out _);
            float ruler = RulerFactor(pKingdom), eff = EfficiencyFactor(pKingdom);
            int total = 0;
            foreach (City c in pKingdom.getCities()) total += Population(c);
            float pace = 0f;
            int reach = 0;
            foreach (City c in Reachable(pKingdom, dom, side, lv, stances))
            {
                float stance = StanceOf(stances, c);
                reach += Population(c);
                if (Resists(StanceToward(stance, side)))
                {
                    c.data.get(KeyResist, out int years, 0);
                    c.data.set(KeyResist, years + 1);
                    continue;
                }
                float rate = Rate(pKingdom, c, side, stance, ruler, eff);
                if (rate <= Eps) continue;
                float before = Adoption(c, dom, side);
                float after = Mathf.Min(lv, before + rate);
                SetAdoption(c, dom, side, after);
                pace += Population(c) * rate;
                if (before < lv - Eps && after >= lv - Eps && total > 0) Completed(pKingdom, c, dom, side, lv, total);
            }
            float cov = Coverage(pKingdom, dom, side, lv);
            if (cov >= Threshold) Succeed(pKingdom, dom, side, lv, cov);
            // 推进范围（含抵制城）按人口加权的平均年进度不足 MinGain 即视为无从推进，议程结束；
            // 以推进范围而非全国人口为分母，大国起步时只推首都也不会被误判
            if (reach <= 0 || pace / reach < MinGain) End(pKingdom, cov < Threshold);
        }

        // 拨款：当年税收入账的 20%，不低于按级定额；国库不足则全国停推
        static int FundNeed(Kingdom pKingdom, int pLv) =>
            Mathf.Max(FundFloor[pLv - 1], Mathf.RoundToInt(Ledger.ThisYear(pKingdom, Ledger.Flow.Tax) * FundShare));

        static bool Fund(Kingdom pKingdom, int pLv)
        {
            int need = FundNeed(pKingdom, pLv);
            if (Treasury.Get(pKingdom) < need) return false;
            int paid = Treasury.Take(pKingdom, need);
            Ledger.Record(pKingdom, Ledger.Flow.Reform, paid);
            return true;
        }

        // 一座城推完一级，积弊按该城人口占比削减
        // 每城每级只削一次：倒退后重推、废除后重推都不再重复削减
        static void Completed(Kingdom pKingdom, City pCity, int pDom, int pSide, int pLv, int pTotal)
        {
            int bit = 1 << (pDom * 6 + pSide * 3 + pLv - 1);
            pCity.data.get(KeyCut, out int done, 0);
            if ((done & bit) != 0) return;
            pCity.data.set(KeyCut, done | bit);
            Cycle.ScaleDecay(pKingdom, 1f - DecayCut * Population(pCity) / pTotal);
        }

        // 推进范围：首都，以及与本级进度过半之城相邻的城；陆路已无可推进的城时，按距首都远近补入一座隔海的城
        static List<City> Reachable(Kingdom pKingdom, int pDom, int pSide, int pLv, Dictionary<City, float> pStances)
        {
            var list = new List<City>();
            City capital = pKingdom.capital;
            float half = pLv - 1 + 0.5f;
            var pending = new List<City>();
            bool front = false;
            foreach (City c in pKingdom.getCities())
            {
                float a = Adoption(c, pDom, pSide);
                if (a >= pLv - Eps) continue;
                bool near = c == capital || a > pLv - 1 + Eps;
                if (!near)
                    foreach (City n in c.neighbours_cities)
                        if (n != null && n.kingdom == pKingdom && Adoption(n, pDom, pSide) >= half) { near = true; break; }
                if (!near) { pending.Add(c); continue; }
                list.Add(c);
                if (!Resists(StanceToward(StanceOf(pStances, c), pSide)) && LoyaltyFactor(c) > 0f) front = true;
            }
            if (!front && pending.Count > 0 && capital != null)
            {
                City best = null;
                float bestD = float.MaxValue;
                foreach (City c in pending)
                {
                    float dist = Toolbox.DistTile(c.getTile(), capital.getTile());
                    if (dist < bestD) { bestD = dist; best = c; }
                }
                if (best != null) list.Add(best);
            }
            return list;
        }

        static float StanceOf(Dictionary<City, float> pStances, City pCity) => pStances.TryGetValue(pCity, out float v) ? v : 0f;

        static void Succeed(Kingdom pKingdom, int pDom, int pSide, int pLv, float pCoverage)
        {
            string done = _doneKey[pDom, pSide, pLv - 1];
            pKingdom.data.get(done, out bool logged, false);
            if (logged) return;
            pKingdom.data.set(done, true);
            pKingdom.data.set(_baseKey[pDom, pSide, pLv - 1], pCoverage);
            Log(WorldLogs.ReformDone, pKingdom, pDom, pSide, pLv);
        }

        static void End(Kingdom pKingdom, bool pFailed)
        {
            int agenda = Agenda(pKingdom);
            if (agenda < 0) return;
            Decode(agenda, out int dom, out int side, out int lv);
            pKingdom.data.set(KeyAgenda, -1);
            pKingdom.data.set(KeyShort, 0);
            foreach (City c in pKingdom.getCities()) c.data.set(KeyResist, 0);
            if (!pFailed) return;
            Log(WorldLogs.ReformFailed, pKingdom, dom, side, lv);
            // 未能推行后统治者暂不重提同一支，避免反复立项失败
            pKingdom.data.set(_coolKey[dom, side], Date.getCurrentYear() + FailCooldown);
        }

        // 刷新已推行等级与基准；失效的级清除基准与日志标记，第 3 级失效时新增档退回端档
        public static void Refresh(Kingdom pKingdom)
        {
            if (pKingdom?.data == null) return;
            bool off = !Eligible(pKingdom);
            bool changed = off != Suspended(pKingdom);
            if (off) pKingdom.data.set(KeyOff, true);
            else pKingdom.data.removeBool(KeyOff);
            for (int d = 0; d < DomainCount; d++)
                for (int s = 0; s < 2; s++)
                {
                    int level = 0;
                    for (int l = 1; l <= 3; l++)
                    {
                        float cov = Coverage(pKingdom, d, s, l);
                        string baseKey = _baseKey[d, s, l - 1];
                        if (cov >= Threshold && level == l - 1)
                        {
                            level = l;
                            pKingdom.data.get(baseKey, out float b, 0f);
                            if (cov > b) pKingdom.data.set(baseKey, cov);
                        }
                        else
                        {
                            pKingdom.data.removeFloat(baseKey);
                            pKingdom.data.removeBool(_doneKey[d, s, l - 1]);
                        }
                    }
                    if (level != Level(pKingdom, d, s))
                    {
                        pKingdom.data.set(_levelKey[d, s], level);
                        changed = true;
                    }
                    if (level < 3 || off) RevertTier(pKingdom, d, s);
                }
            if (changed) EffectsChanged(pKingdom);
        }

        static void Log(string pId, Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            City capital = pKingdom.capital;
            Vector2 at = capital != null ? capital.city_center : Vector2.zero;
            string name = LM.Get(Level(pDom, pSide, pLv).Name);
            if (pId == WorldLogs.ReformBegan)
            {
                Actor king = pKingdom.king;
                WorldLogs.Add(pId, at, king, new[] { king != null ? king.getName() : "", pKingdom.data.name, name }, new[] { pKingdom, pKingdom, pKingdom });
            }
            else WorldLogs.Add(pId, at, null, new[] { pKingdom.data.name, name }, new[] { pKingdom, pKingdom });
        }

        // ---- 议程与玩家操作 ----

        public static bool CanStart(Kingdom pKingdom, int pDom, int pSide, int pLv) =>
            On && Eligible(pKingdom) && pLv >= 1 && pLv <= 3 && State(pKingdom, pDom, pSide, pLv) == ReformState.Open;

        // 立为议程；另有议程时直接替换，旧议程各城进度保留
        public static void Start(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            if (!CanStart(pKingdom, pDom, pSide, pLv)) return;
            if (Agenda(pKingdom) >= 0) End(pKingdom, false);
            pKingdom.data.set(KeyAgenda, Code(pDom, pSide, pLv));
            pKingdom.data.set(KeyAgendaYear, Date.getCurrentYear());
            pKingdom.data.set(KeyShort, 0);
            Log(WorldLogs.ReformBegan, pKingdom, pDom, pSide, pLv);
        }

        // 颁行：全国各城该级立即推满（含抵制的城），按正常推完削减积弊
        public static void Enact(Kingdom pKingdom)
        {
            int agenda = Agenda(pKingdom);
            if (agenda < 0 || !Eligible(pKingdom)) return;
            Decode(agenda, out int dom, out int side, out int lv);
            int total = 0;
            foreach (City c in pKingdom.getCities()) total += Population(c);
            foreach (City c in pKingdom.getCities())
            {
                if (Adoption(c, dom, side) >= lv - Eps) continue;
                SetAdoption(c, dom, side, lv);
                if (total > 0) Completed(pKingdom, c, dom, side, lv, total);
            }
            Succeed(pKingdom, dom, side, lv, Coverage(pKingdom, dom, side, lv));
            End(pKingdom, false);
            Refresh(pKingdom);
        }

        // 中止：结束议程、停止拨款，进度保留；20 年内统治者不再对该支立项
        public static void Halt(Kingdom pKingdom)
        {
            int agenda = Agenda(pKingdom);
            if (agenda < 0) return;
            Decode(agenda, out int dom, out int side, out int lv);
            // 已推行成功的议程中止时不设冷却
            if (Coverage(pKingdom, dom, side, lv) < Threshold) pKingdom.data.set(_coolKey[dom, side], Date.getCurrentYear() + Cooldown);
            End(pKingdom, false);
        }

        // 大叛乱：议程中止，不记日志、不设冷却
        public static void Interrupt(Kingdom pKingdom)
        {
            if (On && pKingdom?.data != null) End(pKingdom, false);
        }

        public static bool CanAbolish(Kingdom pKingdom, int pDom, int pSide, int pLv) =>
            On && pLv >= 1 && Level(pKingdom, pDom, pSide) == pLv && !IsAgenda(pKingdom, pDom, pSide, pLv + 1);

        // 废除：全国各城该级清零，退回上一级
        public static void Abolish(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            if (!CanAbolish(pKingdom, pDom, pSide, pLv)) return;
            foreach (City c in pKingdom.getCities())
                if (Adoption(c, pDom, pSide) > pLv - 1) SetAdoption(c, pDom, pSide, pLv - 1);
            Refresh(pKingdom);
        }

        // 新增档失效：现行政策处于该档时退回端档
        static void RevertTier(Kingdom pKingdom, int pDom, int pSide)
        {
            ReformBranch br = Branches[pDom, pSide];
            Policy p = Policies.Get(br.policy);
            if (p == null || p.Raw(pKingdom) != br.tierOption) return;
            p.Set(pKingdom, pSide == L ? 0 : p.count - 1);
        }

        // ---- 抵制的忠诚惩罚 ----

        public static int ResistLoyaltyOf(City pCity)
        {
            // 计数随城带走：城易手或独立后，新国家没有议程时不再计惩罚
            if (!On || pCity?.data == null || pCity.kingdom == null || Agenda(pCity.kingdom) < 0) return 0;
            pCity.data.get(KeyResist, out int years, 0);
            return years > 0 ? Mathf.Max(ResistCap, ResistLoyalty * years) : 0;
        }
    }
}
