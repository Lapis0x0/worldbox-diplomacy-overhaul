using System;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Efficiency
    {
        public const float Neutral = 50f;
        const float PolicyStep = 5f;
        const float LossMax = 0.9f;
        const float CostUp = 0.6f;
        const float CostDown = 0.2f;
        const float CapStep = 8f;
        const int CapMax = 6;
        const float GovWeight = 0.15f;

        public const string TipId = "vd_efficiency";
        const string Up = "#8FE07A", Down = "#FF8F7A";
        static readonly string[] TierColors = { "#FF5A4A", "#FFA060", "#E6E0C8", "#8FE07A", "#5FC8FF" };

        public static void Init()
        {
            Core.Upsert(AssetManager.tooltips, new TooltipAsset { id = TipId, callback = ShowTip });
        }

        // 默认档亦有扣减，议会关闭时须单独归零
        static float Office(Kingdom pKingdom)
        {
            Policy p = Policies.Get(Policies.Office);
            if (p == null || !Settings.ParliamentEnabled) return 0f;
            return p.Get(pKingdom) == Policies.Merit ? PolicyStep : -PolicyStep;
        }

        static float Territory(Kingdom pKingdom) => Offset(pKingdom, Policies.Territory);

        // 读档早期政策尚未注册时返回 0
        static float Offset(Kingdom pKingdom, string pPolicy)
        {
            Policy p = Policies.Get(pPolicy);
            return p == null ? 0f : (p.Get(pKingdom) - Policies.Default) * PolicyStep;
        }

        public static float Value(Kingdom pKingdom)
        {
            if (pKingdom == null || pKingdom.data == null) return Neutral;
            return Mathf.Clamp(Neutral + Office(pKingdom) + Territory(pKingdom) + Situations.EfficiencyShift(pKingdom) + Reforms.EfficiencyShift(pKingdom) + Reforms.Overreach(pKingdom), 0f, 100f);
        }

        public static int Tier(float pValue) => Mathf.Clamp(Mathf.FloorToInt(pValue / 20f), 0, 4);

        public static string TierKey(float pValue) => "vd_eff_tier_" + Tier(pValue);

        public static string TierColor(float pValue) => TierColors[Tier(pValue)];

        public static float Loss(Kingdom pKingdom) => LossMax * Mathf.Max(0f, Neutral - Value(pKingdom)) / Neutral;

        public static float CostFactor(Kingdom pKingdom)
        {
            float d = (Neutral - Value(pKingdom)) / Neutral;
            return 1f + (d > 0f ? CostUp : CostDown) * d;
        }

        public static int Price(Kingdom pKingdom, int pCost) => pCost <= 0 ? pCost : Mathf.Max(1, Mathf.RoundToInt(pCost * CostFactor(pKingdom)));

        public static int CityBonus(Kingdom pKingdom) => Mathf.Min(CapMax, Mathf.FloorToInt(Mathf.Max(0f, Value(pKingdom) - Neutral) / CapStep));

        public static float Governance(Kingdom pKingdom) => (Value(pKingdom) - Neutral) * GovWeight;

        public static string Text(Kingdom pKingdom) => LM.Get(TierKey(Value(pKingdom)));

        static void ShowTip(Tooltip pTooltip, string pType, TooltipData pData)
        {
            Kingdom k = pData?.kingdom;
            if (k == null || !k.isAlive()) return;
            float v = Value(k);
            pTooltip.name.text = Toolbox.coloredText(LM.Get("vd_eff"), "#F3961F") + "\n<size=7>" + Toolbox.coloredText(LM.Get(TierKey(v)), TierColor(v)) + "</size>";
            pTooltip.setDescription(LM.Get(TierKey(v) + "_info"));

            pTooltip.addLineText("vd_eff_base", Mathf.RoundToInt(Neutral).ToString());
            Source(pTooltip, k, Policies.Office, Office(k));
            Source(pTooltip, k, Policies.Territory, Territory(k));
            foreach (SituationDef d in Situations.All)
            {
                int v2 = Situations.EfficiencyOf(k, d);
                if (v2 != 0) pTooltip.addLineText(Situations.Text(k, d.id), (v2 > 0 ? "+" : "") + v2, v2 > 0 ? Up : Down, pLocalize: false);
            }
            int reform = Reforms.EfficiencyShift(k);
            if (reform != 0) pTooltip.addLineText("vd_eff_reform", (reform > 0 ? "+" : "") + reform, reform > 0 ? Up : Down);
            int overreach = Reforms.Overreach(k);
            if (overreach != 0) pTooltip.addLineText("vd_eff_overreach", overreach.ToString(), Down);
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

        static void Source(Tooltip pTooltip, Kingdom pKingdom, string pPolicy, float pValue)
        {
            int v = Mathf.RoundToInt(pValue);
            if (v == 0) return;
            Policy p = Policies.Get(pPolicy);
            string name = LM.Get(p.OptionName(pKingdom, p.Get(pKingdom)));
            pTooltip.addLineText(name, (v > 0 ? "+" : "") + v, v > 0 ? Up : Down, pLocalize: false);
        }
    }

    [HarmonyPatch(typeof(Kingdom), nameof(Kingdom.getMaxCities))]
    static class Patch_MaxCities
    {
        static void Postfix(Kingdom __instance, ref int __result)
        {
            if (!Safety.On(Sys.Government)) return;
            try { __result += Efficiency.CityBonus(__instance) + Reforms.MaxCitiesBonus(__instance); }
            catch (Exception e) { Safety.Fail(Sys.Government, "行政效率城市上限", e); }
        }
    }
}
