using System;
using System.Collections.Generic;
using System.IO;
using NeoModLoader.constants;
using Newtonsoft.Json;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 设置面板里能调的数值。默认值、范围、步长都写在这里；玩家改过的值单独存进 vd_tuning.json，
    // 只存和默认不同的。读取直接取 Value 字段，热路径上也只是一次字段访问
    public sealed class Knob
    {
        public readonly string id;
        public readonly float def, min, max, step;
        public readonly string unit;   // 单位的语言 key，空为无单位
        public readonly bool sign;     // 显示时带正负号（增减量）
        public float Value;
        public Action changed;

        public Knob(string pId, float pDef, float pMin, float pMax, float pStep, string pUnit = "", bool pSign = false)
        {
            id = pId; def = pDef; min = pMin; max = pMax; step = pStep; unit = pUnit; sign = pSign;
            Value = pDef;
        }

        public int Int => Mathf.RoundToInt(Value);
        // 百分比数值按 0–1 的比例用
        public float Share => Value / 100f;
        public bool Dirty => !Mathf.Approximately(Value, def);
    }

    // 开关。旧的系统开关还存在 NML 的配置里（legacyGroup 不为空），新加的和数值一起存
    public sealed class Toggle
    {
        public readonly string id, legacyGroup;
        public readonly bool def;
        bool _on;
        public Action changed;

        public Toggle(string pId, bool pDef = true, string pLegacyGroup = null)
        {
            id = pId; def = pDef; legacyGroup = pLegacyGroup; _on = pDef;
        }

        public bool On
        {
            get => legacyGroup != null ? Settings.Get(legacyGroup, id) : _on;
            set
            {
                if (legacyGroup != null) Settings.Set(legacyGroup, id, value);
                else _on = value;
            }
        }

        internal void Load(bool pOn) => _on = pOn;
        public bool Dirty => On != def;
    }

    public static partial class Tune
    {
        const string FileName = "vd_tuning.json";

        // 不写初始化器：各项定义在另一个分部文件里，分部类之间静态字段的初始化顺序不定，登记时再建
        static Dictionary<string, Knob> _knobs;
        static Dictionary<string, Toggle> _toggles;

        static Knob K(string pId, float pDef, float pMin, float pMax, float pStep, string pUnit = "", bool pSign = false)
        {
            var k = new Knob(pId, pDef, pMin, pMax, pStep, pUnit, pSign);
            (_knobs ??= new Dictionary<string, Knob>())[pId] = k;
            return k;
        }

        static Toggle T(string pId, bool pDef = true)
        {
            var t = new Toggle(pId, pDef);
            (_toggles ??= new Dictionary<string, Toggle>())[pId] = t;
            return t;
        }

        static Toggle Legacy(string pGroup, string pId)
        {
            var t = new Toggle(pId, true, pGroup);
            (_toggles ??= new Dictionary<string, Toggle>())[pId] = t;
            return t;
        }

        static string Path => System.IO.Path.Combine(Paths.ModsConfigPath, FileName);

        // Core.Start 里调用：读回玩家改过的值，热重载后同样从文件恢复
        public static void Load()
        {
            Throttle.changed = DiplomacyOverhaul.Perf.Perf.Refresh;
            HistoryCap.changed = DiplomacyOverhaul.Perf.Perf.Refresh;
            try
            {
                if (!File.Exists(Path)) return;
                var saved = JsonConvert.DeserializeObject<Dictionary<string, double>>(File.ReadAllText(Path));
                if (saved == null) return;
                foreach (var kv in saved)
                {
                    if (_knobs.TryGetValue(kv.Key, out Knob k)) k.Value = Mathf.Clamp((float)kv.Value, k.min, k.max);
                    else if (_toggles.TryGetValue(kv.Key, out Toggle t) && t.legacyGroup == null) t.Load(kv.Value != 0);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[外交大修] 读取数值设置失败，按默认值：" + e.Message);
            }
            MigrateGovEvents();
        }

        // 旧版「历史事件改制」关着的玩家：把拆出来的几个开关一起关掉，旧开关恢复成开，之后不再迁移
        static void MigrateGovEvents()
        {
            if (Settings.Get(Settings.GroupGovernment, Settings.KeyGovEvents)) return;
            foreach (Toggle t in new[] { ExtinctRepublic, Coup, Mutiny, Regency, Coronation, Vacancy }) t.Load(false);
            Settings.Set(Settings.GroupGovernment, Settings.KeyGovEvents, true);
            Save();
        }

        static void Save()
        {
            try
            {
                var saved = new Dictionary<string, double>();
                foreach (Knob k in _knobs.Values)
                    if (k.Dirty) saved[k.id] = Math.Round(k.Value, 4);
                foreach (Toggle t in _toggles.Values)
                    if (t.legacyGroup == null && t.Dirty) saved[t.id] = t.On ? 1 : 0;
                File.WriteAllText(Path, JsonConvert.SerializeObject(saved, Formatting.Indented));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[外交大修] 保存数值设置失败：" + e.Message);
            }
        }

        public static Knob FindKnob(string pId) => _knobs.TryGetValue(pId, out Knob k) ? k : null;
        public static Toggle FindToggle(string pId) => _toggles.TryGetValue(pId, out Toggle t) ? t : null;

        public static void Set(Knob pKnob, float pValue)
        {
            float v = Mathf.Clamp((float)Math.Round(pValue / pKnob.step) * pKnob.step, pKnob.min, pKnob.max);
            if (Mathf.Approximately(v, pKnob.Value)) return;
            pKnob.Value = v;
            Save();
            Notify(pKnob.changed);
        }

        public static void Set(Toggle pToggle, bool pOn)
        {
            if (pToggle.On == pOn) return;
            pToggle.On = pOn;
            if (pToggle.legacyGroup == null) Save();
            Notify(pToggle.changed);
        }

        static void Notify(Action pChanged)
        {
            try { pChanged?.Invoke(); }
            catch (Exception e) { Debug.LogWarning("[外交大修] 设置变更后刷新失败：" + e); }
        }
    }
}
