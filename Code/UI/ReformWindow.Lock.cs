using NeoModLoader.General;
using UnityEngine;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    // 不适用改革的国家：上栏压暗且不可选中，下栏改为开放条件。设计见设计稿「改革未开放 · 小国与附庸」
    public static partial class ReformWindow
    {
        const string VassalIcon = "ui/Icons/vd_power_make_vassal";
        const float LockIconSize = 36f, LockBoxH = 34f, LockBoxIcon = 18f, LockTextX = 33f, LockPadR = 11f;
        static readonly Color PipOff = Hex("#2a2c25"), DomLocked = Hex("#a8a392");

        static bool _locked;

        static bool AnyReform()
        {
            for (int d = 0; d < Reforms.DomainCount; d++)
                for (int s = 0; s < 2; s++)
                    if (Reforms.Level(_kingdom, d, s) > 0) return true;
            return false;
        }

        // 只可悬停查看效果；已推行的保留暗金框
        static void LockedCard(RectTransform pRow, ReformLevel pLevel, int pDom, int pSide, int pLv, ReformState pState, float pX, float pY)
        {
            RectTransform card = Sliced(pRow, "ui/special/windowInnerSlicedRound", pX, pY, CardW, CardH);
            bool done = pState == ReformState.Done;
            RectTransform content = Face(card, pLevel, pDom, done ? 0.85f : 0.42f, done ? 0.3f : 0.15f);
            Text(content, Tags(pLevel), 4f, 17f, CardW - 6f, 10f, 5, Muted, TextAnchor.MiddleLeft);
            if (done) Straight(card, 0.55f, 1f);
            CardTip(card, pDom, pSide, pLv, pState, pState == ReformState.Locked ? 0f : Reforms.Coverage(_kingdom, pDom, pSide, pLv));
        }

        static void LockPanel()
        {
            _live = null;
            Sliced(_body, "ui/special/windowInnerSliced", PadX, PanelY, RowW, PanelH);
            bool paused = AnyReform();
            float h = LockIconSize + 4f + 16f + (paused ? 13f : 0f) + 9f + LockBoxH, y = PanelY + (PanelH - h) / 2f;
            Icon(_body, ParliamentWindow.LockIcon, (W - LockIconSize) / 2f, y, LockIconSize);
            y += LockIconSize + 4f;
            Text(_body, LM.Get(paused ? "vd_rf_lock_paused" : "vd_rf_lock_title"), PadX, y, RowW, 16f, 12, Gold, TextAnchor.MiddleCenter);
            y += 16f;
            if (paused)
            {
                Text(_body, LM.Get("vd_rf_lock_kept"), PadX, y + 1f, RowW, 12f, 7, Muted, TextAnchor.MiddleCenter);
                y += 13f;
            }
            y += 9f;
            Kingdom lord = Vassals.GetOverlord(_kingdom);
            if (lord != null) VassalCondition(lord, y);
            else SizeCondition(y);
        }

        static RectTransform LockBox(float pX, float pY, float pTextW, string pIcon)
        {
            RectTransform box = Rect(_body, pX, pY, LockTextX + pTextW + LockPadR, LockBoxH, RowBack);
            box.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor = Edge;
            Icon(box, pIcon, 8f, (LockBoxH - LockBoxIcon) / 2f, LockBoxIcon);
            return box;
        }

        static void VassalCondition(Kingdom pLord, float pY)
        {
            string goal = LM.Get("vd_rf_lock_independent"), now = LM.Get("vd_rf_lock_lord").Replace("$lord$", pLord.data.name);
            float w = Mathf.Max(Measure(goal, 8), Measure(now, 7));
            RectTransform box = LockBox((W - LockTextX - w - LockPadR) / 2f, pY, w, VassalIcon);
            Text(box, goal, LockTextX, 5f, w, 12f, 8, Ink, TextAnchor.MiddleLeft);
            Text(box, now, LockTextX, 18f, w, 11f, 7, Muted, TextAnchor.MiddleLeft);
        }

        static void SizeCondition(float pY)
        {
            int need = Cycle.EmpireCities, have = Mathf.Min(_kingdom.countCities(), need);
            string goal = LM.Get("vd_rf_lock_cities").Replace("$n$", need.ToString()), count = have + " / " + need;
            string or = LM.Get("vd_rf_lock_or"), vassal = LM.Get("vd_rf_lock_vassals");
            float w = Mathf.Max(86f, Measure(goal, 8) + 14f + Measure(count, 8)), vw = Measure(vassal, 8), ow = Measure(or, 8) + 16f;
            float x = (W - (w + vw + 2f * (LockTextX + LockPadR) + ow)) / 2f;

            RectTransform cities = LockBox(x, pY, w, Reforms.DomainIcons[2]);
            Text(cities, goal, LockTextX, 6f, w, 12f, 8, Ink, TextAnchor.MiddleLeft);
            Text(cities, count, LockTextX, 6f, w, 12f, 8, Gold, TextAnchor.MiddleRight);
            const float gap = 1.5f;
            float pip = (w - gap * (need - 1)) / need;
            Rect(cities, LockTextX - 0.5f, 21.5f, w + 1f, 5f, LineEdge);
            for (int i = 0; i < need; i++) Rect(cities, LockTextX + i * (pip + gap), 22f, pip, 4f, i < have ? DoneGold : PipOff);

            x += LockTextX + w + LockPadR;
            Text(_body, or, x, pY, ow, LockBoxH, 8, Muted, TextAnchor.MiddleCenter);
            RectTransform box = LockBox(x + ow, pY, vw, VassalIcon);
            Text(box, vassal, LockTextX, 0f, vw, LockBoxH, 8, Ink, TextAnchor.MiddleLeft);
        }
    }
}
