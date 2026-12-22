using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class GreatRebellion
    {
        const int MinCities = 3, MinPoints = 2;

        // 仅约束王朝周期自发触发；玩家神力不受原版叛乱世界法则限制
        public static bool LawOn => WorldLawLibrary.world_law_rebellions.isEnabled();

        // 起事城市的转移不计入天命
        internal static bool Defecting { get; private set; }

        public static int Trigger(Kingdom pKingdom)
        {
            RestoreCapital(pKingdom);
            int count = 0;
            int total = pKingdom.countCities();
            if (total >= MinCities)
            {
                var rebels = new List<Kingdom>();
                if (Tune.RiseClans.On) count += RiseClans(pKingdom, rebels);
                if (Tune.RiseCities.On) count += RiseCities(pKingdom, rebels);
            }

            War war = RebellionWar(pKingdom);
            var broke = new List<Kingdom>();
            foreach (Kingdom vassal in Tune.RiseVassals.On ? Vassals.GetVassals(pKingdom) : new List<Kingdom>())
            {
                float chance = Mathf.Clamp(90f - Integration.Get(vassal), 10f, 90f) / 100f;
                if (!Randy.randomChance(chance)) continue;
                War joined = Independence.JoinRebellion(vassal, pKingdom, war);
                if (joined == null) continue;
                war = joined;
                broke.Add(vassal);
                count++;
            }

            if (count > 0)
            {
                Cycle.OnGreatRebellion(pKingdom);
                WorldLogs.Add(WorldLogs.GreatRebellion, Regime.Location(pKingdom), pKingdom.king, new[] { pKingdom.data.name }, new[] { pKingdom });
                Independence.ReportBreaks(broke, pKingdom);
                WorldTip.showNow(LM.Get("vd_tip_great_rebellion").Replace("$kingdom$", pKingdom.data.name), false, "top");
            }
            // 大叛乱打断改革：当前议程中止、停止拨款，各城进度保留
            if (count > 0) Reforms.Interrupt(pKingdom);
            return count;
        }

        // 首都陷落时原版已清空 capital，起事筛选前须按 KingdomBehCheckCapital 的规则（建筑最多的城）补选。
        // 取 getCities：此时原版城市名单尚未重建，kingdom.cities 仍含失去的首都
        static void RestoreCapital(Kingdom pKingdom)
        {
            if (pKingdom.hasCapital() && pKingdom.capital.isAlive()) return;
            City best = null;
            foreach (City city in pKingdom.getCities())
                if (best == null || city.buildings.Count > best.buildings.Count) best = city;
            pKingdom.setCapital(best);
        }

        static void Defect(City pCity, Kingdom pRebel)
        {
            Defecting = true;
            try { pCity.joinAnotherKingdom(pRebel, false, true); }
            finally { Defecting = false; }
        }

        static int RiseClans(Kingdom pKingdom, List<Kingdom> pRebels)
        {
            List<ParliamentClan> clans = Parliament.Clans(pKingdom);
            ParliamentClan crown = clans.Find(c => c.ruling);
            if (crown == null) return 0;
            var grudges = new List<(ParliamentClan clan, int favor)>();
            foreach (ParliamentClan pc in clans)
            {
                if (pc.ruling) continue;
                int favor = Relations.Value(pc, crown);
                if (favor < 0) grudges.Add((pc, favor));
            }
            grudges.Sort((a, b) => a.favor.CompareTo(b.favor));

            int taken = 0;
            foreach (var (pc, _) in grudges)
            {
                List<City> cities = pc.cities.FindAll(c => c.kingdom == pKingdom && !c.isCapitalCity() && c.units.Count > 0);
                cities.Sort((a, b) => b.getPopulationPeople().CompareTo(a.getPopulationPeople()));
                Kingdom rebel = null;
                City seat = null;
                foreach (City city in cities)
                {
                    rebel = Rebel(city, pKingdom, city.leader);
                    if (rebel == null) continue;
                    seat = city;
                    break;
                }
                if (rebel == null) continue;
                pRebels.Add(rebel);
                taken++;
                foreach (City city in cities)
                {
                    if (city == seat || city.kingdom != pKingdom || !rebel.isAlive()) continue;
                    Defect(city, rebel);
                    taken++;
                }
            }
            return taken;
        }

        static int RiseCities(Kingdom pKingdom, List<Kingdom> pRebels)
        {
            var candidates = new List<City>();
            foreach (City city in pKingdom.getCities())
            {
                if (!city.isCapitalCity() && city.units.Count > 0) candidates.Add(city);
            }
            candidates.Sort((a, b) => a.getCachedLoyalty().CompareTo(b.getCachedLoyalty()));
            int taken = 0;
            foreach (City city in candidates)
            {
                if (city.getCachedLoyalty() >= 0 && pRebels.Count >= MinPoints) break;
                if (city.kingdom != pKingdom) continue;
                Kingdom rebel = Rebel(city, pKingdom, null);
                if (rebel == null) continue;
                pRebels.Add(rebel);
                taken++;
            }
            return taken;
        }

        internal static int RiseParty(Kingdom pKingdom, Bloc pParty, out Kingdom rebel)
        {
            rebel = null;
            var members = new List<ParliamentClan>(pParty.members);
            if (pParty.leader != null)
            {
                members.Remove(pParty.leader);
                members.Insert(0, pParty.leader);
            }
            var cities = new List<City>();
            foreach (ParliamentClan pc in members)
            {
                List<City> own = pc.cities.FindAll(c => c.kingdom == pKingdom && !c.isCapitalCity() && c.units.Count > 0);
                own.Sort((a, b) => b.getPopulationPeople().CompareTo(a.getPopulationPeople()));
                cities.AddRange(own);
            }
            City seat = null;
            foreach (City city in cities)
            {
                rebel = Rebel(city, pKingdom, city.leader);
                if (rebel == null) continue;
                seat = city;
                break;
            }
            if (rebel == null) return 0;
            int taken = 1;
            foreach (City city in cities)
            {
                if (city == seat || city.kingdom != pKingdom || !rebel.isAlive()) continue;
                city.joinAnotherKingdom(rebel, false, true);
                taken++;
            }
            return taken;
        }

        // 沿用原版 DiplomacyHelpersRebellion.startRebellion 流程但不依赖密谋
        static Kingdom Rebel(City pCity, Kingdom pOld, Actor pFounder)
        {
            Actor leader = pFounder != null && pFounder.isAdult() && !pFounder.isKing() && Feudal.CanFound(pFounder) ? pFounder : Feudal.PickFounder(pCity);
            if (leader == null) return null;
            if (leader.isCityLeader()) pCity.removeLeader();
            Kingdom rebel = pCity.makeOwnKingdom(leader, true);
            leader.joinCity(pCity);

            War war = RebellionWar(pOld);
            if (war != null) war.joinDefenders(rebel);
            // 原版会播报「宗主向叛军宣战」，起事另有日志，此处不播报
            else World.world.diplomacy.startWar(pOld, rebel, WarTypeLibrary.rebellion, false);
            return rebel;
        }

        static War RebellionWar(Kingdom pOld)
        {
            foreach (War w in pOld.getWars())
            {
                if (!w.hasEnded() && w.isMainAttacker(pOld) && w.getAsset() == WarTypeLibrary.rebellion) return w;
            }
            return null;
        }
    }
}
