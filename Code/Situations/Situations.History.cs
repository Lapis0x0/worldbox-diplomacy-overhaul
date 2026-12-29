using System.Collections.Generic;
using Newtonsoft.Json;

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
        public int[] picks = new int[Situations.StageCount];
    }

    public static partial class Situations
    {
        public const int KeepYears = 50;

        static string KeyEnd(SituationDef pDef, string pPart) => pDef.id + "_end_" + pPart;
        static string KeyPast(SituationDef pDef) => pDef.id + "_past";

        public static string Desc(Kingdom pKingdom, SituationDef pDef)
        {
            string text = Text(pKingdom, pDef.desc?.Invoke(pKingdom) ?? pDef.id + "_desc");
            return pDef.format != null ? pDef.format(pKingdom, text) : text;
        }

        static void Record(Kingdom pKingdom, SituationDef pDef, ParliamentClan pBy, bool pRight, int pOutcome)
        {
            Archive(pKingdom, pDef);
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

        // 最近一次落幕存于 _end_ 各键，再次落幕时转入 _past（由旧到新的 JSON 列表）
        static void Archive(Kingdom pKingdom, SituationDef pDef)
        {
            SituationEnded last = Ended(pKingdom, pDef);
            if (last == null)
            {
                pKingdom.data.removeString(KeyPast(pDef));
                return;
            }
            List<SituationEnded> past = Past(pKingdom, pDef);
            past.Add(last);
            pKingdom.data.set(KeyPast(pDef), JsonConvert.SerializeObject(past));
        }

        static List<SituationEnded> Past(Kingdom pKingdom, SituationDef pDef)
        {
            pKingdom.data.get(KeyPast(pDef), out string raw, "");
            if (string.IsNullOrEmpty(raw)) return new List<SituationEnded>();
            List<SituationEnded> list = JsonConvert.DeserializeObject<List<SituationEnded>>(raw);
            int now = Date.getCurrentYear();
            list.RemoveAll(e => now - e.year > KeepYears);
            return list;
        }

        // 保留期内的全部落幕记录，由旧到新
        public static List<SituationEnded> History(Kingdom pKingdom, SituationDef pDef)
        {
            SituationEnded last = Ended(pKingdom, pDef);
            if (last == null) return new List<SituationEnded>();
            List<SituationEnded> list = Past(pKingdom, pDef);
            list.Add(last);
            return list;
        }

        // 落幕记录的变化标记，供界面判断是否重建
        public static string HistoryKey(Kingdom pKingdom, SituationDef pDef)
        {
            pKingdom.data.get(KeyEnd(pDef, "year"), out int year, -1);
            pKingdom.data.get(KeyPast(pDef), out string raw, "");
            return year + "," + (raw?.Length ?? 0);
        }

        // 最近一次落幕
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
            pKingdom.data.removeString(KeyPast(pDef));
        }
    }
}
