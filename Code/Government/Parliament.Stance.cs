using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static partial class Parliament
    {
        public static Faction FactionOf(float pX, float pY)
        {
            if (pY >= 0f) return pX < 0f ? Faction.Royalist : Faction.Reformist;
            return pX < 0f ? Faction.Aristocrats : Faction.Republican;
        }

        class StanceContext
        {
            public readonly Kingdom kingdom;
            public readonly float meanLogAge;
            public readonly Vector2 capital;
            public readonly float farthest;
            public float meanAge = 35f;
            public readonly List<Clan> vassalClans = new List<Clan>();

            public StanceContext(Kingdom pKingdom, List<ParliamentClan> pClans)
            {
                kingdom = pKingdom;
                float sum = 0f;
                foreach (ParliamentClan pc in pClans) sum += LogAge(pc.clan);
                meanLogAge = pClans.Count > 0 ? sum / pClans.Count : 0f;
                foreach (Kingdom v in Vassals.GetVassals(pKingdom)) vassalClans.Add(RulingClan(v));
                if (!pKingdom.hasCapital()) return;
                capital = pKingdom.capital.last_city_center;
                foreach (City city in pKingdom.getCities()) farthest = Mathf.Max(farthest, Vector2.Distance(city.last_city_center, capital));
            }

            public void Ages(List<ParliamentClan> pClans)
            {
                float sum = 0f;
                int n = 0;
                foreach (ParliamentClan pc in pClans)
                {
                    if (pc.voice == null || !pc.voice.isAlive()) continue;
                    sum += pc.voice.getAge();
                    n++;
                }
                if (n > 0) meanAge = sum / n;
            }
        }

        // 加 10 年平滑项，防止新建氏族在取对数时产生极端偏移
        static float LogAge(Clan pClan) => Mathf.Log(Date.getYearsSince(pClan.data.created_time) + 10f);

        static void Situation(Kingdom pKingdom, ParliamentClan pClan, StanceContext pContext)
        {
            pClan.voice = VoiceOf(pKingdom, pClan);
            int n = pClan.cities.Count;
            if (n == 0) return;
            float coast = 0f, foreign = 0f, distance = 0f;
            int merit = 0;
            foreach (City city in pClan.cities)
            {
                if (HasDocks(city)) coast++;
                foreign += Foreign(city);
                distance += Vector2.Distance(city.last_city_center, pContext.capital);
                if (Offices.IsMeritAppointee(city)) merit++;
            }
            pClan.coast = coast / n;
            pClan.foreign = foreign / n;
            pClan.far = pClan.ruling || pContext.farthest <= 0f ? 0f : Mathf.Clamp01(distance / n / pContext.farthest);
            pClan.promoted = (float)merit / n;
            int kin = 0;
            foreach (Clan clan in pContext.vassalClans)
                if (clan == pClan.clan) kin++;
            pClan.kin = kin == 0 ? 0f : (float)kin / pContext.vassalClans.Count;
        }

        static Actor VoiceOf(Kingdom pKingdom, ParliamentClan pClan)
        {
            if (pClan.ruling && pKingdom.hasKing() && pKingdom.king.isAlive()) return pKingdom.king;
            if (!pClan.cadet)
            {
                Actor chief = pClan.clan.getChief();
                if (chief != null && chief.isAlive() && chief.kingdom == pKingdom) return chief;
            }
            Actor best = null;
            int bestSeats = -1;
            foreach (City city in pClan.cities)
            {
                if (city.leader == null || !city.leader.isAlive()) continue;
                int seats = CitySeats(city);
                if (seats > bestSeats) { best = city.leader; bestSeats = seats; }
            }
            return best;
        }

        static bool HasDocks(City pCity)
        {
            foreach (Building b in pCity.buildings)
                if (b.component_docks != null && !b.isRekt()) return true;
            return false;
        }

        static readonly Dictionary<long, (int year, float share)> _foreign = WorldCache.Map<long, (int, float)>();

        public static float Foreign(City pCity)
        {
            int year = Date.getCurrentYear();
            if (_foreign.TryGetValue(pCity.id, out var cached) && cached.year == year) return cached.share;
            Kingdom k = pCity.kingdom;
            float sum = 0f;
            int n = 0;
            foreach (Actor a in pCity.units)
            {
                if (a == null || !a.isAlive()) continue;
                int differ = 0;
                if (k.culture != null && a.culture != k.culture) differ++;
                if (k.religion != null && a.religion != k.religion) differ++;
                if (k.language != null && a.language != k.language) differ++;
                sum += differ / 3f;
                n++;
            }
            float share = n > 0 ? sum / n : 0f;
            _foreign[pCity.id] = (year, share);
            return share;
        }

        public static float KingdomForeign(Kingdom pKingdom)
        {
            float sum = 0f;
            int n = 0;
            foreach (City city in pKingdom.getCities())
            {
                sum += Foreign(city);
                n++;
            }
            return n > 0 ? sum / n : 0f;
        }

        const float Inherit = 1f / 3f;
        const float MembersWeight = 0.25f;

        public struct StanceParts
        {
            public float lineage, voiceX, members, styleX;
            public float near, voiceY, styleY;
            // base：各项之和截断后的值，即不计神意时的立场
            public float baseX, baseY, godX, godY, x, y;
        }

        static void Stance(ParliamentClan pClan, StanceContext pContext)
        {
            StanceParts p = Parts(pClan, pContext);
            pClan.x = p.x;
            pClan.y = p.y;
            pClan.faction = FactionOf(pClan.x, pClan.y);
        }

        static StanceParts Parts(ParliamentClan pClan, StanceContext pContext)
        {
            Clan clan = pClan.clan;
            float sum = 0f;
            int n = 0;
            foreach (Actor a in clan.units)
            {
                if (a == null || !a.isAlive() || a.kingdom != pContext.kingdom) continue;
                sum += Temper(a);
                if (++n >= 50) break;
            }
            var p = new StanceParts
            {
                members = MembersWeight * (n > 0 ? sum / n : 0f),
                lineage = -0.6f * Mathf.Clamp((LogAge(clan) - pContext.meanLogAge) / Mathf.Log(4f), -1f, 1f),
                near = (0.6f - 1.2f * pClan.far) * Spread(pContext.kingdom),
                styleX = HouseStyle(clan.id, 1),
                styleY = HouseStyle(clan.id, 2)
            };
            (p.voiceX, p.voiceY) = VoicePart(pClan, pContext);
            p.baseX = Mathf.Clamp(p.lineage + p.voiceX + p.members + p.styleX, -1f, 1f);
            p.baseY = Mathf.Clamp(p.near + p.voiceY + p.styleY, -1f, 1f);
            Branch b = pClan.branch;
            p.godX = b != null ? b.gx : 0f;
            p.godY = b != null ? b.gy : 0f;
            p.x = Mathf.Clamp(p.baseX + p.godX, -1f, 1f);
            p.y = Mathf.Clamp(p.baseY + p.godY, -1f, 1f);
            return p;
        }

        // 供界面展示立场构成；pClans 为 Clans 的结果，pClan 须取自其中
        public static StanceParts Breakdown(Kingdom pKingdom, List<ParliamentClan> pClans, ParliamentClan pClan)
        {
            var context = new StanceContext(pKingdom, pClans);
            context.Ages(pClans);
            return Parts(pClan, context);
        }

        // 写入神意，使立场落在 (pX, pY)
        public static void SetGod(ParliamentClan pClan, StanceParts pParts, float pX, float pY)
        {
            Branch b = pClan.branch;
            if (b == null) return;
            b.gx = Mathf.Clamp(pX - pParts.baseX, -2f, 2f);
            b.gy = Mathf.Clamp(pY - pParts.baseY, -2f, 2f);
            Branches.SaveVoice(b);
        }

        static float Spread(Kingdom pKingdom) => Mathf.Clamp01((pKingdom.countCities() - 1) / 4f);

        // 此处仅做只读推算，不写回支系；实际持久化在年结算 RecordVoices 中完成
        static (float x, float y) VoicePart(ParliamentClan pClan, StanceContext pContext)
        {
            Branch b = pClan.branch;
            Actor v = pClan.voice;
            if (v == null || !v.isAlive()) return b != null ? (b.x, b.y) : (0f, 0f);
            if (b != null && b.voice == v.data.id) return (b.x, b.y);
            float nx = VoiceRadical(v, pContext.meanAge), ny = VoiceCentral(v, pClan.ruling);
            return b != null && b.voice >= 0 ? (b.x + (nx - b.x) * Inherit, b.y + (ny - b.y) * Inherit) : (nx, ny);
        }

        static void RecordVoices(Kingdom pKingdom, List<ParliamentClan> pClans)
        {
            StanceContext context = null;
            foreach (ParliamentClan pc in pClans)
            {
                Branch b = pc.branch;
                if (b == null || pc.voice == null || !pc.voice.isAlive() || b.voice == pc.voice.data.id) continue;
                if (context == null)
                {
                    context = new StanceContext(pKingdom, pClans);
                    context.Ages(pClans);
                }
                (b.x, b.y) = VoicePart(pc, context);
                if (b.voice >= 0)
                {
                    b.voiceSince = Date.getCurrentYear();
                    Relations.NewVoice(b);
                }
                b.voice = pc.voice.data.id;
                Branches.SaveVoice(b);
            }
        }

        public static int VoiceYears(ParliamentClan pClan)
        {
            Branch b = pClan.branch;
            if (b == null) return int.MaxValue;
            if (b.voice >= 0 && pClan.voice != null && b.voice != pClan.voice.data.id) return 0;
            return b.voiceSince < 0 ? int.MaxValue : Date.getCurrentYear() - b.voiceSince;
        }

        static float Temper(Actor pActor)
        {
            float t = 0f;
            if (pActor.hasTrait("ambitious")) t += 0.6f;
            if (pActor.hasTrait("hotheaded")) t += 0.4f;
            if (pActor.hasTrait("deceitful")) t += 0.2f;
            if (pActor.hasTrait("content")) t -= 0.6f;
            if (pActor.hasTrait("honest")) t -= 0.3f;
            if (pActor.hasTrait("paranoid")) t -= 0.3f;
            return t;
        }

        internal static float VoiceRadical(Actor pVoice, float pMeanAge)
        {
            float t = Temper(pVoice);
            if (pVoice.stats["personality_rationality"] < 0f) t *= 2f;
            return t - Mathf.Clamp((pVoice.getAge() - pMeanAge) / 40f, -1f, 1f) * 0.4f;
        }

        internal static float VoiceCentral(Actor pVoice, bool pRuling)
        {
            float c = 0f;
            if (pVoice.hasTrait("paranoid")) c += 0.3f;
            if (pVoice.hasTrait("ambitious")) c += pRuling ? 0.4f : -0.4f;
            return c;
        }

        // 原版仅对国王与城主计算性格，此处对氏族代表沿用原版判定规则
        internal static string Personality(Actor pActor)
        {
            if (pActor == null || !pActor.isAlive()) return "balanced";
            float diplomacy = pActor.stats["diplomacy"], stewardship = pActor.stats["stewardship"];
            string id = "balanced";
            float top = diplomacy;
            if (diplomacy > stewardship) id = "diplomat";
            else if (diplomacy < stewardship)
            {
                id = "administrator";
                top = stewardship;
            }
            if (pActor.stats["warfare"] > top) id = "militarist";
            return id;
        }

        internal static bool Has(Actor pActor, string pTrait) => pActor != null && pActor.isAlive() && pActor.hasTrait(pTrait);

        static float HouseStyle(long pClanId, int pSalt)
        {
            ulong h = (ulong)pClanId * 0x9E3779B97F4A7C15UL + (ulong)pSalt * 0xC2B2AE3D27D4EB4FUL;
            h ^= h >> 29;
            h *= 0xBF58476D1CE4E5B9UL;
            h ^= h >> 32;
            return ((h % 1000UL) / 999f - 0.5f) * 0.8f;
        }
    }
}
