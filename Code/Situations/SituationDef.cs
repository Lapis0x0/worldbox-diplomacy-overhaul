using System;
using System.Collections.Generic;

namespace DiplomacyOverhaul
{
    public class SituationPick
    {
        public string id;
        public int loyalty;
        public int damage;
        public int efficiency;
        public int threshold;
        public bool turn;
    }

    public class SituationPressure
    {
        public string id;
        public Func<Kingdom, int, float> value;
    }

    public class SituationOutcome
    {
        public string id;
        // 发起氏族已消亡时 by 为 null；发起方落败或强制结束时 tally 可能为 null
        public Func<Kingdom, ParliamentClan, SituationTally, float> score;
        public Action<Kingdom, ParliamentClan> apply;
    }

    public class SituationDef : Issue
    {
        public string id;
        public string icon, leftIcon, rightIcon;
        public float[] stageEdges;
        public float years = 6f;
        public bool monthly;
        public float start = 20f;
        public float favor = 0.5f;
        // 针对掌权氏族的局势：掌权氏族不按议席施加推力，其余势力按对其好感反向取态
        public bool againstCrown;

        public Func<bool> enabled;
        public Func<Kingdom, bool> trigger;
        public string[] actors;
        public Func<Kingdom, List<ParliamentClan>, ParliamentClan> initiator;
        // 允许无议席氏族作为发起方，自身不输出推力
        public bool outsider;
        public Action<Kingdom, ParliamentClan> onLeft, onRight;
        public Func<Kingdom, string> desc;
        public SituationOutcome[] leftOutcomes, rightOutcomes;
        // 先于发起方消亡判定，by 可能为 null
        public Func<Kingdom, ParliamentClan, bool> moot;
        public Func<Kingdom, ParliamentClan, bool> fail;
        // 暂停本轮推进（不判 fail 与结局）；前提校验统一放在 moot/fail/hold，结局回调仅负责执行
        public Func<Kingdom, bool> hold;
        // 外部系统驱动：跳过推力公式，自行维护启停、进度与结算
        public Action<Kingdom> drive;
        // 自定义各方态度（范围 [-1, 1]，右端为正）；指定后跳过政见/好感与集团合并
        public Func<Kingdom, ParliamentClan, List<ParliamentClan>, float> attitude;
        // 每轮动态重算发起方；指定后忽略开局记录的支系，返回 null 时局势作废
        public Func<Kingdom, List<ParliamentClan>, ParliamentClan> current;
        public bool settle = true;
        public Func<Kingdom, string, string> format;

        public readonly List<SituationPressure> pressures = new List<SituationPressure>();
        public SituationPick[][] stages = new SituationPick[Situations.StageCount][];
        public float[] pushes = { 0.05f, 0.1f, 0.15f };
        public float[] floors;

        public SituationDef() { count = 2; }
    }
}
