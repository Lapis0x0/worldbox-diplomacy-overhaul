using System;
using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class BoxCommand
    {
        static readonly List<Army> _armies = WorldCache.List<Army>();

        public static void Clear() => _armies.Clear();

        public static bool On => Military.On && Tune.BoxCommand.On;

        public static bool HasBoxSelection()
        {
            foreach (Army army in _armies)
            {
                if (Powers.AliveArmy(army)) return true;
            }
            return false;
        }

        public static bool Escape()
        {
            if (_armies.Count == 0) return false;
            if (ScrollWindow.isWindowActive() || ScrollWindow.isAnimationActive()) return false;
            _armies.Clear();
            WorldTip.showNow("vd_tip_cancelled", true, "top");
            return true;
        }

        public static void SelectInBox(Vector2 pFrom, Vector2 pTo)
        {
            _armies.Clear();
            SelectedUnit.clear();
            float minX = Mathf.Min(pFrom.x, pTo.x), maxX = Mathf.Max(pFrom.x, pTo.x);
            float minY = Mathf.Min(pFrom.y, pTo.y), maxY = Mathf.Max(pFrom.y, pTo.y);
            if (maxX - minX < 2f && maxY - minY < 2f) return;

            var byKingdom = new Dictionary<Kingdom, List<Army>>();
            foreach (Army army in World.world.armies)
            {
                if (!Powers.AliveArmy(army) || Orders.KingdomOf(army) == null) continue;
                Actor lead = army.getCaptain();
                if (lead == null || lead.isRekt()) continue;
                Vector2 pos = lead.current_position;
                if (pos.x < minX || pos.x > maxX || pos.y < minY || pos.y > maxY) continue;
                Kingdom k = Orders.KingdomOf(army);
                if (!byKingdom.TryGetValue(k, out List<Army> list)) byKingdom[k] = list = new List<Army>();
                list.Add(army);
            }
            foreach (List<Army> list in byKingdom.Values)
            {
                if (list.Count > _armies.Count)
                {
                    _armies.Clear();
                    _armies.AddRange(list);
                }
            }
            if (_armies.Count > 0)
                WorldTip.showNow(LM.Get("vd_tip_box_selected").Replace("$count$", _armies.Count.ToString()), false, "top");
        }
        public static void Init()
        {
            // 原版选框仅在近景绘制，开启 render_map 使其在缩远视角可见
            QuantumSpriteAsset box = AssetManager.quantum_sprites.get("square_selection");
            if (box != null) box.render_map = true;
        }

        public static List<Army> SelectedArmies()
        {
            var result = new List<Army>();
            foreach (Army army in _armies)
            {
                if (Powers.AliveArmy(army) && Orders.KingdomOf(army) != null) result.Add(army);
            }
            if (result.Count > 0) return result;
            if (SelectedObjects.getSelectedNanoObject() is Army picked && Powers.AliveArmy(picked) && Orders.KingdomOf(picked) != null)
            {
                result.Add(picked);
                return result;
            }
            if (!SelectedUnit.isSet()) return result;
            foreach (Actor unit in SelectedUnit.getAllSelected())
            {
                Army army = unit?.army;
                if (Powers.AliveArmy(army) && Orders.KingdomOf(army) != null && !result.Contains(army)) result.Add(army);
            }
            return result;
        }

        public static bool AllStationedAt(List<Army> pArmies, WorldTile pTile)
        {
            if (pTile == null || pArmies.Count == 0) return false;
            foreach (Army army in pArmies)
            {
                if (!Orders.IsStationedAt(army, pTile)) return false;
            }
            return true;
        }

        public static bool RightClick(WorldTile pTile)
        {
            if (pTile == null) return false;
            bool fromBox = HasBoxSelection();
            List<Army> armies = SelectedArmies();
            if (armies.Count == 0) return false;

            if (AllStationedAt(armies, pTile))
            {
                foreach (Army army in armies) Orders.Release(army, pTile);
                WorldTip.showNow(LM.Get("vd_tip_box_released").Replace("$count$", armies.Count.ToString()), false, "top");
                if (fromBox) _armies.Clear();
                return true;
            }

            City city = Orders.TargetCity(pTile);
            int done = 0;
            string error = null;
            bool friendly = false;
            foreach (Army army in armies)
            {
                friendly = city != null && Orders.Friendly(city.kingdom, Orders.KingdomOf(army));
                string e = Orders.CommandArmy(army, pTile);
                if (e == null) done++;
                else error = error ?? e;
            }
            if (done == 0)
            {
                WorldTip.showNow(error, true, "top");
                return true;
            }
            if (city == null)
            {
                BaseEffect fx = EffectsLibrary.spawnAt("fx_move", pTile.posV3, 0.1f);
                if (fx != null) fx.sprite_renderer.color = World.world.getArchitectColor();
                WorldTip.showNow(LM.Get("vd_tip_box_hold").Replace("$count$", done.ToString()), false, "top");
            }
            else
            {
                WorldTip.showNow(LM.Get(friendly ? "vd_tip_box_garrison" : "vd_tip_box_attack")
                    .Replace("$count$", done.ToString()).Replace("$target$", city.data.name), false, "top");
            }
            if (fromBox) _armies.Clear();
            return true;
        }
    }

    // 原版在缩远地图视角禁用框选，此处仅放开该分支
    [HarmonyPatch(typeof(PlayerControl), "checkSquareMultiSelection")]
    static class Patch_BoxSelectOnMap
    {
        static bool Prefix(PlayerControl __instance, ref bool __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!BoxCommand.On || !MapBox.isRenderMiniMap()) return true;
                __result = Check(__instance);
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "缩远框选", e); return true; }
        }

        static bool Check(PlayerControl pc)
        {
            if (ControllableUnit.isControllingUnit() || World.world.isAnyPowerSelected()) return false;
            if (ScrollWindow.isWindowActive() || ScrollWindow.isAnimationActive()) return false;
            if (!InputHelpers.mouseSupported) return false;
            if (!InputHelpers.GetMouseButton(0) || InputHelpers.GetMouseButton(1) || InputHelpers.GetMouseButton(2)) return false;
            if (!pc.square_selection_started && !pc._ignore_square_selection)
            {
                if (pc.isOverUI())
                {
                    pc._ignore_square_selection = true;
                }
                else
                {
                    pc.square_selection_started = true;
                    pc.square_selection_position_current = pc.getMousePos();
                }
            }
            return true;
        }
    }

    // 框选军队时借用原版强制视图机制切至城市视图
    [HarmonyPatch(typeof(Zones), nameof(Zones.getForcedMapMode))]
    static class Patch_BoxCityView
    {
        static void Postfix(ref MetaType __result)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (BoxCommand.On && __result.isNone() && !World.world.isAnyPowerSelected() && BoxCommand.HasBoxSelection()) __result = MetaType.City;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "框选城市视图", e); }
        }
    }

    [HarmonyPatch(typeof(HotkeyLibrary), "escapeAction")]
    static class Patch_BoxEscape
    {
        static bool Prefix()
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                return !BoxCommand.On || !BoxCommand.Escape();
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "框选取消", e); return true; }
        }
    }

    [HarmonyPatch(typeof(PlayerControl), "checkSelectedUnits")]
    static class Patch_BoxSelectArmies
    {
        static bool Prefix(PlayerControl __instance)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!BoxCommand.On) return true;
                if (!MapBox.isRenderMiniMap())
                {
                    BoxCommand.Clear();
                    return true;
                }
                BoxCommand.SelectInBox(__instance.square_selection_position_current, __instance.getMousePos());
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "框选军队", e); return true; }
        }
    }

    // 原版框选期间 MoveCamera.zoomToBounds 会强制拉近镜头；缩远框选时屏蔽此信号
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.isSelectionHappens))]
    static class Patch_BoxSelectNoZoom
    {
        static void Postfix(ref bool __result)
        {
            if (!Safety.On(Sys.Military)) return;
            try
            {
                if (BoxCommand.On && __result && MapBox.isRenderMiniMap()) __result = false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "框选镜头", e); }
        }
    }

    [HarmonyPatch(typeof(PlayerControl), "tryToMoveSelectedUnits")]
    static class Patch_BoxRightClick
    {
        static bool Prefix(PlayerControl __instance, ref bool __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!BoxCommand.On || !InputHelpers.mouseSupported || !InputHelpers.GetMouseButtonUp(1)) return true;
                if (MoveCamera.camera_drag_activated || __instance.already_used_camera_drag) return true;
                if (!BoxCommand.RightClick(__instance.getMouseTilePosCachedFrame())) return true;
                __result = true;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "军队右键下令", e); return true; }
        }
    }
}
