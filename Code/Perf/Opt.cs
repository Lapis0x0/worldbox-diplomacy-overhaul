using System.Collections.Generic;
using System.Reflection;

namespace DiplomacyOverhaul.Perf
{
    public static class Opt
    {
        public static bool verify = false;
        public static bool edges_incremental = true;
        public static bool favorites_cache = true;
        public static bool visual_throttle = true;
        public static bool wild_buildings_lazy = true;
        public static bool city_buildings_partial = true;
        public static bool enemy_search_noalloc = true;
        public static bool stats_container_pool = true;
        public static bool sim_zones_buildings = true;
        public static bool history_hud_cap = true;

        public static IEnumerable<FieldInfo> All()
        {
            foreach (FieldInfo field in typeof(Opt).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (field.FieldType == typeof(bool)) yield return field;
        }

        public static bool Set(string pName, bool pValue)
        {
            bool found = false;
            foreach (FieldInfo field in All())
            {
                if (pName == "all" ? field.Name == nameof(verify) : field.Name != pName) continue;
                field.SetValue(null, pValue);
                found = true;
            }
            return found;
        }

        public static string Describe()
        {
            var parts = new List<string>();
            foreach (FieldInfo field in All()) parts.Add(field.Name + "=" + ((bool)field.GetValue(null) ? "on" : "off"));
            return string.Join(" ", parts);
        }
    }
}
