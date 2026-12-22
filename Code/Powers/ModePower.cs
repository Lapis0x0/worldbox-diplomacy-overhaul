using System;
using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 多档神力：重复点击按钮依次切换各档，末档之后取消选择；中途改选其他神力时保留档位，点击取消则回到第一档。
    // 按钮下沿以圆点标示当前档位
    public class ModePower
    {
        public string id;
        // 各档的名称键与圆点图案（原版图层按钮所用的精灵名），两档或三档
        public string[] names, dots;
        // 当前应提示的下一步操作
        public Func<string> prompt;
        public Action onSwitch;

        public int Mode { get; private set; }
        public bool Second => Mode == 1;

        static readonly Dictionary<string, ModePower> _all = new Dictionary<string, ModePower>();

        public static ModePower Register(ModePower pPower) => _all[pPower.id] = pPower;

        // 选中神力时调用
        public void Begin() => onSwitch?.Invoke();

        void Switch()
        {
            Mode++;
            onSwitch?.Invoke();
        }

        static ModePower Of(PowerButton pButton) =>
            pButton != null && pButton.godPower != null && _all.TryGetValue(pButton.godPower.id, out ModePower m) ? m : null;

        // ---- 圆点 ----

        const string DotPrefix = "vd_dot_";
        static readonly string[] DotSources = { "city_layer", "kingdom_layer", "clan_layer", "map_names" };
        // 按档数分组：两档、三档
        static readonly List<ToggleIcon>[] _dots = { new List<ToggleIcon>(), new List<ToggleIcon>() };

        // 位置与原版两档、三档图层按钮一致。选中框与按钮等大且绘制在其上方，圆点挂在选中框下才不会被遮住；
        // 选中框由全部神力共用，因此每种档数只需一组圆点
        internal static void BuildDots()
        {
            Transform frame = PowerButtonSelector.instance.buttonSelectionSprite.transform;
            for (int i = frame.childCount - 1; i >= 0; i--)
                if (frame.GetChild(i).name.StartsWith(DotPrefix)) UnityEngine.Object.DestroyImmediate(frame.GetChild(i).gameObject);
            CopyDots(_dots[0], frame, "city_layer", "toggle_1", "toggle_0");
            CopyDots(_dots[1], frame, "clan_layer", "toggle_1", "toggle_2", "toggle_0");
        }

        // 原版各档对应的节点名并不按次序排列，见 PowerButton.checkToggleIcon
        static void CopyDots(List<ToggleIcon> pDots, Transform pFrame, string pLayer, params string[] pNodes)
        {
            pDots.Clear();
            Transform layer = PowerButton.get(pLayer)?.transform;
            foreach (string node in pNodes)
            {
                Transform source = layer?.Find(node);
                if (source == null) return;
                GameObject dot = UnityEngine.Object.Instantiate(source.gameObject, pFrame);
                dot.name = DotPrefix + pNodes.Length + "_" + pDots.Count;
                dot.SetActive(false);
                pDots.Add(dot.GetComponent<ToggleIcon>());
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
            foreach (List<ToggleIcon> dots in _dots)
            {
                bool active = pMode != null && pMode.dots.Length == dots.Count;
                for (int i = 0; i < dots.Count; i++)
                {
                    if (dots[i] == null) continue;
                    ToggleIcon pattern = active ? Pattern(pMode.dots[i]) : null;
                    if (pattern != null)
                    {
                        dots[i].spriteON = pattern.spriteON;
                        dots[i].spriteOFF = pattern.spriteOFF;
                    }
                    dots[i].updateIconMultiToggle(active, active && pMode.Mode == i);
                }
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
                    if (mode.Mode == mode.names.Length - 1)
                    {
                        mode.Mode = 0;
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
                    WorldTip.instance.showToolbarText(LM.Get(mode.id) + " - " + LM.Get(mode.names[mode.Mode]), mode.prompt());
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
