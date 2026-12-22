using System;
using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 两档神力：重复点击按钮依次为第一档、第二档、取消选择；中途改选其他神力时保留档位，点击取消则回到第一档。
    // 按钮下沿以圆点标示当前档位
    public class ModePower
    {
        public string id;
        // 两档的名称键与圆点图案（原版图层按钮所用的精灵名）
        public string[] names, dots;
        // 当前应提示的下一步操作
        public Func<string> prompt;
        public Action onSwitch;

        public bool Second { get; private set; }

        static readonly Dictionary<string, ModePower> _all = new Dictionary<string, ModePower>();

        public static ModePower Register(ModePower pPower) => _all[pPower.id] = pPower;

        // 选中神力时调用
        public void Begin() => onSwitch?.Invoke();

        void Switch()
        {
            Second = true;
            onSwitch?.Invoke();
        }

        static ModePower Of(PowerButton pButton) =>
            pButton != null && pButton.godPower != null && _all.TryGetValue(pButton.godPower.id, out ModePower m) ? m : null;

        // ---- 圆点 ----

        const string DotPrefix = "vd_dot_";
        static readonly string[] DotSources = { "city_layer", "kingdom_layer", "clan_layer" };
        static readonly ToggleIcon[] _dots = new ToggleIcon[2];

        // 位置与原版两档图层按钮一致。选中框与按钮等大且绘制在其上方，圆点挂在选中框下才不会被遮住；
        // 选中框由全部神力共用，因此只需一对圆点
        internal static void BuildDots()
        {
            Transform frame = PowerButtonSelector.instance.buttonSelectionSprite.transform;
            for (int i = frame.childCount - 1; i >= 0; i--)
                if (frame.GetChild(i).name.StartsWith(DotPrefix)) UnityEngine.Object.DestroyImmediate(frame.GetChild(i).gameObject);
            Transform layer = PowerButton.get("city_layer")?.transform;
            for (int i = 0; i < 2; i++)
            {
                _dots[i] = null;
                Transform source = layer?.Find(i == 0 ? "toggle_1" : "toggle_0");
                if (source == null) continue;
                GameObject dot = UnityEngine.Object.Instantiate(source.gameObject, frame);
                dot.name = DotPrefix + i;
                dot.SetActive(false);
                _dots[i] = dot.GetComponent<ToggleIcon>();
            }
        }

        static ToggleIcon Pattern(string pName)
        {
            foreach (string source in DotSources)
            {
                PowerButton button = PowerButton.get(source);
                if (button == null) continue;
                foreach (ToggleIcon icon in button.GetComponentsInChildren<ToggleIcon>(true))
                    if (icon.spriteON != null && icon.spriteON.name == pName) return icon;
            }
            return null;
        }

        static void ShowDots(ModePower pMode)
        {
            for (int i = 0; i < 2; i++)
            {
                ToggleIcon dot = _dots[i];
                if (dot == null) continue;
                ToggleIcon pattern = pMode != null ? Pattern(pMode.dots[i]) : null;
                if (pattern != null)
                {
                    dot.spriteON = pattern.spriteON;
                    dot.spriteOFF = pattern.spriteOFF;
                }
                dot.updateIconMultiToggle(pMode != null, pMode != null && pMode.Second == (i == 1));
            }
        }

        // 原版再次点击已选神力即取消选择
        [HarmonyPatch(typeof(PowerButtonSelector), nameof(PowerButtonSelector.clickPowerButton))]
        static class Patch_Switch
        {
            static bool Prefix(PowerButtonSelector __instance, PowerButton pButton)
            {
                if (!Safety.On(Sys.Interface)) return true;
                try
                {
                    ModePower mode = Of(pButton);
                    if (mode == null || __instance.selectedButton != pButton) return true;
                    if (mode.Second)
                    {
                        mode.Second = false;
                        return true;
                    }
                    mode.Switch();
                    ShowDots(mode);
                    return false;
                }
                catch (Exception e)
                {
                    Safety.Fail(Sys.Interface, "切换神力档位", e);
                    return true;
                }
            }

            static void Postfix(PowerButtonSelector __instance, PowerButton pButton)
            {
                if (!Safety.On(Sys.Interface)) return;
                try
                {
                    ModePower mode = Of(pButton);
                    if (mode == null || __instance.selectedButton != pButton) return;
                    WorldTip.instance.showToolbarText(LM.Get(mode.id) + " - " + LM.Get(mode.names[mode.Second ? 1 : 0]), mode.prompt());
                }
                catch (Exception e) { Safety.Fail(Sys.Interface, "神力档位提示", e); }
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
                    ShowDots(Of(pButton));
                }
                catch (Exception e) { Safety.Fail(Sys.Interface, "神力档位圆点", e); }
            }
        }
    }
}
