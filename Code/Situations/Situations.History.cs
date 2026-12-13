using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    public class SituationEnded
    {
        public int year, since;
        public bool right;
        public int outcome = -1;
        public string by;
        public string desc;
        public string result;
        public readonly int[] picks = new int[Situations.StageCount];
    }

    public static partial class Situations
    {
        public const int KeepYears = 20;

        static string KeyEnd(SituationDef pDef, string pPart) => pDef.id + "_end_" + pPart;

        public static string Desc(Kingdom pKingdom, SituationDef pDef)
        {
            string text = Text(pKingdom, pDef.desc?.Invoke(pKingdom) ?? pDef.id + "_desc");
            return pDef.format != null ? pDef.format(pKingdom, text) : text;
        }

        static void Record(Kingdom pKingdom, SituationDef pDef, ParliamentClan pBy, bool pRight, int pOutcome)
        {
            pKingdom.data.set(KeyEnd(pDef, "desc"), Desc(pKingdom, pDef));
            pKingdom.data.removeString(KeyEnd(pDef, "result"));
            pKingdom.data.set(KeyEnd(pDef, "outcome"), pOutcome);
            pKingdom.data.get(KeySince(pDef), out int since, Date.getCurrentYear());
            pKingdom.data.set(KeyEnd(pDef, "year"), Date.getCurrentYear());
            pKingdom.data.set(KeyEnd(pDef, "since"), since);
            pKingdom.data.set(KeyEnd(pDef, "right"), pRight);
            pKingdom.data.set(KeyEnd(pDef, "by"), pBy != null ? pBy.clan.name : "");
            for (int s = 0; s < StageCount; s++)
            {
                pKingdom.data.get(KeyPick(pDef, s), out int at, -1);
                pKingdom.data.set(KeyEnd(pDef, "pick" + s), at);
            }
        }

        public static SituationEnded Ended(Kingdom pKingdom, SituationDef pDef)
        {
            pKingdom.data.get(KeyEnd(pDef, "year"), out int year, -1);
            if (year < 0 || Date.getCurrentYear() - year > KeepYears) return null;
            var e = new SituationEnded { year = year };
            pKingdom.data.get(KeyEnd(pDef, "since"), out e.since, year);
            pKingdom.data.get(KeyEnd(pDef, "right"), out e.right, false);
            pKingdom.data.get(KeyEnd(pDef, "by"), out e.by, "");
            pKingdom.data.get(KeyEnd(pDef, "desc"), out e.desc, "");
            pKingdom.data.get(KeyEnd(pDef, "result"), out e.result, "");
            pKingdom.data.get(KeyEnd(pDef, "outcome"), out e.outcome, -1);
            for (int s = 0; s < StageCount; s++) pKingdom.data.get(KeyEnd(pDef, "pick" + s), out e.picks[s], -1);
            return e;
        }

        public static SituationPick EndedPick(SituationDef pDef, SituationEnded pEnded, int pStage)
        {
            SituationPick[] picks = pDef.stages[pStage];
            int at = pEnded.picks[pStage];
            return picks != null && at >= 0 && at < picks.Length ? picks[at] : null;
        }

        public static SituationOutcome EndedOutcome(SituationDef pDef, SituationEnded pEnded)
        {
            SituationOutcome[] list = Outcomes(pDef, pEnded.right);
            return list != null && pEnded.outcome >= 0 && pEnded.outcome < list.Length ? list[pEnded.outcome] : null;
        }

        static readonly string[] EndParts = { "year", "since", "right", "by", "desc", "result", "outcome", "pick0", "pick1", "pick2" };

        // 仅在结局回调中调用（此时落幕记录已写入、局势角色尚未清理）；pPairs 为占位符与值交替
        public static void SetResult(Kingdom pKingdom, SituationDef pDef, string pKey, params string[] pPairs)
        {
            string text = Text(pKingdom, pKey);
            for (int i = 0; i + 1 < pPairs.Length; i += 2) text = text.Replace(pPairs[i], pPairs[i + 1] ?? "");
            pKingdom.data.set(KeyEnd(pDef, "result"), text);
        }

        static void Expire(Kingdom pKingdom, SituationDef pDef)
        {
            pKingdom.data.get(KeyEnd(pDef, "year"), out int year, -1);
            if (year < 0 || Date.getCurrentYear() - year <= KeepYears) return;
            foreach (string part in EndParts)
            {
                string key = KeyEnd(pDef, part);
                pKingdom.data.removeInt(key);
                pKingdom.data.removeBool(key);
                pKingdom.data.removeString(key);
            }
        }
    }
}
