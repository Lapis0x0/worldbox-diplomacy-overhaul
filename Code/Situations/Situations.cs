using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public class SituationPower
    {
        public ParliamentClan clan;
        public float attitude, push;
        public float gain;
        public int favor;
    }

    public class SituationTally
    {
        public readonly List<SituationPower> powers = new List<SituationPower>();
        public readonly List<(SituationPressure pressure, float value)> pressures = new List<(SituationPressure, float)>();
        public readonly List<(SituationPick pick, float value)> picks = new List<(SituationPick, float)>();
        public float total;
    }

    public static partial class Situations
    {
        public const string IconPath = "ui/Icons/vd_situation";
        public const int StageCount = 3;
        public static readonly float[] ThirdEdges = { 0f, 33f, 67f, 100f };
        const float LeftEnd = 0f, RightEnd = 100f;

        public static readonly List<SituationDef> All = new List<SituationDef>();

        public static void Init()
        {
            Bind(Mutiny.Def, Tune.MutinyMonths);
            Bind(Regency.Def, Tune.RegencyYears);
            Bind(Coronation.Def, Tune.CoronationYears);
            Bind(Vacancy.Def, Tune.VacancyYears);
            Bind(Strife.Def, Tune.StrifeYears);
            All.Clear();
            All.Add(Decline.Def);
            All.Add(Mutiny.Def);
            All.Add(Regency.Def);
            All.Add(Coronation.Def);
            All.Add(Vacancy.Def);
            All.Add(Strife.Def);
            Core.Upsert(AssetManager.loyalty_library, new LoyaltyAsset
            {
                id = "loyalty_vd_situation",
                translation_key = "loyalty_vd_situation",
                translation_key_negative = "loyalty_vd_situation",
                calc = Safety.Loyalty(Sys.Situation, "局势忠诚", Loyalty)
            });
        }

        static string KeyProgress(SituationDef pDef) => pDef.id + "_progress";
        static string KeySince(SituationDef pDef) => pDef.id + "_since";
        static string KeySinceMonth(SituationDef pDef) => pDef.id + "_since_month";
        static int MonthIndex => Date.getCurrentYear() * 12 + Date.getCurrentMonth();
        static string KeyBy(SituationDef pDef) => pDef.id + "_by";
        static string KeyPick(SituationDef pDef, int pStage) => pDef.id + "_pick" + pStage;

        public static bool IsActive(Kingdom pKingdom, SituationDef pDef) => Progress(pKingdom, pDef) >= 0f;

        public static bool Available(SituationDef pDef) =>
            Settings.ParliamentEnabled && Safety.On(Sys.Situation) && (pDef.enabled == null || pDef.enabled());

        static void Bind(SituationDef pDef, Knob pKnob)
        {
            pDef.years = pKnob.Value;
            pKnob.changed = () => pDef.years = pKnob.Value;
        }

        public static float Progress(Kingdom pKingdom, SituationDef pDef)
        {
            pKingdom.data.get(KeyProgress(pDef), out float progress, -1f);
            return progress;
        }

        public static string Key(Kingdom pKingdom, string pKey)
        {
            if (pKingdom == null || !Government.IsRepublic(pKingdom)) return pKey;
            string alt = pKey + "_republic";
            return LocalizedTextManager.stringExists(alt) ? alt : pKey;
        }

        public static string Text(Kingdom pKingdom, string pKey) => NeoModLoader.General.LM.Get(Key(pKingdom, pKey));

        public static float[] Edges(SituationDef pDef) => pDef.stageEdges ?? ThirdEdges;

        public static int StageOf(SituationDef pDef, float pProgress)
        {
            float[] edges = Edges(pDef);
            int stage = 0;
            while (stage < StageCount - 1 && pProgress >= edges[stage + 1]) stage++;
            return stage;
        }

        public static int Years(Kingdom pKingdom, SituationDef pDef)
        {
            pKingdom.data.get(KeySince(pDef), out int since, Date.getCurrentYear());
            return Date.getCurrentYear() - since;
        }

        public static int Elapsed(Kingdom pKingdom, SituationDef pDef)
        {
            if (!pDef.monthly) return Years(pKingdom, pDef);
            pKingdom.data.get(KeySinceMonth(pDef), out int since, MonthIndex);
            return MonthIndex - since;
        }

        internal static void RenameInitiator(Kingdom pKingdom, long pOld, long pNew)
        {
            foreach (SituationDef d in All)
            {
                pKingdom.data.get(KeyBy(d), out long key, -1L);
                if (key == pOld) pKingdom.data.set(KeyBy(d), pNew);
            }
        }

        // 宗室分支不适用议会外发起方：失去议席后即不再视为发起方
        public static ParliamentClan Initiator(Kingdom pKingdom, SituationDef pDef, List<ParliamentClan> pClans)
        {
            if (pDef.current != null) return pDef.current(pKingdom, pClans);
            pKingdom.data.get(KeyBy(pDef), out long key, -1L);
            ParliamentClan found = pClans.Find(c => c.Key == key);
            if (found != null || key < 0 || !pDef.outsider) return found;
            Branch branch = Branches.Find(key);
            return branch == null || branch.cadet || branch.kingdom != pKingdom.id ? null : Parliament.Outsider(pKingdom, branch.clan, pClans);
        }

        static string KeyActor(SituationDef pDef, string pRole) => pDef.id + "_" + pRole;

        // 同步保存姓名快照，防止角色死亡或离境后无法填充历史文案
        public static void SetActor(Kingdom pKingdom, SituationDef pDef, string pRole, Actor pActor)
        {
            pKingdom.data.set(KeyActor(pDef, pRole), pActor.data.id);
            pKingdom.data.set(KeyActor(pDef, pRole) + "_name", pActor.getName());
        }

        public static string ActorName(Kingdom pKingdom, SituationDef pDef, string pRole)
        {
            Actor a = ActorOf(pKingdom, pDef, pRole);
            if (a != null) return a.getName();
            pKingdom.data.get(KeyActor(pDef, pRole) + "_name", out string name, "");
            return name;
        }

        public static Actor ActorOf(Kingdom pKingdom, SituationDef pDef, string pRole)
        {
            pKingdom.data.get(KeyActor(pDef, pRole), out long id, -1L);
            Actor a = id >= 0 ? World.world.units.get(id) : null;
            return a != null && a.isAlive() && a.kingdom == pKingdom ? a : null;
        }

        public static SituationPick Picked(Kingdom pKingdom, SituationDef pDef, int pStage)
        {
            pKingdom.data.get(KeyPick(pDef, pStage), out int at, -1);
            SituationPick[] picks = pDef.stages[pStage];
            return picks != null && at >= 0 && at < picks.Length ? picks[at] : null;
        }

        public static SituationTally Tally(Kingdom pKingdom, SituationDef pDef, List<ParliamentClan> pClans, ParliamentClan pBy)
        {
            var tally = new SituationTally();
            if (pDef.attitude != null) CustomPowers(pKingdom, pDef, pClans, tally);
            else Powers(pKingdom, pDef, pClans, pBy, tally);
            int years = Elapsed(pKingdom, pDef);
            foreach (SituationPressure p in pDef.pressures)
            {
                float value = p.value(pKingdom, years);
                tally.pressures.Add((p, value));
                tally.total += value;
            }
            for (int s = 0; s < StageCount; s++)
            {
                SituationPick pick = Picked(pKingdom, pDef, s);
                if (pick == null) continue;
                float value = pick.turn ? -pDef.pushes[s] : pDef.pushes[s];
                tally.picks.Add((pick, value));
                tally.total += value;
            }
            if (pDef.floors != null && IsActive(pKingdom, pDef))
                tally.total = Mathf.Max(tally.total, pDef.floors[StageOf(pDef, Progress(pKingdom, pDef))]);
            return tally;
        }

        static void CustomPowers(Kingdom pKingdom, SituationDef pDef, List<ParliamentClan> pClans, SituationTally pTally)
        {
            int seats = Parliament.TotalSeats(pClans);
            foreach (ParliamentClan pc in pClans)
            {
                float attitude = Mathf.Clamp(pDef.attitude(pKingdom, pc, pClans), -1f, 1f);
                float push = seats > 0 ? attitude * pc.seats / seats : 0f;
                pTally.powers.Add(new SituationPower { clan = pc, attitude = attitude, push = push });
                pTally.total += push;
            }
        }

        // againstCrown 模式下掌权氏族态度与集团合并权重均置 0，避免其政见将盟友拉向发起方
        static void Powers(Kingdom pKingdom, SituationDef pDef, List<ParliamentClan> pClans, ParliamentClan pBy, SituationTally tally)
        {
            var scores = new float[pClans.Count];
            var gains = new float[pClans.Count];
            var favors = new int[pClans.Count];
            ParliamentClan to = pDef.againstCrown ? pClans.Find(c => c.ruling) : pBy;
            float sign = pDef.againstCrown ? -1f : 1f;
            for (int i = 0; i < pClans.Count; i++)
            {
                ParliamentClan pc = pClans[i];
                if (pc.Key == pBy.Key) continue;
                gains[i] = Parliament.StanceGain(pKingdom, pc, pDef, 0, 1);
                favors[i] = Relations.Value(pc, to);
                scores[i] = pDef.againstCrown && pc.ruling ? 0f : gains[i] + sign * pDef.favor * favors[i] / 100f;
            }
            List<Bloc> blocs = Blocs.Of(pKingdom, pClans);
            float[] merged = Blocs.Merged(pClans, blocs, scores, pBy);
            Bloc own = blocs.Find(b => b.Has(pBy));
            int seats = Parliament.TotalSeats(pClans);
            for (int i = 0; i < pClans.Count; i++)
            {
                ParliamentClan pc = pClans[i];
                bool ally = pc.Key == pBy.Key || (own != null && own.Has(pc));
                float attitude = pDef.againstCrown && pc.ruling ? 0f : ally ? 1f : Mathf.Clamp(merged[i] - Parliament.Inertia, -1f, 1f);
                float push = seats > 0 ? attitude * pc.seats / seats : 0f;
                tally.powers.Add(new SituationPower { clan = pc, attitude = attitude, push = push, gain = gains[i], favor = favors[i] });
                tally.total += push;
            }
        }

        // 异常时回滚本次写入并记入局势熔断，避免波及调用方系统
        public static bool Start(Kingdom pKingdom, SituationDef pDef,
            Func<Kingdom, List<ParliamentClan>, bool> pPrepare = null, Action<Kingdom, ParliamentClan> pOpened = null)
        {
            if (!Available(pDef) || IsActive(pKingdom, pDef)) return false;
            try
            {
                List<ParliamentClan> clans = Parliament.Clans(pKingdom);
                if ((pPrepare != null && !pPrepare(pKingdom, clans)) || !Open(pKingdom, pDef, clans))
                {
                    Clear(pKingdom, pDef);
                    return false;
                }
                pOpened?.Invoke(pKingdom, Initiator(pKingdom, pDef, clans));
                SituationMarks.Pop(pKingdom, pDef.icon);
                return true;
            }
            catch (Exception e)
            {
                Clear(pKingdom, pDef);
                Refresh(pKingdom);
                Safety.Fail(Sys.Situation, pDef.id + " 开局", e);
                return false;
            }
        }

        public static bool Open(Kingdom pKingdom, SituationDef pDef, List<ParliamentClan> pClans)
        {
            if (IsActive(pKingdom, pDef) || pDef.initiator == null) return false;
            ParliamentClan by = pDef.initiator(pKingdom, pClans);
            if (by == null) return false;
            pKingdom.data.set(KeyProgress(pDef), pDef.start);
            pKingdom.data.set(KeySince(pDef), Date.getCurrentYear());
            if (pDef.monthly) pKingdom.data.set(KeySinceMonth(pDef), MonthIndex);
            pKingdom.data.set(KeyBy(pDef), by.Key);
            Draw(pKingdom, pDef, pDef.start);
            Refresh(pKingdom);
            return true;
        }

        static void Draw(Kingdom pKingdom, SituationDef pDef, float pProgress)
        {
            int stage = StageOf(pDef, pProgress);
            for (int s = 0; s < StageCount; s++)
            {
                string key = KeyPick(pDef, s);
                SituationPick[] picks = pDef.stages[s];
                if (s > stage || picks == null || picks.Length == 0) pKingdom.data.removeInt(key);
                else if (Picked(pKingdom, pDef, s) == null) pKingdom.data.set(key, Randy.randomInt(0, picks.Length));
            }
        }

        static void Clear(Kingdom pKingdom, SituationDef pDef)
        {
            pKingdom.data.removeFloat(KeyProgress(pDef));
            pKingdom.data.removeInt(KeySince(pDef));
            pKingdom.data.removeInt(KeySinceMonth(pDef));
            pKingdom.data.removeLong(KeyBy(pDef));
            for (int s = 0; s < StageCount; s++) pKingdom.data.removeInt(KeyPick(pDef, s));
            if (pDef.actors == null) return;
            foreach (string role in pDef.actors)
            {
                pKingdom.data.removeLong(KeyActor(pDef, role));
                pKingdom.data.removeString(KeyActor(pDef, role) + "_name");
            }
        }

        static void Settle(SituationTally pTally, ParliamentClan pBy, bool pRight)
        {
            foreach (SituationPower p in pTally.powers)
            {
                if (p.clan.Key == pBy.Key) continue;
                float stake = Mathf.Abs(p.attitude);
                if (p.attitude < 0f)
                {
                    if (pRight) Relations.Resent(p.clan, pBy, stake);
                    else Relations.Rival(pBy, p.clan, stake);
                }
                else if (p.attitude > 0f && pRight) Relations.Thank(p.clan, pBy, stake);
            }
        }

        public static SituationOutcome[] Outcomes(SituationDef pDef, bool pRight) => pRight ? pDef.rightOutcomes : pDef.leftOutcomes;

        public static float[] Odds(Kingdom pKingdom, SituationDef pDef, bool pRight, ParliamentClan pBy, SituationTally pTally)
        {
            SituationOutcome[] list = Outcomes(pDef, pRight);
            if (list == null || list.Length == 0) return null;
            var odds = new float[list.Length];
            float sum = 0f;
            for (int i = 0; i < list.Length; i++)
            {
                odds[i] = list[i].score != null ? Mathf.Max(0f, list[i].score(pKingdom, pBy, pTally)) : 0f;
                sum += odds[i];
            }
            if (sum <= 0f)
            {
                odds[0] = 1f;
                return odds;
            }
            for (int i = 0; i < odds.Length; i++) odds[i] /= sum;
            return odds;
        }

        public static float OpposeShare(SituationTally pTally)
        {
            if (pTally == null) return 0f;
            float against = 0f, all = 0f;
            foreach (SituationPower p in pTally.powers)
            {
                all += Mathf.Abs(p.push);
                if (p.push < 0f) against -= p.push;
            }
            return all > 0f ? against / all : 0f;
        }

        static int Choose(float[] pOdds)
        {
            float r = Randy.random();
            for (int i = 0; i < pOdds.Length; i++)
            {
                r -= pOdds[i];
                if (r < 0f) return i;
            }
            return pOdds.Length - 1;
        }

        internal static readonly List<string> DevEnds = new List<string>();

        static void DevNote(Kingdom pKingdom, SituationDef pDef, string pOutcome)
        {
            if (DevEnds.Count >= 200) DevEnds.RemoveAt(0);
            DevEnds.Add($"{pKingdom.data.name} {pDef.id} {pOutcome} years={Years(pKingdom, pDef)} progress={Progress(pKingdom, pDef):F0}");
        }

        static void End(Kingdom pKingdom, SituationDef pDef, SituationTally pTally, ParliamentClan pBy, bool pRight, int pForce = -1)
        {
            if (pTally != null && pDef.settle) Settle(pTally, pBy, pRight);
            // 结局权重依赖落幕前状态，须在清理前抽取
            float[] odds = Odds(pKingdom, pDef, pRight, pBy, pTally);
            int outcome = odds == null ? -1 : pForce >= 0 && pForce < odds.Length ? pForce : Choose(odds);
            DevNote(pKingdom, pDef, outcome >= 0 ? Outcomes(pDef, pRight)[outcome].id : pRight ? "right" : "left");
            Record(pKingdom, pDef, pBy, pRight, outcome);
            // 结局回调执行期间保留局势角色数据，结束后在 finally 统一清理
            try
            {
                if (outcome >= 0) Outcomes(pDef, pRight)[outcome].apply?.Invoke(pKingdom, pBy);
                else (pRight ? pDef.onRight : pDef.onLeft)?.Invoke(pKingdom, pBy);
            }
            finally
            {
                Clear(pKingdom, pDef);
                Refresh(pKingdom);
            }
        }

        static bool Advance(Kingdom pKingdom, SituationDef pDef, List<ParliamentClan> pClans)
        {
            ParliamentClan by = Initiator(pKingdom, pDef, pClans);
            // 动态发起方返回 null 视为前提失效，直接清理而非走左端结局
            if (by == null && pDef.current != null)
            {
                DevNote(pKingdom, pDef, "moot");
                Clear(pKingdom, pDef);
                return true;
            }
            if (pDef.moot != null && pDef.moot(pKingdom, by))
            {
                Clear(pKingdom, pDef);
                return true;
            }
            if (by == null)
            {
                End(pKingdom, pDef, null, null, false);
                return true;
            }
            if (pDef.hold != null && pDef.hold(pKingdom)) return false;
            SituationTally tally = Tally(pKingdom, pDef, pClans, by);
            if (pDef.fail != null && pDef.fail(pKingdom, by))
            {
                End(pKingdom, pDef, tally, by, false);
                return true;
            }
            float progress = Progress(pKingdom, pDef) + tally.total * RightEnd / pDef.years;
            if (progress <= LeftEnd || progress >= RightEnd)
            {
                End(pKingdom, pDef, tally, by, progress >= RightEnd);
                return true;
            }
            pKingdom.data.set(KeyProgress(pDef), progress);
            Draw(pKingdom, pDef, progress);
            return false;
        }

        public static void UpdateAll()
        {
            if (All.Count == 0) return;
            foreach (Kingdom k in Clock.Settling())
            {
                if (k.isAlive() && k.isCiv()) Tick(k);
            }
        }

        // 按月局势所有国家同月统一推进（不按结算月分批），已禁用局势当月清理
        public static void MonthlyAll()
        {
            if (All.Count == 0) return;
            foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                List<ParliamentClan> clans = null;
                bool changed = false;
                foreach (SituationDef d in All)
                {
                    if (!IsActive(k, d)) continue;
                    if (!Available(d)) Clear(k, d);
                    else if (!d.monthly) continue;
                    else if (Advance(k, d, clans ??= Parliament.Clans(k))) clans = null;
                    changed = true;
                }
                if (changed) Refresh(k);
            }
        }

        internal static void Tick(Kingdom pKingdom)
        {
            List<ParliamentClan> clans = null;
            foreach (SituationDef d in All)
            {
                Expire(pKingdom, d);
                if (!Available(d))
                {
                    if (IsActive(pKingdom, d)) Clear(pKingdom, d);
                }
                else if (d.drive != null) d.drive(pKingdom);
                else if (IsActive(pKingdom, d))
                {
                    if (!d.monthly && Advance(pKingdom, d, clans ??= Parliament.Clans(pKingdom))) clans = null;
                }
                else if (d.trigger != null && d.trigger(pKingdom) && Start(pKingdom, d)) clans = null;
            }
            Refresh(pKingdom);
        }

        internal static void Drive(Kingdom pKingdom, SituationDef pDef, float pProgress)
        {
            if (!IsActive(pKingdom, pDef))
            {
                pKingdom.data.set(KeySince(pDef), Date.getCurrentYear());
                pKingdom.data.removeLong(KeyBy(pDef));
            }
            pProgress = Mathf.Clamp(pProgress, LeftEnd, RightEnd);
            pKingdom.data.set(KeyProgress(pDef), pProgress);
            Draw(pKingdom, pDef, pProgress);
        }

        internal static void DriveEnd(Kingdom pKingdom, SituationDef pDef, bool pRight, bool pRecord)
        {
            if (!IsActive(pKingdom, pDef)) return;
            if (pRecord) Record(pKingdom, pDef, null, pRight, -1);
            Clear(pKingdom, pDef);
        }

        internal static void ForceEnd(Kingdom pKingdom, SituationDef pDef, bool pRight, string pOutcome = null)
        {
            if (!IsActive(pKingdom, pDef)) return;
            List<ParliamentClan> clans = Parliament.Clans(pKingdom);
            ParliamentClan by = Initiator(pKingdom, pDef, clans);
            bool right = pRight && by != null && (pDef.fail == null || !pDef.fail(pKingdom, by));
            int force = pOutcome != null && Outcomes(pDef, right) != null ? System.Array.FindIndex(Outcomes(pDef, right), o => o.id == pOutcome) : -1;
            End(pKingdom, pDef, by != null ? Tally(pKingdom, pDef, clans, by) : null, by, right, force);
        }

        internal static void SetProgress(Kingdom pKingdom, SituationDef pDef, float pProgress)
        {
            pKingdom.data.set(KeyProgress(pDef), pProgress);
            Draw(pKingdom, pDef, pProgress);
            Refresh(pKingdom);
        }
    }
}
