using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 首都上方的局势标记：每国只显示进度最高的一项
    public static class SituationMarks
    {
        public const string PowerId = "vd_marks_situations";
        const string OptionId = "vd_marks_situations";
        const string IconPath = "ui/Icons/vd_situation_marks";
        const float Grow = 0.2f, Settle = 0.15f, Shrink = 0.5f;
        const float ZoomBase = 30f;
        // 与原版密谋图标同高；君主正在密谋时其图标占据该位置，改叠在上方
        const float Lift = 5.5f, Stacked = 11f;
        // 重新汇总各国局势的间隔（真实时间）
        const float Interval = 0.5f;

        class Mark
        {
            // 原版复用已销毁的王国实例，跨帧只保存 id
            public long kingdom;
            public SituationDef def;
            public Sprite sprite;
            public float since;
            public float ended = -1f;
        }

        static readonly List<Mark> _marks = WorldCache.List<Mark>();
        static float _next;

        public static void Init()
        {
            Core.Upsert(AssetManager.options_library, new OptionAsset { id = OptionId, type = OptionType.Bool, default_bool = true });
            // 经原版配置登记，开关状态随原版设置保存
            if (!PlayerConfig.dict.ContainsKey(OptionId)) PlayerConfig.instance.data.add(new PlayerOptionData(OptionId) { boolVal = true });
            Core.Upsert(AssetManager.powers, new GodPower
            {
                id = PowerId,
                name = PowerId,
                unselect_when_window = true,
                toggle_name = OptionId,
                toggle_action = Toggle
            });
            Visuals.Register(new QuantumSpriteAsset
            {
                id = "vd_situation_marks",
                id_prefab = "p_plot",
                base_scale = 0.3f,
                render_map = true,
                render_gameplay = true,
                selected_city_scale = true,
                add_camera_zoom_multiplier = false,
                draw_call = Draw,
                default_amount = 4
            });
            _next = 0f;
        }

        static void Toggle(string pPower)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                WorldTip.instance.showToolbarText(AssetManager.powers.get(pPower));
                PlayerOptionData data = PlayerConfig.dict[OptionId];
                data.boolVal = !data.boolVal;
                PlayerConfig.saveData();
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "局势标记开关", e); }
        }

        internal static void BuildButton(PowerButton pSource, int pAt)
        {
            // 先在未激活容器下实例化并重命名再挂入父节点：PowerButton 启用时按节点名检索 GodPower。
            var holder = new GameObject("vd_holder");
            holder.SetActive(false);
            GameObject button = UnityEngine.Object.Instantiate(pSource.gameObject, holder.transform);
            button.name = PowerId;
            PowerButton power = button.GetComponent<PowerButton>();
            if (power.icon != null) power.icon.sprite = SpriteTextureLoader.getSprite(IconPath);
            button.transform.SetParent(pSource.transform.parent, false);
            button.transform.SetSiblingIndex(pAt);
            UnityEngine.Object.Destroy(holder);
            power.checkToggleIcon();
        }

        // 开局时立即更新，不等待下一次汇总
        public static void Pop() => _next = 0f;

        static void Collect(float pNow)
        {
            var top = new Dictionary<long, Situations.Ongoing>();
            foreach (Situations.Ongoing s in Situations.AllOngoing())
                if (!top.TryGetValue(s.kingdom.id, out Situations.Ongoing best) || s.progress > best.progress) top[s.kingdom.id] = s;

            for (int i = _marks.Count - 1; i >= 0; i--)
            {
                Mark mark = _marks[i];
                if (top.TryGetValue(mark.kingdom, out Situations.Ongoing s))
                {
                    if (mark.ended < 0f && mark.def == s.def) top.Remove(mark.kingdom);
                    else _marks.RemoveAt(i);
                }
                else if (mark.ended < 0f) mark.ended = pNow;
            }
            foreach (Situations.Ongoing s in top.Values)
                _marks.Add(new Mark
                {
                    kingdom = s.kingdom.id,
                    def = s.def,
                    sprite = SpriteTextureLoader.getSprite(s.def.icon ?? Situations.IconPath),
                    since = pNow
                });
        }

        static float Scale(Mark pMark, float pNow)
        {
            if (pMark.ended >= 0f) return Mathf.Lerp(1f, 0f, (pNow - pMark.ended) / Shrink);
            float elapsed = pNow - pMark.since;
            if (elapsed < Grow) return Mathf.Lerp(0f, 1.3f, elapsed / Grow);
            if (elapsed < Grow + Settle) return Mathf.Lerp(1.3f, 1f, (elapsed - Grow) / Settle);
            return 1f;
        }

        static void Draw(QuantumSpriteAsset pAsset)
        {
            if (!Safety.On(Sys.Situation) || !PlayerConfig.optionBoolEnabled(OptionId)) return;
            try
            {
                float now = Time.realtimeSinceStartup;
                if (now >= _next)
                {
                    _next = now + Interval;
                    Collect(now);
                }
                if (_marks.Count == 0) return;
                // 自行按镜头正交尺寸缩放，避免原版最小系数为 1 导致近景图标过大
                float zoom = Mathf.Clamp(MoveCamera.instance.main_camera.orthographicSize / ZoomBase, 0.05f, 8f);
                for (int i = _marks.Count - 1; i >= 0; i--)
                {
                    Mark mark = _marks[i];
                    Kingdom kingdom = World.world.kingdoms.get(mark.kingdom);
                    City capital = kingdom?.capital;
                    if (capital == null || capital.isRekt() || mark.ended >= 0f && now - mark.ended > Shrink)
                    {
                        _marks.RemoveAt(i);
                        continue;
                    }
                    WorldTile tile = capital.getTile();
                    if (tile == null || !tile.zone.visible) continue;
                    Vector3 pos = capital.last_city_center;
                    bool stacked = kingdom.king != null && kingdom.king.city == capital && kingdom.king.hasPlot();
                    pos.y += (stacked ? Stacked : Lift) * zoom * capital.mark_scale_effect;
                    QuantumSprite sprite = QuantumSpriteLibrary.drawQuantumSprite(pAsset, pos, null, null, capital, null, Scale(mark, now) * zoom);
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
