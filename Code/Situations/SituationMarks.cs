using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 局势开局时在首都上方弹出图标，停几秒后缩没，做法同原版密谋结束时的图标（drawPlotRemovals）。
    // 局势进行期间地图上不显示；原版「密谋标记」关闭时不弹
    public static class SituationMarks
    {
        // 弹出、停留、缩没的时长（秒，按真实时间）
        const float Grow = 0.2f, Settle = 0.15f, Shrink = 0.5f, Life = 3f;
        // 这个镜头远近下图标按 base_scale 原大显示
        const float ZoomBase = 30f;

        struct Mark
        {
            public Kingdom kingdom;
            public Sprite sprite;
            public float since;
        }

        static readonly List<Mark> _marks = new List<Mark>();

        public static void Init()
        {
            Visuals.Register(new QuantumSpriteAsset
            {
                id = "vd_situation_marks",
                id_prefab = "p_plot",
                base_scale = 0.18f,
                render_map = true,
                render_gameplay = true,
                selected_city_scale = true,
                add_camera_zoom_multiplier = false,
                draw_call = Draw,
                default_amount = 4
            });
        }

        public static void Pop(Kingdom pKingdom, string pIcon)
        {
            if (pKingdom == null || pKingdom.isRekt()) return;
            Sprite sprite = SpriteTextureLoader.getSprite(pIcon ?? Situations.IconPath);
            if (sprite == null) return;
            _marks.Add(new Mark { kingdom = pKingdom, sprite = sprite, since = Time.realtimeSinceStartup });
        }

        static float Scale(float pElapsed)
        {
            if (pElapsed < Grow) return Mathf.Lerp(0f, 1.3f, pElapsed / Grow);
            if (pElapsed < Grow + Settle) return Mathf.Lerp(1.3f, 1f, (pElapsed - Grow) / Settle);
            if (pElapsed > Life - Shrink) return Mathf.Lerp(1f, 0f, (pElapsed - (Life - Shrink)) / Shrink);
            return 1f;
        }

        static void Draw(QuantumSpriteAsset pAsset)
        {
            if (_marks.Count == 0) return;
            try
            {
                bool show = PlayerConfig.optionBoolEnabled("marks_plots");
                float now = Time.realtimeSinceStartup;
                // 按镜头远近缩放，屏幕上的大小不随缩放变化（原版的缩放系数最小为 1，拉近时图标会盖住整座城）
                float zoom = Mathf.Clamp(MoveCamera.instance.main_camera.orthographicSize / ZoomBase, 0.05f, 8f);
                for (int i = _marks.Count - 1; i >= 0; i--)
                {
                    Mark mark = _marks[i];
                    float elapsed = now - mark.since;
                    City capital = mark.kingdom != null && !mark.kingdom.isRekt() ? mark.kingdom.capital : null;
                    if (elapsed > Life || capital == null || capital.isRekt())
                    {
                        _marks.RemoveAt(i);
                        continue;
                    }
                    WorldTile tile = capital.getTile();
                    if (!show || tile == null || !tile.zone.visible) continue;
                    Vector3 pos = capital.last_city_center;
                    pos.y += 2.2f * zoom * capital.mark_scale_effect;
                    QuantumSprite sprite = QuantumSpriteLibrary.drawQuantumSprite(pAsset, pos, null, null, capital, null, Scale(elapsed) * zoom);
                    sprite.setSprite(mark.sprite);
                    CircleIconShaderMod circle = sprite.GetComponent<CircleIconShaderMod>();
                    circle.sprite_renderer_with_mat.sprite = mark.sprite;
                    circle.setShaderVal(1f);
                }
            }
            catch (Exception e)
            {
                _marks.Clear();
                Safety.Fail(Sys.Situation, "局势地图图标", e);
            }
        }
    }
}
