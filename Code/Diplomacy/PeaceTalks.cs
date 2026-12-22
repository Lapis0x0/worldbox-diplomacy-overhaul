using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityPools;

namespace DiplomacyOverhaul
{
    public enum Treaty
    {
        None = 0,
        White = 1,
        Reparations = 2,
        Cession = 3,
        Submission = 4
    }

    public static class PeaceTalks
    {
        const string KeyCities = "vd_cities_", KeyCapital = "vd_capital_";
        const string KeyLastCheck = "vd_last_check";
        const string KeyTreaty = "vd_treaty";
        const string KeyTreatyAttackers = "vd_treaty_att";
        const string KeyTreatyCeded = "vd_treaty_ceded";
        const string KeyTreatyPaid = "vd_treaty_paid";
        const string KeyShame = "vd_shame_", KeyShameTime = "vd_shame_t_";

        const float CityWeight = 80f, CapitalWeight = 20f, PowerWeight = 10f;
        const float ExpectBase = 40f, ExpectAggression = 100f, ExpectYear = 4f, ExpectLosses = 40f;
        static float TierReparations => Tune.TierReparations.Value;
        static float TierCession => Tune.TierCession.Value;
        static float TierSubmission => Tune.TierSubmission.Value;
        static int MinYears => Tune.PeaceMinYears.Int;
        static int ReparationRate => Tune.ReparationRate.Int;
        const int CessionExtraRate = 10;
        const float CedeChance = 0.5f, CedeChanceMax = 0.9f;
        const int ShameReparations = 20, ShameCession = 40;
        const float ShameYears = 10f;
        internal const float ReparationsWin = 2f, ReparationsLoss = -4f;
        const int PaidShown = 4;

        public static PlotAsset plot_peace;

        public static void Init()
        {
            plot_peace = Core.Upsert(AssetManager.plots_library, new PlotAsset
            {
                id = "vd_peace_talks",
                is_basic_plot = true,
                path_icon = "plots/icons/plot_stop_war",
                group_id = "diplomacy",
                min_level = 1,
                money_cost = 5,
                can_be_done_by_king = true,
                check_target_war = true,
                requires_diplomacy = true,
                check_is_possible = pActor => Settings.PeaceEnabled && PickWar(pActor, false) != null,
                check_can_be_forced = pActor => PickWar(pActor, true) != null,
                try_to_start_advanced = (pActor, pAsset, pForced) =>
                {
                    // 原版 AI 发起密谋时亦传入 pForced = true，先按常规条件筛选，失败再放宽（供编辑器强制发起）
                    War war = PickWar(pActor, false) ?? PickWar(pActor, true);
                    if (war == null) return false;
                    Plot plot = World.world.plots.newPlot(pActor, pAsset, pForced);
                    plot.target_war = war;
                    return true;
                },
                check_should_continue = pActor =>
                {
                    War war = pActor.plot?.target_war;
                    return war != null && !war.hasEnded() && CanTalk(war, pActor.kingdom);
                },
                action = pActor =>
                {
                    War war = pActor.plot?.target_war;
                    if (war == null || war.hasEnded()) return false;
                    Conclude(war, pActor.kingdom);
                    return true;
                }
            });
            if (!AssetManager.plots_library.basic_plots.Contains(plot_peace))
                AssetManager.plots_library.basic_plots.Add(plot_peace);
            Motives.Register(plot_peace, Sys.Peace, Motive);

            Core.Upsert(AssetManager.opinion_library, new OpinionAsset
            {
                id = "opinion_vd_shame",
                translation_key = "opinion_vd_shame",
                calc = Safety.Opinion(Sys.Peace, "屈辱好感", (pMain, pTarget) => -Shame(pMain, pTarget))
            });
        }

        static bool Eligible(War pWar) => pWar != null && !pWar.hasEnded() && !pWar.isTotalWar()
                                          && pWar.main_attacker != null && pWar.main_defender != null;

        static bool IsMain(War pWar, Kingdom pKingdom) => pWar.isMainAttacker(pKingdom) || pWar.isMainDefender(pKingdom);

        static Kingdom Opponent(War pWar, Kingdom pKingdom) => pWar.isAttacker(pKingdom) ? pWar.main_defender : pWar.main_attacker;

        static bool CanTalk(War pWar, Kingdom pKingdom)
        {
            if (pKingdom == null || !pWar.isAttacker(pKingdom) && !pWar.isDefender(pKingdom)) return false;
            if (IsMain(pWar, pKingdom)) return true;
            Kingdom lord = Vassals.GetOverlord(pKingdom);
            return lord == null || !pWar.onTheSameSide(pKingdom, lord);
        }

        public static void RecordJoin(War pWar, Kingdom pKingdom)
        {
            if (pWar?.data == null || pKingdom == null || pWar.isTotalWar()) return;
            pWar.data.get(KeyCities + pKingdom.id, out int cities, -1);
            if (cities >= 0) return;
            pWar.data.set(KeyCities + pKingdom.id, pKingdom.countCities());
            pWar.data.set(KeyCapital + pKingdom.id, pKingdom.hasCapital() ? pKingdom.capital.id : -1L);
        }

        static float Lost(War pWar, Kingdom pKingdom)
        {
            RecordJoin(pWar, pKingdom);
            pWar.data.get(KeyCities + pKingdom.id, out int start, 0);
            if (start <= 0) return 0f;
            return Mathf.Clamp01((start - pKingdom.countCities()) / (float)start);
        }

        static bool CapitalTaken(War pWar, Kingdom pKingdom)
        {
            pWar.data.get(KeyCapital + pKingdom.id, out long id, -1L);
            if (id < 0) return false;
            City c = World.world.cities.get(id);
            if (c == null || !c.isAlive() || c.kingdom == null) return false;
            return pWar.isAttacker(pKingdom) ? pWar.isDefender(c.kingdom) : pWar.isAttacker(c.kingdom);
        }

        public static float Score(War pWar, Kingdom pKingdom)
        {
            if (!Eligible(pWar)) return 0f;
            Kingdom other = Opponent(pWar, pKingdom);
            float score = (Lost(pWar, other) - Lost(pWar, pKingdom)) * CityWeight;
            if (CapitalTaken(pWar, other)) score += CapitalWeight;
            if (CapitalTaken(pWar, pKingdom)) score -= CapitalWeight;
            float mine = Vassals.Power(pKingdom), theirs = Vassals.Power(other);
            score += (mine - theirs) / (mine + theirs) * PowerWeight;
            return Mathf.Clamp(score, -100f, 100f);
        }

        public static float Expectation(War pWar, Kingdom pLeader)
        {
            float aggression = pLeader?.king != null && pLeader.king.isAlive() ? Motives.Stat(pLeader.king, Motives.Aggression) : 0.2f;
            float start = Mathf.Min(ExpectBase + ExpectAggression * aggression, 100f);
            bool attackers = pWar.isAttacker(pLeader);
            int dead = attackers ? pWar.getDeadAttackers() : pWar.getDeadDefenders();
            int alive = attackers ? pWar.countAttackersWarriors() : pWar.countDefendersWarriors();
            float losses = dead + alive > 0 ? dead / (float)(dead + alive) : 0f;
            return Mathf.Max(0f, start - pWar.getAge() * ExpectYear - losses * ExpectLosses);
        }

        static Treaty TierOf(float pGap)
        {
            if (pGap >= TierSubmission && Tune.Submission.On) return Treaty.Submission;
            if (pGap >= TierCession && Tune.Cession.On) return Treaty.Cession;
            if (pGap >= TierReparations) return Treaty.Reparations;
            return Treaty.White;
        }

        static War PickWar(Actor pActor, bool pForced)
        {
            Kingdom k = pActor.kingdom;
            if (k == null) return null;
            War best = null;
            float bestMotive = -1f;
            foreach (War war in k.getWars())
            {
                if (!Eligible(war) || !CanTalk(war, k) || !war.getAsset().can_end_with_plot) continue;
                if (!pForced && war.getAge() < MinYears) continue;
                if (Running(war, k)) continue;
                float m = WarMotive(war, k, pActor);
                if (m > bestMotive) { best = war; bestMotive = m; }
            }
            return best;
        }

        static bool Running(War pWar, Kingdom pKingdom)
        {
            foreach (Plot plot in World.world.plots)
            {
                if (!plot.isActive() || !plot.isSameType(plot_peace) || plot.target_war != pWar) continue;
                Kingdom by = plot.getAuthor()?.kingdom;
                if (by == pKingdom || (by != null && IsMain(pWar, by) && IsMain(pWar, pKingdom))) return true;
            }
            return false;
        }

        static float WarMotive(War pWar, Kingdom pKingdom, Actor pKing)
        {
            float score = Score(pWar, pKingdom);
            float gap = Mathf.Abs(score);
            if (score >= 0f) return gap >= Expectation(pWar, pKingdom) ? 2f : 0f;
            float urgency = Mathf.Min(gap / 40f * pWar.getAge() / 5f, 2f);
            return urgency * Motives.Personality(pKing, Motives.Stat(pKing, Motives.Diplomacy), false);
        }

        static float Motive(Actor pActor)
        {
            War war = PickWar(pActor, false);
            return war == null ? 0f : WarMotive(war, pActor.kingdom, pActor);
        }

        public static void RemoveVanillaStopWar(ListPool<PlotAsset> pPool)
        {
            if (!Settings.PeaceEnabled) return;
            pPool.RemoveAll(p => p.id == "attacker_stop_war");
        }

        static readonly List<Kingdom> _sides = new List<Kingdom>();

        // 原版国王轮询密谋频率较低，按年直接触发和谈检查以避免停战长期延误
        public static void YearlyCheck(War pWar)
        {
            if (!Settings.PeaceEnabled || !Eligible(pWar) || !pWar.getAsset().can_end_with_plot) return;
            double now = World.world.getCurWorldTime();
            pWar.data.get(KeyLastCheck, out float last, -1f);
            if (last >= 0 && now - last < Clock.YearLength) return;
            pWar.data.set(KeyLastCheck, (float)now);
            if (pWar.getAge() < MinYears) return;

            _sides.Clear();
            _sides.AddRange(pWar.getAttackers());
            _sides.AddRange(pWar.getDefenders());
            foreach (Kingdom k in _sides)
            {
                Actor king = k.king;
                if (king == null || !king.isAlive() || king.hasPlot() || !CanTalk(pWar, k) || Running(pWar, k)) continue;
                if (!plot_peace.checkIsPossible(king)) continue;
                float m = WarMotive(pWar, k, king);
                if (m <= 0f || !Randy.randomChance(m / (m + 1f))) continue;
                Plot plot = World.world.plots.newPlot(king, plot_peace, false);
                plot.target_war = pWar;
            }
            _sides.Clear();
        }

        static void Conclude(War pWar, Kingdom pKingdom)
        {
            if (!Eligible(pWar) || !CanTalk(pWar, pKingdom)) return;
            Kingdom other = Opponent(pWar, pKingdom);
            float score = Score(pWar, pKingdom);
            Kingdom winner = score >= 0f ? pKingdom : other;
            Kingdom loser = score >= 0f ? other : pKingdom;
            float gap = Mathf.Abs(score);
            if (gap < Expectation(pWar, winner)) return;
            Treaty treaty = TierOf(gap);
            if (!IsMain(pWar, pKingdom) && winner == pKingdom && treaty > Treaty.Reparations) treaty = Treaty.Reparations;
            Settle(pWar, winner, loser, treaty);
        }

        public static Treaty TreatyOf(War pWar)
        {
            if (pWar?.data == null) return Treaty.None;
            pWar.data.get(KeyTreaty, out int t, 0);
            return (Treaty)t;
        }

        internal static void Settle(War pWar, Kingdom winner, Kingdom loser, Treaty pTreaty)
        {
            bool whole = IsMain(pWar, winner) && IsMain(pWar, loser);
            bool attackersWin = pWar.isAttacker(winner);
            Kingdom attacker = attackersWin ? winner : loser, defender = attackersWin ? loser : winner;
            Vector2 where = loser.hasCapital() ? loser.capital.last_city_center : Vector2.zero;
            if (whole)
            {
                pWar.data.set(KeyTreaty, (int)pTreaty);
                pWar.data.set(KeyTreatyAttackers, attackersWin ? 1 : 0);
            }
            else
            {
                pWar.leaveWar(IsMain(pWar, winner) ? loser : winner);
                if (Safety.On(Sys.Cycle)) Cycle.OnSeparatePeace(winner, loser, pTreaty);
            }

            if (pTreaty == Treaty.White)
            {
                if (whole) World.world.wars.endWar(pWar, WarWinner.Peace);
                WorldLogs.Add(WorldLogs.PeaceWhite, where, loser.king, new[] { attacker.data.name, defender.data.name },
                    new[] { attacker, defender });
                return;
            }

            int rate = ReparationRate + (pTreaty == Treaty.Reparations ? 0 : CessionExtraRate);
            string paid = Reparations(loser, winner, rate);
            if (whole) pWar.data.set(KeyTreatyPaid, paid);

            Kingdom lord = Vassals.Root(winner);
            bool submit = pTreaty == Treaty.Submission && lord != loser;
            if (submit) AbsorbProvinces(loser);
            List<Kingdom> vassals = Vassals.GetVassals(loser);
            // 不允许附庸链：称臣前先剥离败方原有附庸，随后逐一裁定转属或独立
            if (submit) foreach (Kingdom v in vassals) Vassals.Clear(v);

            if (whole) World.world.wars.endWar(pWar, attackersWin ? WarWinner.Attackers : WarWinner.Defenders);

            int ceded = 0;
            if (pTreaty >= Treaty.Cession && lord != loser)
            {
                foreach (Kingdom v in vassals)
                {
                    if (!v.isAlive()) continue;
                    if (Takes(lord, loser, v, submit))
                    {
                        Vassals.Clear(v);
                        if (Vassals.MakeVassal(lord, v, Integration.Tribute) == null)
                        {
                            ceded++;
                            WorldLogs.Add(WorldLogs.Ceded, v.hasCapital() ? v.capital.last_city_center : where, v.king,
                                new[] { v.data.name, lord.data.name }, new[] { v, lord });
                            continue;
                        }
                    }
                    if (submit) Vassals.Release(v);
                }
            }
            if (whole) pWar.data.set(KeyTreatyCeded, ceded);

            if (submit && Vassals.MakeVassal(lord, loser, Integration.Conquered) == null)
            {
                WorldLogs.Add(WorldLogs.Capitulated, where, loser.king, new[] { loser.data.name, lord.data.name }, new[] { loser, lord });
            }
            else
            {
                AddShame(loser, winner, pTreaty == Treaty.Reparations ? ShameReparations : ShameCession);
                WorldLogs.Add(pTreaty == Treaty.Reparations ? WorldLogs.PeaceReparations : WorldLogs.PeaceCession, where, loser.king,
                    new[] { loser.data.name, winner.data.name }, new[] { loser, winner });
            }
        }

        static void AbsorbProvinces(Kingdom pLoser)
        {
            foreach (Kingdom v in Vassals.GetVassals(pLoser))
            {
                if (!v.isAlive() || !Integration.IsProvince(v)) continue;
                Vector2 location = v.hasCapital() ? v.capital.last_city_center : Vector2.zero;
                string name = v.data.name;
                if (CityActions.Annex(pLoser, v) != null) continue;
                WorldLogs.Add(WorldLogs.DirectRule, location, pLoser.king, new[] { pLoser.data.name, name }, new[] { pLoser, pLoser });
            }
        }

        static bool Takes(Kingdom pLord, Kingdom pLoser, Kingdom pVassal, bool pSubmit)
        {
            CyclePhase phase = Cycle.Get(pLord);
            if (phase == CyclePhase.Decline || phase == CyclePhase.Collapse) return false;
            if (!Borders(pVassal, pLord, pSubmit ? pLoser : null)) return false;
            Actor king = pLord.king;
            float chance = king != null && king.isAlive()
                ? CedeChance * Motives.Personality(king, Motives.Stat(king, Motives.Diplomacy), true)
                : CedeChance;
            return Randy.randomChance(Mathf.Min(chance, CedeChanceMax));
        }

        static bool Borders(Kingdom pVassal, Kingdom pLord, Kingdom pAlso)
        {
            foreach (City c in pVassal.getCities())
            {
                foreach (City n in c.neighbours_cities)
                {
                    if (n.kingdom == null || n.kingdom == pVassal) continue;
                    if (n.kingdom == pAlso || Vassals.Root(n.kingdom) == pLord) return true;
                }
            }
            return false;
        }

        static string Reparations(Kingdom pLoser, Kingdom pWinner, int pRate)
        {
            int paid = Treasury.Take(pLoser, Treasury.Get(pLoser) * pRate / 100);
            Ledger.Record(pLoser, Ledger.Flow.ReparationsPaid, paid);
            Ledger.Log(pLoser, "vd_ledger_reparations_paid", pWinner.data.name, -paid);
            foreach (City city in pLoser.getCities())
            {
                int take = city.getResourcesAmount("gold") * pRate / 100;
                if (take <= 0) continue;
                city.takeResource("gold", take);
                paid += take;
            }
            Treasury.Add(pWinner, paid);
            Ledger.Record(pWinner, Ledger.Flow.Reparations, paid);
            Ledger.Log(pWinner, "vd_ledger_reparations", pLoser.data.name, paid);
            return "gold:" + paid;
        }

        static void AddShame(Kingdom pLoser, Kingdom pWinner, int pAmount)
        {
            DiplomacyRelation rel = World.world.diplomacy.getRelation(pLoser, pWinner);
            rel.data.set(KeyShame + pLoser.id, pAmount);
            rel.data.set(KeyShameTime + pLoser.id, (float)World.world.getCurWorldTime());
        }

        static int Shame(Kingdom pMain, Kingdom pTarget)
        {
            DiplomacyRelation rel = World.world.diplomacy.getRelation(pMain, pTarget);
            rel.data.get(KeyShame + pMain.id, out int amount, 0);
            if (amount <= 0) return 0;
            rel.data.get(KeyShameTime + pMain.id, out float since, 0f);
            float years = (float)((World.world.getCurWorldTime() - since) / Clock.YearLength);
            if (years >= ShameYears)
            {
                rel.data.removeInt(KeyShame + pMain.id);
                rel.data.removeFloat(KeyShameTime + pMain.id);
                return 0;
            }
            return Mathf.RoundToInt(amount * (1f - years / ShameYears));
        }

        public static bool MandateDelta(War pWar, bool pWon, out float pDelta)
        {
            pDelta = pWon ? ReparationsWin : ReparationsLoss;
            return TreatyOf(pWar) == Treaty.Reparations;
        }

        static string SideName(War pWar, bool pAttackers) => LocalizedTextManager.getText(pAttackers ? "vd_side_attackers" : "vd_side_defenders");
        static string SideColor(War pWar, bool pAttackers) => pAttackers ? pWar.getAttackersColorTextString() : pWar.getDefendersColorTextString();

        public static string ScoreText(War pWar, out string pColor)
        {
            float score = Eligible(pWar) ? Score(pWar, pWar.main_attacker) : 0f;
            int gap = Mathf.RoundToInt(Mathf.Abs(score));
            pColor = null;
            if (gap < 5) return LocalizedTextManager.getText("vd_score_even");
            bool att = score > 0f;
            pColor = SideColor(pWar, att);
            return LocalizedTextManager.getText("vd_score_lead").Replace("$side$", SideName(pWar, att)).Replace("$value$", gap.ToString());
        }

        public static Kingdom TalksBy(War pWar)
        {
            foreach (Plot plot in World.world.plots)
            {
                if (plot.isActive() && plot.isSameType(plot_peace) && plot.target_war == pWar) return plot.getAuthor()?.kingdom;
            }
            return null;
        }

        public static string TreatyText(War pWar)
        {
            Treaty t = TreatyOf(pWar);
            if (t == Treaty.None) return null;
            if (t == Treaty.Cession)
            {
                pWar.data.get(KeyTreatyCeded, out int n, 0);
                if (n > 0) return LocalizedTextManager.getText("vd_treaty_cession").Replace("$count$", n.ToString());
                return LocalizedTextManager.getText("vd_treaty_reparations");
            }
            return LocalizedTextManager.getText("vd_treaty_" + t.ToString().ToLower());
        }

        public static string PaidText(War pWar)
        {
            pWar.data.get(KeyTreatyPaid, out string raw, null);
            if (string.IsNullOrEmpty(raw)) return null;
            var items = new List<KeyValuePair<string, int>>();
            foreach (string item in raw.Split(';'))
            {
                string[] kv = item.Split(':');
                if (kv.Length == 2 && int.TryParse(kv[1], out int n)) items.Add(new KeyValuePair<string, int>(kv[0], n));
            }
            items.Sort((a, b) => a.Key == "gold" ? -1 : b.Key == "gold" ? 1 : b.Value.CompareTo(a.Value));
            var parts = new List<string>();
            for (int i = 0; i < items.Count && i < PaidShown; i++)
            {
                ResourceAsset res = AssetManager.resources.get(items[i].Key);
                parts.Add((res != null ? res.getTranslatedName() : items[i].Key) + " " + items[i].Value);
            }
            if (parts.Count == 0) return null;
            string text = string.Join("、", parts);
            return items.Count > PaidShown ? LocalizedTextManager.getText("vd_paid_more").Replace("$list$", text) : text;
        }
    }

    [HarmonyPatch(typeof(War), nameof(War.update))]
    static class Patch_WarUpdate
    {
        static void Postfix(War __instance)
        {
            if (!Safety.On(Sys.Peace)) return;
            try { PeaceTalks.YearlyCheck(__instance); }
            catch (Exception e) { Safety.Fail(Sys.Peace, "和谈检查", e); }
        }
    }

    [HarmonyPatch(typeof(WarWindow), nameof(WarWindow.showStatsRows))]
    static class Patch_WarWindow
    {
        static void Postfix(WarWindow __instance)
        {
            if (!Safety.On(Sys.Peace)) return;
            try
            {
                War war = SelectedMetas.selected_war;
                if (war == null || war.isTotalWar()) return;
                if (war.hasEnded())
                {
                    string treaty = PeaceTalks.TreatyText(war);
                    if (treaty != null) __instance.showStatRow("vd_row_treaty", treaty, MetaType.None, -1L, "iconWar");
                    return;
                }
                string score = PeaceTalks.ScoreText(war, out string color);
                if (color != null) __instance.showStatRow("vd_row_war_score", score, color, MetaType.None, -1L, pColorText: true, "iconAttackRate");
                else __instance.showStatRow("vd_row_war_score", score, MetaType.None, -1L, "iconAttackRate");
                Kingdom talks = PeaceTalks.TalksBy(war);
                if (talks != null) __instance.showStatRow("vd_row_peace_talks", talks.data.name, MetaType.Kingdom, talks.getID(), "iconKingdom");
            }
            catch (Exception e) { Safety.Fail(Sys.Peace, "战争窗口", e); }
        }
    }

    [HarmonyPatch(typeof(TooltipLibrary), "showWar")]
    static class Patch_WarTooltip
    {
        static void Postfix(Tooltip pTooltip, TooltipData pData)
        {
            if (!Safety.On(Sys.Peace)) return;
            try
            {
                War war = pData?.war;
                if (war == null || war.isTotalWar()) return;
                if (war.hasEnded())
                {
                    string treaty = PeaceTalks.TreatyText(war);
                    if (treaty == null) return;
                    pTooltip.addLineBreak();
                    pTooltip.addLineText("vd_row_treaty", treaty);
                    string paid = PeaceTalks.PaidText(war);
                    if (paid != null) pTooltip.addLineText("vd_row_paid", paid);
                    return;
                }
                pTooltip.addLineBreak();
                pTooltip.addLineText("vd_row_war_score", PeaceTalks.ScoreText(war, out string color), color);
                Kingdom talks = PeaceTalks.TalksBy(war);
                if (talks != null) pTooltip.addLineText("vd_row_peace_talks", talks.data.name, talks.getColor().color_text);
            }
            catch (Exception e) { Safety.Fail(Sys.Peace, "战争提示", e); }
        }
    }
}
