using System;
using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    // 与当前世界绑定的缓存：创建时登记，读档或新建世界时统一清空。
    // 原版销毁对象后复用同一实例，isRekt 与 data 判空均不能证明旧引用仍指向原对象，跨帧缓存须存 id 并在使用时查取
    public static class WorldCache
    {
        static readonly List<Action> _clears = new List<Action>();

        public static Dictionary<TKey, TValue> Map<TKey, TValue>()
        {
            var map = new Dictionary<TKey, TValue>();
            _clears.Add(map.Clear);
            return map;
        }

        public static HashSet<T> Set<T>()
        {
            var set = new HashSet<T>();
            _clears.Add(set.Clear);
            return set;
        }

        public static List<T> List<T>()
        {
            var list = new List<T>();
            _clears.Add(list.Clear);
            return list;
        }

        // 单值状态在静态构造或 Init 中登记
        public static void OnClear(Action pClear) => _clears.Add(pClear);

        internal static void Clear()
        {
            foreach (Action clear in _clears)
            {
                try { clear(); }
                catch (Exception e) { Isolation.Report("清空世界缓存", e); }
            }
        }
    }
}
