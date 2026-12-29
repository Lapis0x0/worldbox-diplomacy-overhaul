using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public enum CyclePhase
    {
        None = 0,
        Renewal = 1,
        Prime = 2,
        Decline = 3,
        Collapse = 4
    }

    public static class Cycle
    {
        const string KeyPhase = "vd_cycle_phase";
        const string KeySince = "vd_cycle_since";
        const string KeyMandate = "vd_mandate";
        const string KeyDecay = "vd_decay";
        const string KeyScar = "vd_scar";
        const string KeyDamage = "vd_mandate_damage";

        public static int EmpireCities => Tune.EmpireCities.Int;
        const int StayCities = 3;

        const float Base = 84f;
        const float Pull = 0.1f;
        const float AgingDiv = 100f;
        const float DecayScale = 25f;
        const float DecayMin = 0.3f, DecayMax = 2f;
        const float LoyalWeight = 40f, LoyalMid = 0.85f;
        internal const float RulerMid = 29f;
        const float RulerWeight = 0.6f, RulerCap = 10f, NoRuler = -10f;
        const float VassalWeight = 0.2f, VassalMid = 50f;
        const float PeopleWeight = 40f, PeopleMid = 0.33f, PeopleCap = 5f;
        const float SmallLord = 5f;

        static float WarWon => Tune.WarWon.Value;
        static float WarLost => Tune.WarLost.Value;
        static float CapitalLost => Tune.CapitalLost.Value;
        const float CityLost = -2f, CityGained = 1f;

        const float Start = 60f;
        internal static float RebellionBelow => Tune.RebellionBelow.Value;
        internal static float DeclineBelow => Mathf.Max(Tune.DeclineBelow.Value, RebellionBelow + 1f);
        internal static float PrimeAt => Mathf.Max(Tune.PrimeAt.Value, DeclineBelow + 1f);
        static float StillbornBelow => Mathf.Max(DeclineBelow - 10f, RebellionBelow + 1f);
        const float ScarPerRebellion = 10f;
        const float DeclineLoyalty = 8f;
        const float DeclineOpinion = 10f, DeclineOpinionPer = 3f;
        const int DeclineOpinionMax = 90;
        const int InitialDecayMax = 60;

        public const string GroupId = "vd_cycle";
        static readonly string[] TraitIds = { null, "vd_cycle_renewal", "vd_cycle_prime", "vd_cycle_decline", "vd_cycle_collapse" };
        static readonly string[] Colors = { null, "8FE07A", "FFD24A", "C9A27E", "FF5A4A" };

        // 阶段特质仅作为 KeyPhase 的 UI 镜像；玩家在特质编辑器中更改特质视为手动设定阶段
        public static void Init()
        {
            WorldCache.OnClear(() => _sessionStart = -1);
            Tune.CycleDamage.changed = () =>
            {
                if (World.world?.kingdoms == null) return;
                foreach (Kingdom k in World.world.kingdoms)
                    if (k.isAlive() && k.isCiv()) RefreshDamage(k);
            };
            Government.AddTraitGroup(GroupId, "#FFB347",
                new[] { TraitIds[1], TraitIds[2], TraitIds[3], TraitIds[4] },
                new[] { "ui/Icons/vd_cycle_renewal", "ui/Icons/vd_cycle_prime", "ui/Icons/vd_cycle_decline", "ui/Icons/vd_cycle_collapse" });
            Core.Upsert(AssetManager.opinion_library, new OpinionAsset
            {
                id = "opinion_vd_cycle",
                translation_key = "opinion_vd_cycle",
                calc = Safety.Opinion(Sys.Cycle, "周期好感", (pMain, pTarget) => Vassals.GetOverlord(pMain) == pTarget ? VassalOpinion(pTarget) : 0)
            });
            Core.Upsert(AssetManager.opinion_library, new OpinionAsset
            {
                id = "opinion_vd_weak_lord",
                translation_key = "opinion_vd_weak_lord",
                calc = Safety.Opinion(Sys.Cycle, "弱主好感", (pMain, pTarget) => Vassals.GetOverlord(pMain) == pTarget ? WeakLordOpinion(pTarget) : 0)
            });
            Core.Upsert(AssetManager.loyalty_library, new LoyaltyAsset
            {
                id = "loyalty_vd_cycle",
                translation_key = "loyalty_vd_cycle_prime",
                translation_key_negative = "loyalty_vd_cycle_decline",
                calc = Safety.Loyalty(Sys.Cycle, "周期忠诚", CityLoyalty)
            });
            // 周期启用时屏蔽原版「新征服」全局忠诚加成（战事胜负已折入天命），关闭周期时恢复原版逻辑
            LoyaltyAsset conquest = AssetManager.loyalty_library.get("new_conquest");
            if (conquest != null)
            {
                LoyaltyDelegateCalc vanilla = Safety.VanillaOf(conquest.calc);
                conquest.calc = Safety.Loyalty(Sys.Cycle, "新征服忠诚", c => Settings.CycleEnabled ? 0 : vanilla?.Invoke(c) ?? 0, vanilla);
            }
        }

        static CyclePhase TraitPhase(Kingdom pKingdom)
        {
            foreach (KingdomTrait t in pKingdom.getTraits())
            {
                int i = System.Array.IndexOf(TraitIds, t.id);
                if (i > 0) return (CyclePhase)i;
            }
            return CyclePhase.None;
        }

        static void SyncTrait(Kingdom pKingdom, CyclePhase pPhase)
        {
            CyclePhase shown = TraitPhase(pKingdom);
            if (shown == pPhase) return;
            if (pPhase == CyclePhase.None) pKingdom.removeTrait(TraitIds[(int)shown]);
            else pKingdom.addTrait(TraitIds[(int)pPhase], true);
        }

        // 读档或切换世界后，对既有大国首次结算按鼎盛并随机初始化积弊；因年结算按国错开，需逐国记录首次判定状态
        static double _sessionStart = -1;
        static readonly HashSet<long> _judged = WorldCache.Set<long>();

        public static CyclePhase Get(Kingdom pKingdom)
        {
            if (!Settings.CycleEnabled || pKingdom?.data == null) return CyclePhase.None;
            pKingdom.data.get(KeyPhase, out int phase, 0);
            return (CyclePhase)phase;
        }

        public static float Mandate(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyMandate, out float m, -1f);
            return m;
        }

        static float Decay(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyDecay, out float d, 0f);
            return d;
        }

        public static float Scar(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyScar, out float s, 0f);
            return s;
        }

        internal static void SetMandate(Kingdom pKingdom, float pValue)
        {
            pKingdom.data.set(KeyMandate, Mathf.Clamp(pValue, 0f, 100f));
            RefreshDamage(pKingdom);
        }

        static void SetDecay(Kingdom pKingdom, float pValue) => pKingdom.data.set(KeyDecay, Mathf.Max(0f, pValue));

        internal static float DecayOf(Kingdom pKingdom) => Decay(pKingdom);

        // 改革削减积弊：按比例削减已有积弊，所减部分按 pToScar 转为沉疴
        internal static void CutDecay(Kingdom pKingdom, float pShare, float pToScar = 0f)
        {
            float cut = Decay(pKingdom) * pShare;
            SetDecay(pKingdom, Decay(pKingdom) - cut);
            if (pToScar > 0f) SetScar(pKingdom, Scar(pKingdom) + cut * pToScar);
        }

        static void SetScar(Kingdom pKingdom, float pValue) => pKingdom.data.set(KeyScar, Mathf.Max(0f, pValue));

        static readonly float[] DamageAt = { 0f, 20f, 35f, 50f, 80f, 100f, 150f, 200f };
        static readonly float[] DamagePct = { -25f, -15f, -5f, 0f, 5f, 10f, 25f, 40f };

        public static int DamagePercent(Kingdom pKingdom)
        {
            if (!Safety.On(Sys.Cycle) || !Tune.CycleDamage.On || Get(pKingdom) == CyclePhase.None) return 0;
            float m = Mandate(pKingdom);
            if (m < 0f) return 0;
            int last = DamageAt.Length - 1;
            if (m >= DamageAt[last]) return Mathf.RoundToInt(DamagePct[last]);
            int i = 1;
            while (m > DamageAt[i]) i++;
            float t = (m - DamageAt[i - 1]) / (DamageAt[i] - DamageAt[i - 1]);
            return Mathf.RoundToInt(Mathf.Lerp(DamagePct[i - 1], DamagePct[i], t));
        }

        static void RefreshDamage(Kingdom pKingdom)
        {
            int pct = DamagePercent(pKingdom);
            pKingdom.data.get(KeyDamage, out int applied, 0);
            if (pct == applied) return;
            if (pct == 0) pKingdom.data.removeInt(KeyDamage);
            else pKingdom.data.set(KeyDamage, pct);
            foreach (Actor a in pKingdom.units) a.setStatsDirty();
        }

        static void AddMandate(Kingdom pKingdom, float pDelta)
        {
            CyclePhase phase = Get(pKingdom);
            if (phase == CyclePhase.None || phase == CyclePhase.Collapse) return;
            SetMandate(pKingdom, Mandate(pKingdom) + pDelta);
        }

        public struct Governance
        {
            public float Cities, Ruler, Vassals, People, SmallLord, Admin;
            public float Total => Cities + Ruler + Vassals + People + SmallLord + Admin;
        }

        public static Governance Govern(Kingdom pKingdom)
        {
            var g = new Governance();
            // 扣除周期与局势自身的忠诚修正，避免衰落期形成负反馈自我加速
            int n = 0, loyal = 0;
            foreach (City c in pKingdom.getCities())
            {
                if (c.isCapitalCity()) continue;
                n++;
                if (c.getCachedLoyalty() - CityLoyalty(c) - Situations.Loyalty(c) >= 0) loyal++;
            }
            g.Cities = LoyalWeight * ((n > 0 ? (float)loyal / n : 1f) - LoyalMid);

            Actor king = pKingdom.king;
            g.Ruler = king != null && king.isAlive()
                ? Mathf.Clamp(RulerWeight * (king.stewardship + king.intelligence - RulerMid), -RulerCap, RulerCap)
                : NoRuler;
            if (g.Ruler < 0f) g.Ruler *= Reforms.RulerPenaltyFactor(pKingdom);

            List<Kingdom> vassals = Vassals.GetVassals(pKingdom);
            if (vassals.Count > 0)
            {
                float sum = 0f;
                foreach (Kingdom v in vassals) sum += Integration.Get(v);
                g.Vassals = VassalWeight * (sum / vassals.Count - VassalMid);
            }

            int units = pKingdom.countUnits();
            if (units > 0)
                g.People = Mathf.Clamp(PeopleWeight * (PeopleMid - (float)pKingdom.countHomeless() / units), -PeopleCap, PeopleCap);
            g.SmallLord = -SmallLord * Shortfall(pKingdom);
            g.Admin = Efficiency.Governance(pKingdom);
            return g;
        }

        public static float Aging(Kingdom pKingdom)
        {
            float d = Decay(pKingdom) + Scar(pKingdom);
            return d * d / AgingDiv;
        }

        public static float ScarAging(Kingdom pKingdom)
        {
            float d = Decay(pKingdom), s = Scar(pKingdom);
            return d + s > 0f ? Aging(pKingdom) * s / (d + s) : 0f;
        }

        public static float Target(Kingdom pKingdom, Governance pGov) => Base + pGov.Total - Aging(pKingdom);

        public static float Change(Kingdom pKingdom, Governance pGov, float pExtra) => Pull * (Target(pKingdom, pGov) + pExtra - Mandate(pKingdom));

        static void Place(Kingdom pKingdom, CyclePhase pPhase, float pMandate)
        {
            if (pPhase == CyclePhase.Renewal) SetDecay(pKingdom, 0f);
            else SetDecay(pKingdom, Mathf.Sqrt(Mathf.Max(0f, Base + Govern(pKingdom).Total - pMandate) * AgingDiv) - Scar(pKingdom));
            SetMandate(pKingdom, pMandate);
            Set(pKingdom, pPhase);
        }

        static float EntryMandate(CyclePhase pPhase)
        {
            switch (pPhase)
            {
                case CyclePhase.Prime: return PrimeAt + 5f;
                case CyclePhase.Decline: return DeclineBelow - 5f;
                default: return Start;
            }
        }

        static int Years(Kingdom pKingdom)
        {
            pKingdom.data.get(KeySince, out int since, Date.getCurrentYear());
            return Date.getCurrentYear() - since;
        }

        static void Set(Kingdom pKingdom, CyclePhase pPhase, int pYearsAgo = 0)
        {
            SyncTrait(pKingdom, pPhase);
            if (pPhase == CyclePhase.None)
            {
                pKingdom.data.removeInt(KeyPhase);
                pKingdom.data.removeInt(KeySince);
                pKingdom.data.removeFloat(KeyMandate);
                pKingdom.data.removeFloat(KeyDecay);
                pKingdom.data.removeFloat(KeyScar);
                RefreshDamage(pKingdom);
                return;
            }
            pKingdom.data.set(KeyPhase, (int)pPhase);
            pKingdom.data.set(KeySince, Date.getCurrentYear() - pYearsAgo);
            RefreshDamage(pKingdom);
        }

        public static bool IsEmpire(Kingdom pKingdom) =>
            pKingdom.isAlive() && pKingdom.isCiv() && !Vassals.IsVassal(pKingdom) && Vassals.BlocCities(pKingdom) >= EmpireCities;

        static bool Eligible(Kingdom pKingdom) =>
            IsEmpire(pKingdom) || pKingdom.isAlive() && pKingdom.isCiv() && !Vassals.IsVassal(pKingdom) && Vassals.HasVassals(pKingdom);

        // 进出门槛分开：丢一两座城不退出周期，避免衰落期失城后以新生身份重入
        static bool Stays(Kingdom pKingdom) =>
            Eligible(pKingdom) || pKingdom.isAlive() && pKingdom.isCiv() && !Vassals.IsVassal(pKingdom) && pKingdom.countCities() >= StayCities;

        // 成规模的王朝国家：处于王朝周期中；关闭周期设置时按入周期条件判定
        public static bool Established(Kingdom pKingdom) =>
            pKingdom?.data != null && (Settings.CycleEnabled ? Get(pKingdom) != CyclePhase.None : Eligible(pKingdom));

        public static int Shortfall(Kingdom pLord) =>
            Vassals.HasVassals(pLord) ? Mathf.Max(0, EmpireCities - pLord.countCities()) : 0;

        public static void YearEnd(Kingdom k)
        {
            if (!Settings.CycleEnabled)
            {
                // 停用周期时仅摘除显示特质并保留持久化数据，重新启用后可续接进度
                SyncTrait(k, CyclePhase.None);
                return;
            }
            if (_sessionStart < 0) _sessionStart = World.world.getCurWorldTime();
            Update(k, k.data.created_time <= _sessionStart && !_judged.Contains(k.id));
            _judged.Add(k.id);
        }

        static void Update(Kingdom pKingdom, bool pInitial)
        {
            CyclePhase phase = Get(pKingdom);
            CyclePhase shown = TraitPhase(pKingdom);
            if (shown != CyclePhase.None && shown != phase)
            {
                Place(pKingdom, shown, EntryMandate(shown));
                return;
            }
            if (shown == CyclePhase.None && phase != CyclePhase.None) SyncTrait(pKingdom, phase);
            if (phase == CyclePhase.Collapse)
            {
                if (InCrisis(pKingdom)) return;
                if (Stays(pKingdom))
                {
                    SetScar(pKingdom, Scar(pKingdom) + ScarPerRebellion);
                    SetDecay(pKingdom, 0f);
                    SetMandate(pKingdom, EntryMandate(CyclePhase.Decline));
                    Set(pKingdom, CyclePhase.Decline);
                }
                else Set(pKingdom, CyclePhase.None);
                return;
            }
            if (phase == CyclePhase.None ? !Eligible(pKingdom) : !Stays(pKingdom))
            {
                if (phase != CyclePhase.None) Set(pKingdom, CyclePhase.None);
                return;
            }

            if (phase == CyclePhase.None)
            {
                if (pInitial)
                {
                    float decay = Randy.randomInt(0, InitialDecayMax);
                    SetDecay(pKingdom, decay);
                    SetMandate(pKingdom, Mathf.Max(PrimeAt, Target(pKingdom, Govern(pKingdom))));
                    Set(pKingdom, CyclePhase.Prime);
                }
                else
                {
                    SetDecay(pKingdom, 0f);
                    SetScar(pKingdom, 0f);
                    SetMandate(pKingdom, Start);
                    Set(pKingdom, CyclePhase.Renewal);
                }
                return;
            }
            // 兼容旧存档：补齐缺失的天命值
            if (Mandate(pKingdom) < 0f)
            {
                Place(pKingdom, phase, EntryMandate(phase));
                return;
            }

            Governance gov = Govern(pKingdom);
            float decayRate = Mathf.Clamp(1f - gov.Total / DecayScale, DecayMin, DecayMax);
            SetDecay(pKingdom, Decay(pKingdom) + decayRate);
            float extra = phase == CyclePhase.Decline ? Decline.Extra(pKingdom) : 0f;
            float m = Mandate(pKingdom) + Change(pKingdom, gov, extra);
            SetMandate(pKingdom, m);

            switch (phase)
            {
                case CyclePhase.Renewal:
                    if (m >= PrimeAt) Set(pKingdom, CyclePhase.Prime);
                    else if (m < StillbornBelow) Set(pKingdom, CyclePhase.Decline);
                    break;
                case CyclePhase.Prime:
                    if (m < DeclineBelow) Set(pKingdom, CyclePhase.Decline);
                    break;
                case CyclePhase.Decline:
                    if (m >= PrimeAt)
                    {
                        Set(pKingdom, CyclePhase.Prime);
                        Actor king = pKingdom.king;
                        if (king != null && king.isAlive())
                            WorldLogs.Add(WorldLogs.Restored, pKingdom.hasCapital() ? pKingdom.capital.last_city_center : Vector2.zero, king,
                                new[] { king.getName(), pKingdom.data.name }, new[] { pKingdom, pKingdom });
                    }
                    else if (m < RebellionBelow && GreatRebellion.LawOn) GreatRebellion.Trigger(pKingdom);
                    break;
            }
        }

        static bool InCrisis(Kingdom pKingdom)
        {
            foreach (War war in pKingdom.getWars())
            {
                if (war.hasEnded()) continue;
                if (war.getAsset() == WarTypeLibrary.rebellion && war.isMainAttacker(pKingdom)) return true;
                war.data.get(Vassals.KeyWarLord, out long lordId, -1L);
                if (lordId == pKingdom.id) return true;
            }
            return false;
        }

        public static string Advance(Kingdom pKingdom)
        {
            if (!Settings.CycleEnabled) return "vd_tip_cycle_disabled";
            CyclePhase phase = Get(pKingdom);
            if (phase == CyclePhase.None && !Eligible(pKingdom)) return "vd_tip_cycle_not_empire";
            switch (phase)
            {
                case CyclePhase.None:
                case CyclePhase.Collapse:
                    Place(pKingdom, CyclePhase.Renewal, Start);
                    break;
                case CyclePhase.Renewal:
                    Place(pKingdom, CyclePhase.Prime, EntryMandate(CyclePhase.Prime));
                    break;
                case CyclePhase.Prime:
                    Place(pKingdom, CyclePhase.Decline, EntryMandate(CyclePhase.Decline));
                    break;
                case CyclePhase.Decline:
                    if (GreatRebellion.Trigger(pKingdom) == 0) return "vd_tip_great_rebellion_failed";
                    return null;
            }
            WorldTip.showNow(NeoModLoader.General.LM.Get("vd_tip_cycle_advanced")
                .Replace("$kingdom$", pKingdom.data.name).Replace("$phase$", Label(pKingdom)), false, "top");
            return null;
        }

        public static UnityEngine.Color? PhaseColor(Kingdom pKingdom)
        {
            int i = (int)Get(pKingdom);
            if (i == 0 || !UnityEngine.ColorUtility.TryParseHtmlString("#" + Colors[i], out UnityEngine.Color c)) return null;
            c.a = 0.35f;
            return c;
        }

        public static void OnGreatRebellion(Kingdom pKingdom)
        {
            CyclePhase phase = Get(pKingdom);
            if (phase != CyclePhase.None && phase != CyclePhase.Collapse) Set(pKingdom, CyclePhase.Collapse);
        }

        // 政权易手后国家机构依旧，积弊与沉疴只清去一半；武力夺权者名分不足，起始天命较低
        const float InheritedDecay = 0.5f, CoupPenalty = 15f;

        public static void Takeover(Kingdom pKingdom, bool pForced)
        {
            if (!Settings.CycleEnabled) return;
            if (Get(pKingdom) == CyclePhase.None && !Eligible(pKingdom)) return;
            SetDecay(pKingdom, Decay(pKingdom) * InheritedDecay);
            SetScar(pKingdom, Scar(pKingdom) * InheritedDecay);
            SetMandate(pKingdom, pForced ? Start - CoupPenalty : Start);
            Set(pKingdom, CyclePhase.Renewal);
        }

        public static void OnCityChanged(Kingdom pOld, Kingdom pNew, bool pCapitalCaptured)
        {
            if (pOld == pNew || GreatRebellion.Defecting) return;
            if (pNew != null && pOld != null && (Vassals.GetOverlord(pNew) == pOld || Vassals.GetOverlord(pOld) == pNew)) return;
            if (pNew != null && pNew.isAlive()) AddMandate(pNew, CityGained);
            if (pOld == null || !pOld.isAlive()) return;
            AddMandate(pOld, CityLost + (pCapitalCaptured ? CapitalLost : 0f));
            if (pCapitalCaptured && Get(pOld) == CyclePhase.Decline && GreatRebellion.LawOn) GreatRebellion.Trigger(pOld);
        }

        static float WarDelta(War pWar, bool pWon) =>
            PeaceTalks.MandateDelta(pWar, pWon, out float d) ? d : pWon ? WarWon : WarLost;

        public static void OnWarEnded(War pWar, WarWinner pWinner)
        {
            if (pWinner != WarWinner.Attackers && pWinner != WarWinner.Defenders) return;
            foreach (Kingdom k in pWar.getAttackers()) AddMandate(k, WarDelta(pWar, pWinner == WarWinner.Attackers));
            foreach (Kingdom k in pWar.getDefenders()) AddMandate(k, WarDelta(pWar, pWinner == WarWinner.Defenders));
        }

        public static void OnSeparatePeace(Kingdom pWinner, Kingdom pLoser, Treaty pTreaty)
        {
            if (pTreaty == Treaty.White) return;
            bool reparations = pTreaty == Treaty.Reparations;
            AddMandate(pWinner, reparations ? PeaceTalks.ReparationsWin : WarWon);
            AddMandate(pLoser, reparations ? PeaceTalks.ReparationsLoss : WarLost);
        }

        public static int VassalOpinion(Kingdom pLord)
        {
            switch (Get(pLord))
            {
                case CyclePhase.Renewal: return 10;
                case CyclePhase.Prime: return 20;
                case CyclePhase.Decline:
                case CyclePhase.Collapse:
                    float below = Mathf.Max(0f, DeclineBelow - Mandate(pLord));
                    return -Mathf.Min(DeclineOpinionMax, Mathf.RoundToInt(DeclineOpinion + DeclineOpinionPer * below));
                default: return 0;
            }
        }

        public static int WeakLordOpinion(Kingdom pLord) => -10 * Shortfall(pLord);

        public static int CityLoyalty(City pCity)
        {
            Kingdom k = pCity.kingdom;
            if (k == null) return 0;
            switch (Get(k))
            {
                case CyclePhase.Prime: return 10;
                case CyclePhase.Decline:
                case CyclePhase.Collapse: return -Mathf.RoundToInt(DeclineLoyalty * Mathf.Max(0f, DeclineBelow - Mandate(k)));
                default: return 0;
            }
        }

        public static string Label(Kingdom pKingdom)
        {
            int i = (int)Get(pKingdom);
            if (i == 0) return null;
            return $"<color=#{Colors[i]}>{NeoModLoader.General.LM.Get("kingdom_trait_" + TraitIds[i])}</color>";
        }
    }

    static class MandateTooltip
    {
        internal static void Show(Tooltip pTooltip, TooltipData pData)
        {
            Kingdom k = SelectedMetas.selected_kingdom;
            KingdomTrait trait = pData?.kingdom_trait;
            if (k == null || trait == null || trait.group_id != Cycle.GroupId || !k.hasTrait(trait)) return;
            CyclePhase phase = Cycle.Get(k);
            if (phase == CyclePhase.None || phase == CyclePhase.Collapse || Cycle.Mandate(k) < 0f) return;
            Cycle.Governance g = Cycle.Govern(k);
            pTooltip.addLineText("vd_mandate_value", Mathf.RoundToInt(Cycle.Mandate(k)).ToString());
            Line(pTooltip, "vd_mandate_cities", g.Cities);
            Line(pTooltip, Situations.Key(k, "vd_mandate_ruler"), g.Ruler);
            if (Vassals.HasVassals(k)) Line(pTooltip, "vd_mandate_vassals", g.Vassals);
            Line(pTooltip, "vd_mandate_people", g.People);
            if (g.SmallLord != 0f) Line(pTooltip, "vd_mandate_small_lord", g.SmallLord);
            if (Mathf.RoundToInt(g.Admin) != 0) Line(pTooltip, "vd_mandate_admin", g.Admin);
            float scar = Cycle.ScarAging(k);
            Line(pTooltip, "vd_mandate_decay", scar - Cycle.Aging(k));
            if (Cycle.Scar(k) > 0f) Line(pTooltip, "vd_mandate_scar", -scar);
            int dmg = Cycle.DamagePercent(k);
            if (dmg != 0) pTooltip.addLineText("vd_mandate_damage", (dmg > 0 ? "+" : "") + dmg + "%", dmg > 0 ? "#8FE07A" : "#FF8F7A");
            pTooltip.showStatValues();
        }

        static void Line(Tooltip pTooltip, string pKey, float pValue)
        {
            int v = Mathf.RoundToInt(pValue);
            pTooltip.addLineText(pKey, v > 0 ? "+" + v : v.ToString(), v > 0 ? "#8FE07A" : v < 0 ? "#FF8F7A" : null);
        }
    }
}
