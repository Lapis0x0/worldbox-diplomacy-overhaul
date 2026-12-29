using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    public static partial class Situations
    {
        // 一国正在进行的一项局势，供全球列表与地图标记使用
        public class Ongoing
        {
            public Kingdom kingdom;
            public SituationDef def;
            public float progress;
            public int months;
        }

        public static List<Ongoing> AllOngoing()
        {
            var list = new List<Ongoing>();
            if (!Settings.ParliamentEnabled || !Safety.On(Sys.Situation)) return list;
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.IsRealm()) continue;
                foreach (SituationDef d in All)
                {
                    if (!IsActive(k, d)) continue;
                    int elapsed = Elapsed(k, d);
                    list.Add(new Ongoing
                    {
                        kingdom = k,
                        def = d,
                        progress = d == Decline.Def ? Decline.Position(Cycle.Mandate(k)) : Progress(k, d),
                        months = d.monthly ? elapsed : elapsed * 12
                    });
                }
            }
            return list;
        }

        // 局势的主角：优先取局势记录的首个角色，其次为君主，再次为发起方的代表
        public static Actor Lead(Kingdom pKingdom, SituationDef pDef)
        {
            Actor lead = pDef.actors != null ? ActorOf(pKingdom, pDef, pDef.actors[0]) : null;
            if (lead != null) return lead;
            if (pKingdom.king != null && pKingdom.king.isAlive()) return pKingdom.king;
            lead = Initiator(pKingdom, pDef, Parliament.Clans(pKingdom))?.voice;
            return lead != null && lead.isAlive() ? lead : null;
        }
    }
}
