using System;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 行政效率：中央的政令能不能贯彻到地方，0–100，50 是原版的样子。不单独存，每次由各项来源加出来：
    // 基础 50，加上选官制度、领地制度两项政策，再加上局势抽中的候选（党争）。低于 50 时城主上缴的税有一部分收不上来，国库置办军械、营建要多花钱；
    // 高于 50 时原版的治理城市上限放宽、军械和营建省钱。天命的治理里有一项跟着它走（Cycle.Govern）
    public static class Efficiency
    {
        public const float Neutral = 50f;
        const float PolicyStep = 5f;      // 选官制度、领地制度每偏一档
        const float LossMax = 0.9f;       // 效率 0 时上缴收不上来的比例
        const float CostUp = 0.6f;        // 效率 0 时花费 ×1.6
        const float CostDown = 0.2f;      // 效率 100 时花费 ×0.8
        const float CapStep = 8f;         // 高于 50 每这么多点城市上限 +1
        const int CapMax = 6;
        const float GovWeight = 0.15f;    // 治理里「行政」一项 = (效率 − 50) × 它

        public const string TipId = "vd_efficiency";
        const string Up = "#8FE07A", Down = "#FF8F7A";
        static readonly string[] TierColors = { "#FF5A4A", "#FFA060", "#E6E0C8", "#8FE07A", "#5FC8FF" };

        public static void Init()
        {
            Core.Upsert(AssetManager.tooltips, new TooltipAsset { id = TipId, callback = ShowTip });
        }

        // 政策偏离中间一档几档，议会关掉时政策都按中间一档算。读档早期政策还没注册时算 0
        static float Office(Kingdom pKingdom) => Offset(pKingdom, Policies.Office);

        static float Territory(Kingdom pKingdom) => Offset(pKingdom, Policies.Territory);

        static float Offset(Kingdom pKingdom, string pPolicy)
        {
            Policy p = Policies.Get(pPolicy);
            return p == null ? 0f : (p.Get(pKingdom) - Policies.Default) * PolicyStep;
        }

        public static float Value(Kingdom pKingdom)
        {
            if (pKingdom == null || pKingdom.data == null) return Neutral;
            return Mathf.Clamp(Neutral + Office(pKingdom) + Territory(pKingdom) + Situations.EfficiencyShift(pKingdom), 0f, 100f);
        }

        public static int Tier(float pValue) => Mathf.Clamp(Mathf.FloorToInt(pValue / 20f), 0, 4);

        public static string TierKey(float pValue) => "vd_eff_tier_" + Tier(pValue);

        public static string TierColor(float pValue) => TierColors[Tier(pValue)];

        // 上缴收不上来的比例
        public static float Loss(Kingdom pKingdom) => LossMax * Mathf.Max(0f, Neutral - Value(pKingdom)) / Neutral;

        // 国库出钱置办军械、营建的价钱倍数
        public static float CostFactor(Kingdom pKingdom)
        {
            float d = (Neutral - Value(pKingdom)) / Neutral;
            return 1f + (d > 0f ? CostUp : CostDown) * d;
        }

        public static int Price(Kingdom pKingdom, int pCost) => pCost <= 0 ? pCost : Mathf.Max(1, Mathf.RoundToInt(pCost * CostFactor(pKingdom)));

        // 原版治理城市上限加几座
        public static int CityBonus(Kingdom pKingdom) => Mathf.Min(CapMax, Mathf.FloorToInt(Mathf.Max(0f, Value(pKingdom) - Neutral) / CapStep));

        public static float Governance(Kingdom pKingdom) => (Value(pKingdom) - Neutral) * GovWeight;

        // 王国窗口、王国提示里只写档位，具体数值在悬停提示里
        public static string Text(Kingdom pKingdom) => LM.Get(TierKey(Value(pKingdom)));

        // 悬停提示：档位的说明，各项来源，眼下的影响
        static void ShowTip(Tooltip pTooltip, string pType, TooltipData pData)
        {
            Kingdom k = pData?.kingdom;
            if (k == null || !k.isAlive()) return;
            float v = Value(k);
            // 照原版王国提示的标题：名字一行，下面一行小字是档位，按档位上色
            pTooltip.name.text = Toolbox.coloredText(LM.Get("vd_eff"), "#F3961F") + "\n<size=7>" + Toolbox.coloredText(LM.Get(TierKey(v)), TierColor(v)) + "</size>";
            pTooltip.setDescription(LM.Get(TierKey(v) + "_info"));

            pTooltip.addLineText("vd_eff_base", Mathf.RoundToInt(Neutral).ToString());
            Source(pTooltip, k, Policies.Office, Office(k));
            Source(pTooltip, k, Policies.Territory, Territory(k));
            // 局势抽中的候选：每场局势一行，写局势的名字
            foreach (SituationDef d in Situations.All)
            {
                int v2 = Situations.EfficiencyOf(k, d);
                if (v2 != 0) pTooltip.addLineText(Situations.Text(k, d.id), (v2 > 0 ? "+" : "") + v2, v2 > 0 ? Up : Down, pLocalize: false);
            }
            pTooltip.addLineText("vd_eff_total", Mathf.RoundToInt(v).ToString(), TierColor(v));

            int cities = CityBonus(k);
            float loss = Loss(k), cost = CostFactor(k) - 1f;
            int gov = Mathf.RoundToInt(Governance(k));
            if (cities != 0 || loss > 0f || Mathf.RoundToInt(cost * 100f) != 0 || gov != 0) pTooltip.addLineBreak();
            if (cities != 0) pTooltip.addLineText("vd_eff_cities", "+" + cities, Up);
            if (loss > 0f) pTooltip.addLineText("vd_eff_loss", "-" + Mathf.RoundToInt(loss * 100f) + "%", Down);
            int pct = Mathf.RoundToInt(cost * 100f);
            if (pct != 0) pTooltip.addLineText("vd_eff_cost", (pct > 0 ? "+" : "") + pct + "%", pct > 0 ? Down : Up);
            if (gov != 0) pTooltip.addLineText("vd_eff_governance", (gov > 0 ? "+" : "") + gov, gov > 0 ? Up : Down);
            pTooltip.showStatValues();
        }

        // 一项政策来源：名字写现行选项，中间一档不列
        static void Source(Tooltip pTooltip, Kingdom pKingdom, string pPolicy, float pValue)
        {
            int v = Mathf.RoundToInt(pValue);
            if (v == 0) return;
            Policy p = Policies.Get(pPolicy);
            string name = LM.Get(p.OptionName(pKingdom, p.Get(pKingdom)));
            pTooltip.addLineText(name, (v > 0 ? "+" : "") + v, v > 0 ? Up : Down, pLocalize: false);
        }
    }

    // 原版治理城市上限：行政效率高于 50 时放宽。原版的超限扣忠诚、叛乱密谋的门槛、
    // 分封宗室、收归直辖、攻城改分封都读它，一起跟着变
    [HarmonyPatch(typeof(Kingdom), nameof(Kingdom.getMaxCities))]
    static class Patch_MaxCities
    {
        static void Postfix(Kingdom __instance, ref int __result)
        {
            if (!Safety.On(Sys.Government)) return;
            try { __result += Efficiency.CityBonus(__instance); }
            catch (Exception e) { Safety.Fail(Sys.Government, "行政效率城市上限", e); }
        }
    }
}
