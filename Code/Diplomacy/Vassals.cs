using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    public static class Vassals
    {
        public const string KeyOverlord = "vd_overlord_id";
        const int OverlordOpinion = 30;
        public const string KeyWarLord = "vd_indep_lord";
        public const string KeyWarRebel = "vd_indep_rebel";

        public static void Init()
        {
            OpinionAsset sameWars = AssetManager.opinion_library.get("opinion_same_wars");
            if (sameWars != null) sameWars.calc = Safety.Opinion(Sys.Vassal, "共同敌人", SameWarsOpinion, sameWars.calc);
            Core.Upsert(AssetManager.opinion_library, new OpinionAsset
            {
                id = "opinion_vd_overlord",
                translation_key = "opinion_vd_overlord",
                calc = Safety.Opinion(Sys.Vassal, "宗主好感", (pMain, pTarget) => GetOverlord(pMain) == pTarget ? OverlordOpinion : 0)
            });
        }

        static int SameWarsOpinion(Kingdom pMain, Kingdom pTarget)
        {
            if (pMain.isEnemy(pTarget)) return 0;
            if (GetOverlord(pMain) != pTarget) return pMain.isInWarOnSameSide(pTarget) ? 50 : 0;
            foreach (War war in pMain.getWars())
            {
                if (!war.hasEnded() && war.isMainDefender(pMain) && war.isDefender(pTarget)) return 50;
            }
            return 0;
        }

        public static Kingdom Find(long pId)
        {
            if (pId < 0) return null;
            Kingdom k = World.world.kingdoms.getCivOrWildViaID(pId);
            return k != null && k.isAlive() && k.isCiv() ? k : null;
        }

        public static Kingdom GetOverlord(Kingdom pKingdom)
        {
            if (pKingdom == null || pKingdom.data == null) return null;
            pKingdom.data.get(KeyOverlord, out long id, -1L);
            if (id < 0) return null;
            Kingdom lord = Find(id);
            if (lord == null) Clear(pKingdom);
            return lord;
        }

        public static bool IsVassal(Kingdom pKingdom) => GetOverlord(pKingdom) != null;

        // 原版 AI 发起结盟密谋按强制处理，会绕过 canJoin 先创建密谋再于下次检查作废，需从候选池提前移除
        public static void RemoveAlliancePlots(Actor pActor, ListPool<PlotAsset> pPool)
        {
            if (!IsVassal(pActor.kingdom)) return;
            pPool.RemoveAll(p => p == PlotsLibrary.alliance_create || p.id == "alliance_join");
        }

        public static List<Kingdom> GetVassals(Kingdom pLord)
        {
            var list = new List<Kingdom>();
            if (pLord == null) return list;
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (k != pLord && GetOverlord(k) == pLord) list.Add(k);
            }
            return list;
        }

        public static bool HasVassals(Kingdom pLord)
        {
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (k != pLord && GetOverlord(k) == pLord) return true;
            }
            return false;
        }

        public static Kingdom Root(Kingdom pKingdom) => GetOverlord(pKingdom) ?? pKingdom;

        public static bool SameBloc(Kingdom a, Kingdom b)
        {
            if (a == null || b == null || a == b) return false;
            return Root(a) == Root(b);
        }

        public static int BlocCities(Kingdom pLord)
        {
            int n = pLord.countCities();
            foreach (Kingdom v in GetVassals(pLord)) n += v.countCities();
            return n;
        }

        // 与原版 DiplomacyManager 计算 kingdom.power 的公式保持一致
        public static int Power(Kingdom k) => k.countTotalWarriors() * 2 + k.countCities() * 5 + 1;

        public static int BlocPower(Kingdom pLord)
        {
            int n = Power(pLord);
            foreach (Kingdom v in GetVassals(pLord)) n += Power(v);
            return n;
        }

        public static void OnKingdomRemoved(Kingdom pKingdom)
        {
            List<Kingdom> vassals = GetVassals(pKingdom);
            if (vassals.Count == 0 && !IsVassal(pKingdom)) return;
            foreach (Kingdom v in vassals) Clear(v);
            World.world.zone_calculator.dirtyAndClear();
        }

        public static void Clear(Kingdom pKingdom)
        {
            pKingdom.data.removeLong(KeyOverlord);
            Integration.Clear(pKingdom);
        }

        public static string MakeVassal(Kingdom pLord, Kingdom pVassal, float pIntegration = Integration.Tribute)
        {
            if (pLord == null || pVassal == null || pLord == pVassal || pLord.isNeutral() || pVassal.isNeutral()) return "vd_tip_invalid";
            if (IsVassal(pLord)) return "vd_tip_lord_is_vassal";
            if (HasVassals(pVassal)) return "vd_tip_vassal_has_vassals";
            if (GetOverlord(pVassal) == pLord) return "vd_tip_already";

            foreach (War war in new List<War>(pVassal.getWars()))
            {
                if (!war.isInWarWith(pVassal, pLord)) continue;
                bool mainPair = (war.isMainAttacker(pVassal) || war.isMainDefender(pVassal))
                                && (war.isMainAttacker(pLord) || war.isMainDefender(pLord));
                if (mainPair) World.world.wars.endWar(war, WarWinner.Peace);
                else war.leaveWar(pVassal);
            }

            if (pVassal.hasAlliance()) pVassal.getAlliance().leave(pVassal);

            Kingdom former = GetOverlord(pVassal);
            if (former != null) Ledger.VassalLeft(former, pVassal);
            pVassal.data.set(KeyOverlord, pLord.id);
            Ledger.VassalJoined(pLord, pVassal);
            Integration.Set(pVassal, pIntegration);
            if (Settings.GovernmentAutoEnabled) Government.Update(pVassal);

            SyncWars(pVassal, pLord);

            Refresh();
            return null;
        }

        public static string ReleaseCity(City pCity, out Kingdom pNew)
        {
            pNew = null;
            Kingdom owner = pCity?.kingdom;
            if (!owner.IsRealm()) return "vd_tip_invalid";
            if (pCity.isCapitalCity() || owner.countCities() < 2) return "vd_tip_city_is_capital";
            Kingdom lord = GetOverlord(owner) ?? owner;

            Actor ruler = pCity.hasLeader() && Feudal.CanFound(pCity.leader) ? pCity.leader : Feudal.PickFounder(pCity);
            if (ruler == null) return "vd_tip_city_empty";

            pNew = pCity.makeOwnKingdom(ruler);
            ruler.joinCity(pCity);
            return MakeVassal(lord, pNew, Integration.Granted);
        }

        public static void SyncWars(Kingdom pVassal, Kingdom pLord)
        {
            foreach (War war in new List<War>(pVassal.getWars()))
            {
                if (war.hasEnded() || war.isTotalWar()) continue;
                if (IsOwnRebellion(war, pVassal))
                {
                    SupportSuppression(war, pVassal, pLord);
                    continue;
                }
                bool sameSide = (war.isAttacker(pVassal) && war.isAttacker(pLord))
                                || (war.isDefender(pVassal) && war.isDefender(pLord));
                if (!sameSide) war.removeFromWar(pVassal, true);
            }
            foreach (War war in new List<War>(pLord.getWars()))
            {
                if (war.hasEnded() || war.isTotalWar() || war.hasKingdom(pVassal)) continue;
                if (war.isAttacker(pLord)) { if (Integration.JoinsOffensive(war, pVassal)) war.joinAttackers(pVassal); }
                else if (war.isDefender(pLord)) war.joinDefenders(pVassal);
            }
        }

        // 原版叛乱战争中，失去城市的原属国作为主攻方
        public static bool IsOwnRebellion(War pWar, Kingdom pVassal) =>
            pWar.getAsset() == WarTypeLibrary.rebellion && pWar.isMainAttacker(pVassal);

        public static void SupportSuppression(War pWar, Kingdom pVassal, Kingdom pLord)
        {
            if (pWar.hasKingdom(pLord) || !Integration.JoinsOffensive(pWar, pVassal)) return;
            pWar.joinAttackers(pLord);
        }

        public static void SyncAllWars()
        {
            foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
            {
                Kingdom lord = GetOverlord(k);
                if (lord != null) SyncWars(k, lord);
            }
        }

        public static void Release(Kingdom pVassal)
        {
            if (pVassal?.data == null) return;
            Ledger.VassalLeft(GetOverlord(pVassal), pVassal);
            Clear(pVassal);
            if (Settings.GovernmentAutoEnabled) Government.Update(pVassal);
            Refresh();
        }

        public static void Refresh()
        {
            World.world.wars.warStateChanged();
            Kingdom.cache_enemy_check.clear();
            World.world.zone_calculator.dirtyAndClear();
        }
    }
}
