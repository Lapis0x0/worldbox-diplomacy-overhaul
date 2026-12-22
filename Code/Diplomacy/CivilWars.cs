using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 议会集团起兵引发的内战中，附庸按对双方的倾向选择平叛、观望或投向叛军，并逐年重估
    public static class CivilWars
    {
        public enum Side
        {
            None = -1,
            Neutral = 0,
            Loyal = 1,
            Rebel = 2
        }

        const string KeyRebel = "vd_civil_rebel";
        const string KeyWar = "vd_civil_war", KeySide = "vd_civil_side";

        const float LoyalAt = 0.4f, RebelAt = -0.4f, DefectAt = -0.9f;
        const float OpinionScale = 80f, OpinionMax = 1.5f, IntegrationScale = 60f, PolicyWeight = 0.4f, TideWeight = 0.8f;
        const float ClanTie = 0.8f, CultureTie = 0.4f, BorderTie = 0.2f, Temper = 0.3f;
        const int NamedLogs = 2;

        // 起兵过程中战争先于叛军成形，期间暂缓该宗主名下附庸的参战判定，由 Open 统一裁定
        static Kingdom _opening;

        internal static void Begin(Kingdom pLord) => _opening = pLord;
        internal static void Cancel() => _opening = null;

        internal static void Open(Kingdom pLord, Kingdom pRebel)
        {
            if (!Safety.On(Sys.Vassal) || pRebel == null || !pRebel.isAlive()) return;
            try
            {
                War war = null;
                foreach (War w in pRebel.getWars())
                    if (w.isMainAttacker(pLord) && w.isDefender(pRebel)) war = w;
                if (war == null) return;
                war.data.set(KeyRebel, pRebel.id);
                // 先对全部附庸估值再行动，结果不受遍历顺序影响
                float tide = Tide(war);
                var loyal = new List<Kingdom>();
                var rebels = new List<Kingdom>();
                foreach (Kingdom v in Vassals.GetVassals(pLord))
                {
                    if (war.hasKingdom(v)) Store(v, war, Side.Loyal);
                    else
                    {
                        Side side = Choose(Weigh(war, v, pLord, pRebel, tide), false);
                        if (side == Side.Rebel) rebels.Add(v);
                        else
                        {
                            Store(v, war, side);
                            if (side == Side.Loyal) loyal.Add(v);
                        }
                    }
                }
                foreach (Kingdom v in loyal) war.joinAttackers(v);
                rebels.RemoveAll(v => Independence.JoinRebellion(v, pLord, war) == null);
                Report(WorldLogs.CivilLoyal, WorldLogs.CivilLoyalMany, loyal, pLord);
                Report(WorldLogs.CivilRebel, WorldLogs.CivilRebelMany, rebels, pLord, pRebel);
            }
            catch (Exception e) { Safety.Fail(Sys.Vassal, "内战·附庸选边", e); }
        }

        // 仅当宗主为内战主攻方时接管附庸的参战判定，其余战争仍按整合度
        internal static bool Decides(War pWar, Kingdom pVassal, out bool pJoins)
        {
            pJoins = false;
            Kingdom lord = Vassals.GetOverlord(pVassal);
            if (lord == null) return false;
            if (lord == _opening) return true;
            if (Rebel(pWar, lord) == null) return false;
            pJoins = SideOf(pVassal, pWar) == Side.Loyal;
            return true;
        }

        public static void UpdateAll()
        {
            foreach (Kingdom v in Clock.Settling())
            {
                if (!v.isAlive() || !v.isCiv()) continue;
                Kingdom lord = Vassals.GetOverlord(v);
                if (lord == null) continue;
                War war = Of(lord, out Kingdom rebel);
                if (war == null) continue;
                Side now = SideOf(v, war);
                Side next = Choose(Weigh(war, v, lord, rebel, Tide(war)), now == Side.Loyal);
                if (next == now) continue;
                if (next == Side.Rebel)
                {
                    if (Independence.JoinRebellion(v, lord, war) != null) Report(WorldLogs.CivilRebel, null, new List<Kingdom> { v }, lord, rebel);
                    continue;
                }
                Store(v, war, next);
                if (next != Side.Loyal || war.hasKingdom(v)) continue;
                war.joinAttackers(v);
                Report(WorldLogs.CivilLoyal, null, new List<Kingdom> { v }, lord);
            }
        }

        internal static War Of(Kingdom pLord, out Kingdom pRebel)
        {
            foreach (War w in pLord.getWars())
            {
                pRebel = Rebel(w, pLord);
                if (pRebel != null) return w;
            }
            pRebel = null;
            return null;
        }

        // 起兵的叛军退出或灭亡后，由叛乱方现任主国代表
        static Kingdom Rebel(War pWar, Kingdom pLord)
        {
            if (pWar?.data == null || pWar.hasEnded() || !pWar.isMainAttacker(pLord)) return null;
            pWar.data.get(KeyRebel, out long id, -1L);
            if (id < 0) return null;
            Kingdom k = Vassals.Find(id);
            return k != null && pWar.isDefender(k) ? k : pWar.main_defender;
        }

        internal static Side SideOf(Kingdom pVassal, War pWar)
        {
            pVassal.data.get(KeyWar, out long id, -1L);
            if (id != pWar.getID()) return Side.None;
            pVassal.data.get(KeySide, out int side, 0);
            return (Side)side;
        }

        static void Store(Kingdom pVassal, War pWar, Side pSide)
        {
            pVassal.data.set(KeyWar, pWar.getID());
            pVassal.data.set(KeySide, (int)pSide);
        }

        // 已出兵平叛的附庸不再退回观望，仅在倾向跌破 DefectAt 时倒戈
        internal static Side Choose(Lean pLean, bool pCommitted)
        {
            float t = pLean.Total;
            if (pCommitted) return t <= DefectAt ? Side.Rebel : Side.Loyal;
            return t >= LoyalAt ? Side.Loyal : t <= RebelAt ? Side.Rebel : Side.Neutral;
        }

        internal struct Lean
        {
            public float opinion, integration, policy, tide, ties, temper;
            public float Total => opinion + integration + policy + tide - ties + temper;
        }

        internal static Lean Weigh(War pWar, Kingdom pVassal, Kingdom pLord, Kingdom pRebel, float pTide)
        {
            var lean = new Lean();
            lean.opinion = Mathf.Clamp(World.world.diplomacy.getOpinion(pVassal, pLord).total / OpinionScale, -OpinionMax, OpinionMax);
            lean.integration = (Integration.Get(pVassal) - 50f) / IntegrationScale;
            lean.policy = (Policies.Value(pVassal, Policies.Overlord) - 1) * PolicyWeight;
            lean.tide = pTide * TideWeight;
            lean.ties = Ties(pVassal, pLord, pRebel);
            // 按战争与附庸取定值，逐年重估时倾向只随局势变化
            lean.temper = (Integration.Hash(pWar, pVassal) / 50f - 1f) * Temper;
            return lean;
        }

        static float Ties(Kingdom pVassal, Kingdom pLord, Kingdom pRebel)
        {
            float ties = 0f;
            Clan clan = pVassal.king?.clan;
            bool kin = clan != null && pRebel.king?.clan == clan, border = false;
            foreach (City city in pRebel.getCities())
            {
                if (clan != null && city.leader?.clan == clan) kin = true;
                if (city.neighbours_kingdoms.Contains(pVassal)) border = true;
            }
            if (kin) ties += ClanTie;
            if (pVassal.culture != null && pVassal.culture == pRebel.culture && pVassal.culture != pLord.culture) ties += CultureTie;
            if (border) ties += BorderTie;
            return ties;
        }

        // 平叛方与叛乱方现有实力之差占两者之和的比例
        internal static float Tide(War pWar)
        {
            float loyal = 0f, rebels = 0f;
            foreach (Kingdom k in pWar.getAttackers()) loyal += Vassals.Power(k);
            foreach (Kingdom k in pWar.getDefenders()) rebels += Vassals.Power(k);
            return loyal + rebels > 0f ? (loyal - rebels) / (loyal + rebels) : 0f;
        }

        // 不超过 NamedLogs 个时逐一播报，更多时合并播报，各条仍写入历史
        static void Report(string pLog, string pMany, List<Kingdom> pVassals, Kingdom pLord, Kingdom pRebel = null)
        {
            bool named = pMany == null || pVassals.Count <= NamedLogs;
            foreach (Kingdom v in pVassals)
                WorldLogs.Add(pLog, Regime.Location(v), v.king,
                    pRebel == null ? new[] { v.data.name, pLord.data.name } : new[] { v.data.name, pLord.data.name, pRebel.data.name },
                    pRebel == null ? new[] { v, pLord } : new[] { v, pLord, pRebel }, named);
            if (named) return;
            string count = pVassals.Count.ToString();
            WorldLogs.Add(pMany, Regime.Location(pLord), pLord.king,
                pRebel == null ? new[] { pLord.data.name, count } : new[] { pLord.data.name, count, pRebel.data.name },
                pRebel == null ? new[] { pLord } : new[] { pLord, pLord, pRebel });
        }
    }
}
