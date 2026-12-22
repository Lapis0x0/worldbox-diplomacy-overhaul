using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 「吞并」神力：先选吞并方，再选目标。重复点击按钮依次切换为吞并城市、吞并国家、取消选择
    public static class Annexation
    {
        public const string PowerId = "vd_annex";

        internal static Kingdom _annexer;
        internal static bool _whole;

        public static void Init()
        {
            Core.Upsert(AssetManager.powers, new GodPower
            {
                id = PowerId,
                name = PowerId,
                force_map_mode = MetaType.City,
                can_drag_map = true,
                select_button_action = _ =>
                {
                    _annexer = null;
                    SetMode(false);
                    return false;
                },
                click_special_action = (pTile, _) => Click(pTile)
            });
        }

        static void SetMode(bool pWhole)
        {
            _whole = pWhole;
            AssetManager.powers.get(PowerId).force_map_mode = pWhole ? MetaType.Kingdom : MetaType.City;
        }

        static Kingdom Annexer => _annexer != null && !_annexer.isRekt() ? _annexer : null;

        static bool Click(WorldTile pTile)
        {
            Kingdom k = Powers.KingdomAt(pTile);
            if (k == null) return false;
            Kingdom annexer = Annexer;
            if (annexer == null)
            {
                _annexer = k;
                Powers.Tip(TargetTip(k));
                return false;
            }
            if (annexer == k)
            {
                _annexer = null;
                WorldTip.showNow("vd_tip_cancelled", true, "top");
                return false;
            }
            City city = pTile.zone.city;
            string cityName = city.data.name, from = k.data.name;
            bool all = _whole || k.countCities() <= 1;
            string error = all ? CityActions.Annex(annexer, k) : CityActions.TransferCity(city, annexer);
            if (error != null)
            {
                WorldTip.showNow(error, true, "top");
                return false;
            }
            // 保留吞并方，以便连续选取目标
            Powers.Tip(LM.Get(all ? "vd_tip_annexed" : "vd_tip_annexed_city").Replace("$survivor$", annexer.data.name)
                .Replace("$absorbed$", from).Replace("$city$", cityName));
            return true;
        }

        static string TargetTip(Kingdom pAnnexer) =>
            LM.Get(_whole ? "vd_tip_pick_annexed" : "vd_tip_pick_annexed_city").Replace("$kingdom$", pAnnexer.data.name);

        static bool IsMine(PowerButton pButton) => pButton != null && pButton.godPower != null && pButton.godPower.id == PowerId;

        // ---- 模式圆点 ----

        // 复制原版城市、王国图层按钮第一档的圆点
        const string FirstDot = "vd_dot_city", SecondDot = "vd_dot_kingdom";
        // 原版圆点贴着按钮下沿，会被选中框遮住
        const float DotDrop = 4f;

        internal static void AddDots(PowerButton pButton)
        {
            Transform left = PowerButton.get("city_layer")?.transform.Find("toggle_1"), right = PowerButton.get("city_layer")?.transform.Find("toggle_0");
            ToggleIcon kingdom = PowerButton.get("kingdom_layer")?.transform.Find("toggle_1")?.GetComponent<ToggleIcon>();
            if (left == null || right == null) return;
            Dot(pButton, left, FirstDot);
            ToggleIcon second = Dot(pButton, right, SecondDot);
            if (kingdom != null) second.spriteON = kingdom.spriteON;
            ShowDots(pButton, false);
        }

        static ToggleIcon Dot(PowerButton pButton, Transform pSource, string pName)
        {
            GameObject copy = Object.Instantiate(pSource.gameObject, pButton.transform);
            copy.name = pName;
            copy.GetComponent<RectTransform>().anchoredPosition += new Vector2(0f, -DotDrop);
            return copy.GetComponent<ToggleIcon>();
        }

        static void ShowDots(PowerButton pButton, bool pSelected)
        {
            pButton.transform.Find(FirstDot)?.GetComponent<ToggleIcon>()?.updateIconMultiToggle(pSelected, !_whole);
            pButton.transform.Find(SecondDot)?.GetComponent<ToggleIcon>()?.updateIconMultiToggle(pSelected, _whole);
        }

        // 原版再次点击已选神力即取消选择
        [HarmonyPatch(typeof(PowerButtonSelector), nameof(PowerButtonSelector.clickPowerButton))]
        static class Patch_SwitchMode
        {
            static bool Prefix(PowerButtonSelector __instance, PowerButton pButton)
            {
                if (!Safety.On(Sys.Interface)) return true;
                try
                {
                    if (_whole || !IsMine(pButton) || __instance.selectedButton != pButton) return true;
                    SetMode(true);
                    ShowDots(pButton, true);
                    return false;
                }
                catch (System.Exception e)
                {
                    Safety.Fail(Sys.Interface, "切换吞并范围", e);
                    return true;
                }
            }

            static void Postfix(PowerButtonSelector __instance, PowerButton pButton)
            {
                if (!Safety.On(Sys.Interface)) return;
                try
                {
                    if (!IsMine(pButton) || __instance.selectedButton != pButton) return;
                    Kingdom annexer = Annexer;
                    WorldTip.instance.showToolbarText(LM.Get(PowerId) + " - " + LM.Get(_whole ? "vd_annex_kingdom" : "vd_annex_city"),
                        annexer != null ? TargetTip(annexer) : LM.Get("vd_tip_pick_annexer"));
                }
                catch (System.Exception e) { Safety.Fail(Sys.Interface, "吞并范围提示", e); }
            }
        }

        // 选中、改选与取消选择均经过此处
        [HarmonyPatch(typeof(PowerButtonSelector), nameof(PowerButtonSelector.setPower))]
        static class Patch_Dots
        {
            static void Postfix(PowerButton pButton)
            {
                if (!Safety.On(Sys.Interface)) return;
                try
                {
                    PowerButton mine = PowerButton.get(PowerId);
                    if (mine != null) ShowDots(mine, mine == pButton);
                }
                catch (System.Exception e) { Safety.Fail(Sys.Interface, "吞并范围圆点", e); }
            }
        }
    }
}
