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

    // 一城的表态：central 为集权坐标，toward 为对四个象限改革的赞成程度
    public class CityStance
    {
        public float central;
        public readonly float[] toward = new float[Reforms.QuadCount];
    }

    // 一国各城的表态；ruling 为掌权家族的表态，radical、central 为其自身坐标，掌权家族无城时为空
    public class RealmStances : Dictionary<City, CityStance>
    {
        public CityStance ruling;
        public float radical, central;
    }

    // 改革：推行进度记在城市上，生效与否以国家为单位。规则见 docs/dev/reform.md
    public static partial class Reforms
    {
        const string KeyAgenda = "vd_rf_agenda";
        const string KeyAgendaYear = "vd_rf_agenda_year";
        const string KeySponsor = "vd_rf_agenda_bloc";
        const string KeyShort = "vd_rf_agenda_short";
        const string KeyResist = "vd_rf_resist";
        const string KeyCut = "vd_rf_cut";
        const string KeyOff = "vd_rf_off";
        const float Eps = 0.0001f;

        public const float Majority = 0.5f;
        const int GiveUpYears = 5;
        static readonly int[] FundFloor = { 60, 90, 120 };
        const float DecayCut = 0.1f;
        const int ResistLoyalty = -5, ResistCap = -30;
        public const int Cooldown = 20, FailCooldown = 10;
        const float StanceStop = -0.2f;
        // 每推成一级改革，各势力对对角象限改革的赞成程度降低的数值
        const float Backlash = 0.1f;
        const float SubdueSlope = 0.2f, SubdueFrom = 0.5f, SubdueMax = 0.3f;
        const float StallPace = 0.1f;
        // 未在推行的改革每年消退的进度，一级 20 年退尽
        const float FadeRate = 0.05f;
        static readonly float[] LevelYears = { 0.8f, 1f, 1.4f };

        static readonly string[,] _cityKey = new string[DomainCount + 1, 2];
        static readonly string[,] _levelKey = new string[DomainCount + 1, 2];
        static readonly string[,] _coolKey = new string[DomainCount + 1, 2];
        static readonly string[,] _waneKey = new string[DomainCount + 1, 2];

        public static bool On => Settings.ParliamentEnabled && Tune.Reform.On && Safety.On(Sys.Reform);

        public static void Init()
        {
            Define();
            for (int d = 0; d <= Relief; d++)
                for (int s = 0; s < 2; s++)
                {
                    _cityKey[d, s] = "vd_rf_" + d + s;
                    _levelKey[d, s] = "vd_rf_lv_" + d + s;
                    _coolKey[d, s] = "vd_rf_cool_" + d + s;
                    _waneKey[d, s] = "vd_rf_wane_" + d + s;
                }
            InitEffects();
            InitPlot();
            Tune.Reform.changed = OnToggle;
        }

        // 关闭期间议程、进度与等级原样保留；重新开启时补一次刷新，使暂停状态与等级同步至当前国情
        static void OnToggle()
        {
            if (World.world?.kingdoms != null)
                foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
                {
                    if (!k.isAlive() || !k.isCiv()) continue;
                    if (On) Refresh(k);
                    EffectsChanged(k);
                }
            ParliamentWindow.Shell?.Refresh();
        }

        // ---- 城市进度 ----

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

        // 推行进度：全国各城该级进度按人口加权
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

        static bool AllHave(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            if (pKingdom.countCities() == 0) return false;
            foreach (City c in pKingdom.getCities())
                if (!CityHas(c, pDom, pSide, pLv)) return false;
            return true;
        }

        // ---- 国家状态 ----

        // 已推行等级：全国推满时升级，只因废弛与废除降级；供高频与并行线程读取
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
            int level = Level(pKingdom, pDom, pSide);
            if (level >= pLv) return ReformState.Done;
            if (IsAgenda(pKingdom, pDom, pSide, pLv)) return ReformState.Active;
            return level == pLv - 1 ? ReformState.Open : ReformState.Locked;
        }

        public static int CoolUntil(Kingdom pKingdom, int pDom, int pSide)
        {
            pKingdom.data.get(_coolKey[pDom, pSide], out int v, -1);
            return v;
        }

        // ---- 立场与反对 ----

        // 各城城主所属势力的表态，沿用议会算法：立场在象限方向上的投影加上对掌权家族的好感，
        // 减去对角象限已推行改革的受益者造成的抵触，集团按议席加权一致行动
        public static RealmStances Stances(Kingdom pKingdom, out Dictionary<City, string> pWho, Dictionary<City, ParliamentClan> pOwners = null)
        {
            var result = new RealmStances();
            pWho = new Dictionary<City, string>();
            if (!Settings.ParliamentEnabled) return result;
            List<ParliamentClan> clans = Parliament.Clans(pKingdom);
            List<Bloc> blocs = Blocs.Of(pKingdom, clans);
            ParliamentClan ruling = clans.Find(c => c.ruling);
            var scores = new float[clans.Count];
            var views = new CityStance[clans.Count];
            for (int i = 0; i < clans.Count; i++)
            {
                scores[i] = clans[i].y;
                views[i] = new CityStance();
            }
            // 不传提案方：掌权家族所在集团若一律支持，前朝留下的反向改革便不会废弛
            float[] merged = Blocs.Merged(clans, blocs, scores, null);
            for (int i = 0; i < clans.Count; i++) views[i].central = merged[i];
            for (int q = 0; q < QuadCount; q++)
            {
                float backlash = Backlash * QuadLevels(pKingdom, Opposite(q));
                for (int i = 0; i < clans.Count; i++) scores[i] = Toward(clans[i], q) + Parliament.Favor(clans[i], ruling) - backlash;
                merged = Blocs.Merged(clans, blocs, scores, null);
                for (int i = 0; i < clans.Count; i++) views[i].toward[q] = merged[i];
            }
            for (int i = 0; i < clans.Count; i++)
            {
                Bloc bloc = Blocs.Find(blocs, clans[i]);
                string who = bloc != null ? Blocs.Name(bloc) : clans[i].clan?.data?.name ?? "";
                foreach (City c in clans[i].cities)
                {
                    result[c] = views[i];
                    pWho[c] = who;
                    if (pOwners != null) pOwners[c] = clans[i];
                }
                if (clans[i] != ruling) continue;
                result.ruling = views[i];
                result.radical = ruling.x;
                result.central = ruling.y;
            }
            return result;
        }

        // 立场在象限方向上的投影，−1 至 1
        static float Toward(ParliamentClan pClan, int pQuad) =>
            ((RadicalQuad(pQuad) ? pClan.x : -pClan.x) + (CentralQuad(pQuad) ? pClan.y : -pClan.y)) / 2f;

        static int Opposite(int pQuad) => QuadCount - 1 - pQuad;

        // 该象限两条线已推行的等级之和
        public static int QuadLevels(Kingdom pKingdom, int pQuad)
        {
            int sum = 0;
            foreach (var (d, s) in Quads[pQuad]) sum += Level(pKingdom, d, s);
            return sum;
        }

        // 仅明确不赞成者计为反对，立场中立者视为默许
        public static bool Resists(float pStance) => pStance <= StanceStop;

        internal static float StanceOf(Dictionary<City, CityStance> pStances, City pCity, int pQuad) =>
            pQuad >= 0 && pStances.TryGetValue(pCity, out CityStance v) ? v.toward[pQuad] : 0f;

        // 反对该象限改革的城所占人口比例，未扣除统治者的压制
        public static float Opposition(Kingdom pKingdom, int pQuad)
        {
            if (pQuad < 0) return 0f;
            RealmStances stances = CachedStances(pKingdom);
            int total = 0, oppose = 0;
            foreach (City c in pKingdom.getCities())
            {
                int pop = Population(c);
                total += pop;
                if (Resists(StanceOf(stances, c, pQuad))) oppose += pop;
            }
            return total > 0 ? (float)oppose / total : 0f;
        }

        // 统治者压制的反对人口比例：按其对应领域的能力与当世统治者均值之比折算；无统治者时为 0
        public static float Subdue(Kingdom pKingdom, int pDomain)
        {
            Actor king = pKingdom.king;
            if (pDomain == Relief || king == null || !king.isAlive()) return 0f;
            RulerNorms();
            float mean = _abilityMean[pDomain];
            // 当世统治者不足以求均值时按中等能力计
            float ratio = mean > 0f ? Ability(king, pDomain) / mean : 1f;
            return Mathf.Clamp(SubdueSlope * (ratio - SubdueFrom), 0f, SubdueMax);
        }

        // 净反对可为负：压制有余时推行更快
        public static float NetOpposition(Kingdom pKingdom, int pDom, int pSide, int pLv) =>
            Opposition(pKingdom, QuadOf(pDom, pSide)) - Subdue(pKingdom, DomainOf(pDom, pSide, pLv));

        public static bool Opposed(Kingdom pKingdom, int pDom, int pSide, int pLv) => NetOpposition(pKingdom, pDom, pSide, pLv) > Majority + Eps;

        // ---- 推进 ----

        public static float EfficiencyFactor(Kingdom pKingdom) => 0.7f + 0.006f * Efficiency.Value(pKingdom);

        // 民意：净反对为 0 时 1，过半时转负，进度随之倒退；未过半时按平方减速，少数人反对影响有限，接近一半才骤降
        public static float Momentum(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            if (pDom == Relief) return ReliefMomentum(pKingdom);
            float net = NetOpposition(pKingdom, pDom, pSide, pLv);
            if (Mathf.Abs(net - Majority) <= Eps) return 0f;
            float r = net / Majority;
            return r > 0f && r < 1f ? 1f - r * r : 1f - r;
        }

        // 全国每年进度（1 = 一级），未计各城的速度修正。行政效率只加快推进，不加快倒退
        public static float Pace(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            float m = Momentum(pKingdom, pDom, pSide, pLv);
            return m * (m > 0f ? EfficiencyFactor(pKingdom) : 1f) / (Tune.ReformCityYears.Value * LevelYears[pLv - 1]);
        }

        public static float Rate(Kingdom pKingdom, float pPace) => pPace > 0f ? pPace * SpeedFactor(pKingdom) : pPace;

        public static bool Stalled(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            float m = Momentum(pKingdom, pDom, pSide, pLv);
            return m >= 0f && m < StallPace;
        }

        // ---- 年结 ----

        public static void YearEnd(Kingdom k)
        {
            if (On && k.countCities() > 0) Update(k);
        }

        internal static void Update(Kingdom pKingdom)
        {
            _clanStance.Remove(pKingdom.id);
            if (Eligible(pKingdom))
            {
                Wane(pKingdom);
                int agenda = Agenda(pKingdom);
                if (agenda >= 0) Advance(pKingdom, agenda);
            }
            else End(pKingdom);
            Refresh(pKingdom);
            // 须在 Refresh 之后：新国家所带城市全部推满时先计为已推行，再判断哪些进度属于未完成
            Fade(pKingdom);
            RefreshDamage(pKingdom);
        }

        // 未在推行的改革，各城超出已推行等级的进度逐年消退
        static void Fade(Kingdom pKingdom)
        {
            if (Suspended(pKingdom)) return;
            int agenda = Agenda(pKingdom), dom = -1, side = -1;
            if (agenda >= 0) Decode(agenda, out dom, out side, out _);
            foreach (City c in pKingdom.getCities())
                for (int d = 0; d <= Relief; d++)
                    for (int s = 0; s < 2; s++)
                    {
                        if (d == dom && s == side) continue;
                        float a = Adoption(c, d, s);
                        if (a <= 0f) continue;
                        int level = Level(pKingdom, d, s);
                        if (a > level) SetAdoption(c, d, s, Mathf.Max(level, a - FadeRate));
                    }
        }

        // ---- 废弛 ----

        // 已推行的最外一级流失的比例，满 1 即废除该级；与各城进度分开记，新征服的城不影响它
        public static float Erosion(Kingdom pKingdom, int pDom, int pSide)
        {
            pKingdom.data.get(_waneKey[pDom, pSide], out float v, 0f);
            return v;
        }

        static void SetErosion(Kingdom pKingdom, int pDom, int pSide, float pValue)
        {
            if (Erosion(pKingdom, pDom, pSide) != pValue) pKingdom.data.set(_waneKey[pDom, pSide], pValue);
        }

        // 该象限当前流失的线，以领域表示，无则为 −1：每次只流失一项，推行中的一级先退，其次为等级最高、流失最多者
        public static int WaneTarget(Kingdom pKingdom, int pQuad)
        {
            int agenda = Agenda(pKingdom);
            if (agenda >= 0)
            {
                Decode(agenda, out int ad, out int aside, out int alv);
                if (QuadOf(ad, aside) == pQuad && Opposed(pKingdom, ad, aside, alv)) return -1;
            }
            int best = -1, top = 0;
            float lost = 0f;
            foreach (var (d, s) in Quads[pQuad])
            {
                int lv = Level(pKingdom, d, s);
                if (lv == 0) continue;
                float e = Erosion(pKingdom, d, s);
                if (best >= 0 && (lv < top || lv == top && e <= lost)) continue;
                if (!Opposed(pKingdom, d, s, lv)) continue;
                best = d;
                top = lv;
                lost = e;
            }
            return best;
        }

        // 照当前形势，流失中的一级还能维持的年数
        public static int WaneYears(Kingdom pKingdom, int pDom, int pSide)
        {
            float pace = Pace(pKingdom, pDom, pSide, Mathf.Max(1, Level(pKingdom, pDom, pSide)));
            return Mathf.Max(1, Mathf.CeilToInt((1f - Erosion(pKingdom, pDom, pSide)) / Mathf.Max(-pace, 0.001f) - Eps));
        }

        internal static void Wane(Kingdom pKingdom)
        {
            for (int q = 0; q < QuadCount; q++)
            {
                int target = WaneTarget(pKingdom, q);
                foreach (var (d, s) in Quads[q])
                {
                    int lv = Level(pKingdom, d, s);
                    if (lv == 0) continue;
                    float lost = Erosion(pKingdom, d, s);
                    if (d != target && lost <= 0f) continue;
                    float pace = Pace(pKingdom, d, s, lv);
                    if (d != target && pace < 0f) continue;
                    lost = Mathf.Max(0f, lost - pace);
                    if (lost < 1f - Eps)
                    {
                        SetErosion(pKingdom, d, s, lost);
                        continue;
                    }
                    Drop(pKingdom, d, s, lv);
                    Log(WorldLogs.ReformWaned, pKingdom, d, s, lv);
                }
            }
        }

        // 推行中的一级倒退：全国各城同时流失，不拨款；全部退尽即未能推行
        static void Recede(Kingdom pKingdom, int pDom, int pSide, int pLv, float pPace)
        {
            bool left = false;
            foreach (City c in pKingdom.getCities())
            {
                float a = Adoption(c, pDom, pSide);
                if (a <= pLv - 1 + Eps) continue;
                float after = Mathf.Max(pLv - 1, Mathf.Min(a, pLv) + pPace);
                SetAdoption(c, pDom, pSide, after);
                if (after > pLv - 1 + Eps) left = true;
            }
            if (!left) Fail(pKingdom);
        }

        static void Advance(Kingdom pKingdom, int pAgenda)
        {
            Decode(pAgenda, out int dom, out int side, out int lv);
            // 革除积弊无人反对、不会倒退，积弊过深时须主动放弃，以免长期占用议程
            if (dom == Relief && Stalled(pKingdom, dom, side, lv))
            {
                Fail(pKingdom);
                return;
            }
            float pace = Pace(pKingdom, dom, side, lv);
            if (pace < 0f)
            {
                pKingdom.data.set(KeyShort, 0);
                Recede(pKingdom, dom, side, lv, pace);
                return;
            }
            if (!Fund(pKingdom, lv))
            {
                pKingdom.data.get(KeyShort, out int shortYears, 0);
                pKingdom.data.set(KeyShort, ++shortYears);
                if (shortYears >= GiveUpYears) Fail(pKingdom);
                return;
            }
            pKingdom.data.set(KeyShort, 0);

            RealmStances stances = CachedStances(pKingdom);
            int quad = QuadOf(dom, side), total = 0;
            foreach (City c in pKingdom.getCities()) total += Population(c);
            foreach (City c in Reachable(pKingdom, dom, side, lv))
            {
                if (Resists(StanceOf(stances, c, quad)))
                {
                    c.data.get(KeyResist, out int years, 0);
                    c.data.set(KeyResist, years + 1);
                }
                float before = Adoption(c, dom, side);
                float after = Mathf.Min(lv, before + Rate(pKingdom, pace));
                SetAdoption(c, dom, side, after);
                Crossed(pKingdom, c, dom, side, before, after, total);
            }
            if (AllHave(pKingdom, dom, side, lv)) Finish(pKingdom, dom, side, lv);
        }

        static void Finish(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            Log(WorldLogs.ReformDone, pKingdom, pDom, pSide, pLv);
            End(pKingdom);
            if (pDom == Relief) ClearRelief(pKingdom);
        }

        // 拨款：当年税收入账的一定比例，不低于按级定额；国库不足则全国停推
        static int FundNeed(Kingdom pKingdom, int pLv) =>
            Mathf.Max(FundFloor[pLv - 1], Mathf.RoundToInt(Ledger.ThisYear(pKingdom, Ledger.Flow.Tax) * Tune.ReformFund.Share));

        static bool Fund(Kingdom pKingdom, int pLv)
        {
            int need = FundNeed(pKingdom, pLv);
            if (Treasury.Get(pKingdom) < need) return false;
            int paid = Treasury.Take(pKingdom, need);
            Ledger.Record(pKingdom, Ledger.Flow.Reform, paid);
            return true;
        }

        // 进度跨过的每一级都按该城人口占比削减积弊；每城每级只削一次，废弛或废除后重推不再削减，革除积弊不受此限
        static void Crossed(Kingdom pKingdom, City pCity, int pDom, int pSide, float pBefore, float pAfter, int pTotal)
        {
            if (pTotal <= 0) return;
            float share = (float)Population(pCity) / pTotal;
            if (pDom == Relief)
            {
                if (pBefore < 1f - Eps && pAfter >= 1f - Eps) Cycle.CutDecay(pKingdom, 1f - Mathf.Pow(1f - ReliefCut, share), ReliefScar);
                return;
            }
            for (int m = Mathf.FloorToInt(pBefore + Eps) + 1; m <= 3 && pAfter >= m - Eps; m++)
            {
                int bit = 1 << (pDom * 6 + pSide * 3 + m - 1);
                pCity.data.get(KeyCut, out int done, 0);
                if ((done & bit) != 0) continue;
                pCity.data.set(KeyCut, done | bit);
                Cycle.CutDecay(pKingdom, 1f - Mathf.Pow(1f - DecayCut, share));
            }
        }

        // 推进范围：首都、已开始推这一级的城，以及与已推满这一级的同国城市陆路相邻的城；
        // 陆路推不下去而仍有未推满的城（隔海或被隔开）时，这些城同时开始
        internal static List<City> Reachable(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            var list = new List<City>();
            var pending = new List<City>();
            City capital = pKingdom.capital;
            foreach (City c in pKingdom.getCities())
            {
                float a = Adoption(c, pDom, pSide);
                if (a >= pLv - Eps) continue;
                bool near = c == capital || a > pLv - 1 + Eps;
                if (!near)
                    foreach (City n in c.neighbours_cities)
                        if (n != null && n.kingdom == pKingdom && CityHas(n, pDom, pSide, pLv)) { near = true; break; }
                (near ? list : pending).Add(c);
            }
            return list.Count > 0 ? list : pending;
        }

        static void Fail(Kingdom pKingdom)
        {
            int agenda = Agenda(pKingdom);
            if (agenda < 0) return;
            Decode(agenda, out int dom, out int side, out int lv);
            Log(WorldLogs.ReformFailed, pKingdom, dom, side, lv);
            // 未能推行后统治者暂不重提同一支，避免反复立项失败
            pKingdom.data.set(_coolKey[dom, side], Date.getCurrentYear() + FailCooldown);
            End(pKingdom);
        }

        static void End(Kingdom pKingdom)
        {
            if (Agenda(pKingdom) < 0) return;
            pKingdom.data.set(KeyAgenda, -1);
            pKingdom.data.removeInt(KeySponsor);
            pKingdom.data.set(KeyShort, 0);
            foreach (City c in pKingdom.getCities()) c.data.set(KeyResist, 0);
        }

        // 刷新：全国推满即升级（含继承来的进度）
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
                    int level = Level(pKingdom, d, s);
                    int raised = level;
                    while (raised < 3 && AllHave(pKingdom, d, s, raised + 1)) raised++;
                    if (raised != level)
                    {
                        pKingdom.data.set(_levelKey[d, s], raised);
                        SetErosion(pKingdom, d, s, 0f);
                        changed = true;
                    }
                }
            if (changed) EffectsChanged(pKingdom);
        }

        // 开发命令：全国各城该支进度设为 pValue，等级取其整数部分
        internal static void DevSet(Kingdom pKingdom, int pDom, int pSide, float pValue)
        {
            foreach (City c in pKingdom.getCities()) SetAdoption(c, pDom, pSide, pValue);
            pKingdom.data.set(_levelKey[pDom, pSide], Mathf.Clamp(Mathf.FloorToInt(pValue + Eps), 0, 3));
            SetErosion(pKingdom, pDom, pSide, 0f);
            EffectsChanged(pKingdom);
            Refresh(pKingdom);
        }

        // 降至 pLv − 1 级：全国各城该级及以上的进度一并清除
        static void Drop(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            foreach (City c in pKingdom.getCities())
                if (Adoption(c, pDom, pSide) > pLv - 1) SetAdoption(c, pDom, pSide, pLv - 1);
            pKingdom.data.set(_levelKey[pDom, pSide], pLv - 1);
            SetErosion(pKingdom, pDom, pSide, 0f);
            EffectsChanged(pKingdom);
        }

        // ---- 派系妥协 ----

        // 两党妥协：各自要求废除最反对的象限中等级最高的一级，没有明确反对者不提；返回被废除的各级。
        // 两党的要求按妥协前的形势同时确定，指向同一象限时只废一级
        internal static List<ReformLevel> Concede(Kingdom pKingdom, Bloc pA, Bloc pB)
        {
            var result = new List<ReformLevel>();
            if (!On || Suspended(pKingdom)) return result;
            int a = Grievance(pKingdom, pA), b = Grievance(pKingdom, pB);
            Yield(a);
            if (b != a) Yield(b);
            if (result.Count > 0) Refresh(pKingdom);
            return result;

            void Yield(int pQuad)
            {
                if (pQuad < 0) return;
                int dom = -1, side = 0, top = 0;
                foreach (var (d, s) in Quads[pQuad])
                {
                    int lv = Level(pKingdom, d, s);
                    if (lv <= top) continue;
                    dom = d;
                    side = s;
                    top = lv;
                }
                if (dom < 0) return;
                if (IsAgenda(pKingdom, dom, side, top + 1)) End(pKingdom);
                Drop(pKingdom, dom, side, top);
                Log(WorldLogs.ReformConceded, pKingdom, dom, side, top);
                result.Add(Level(dom, side, top));
            }
        }

        // 该集团在已有改革的象限中最反对的一个，均不反对则为 −1
        static int Grievance(Kingdom pKingdom, Bloc pBloc)
        {
            if (pBloc?.leader == null || pBloc.leader.cities.Count == 0
                || !CachedStances(pKingdom).TryGetValue(pBloc.leader.cities[0], out CityStance view)) return -1;
            int worst = -1;
            for (int q = 0; q < QuadCount; q++)
                if (Resists(view.toward[q]) && QuadLevels(pKingdom, q) > 0 && (worst < 0 || view.toward[q] < view.toward[worst])) worst = q;
            return worst;
        }

        // ---- 易手与改朝换代 ----

        // 城市易手时各线进度降一级，避免新国家全盘继承旧国改革的忠诚惩罚；宗主与附庸之间的移交不计
        public static void OnCityChanged(City pCity, Kingdom pOld, Kingdom pNew)
        {
            if (!On || pCity?.data == null || pOld == null || pNew == null || pOld == pNew) return;
            if (Vassals.GetOverlord(pNew) == pOld || Vassals.GetOverlord(pOld) == pNew) return;
            Regress(pCity);
        }

        // 改朝换代：全国各线降一级，进行中的议程中止
        public static void OnTakeover(Kingdom pKingdom)
        {
            if (!On || pKingdom?.data == null) return;
            End(pKingdom);
            foreach (City c in pKingdom.getCities()) Regress(c);
            for (int d = 0; d < DomainCount; d++)
                for (int s = 0; s < 2; s++)
                {
                    int level = Level(pKingdom, d, s);
                    if (level == 0) continue;
                    pKingdom.data.set(_levelKey[d, s], level - 1);
                    SetErosion(pKingdom, d, s, 0f);
                }
            EffectsChanged(pKingdom);
            Refresh(pKingdom);
        }

        static void Regress(City pCity)
        {
            for (int d = 0; d <= Relief; d++)
                for (int s = 0; s < 2; s++)
                {
                    float a = Adoption(pCity, d, s);
                    if (a > 0f) SetAdoption(pCity, d, s, a - 1f);
                }
        }

        static void Log(string pId, Kingdom pKingdom, int pDom, int pSide, int pLv, Actor pBy = null)
        {
            City capital = pKingdom.capital;
            Vector2 at = capital != null ? capital.city_center : Vector2.zero;
            string name = LM.Get(Level(pDom, pSide, pLv).Name);
            if (pId == WorldLogs.ReformBegan)
            {
                Actor by = pBy ?? pKingdom.king;
                WorldLogs.Add(pId, at, by, new[] { by != null ? by.getName() : "", pKingdom.data.name, name }, new[] { pKingdom, pKingdom, pKingdom });
            }
            else WorldLogs.Add(pId, at, null, new[] { pKingdom.data.name, name }, new[] { pKingdom, pKingdom });
        }

        // ---- 推演 ----

        // 预计推行完毕的年数：各城自首都起按相邻关系逐城接续，陆路推不到的城在陆路推完后同时开始（不计断供、统治者更替与反对的消长）
        public static int ForecastYears(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            var finish = new Dictionary<City, float>();
            float pace = Pace(pKingdom, pDom, pSide, pLv);
            var open = new List<City>();
            City capital = pKingdom.capital;
            foreach (City c in pKingdom.getCities())
            {
                float a = Adoption(c, pDom, pSide);
                if (a >= pLv - Eps) finish[c] = 0f;
                else if (c == capital || a > pLv - 1 + Eps) finish[c] = (pLv - a) / Mathf.Max(Rate(pKingdom, pace), 0.001f);
                else open.Add(c);
            }
            float last = 0f;
            foreach (float f in finish.Values) last = Mathf.Max(last, f);
            // 逐次取最早能开始的城（Dijkstra），城数有限，平方复杂度可接受
            while (open.Count > 0)
            {
                City best = null;
                float bestStart = float.MaxValue;
                foreach (City c in open)
                    foreach (City n in c.neighbours_cities)
                        if (n != null && finish.TryGetValue(n, out float f) && f < bestStart) { bestStart = f; best = c; }
                if (best == null)
                {
                    float t0 = last;
                    foreach (City c in open) last = Mathf.Max(last, t0 + (pLv - Adoption(c, pDom, pSide)) / Mathf.Max(Rate(pKingdom, pace), 0.001f));
                    break;
                }
                float done = bestStart + (pLv - Adoption(best, pDom, pSide)) / Mathf.Max(Rate(pKingdom, pace), 0.001f);
                finish[best] = done;
                last = Mathf.Max(last, done);
                open.Remove(best);
            }
            return Mathf.Max(1, Mathf.CeilToInt(last - Eps));
        }

        // ---- 议程与玩家操作 ----

        public static bool CanStart(Kingdom pKingdom, int pDom, int pSide, int pLv) =>
            On && Eligible(pKingdom) && pLv >= 1 && pLv <= 3 && State(pKingdom, pDom, pSide, pLv) == ReformState.Open && !Opposed(pKingdom, pDom, pSide, pLv)
            && (pDom != Relief || !Stalled(pKingdom, pDom, pSide, pLv));

        // 立为议程；另有议程时直接替换，旧议程各城进度保留
        public static void Start(Kingdom pKingdom, int pDom, int pSide, int pLv, Actor pBy = null, Bloc pBloc = null)
        {
            if (!CanStart(pKingdom, pDom, pSide, pLv)) return;
            End(pKingdom);
            // 各城进度可能全部承自旧国，此时须从头推行
            if (pDom == Relief && AllHave(pKingdom, pDom, pSide, pLv)) ClearRelief(pKingdom);
            pKingdom.data.set(KeyAgenda, Code(pDom, pSide, pLv));
            pKingdom.data.set(KeyAgendaYear, Date.getCurrentYear());
            pKingdom.data.set(KeyShort, 0);
            if (pBloc != null) pKingdom.data.set(KeySponsor, pBloc.id);
            Log(WorldLogs.ReformBegan, pKingdom, pDom, pSide, pLv, pBy);
        }

        // 推动当前议程的集团名；由统治者或玩家立项、集团已解散时为空
        public static string Sponsor(Kingdom pKingdom)
        {
            pKingdom.data.get(KeySponsor, out int id, -1);
            if (id < 0 || Agenda(pKingdom) < 0) return null;
            Bloc bloc = Blocs.Of(pKingdom, Parliament.Clans(pKingdom)).Find(b => b.id == id);
            return bloc != null ? Blocs.Name(bloc) : null;
        }

        // 颁行：全国各城该级立即推满，按正常推完削减积弊
        public static void Enact(Kingdom pKingdom)
        {
            int agenda = Agenda(pKingdom);
            if (agenda < 0 || !Eligible(pKingdom)) return;
            Decode(agenda, out int dom, out int side, out int lv);
            int total = 0;
            foreach (City c in pKingdom.getCities()) total += Population(c);
            foreach (City c in pKingdom.getCities())
            {
                float before = Adoption(c, dom, side);
                if (before >= lv - Eps) continue;
                SetAdoption(c, dom, side, lv);
                Crossed(pKingdom, c, dom, side, before, lv, total);
            }
            Finish(pKingdom, dom, side, lv);
            Refresh(pKingdom);
        }

        // 中止：结束议程、停止拨款，各城进度保留；20 年内统治者不再对该支立项
        public static void Halt(Kingdom pKingdom)
        {
            int agenda = Agenda(pKingdom);
            if (agenda < 0) return;
            Decode(agenda, out int dom, out int side, out _);
            pKingdom.data.set(_coolKey[dom, side], Date.getCurrentYear() + Cooldown);
            End(pKingdom);
        }

        // 大叛乱：议程中止，不记日志、不设冷却
        public static void Interrupt(Kingdom pKingdom)
        {
            if (On && pKingdom?.data != null) End(pKingdom);
        }

        public static bool CanAbolish(Kingdom pKingdom, int pDom, int pSide, int pLv) =>
            On && pLv >= 1 && Level(pKingdom, pDom, pSide) == pLv && !IsAgenda(pKingdom, pDom, pSide, pLv + 1);

        // 废除：退回上一级
        public static void Abolish(Kingdom pKingdom, int pDom, int pSide, int pLv)
        {
            if (CanAbolish(pKingdom, pDom, pSide, pLv)) Drop(pKingdom, pDom, pSide, pLv);
        }

        // ---- 反对城的忠诚惩罚 ----

        public static int ResistLoyaltyOf(City pCity)
        {
            // 计数随城带走：城易手或独立后，新国家没有议程时不再计惩罚
            if (!On || pCity?.data == null || pCity.kingdom == null || Agenda(pCity.kingdom) < 0) return 0;
            pCity.data.get(KeyResist, out int years, 0);
            return years > 0 ? Mathf.Max(ResistCap, ResistLoyalty * years) : 0;
        }
    }
}
