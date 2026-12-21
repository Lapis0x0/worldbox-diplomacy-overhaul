using System;
using ai.behaviours;
using HarmonyLib;

namespace DiplomacyOverhaul
{
    public static class Offices
    {
        const string KeyClan = "vd_leader_clan";
        const string KeyMerit = "vd_merit_leader";
        const string KeyLeader = "vd_leader_id";
        const string KeyInherited = "vd_leader_inherited";

        public static bool FindLeader(City pCity)
        {
            if (pCity.hasLeader())
            {
                Remember(pCity);
                return true;
            }
            Kingdom k = pCity.kingdom;
            if (pCity.isGettingCaptured() || k == null || !k.isAlive()) return true;
            int policy = Policies.Value(k, Policies.Office);
            Actor pick = policy == Policies.Hereditary ? Heir(pCity) : policy == Policies.Merit ? Best(pCity) : null;
            if (pick == null) return true;
            if (pick.city != pCity) pick.stopBeingWarrior();
            pick.joinCity(pCity);
            pCity.setLeader(pick, true);
            if (policy == Policies.Merit) pCity.data.set(KeyMerit, pick.data.id);
            return false;
        }

        // 原版新任城主可能尚未归属氏族（下一周期才会创建），仅在已有氏族时记录
        static void Remember(City pCity)
        {
            Actor leader = pCity.leader;
            if (!leader.hasClan()) return;
            pCity.data.get(KeyClan, out long id, -1L);
            pCity.data.get(KeyLeader, out long was, -1L);
            if (was != leader.data.id)
            {
                // 城主更替时记下新任是否与前任同氏族，供改革「世袭特权」判定
                pCity.data.set(KeyLeader, leader.data.id);
                pCity.data.set(KeyInherited, was >= 0 && id == leader.clan.id);
            }
            if (id != leader.clan.id) pCity.data.set(KeyClan, leader.clan.id);
        }

        public static bool Inherited(City pCity)
        {
            if (pCity?.data == null || !pCity.hasLeader()) return false;
            pCity.data.get(KeyLeader, out long id, -1L);
            if (id != pCity.leader.data.id) return false;
            pCity.data.get(KeyInherited, out bool v, false);
            return v;
        }

        static Actor Heir(City pCity)
        {
            pCity.data.get(KeyClan, out long id, -1L);
            if (id < 0) return null;
            Clan clan = World.world.clans.get(id);
            if (clan == null || clan.isRekt()) return null;
            using var pool = new ListPool<Actor>();
            foreach (Actor a in clan.units)
            {
                if (a == null || !a.isUnitFitToRule() || a.isKing() || a.isCityLeader()) continue;
                if (a.city == null || a.city.kingdom != pCity.kingdom) continue;
                pool.Add(a);
            }
            if (pool.Count == 0) return null;
            if (pCity.hasCulture()) return ListSorters.getUnitSortedByAgeAndTraits(pool, pCity.culture);
            pool.Sort(ListSorters.sortUnitByAgeOldFirst);
            return pool[0];
        }

        static Actor Best(City pCity)
        {
            Actor best = null;
            int bestScore = -1;
            foreach (City city in pCity.kingdom.getCities())
            {
                foreach (Actor a in city.getUnits())
                {
                    if (!a.isUnitFitToRule() || !a.isAdult() || a.isKing() || a.isCityLeader()) continue;
                    int score = a.stewardship + a.intelligence;
                    if (best == null || score > bestScore || (score == bestScore && a.getAge() > best.getAge()))
                    {
                        best = a;
                        bestScore = score;
                    }
                }
            }
            return best;
        }

        public static bool IsMeritAppointee(City pCity)
        {
            if (pCity.isCapitalCity() || pCity.leader == null || !pCity.leader.isAlive()) return false;
            pCity.data.get(KeyMerit, out long id, -1L);
            return id == pCity.leader.data.id;
        }
    }

    [HarmonyPatch(typeof(CityBehCheckLeader), "checkFindLeader")]
    static class Patch_FindLeader
    {
        static bool Prefix(City pCity)
        {
            if (!Safety.On(Sys.Government)) return true;
            try { return Offices.FindLeader(pCity); }
            catch (Exception e) { Safety.Fail(Sys.Government, "挑选城主", e); return true; }
        }
    }
}
