using System.Collections.Concurrent;
using NeoModLoader.api;

namespace DiplomacyOverhaul
{
    public static class Settings
    {
        public static ModConfig Config;

        public const string GroupVassal = "vd_group_vassal";
        public const string GroupPeace = "vd_group_peace";
        public const string GroupGovernment = "vd_group_government";
        public const string GroupCycle = "vd_group_cycle";
        public const string GroupPerf = "vd_group_perf";
        public const string GroupParliament = "vd_group_parliament";
        public const string KeyParliament = "vd_parliament_enabled";
        public const string GroupMilitary = "vd_group_military";
        public const string KeyMilitary = "vd_military_enabled";
        public const string GroupEconomy = "vd_group_economy";
        public const string GroupDisplay = "vd_group_display";
        public const string KeyBuildings = "vd_buildings_enabled";

        public static bool FeudalEnabled => Get(GroupVassal, "vd_feudal_enabled");
        public static bool PeaceEnabled => Get(GroupPeace, "vd_peace_enabled");
        public static bool CycleEnabled => Get(GroupCycle, "vd_cycle_enabled");
        public static bool GovernmentAutoEnabled => Get(GroupGovernment, "vd_gov_auto_enabled");
        public static bool GovernmentNameEnabled => Get(GroupGovernment, "vd_gov_name_enabled");
        // 旧版「历史事件改制」总开关，仅用于配置迁移
        public const string KeyGovEvents = "vd_gov_events_enabled";
        public static bool PerfEnabled => Get(GroupPerf, "vd_perf_enabled");
        public static bool ParliamentEnabled => Get(GroupParliament, KeyParliament);
        public static bool PolicyLogEnabled => Get(GroupParliament, "vd_policy_log_enabled");
        public static bool MilitaryEnabled => Get(GroupMilitary, KeyMilitary);
        public static bool BuildingsEnabled => Get(GroupEconomy, KeyBuildings);
        public static bool BordersEnabled => Get(GroupDisplay, "vd_borders_enabled");

        // 单位更新在多个线程上读取设置，首次读取即写入缓存
        static readonly ConcurrentDictionary<string, bool> _cache = new ConcurrentDictionary<string, bool>();

        public static bool Get(string pGroup, string pId)
        {
            if (_cache.TryGetValue(pId, out bool v)) return v;
            try { v = Config[pGroup][pId].BoolVal; }
            catch { v = true; }
            _cache[pId] = v;
            return v;
        }

        public static void Set(string pGroup, string pId, bool pValue)
        {
            try
            {
                Config[pGroup][pId].SetValue(pValue);
                Config.Save();
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("[外交大修] 保存设置失败：" + pGroup + "/" + pId + " " + e.Message);
            }
            _cache[pId] = pValue;
            if (pId == KeyParliament) Parliament.OnToggle(pValue);
            if (pId == KeyMilitary) Military.OnToggle(pValue);
        }
    }
}
