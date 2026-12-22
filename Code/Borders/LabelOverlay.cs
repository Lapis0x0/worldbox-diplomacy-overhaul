using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    internal static class LabelOverlay
    {
        public const int FontSize = 96;
        const float FadeInFrom = 9f, FadeInTo = 14f, FadeOutFrom = 0.15f, FadeOutTo = 0.3f;
        // 远近分级：主体名称占屏高超过拆分阈值 1 ± SplitGap 时切换（留回差防抖），并按实时 SwapSeconds 交叉淡入淡出。
        const float SplitGap = 0.06f, SwapSeconds = 0.3f;

        public sealed class Tier
        {
            public float Em;
            public bool Split;
            public float Mix;
            public bool Known;
            public int Frame;
        }
        const float HaloWidth = 0.035f;
        static readonly Vector2[] Halo =
        {
            new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
            new Vector2(0.71f, 0.71f), new Vector2(-0.71f, 0.71f), new Vector2(0.71f, -0.71f), new Vector2(-0.71f, -0.71f)
        };
        static readonly Color32 HaloLight = new Color32(240, 236, 220, 110), HaloDark = new Color32(12, 16, 20, 90);

        public struct Glyph
        {
            public char C;
            public Vector2 At, Dir;
        }

        public sealed class Label
        {
            public Glyph[] Glyphs;
            public float Em, Mid;
            public int Tile, Tile2;
            public Color32 Color;
            public Tier Own;
            public Tier Up;
            public int VStart, VMain, VEnd;
        }

        static GameObject _object;
        static MeshRenderer _renderer;
        static Mesh _mesh;
        static Material _material;
        static Transform _parent;
        static Font _font;
        static bool _subscribed, _rebuilt;
        static float _lastScale = -1f, _lastOpacity = -1f;
        static readonly List<Vector3> _vertices = new List<Vector3>();
        static readonly List<Vector2> _uvs = new List<Vector2>();
        static readonly List<Color32> _colors = new List<Color32>();
        static readonly List<int> _triangles = new List<int>();
        static readonly System.Text.StringBuilder _chars = new System.Text.StringBuilder();

        static Font CurrentFont => LocalizedTextManager.current_font;

        public static bool Measure(string pText, out float[] pAdvance, out float pMinY, out float pMaxY)
        {
            pAdvance = null;
            pMinY = pMaxY = 0f;
            Font font = CurrentFont;
            if (font == null || string.IsNullOrEmpty(pText)) return false;
            Watch(font);
            font.RequestCharactersInTexture(pText, FontSize, FontStyle.Normal);
            pAdvance = new float[pText.Length];
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < pText.Length; i++)
            {
                if (!font.GetCharacterInfo(pText[i], out CharacterInfo info, FontSize, FontStyle.Normal))
                {
                    pAdvance[i] = 0.5f;
                    continue;
                }
                pAdvance[i] = info.advance / (float)FontSize;
                if (info.maxY <= info.minY) continue;
                min = Mathf.Min(min, info.minY / (float)FontSize);
                max = Mathf.Max(max, info.maxY / (float)FontSize);
            }
            if (min >= max) return false;
            pMinY = min;
            pMaxY = max;
            return true;
        }

        // 字体图集重建会使已缓存字形 UV 失效，需标记重建网格。
        static void Watch(Font pFont)
        {
            if (!_subscribed)
            {
                Font.textureRebuilt += OnRebuilt;
                _subscribed = true;
            }
            if (_font != pFont)
            {
                _font = pFont;
                _rebuilt = true;
            }
        }

        static void OnRebuilt(Font pFont)
        {
            if (pFont == _font) _rebuilt = true;
        }

        public static void Draw(List<Label> pLabels, bool pChanged)
        {
            SpriteRenderer source = World.world?.zone_calculator?.sprRnd;
            Camera camera = World.world?.camera;
            Font font = CurrentFont;
            if (pLabels.Count == 0 || source?.sprite == null || !source.enabled || camera == null || camera.orthographicSize <= 0f || font == null)
            {
                Hide();
                return;
            }
            Watch(font);
            float scale = Screen.height / (2f * camera.orthographicSize);
            float opacity = Mathf.Clamp01(source.color.a / 0.78f);
            Ensure(source);
            bool geometry = pChanged || _rebuilt || _vertices.Count == 0;
            bool swapping = UpdateTiers(pLabels, scale);
            if (!geometry && !swapping && Mathf.Approximately(scale, _lastScale) && Mathf.Approximately(opacity, _lastOpacity))
            {
                if (_visible > 0 && !_renderer.enabled) _renderer.enabled = true;
                return;
            }
            _lastScale = scale;
            _lastOpacity = opacity;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            if (geometry) BuildGeometry(pLabels, font, source);
            // 占屏比例以此为下限：小国的字再小，也与大国在同一段镜头距离内淡出，至切换到建筑画面时恰好消失。
            float minShare = FadeOutTo * World.world.quality_changer.getZoomRateBoundLow() / camera.orthographicSize;
            Recolor(pLabels, scale, opacity, minShare);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (ms > RebuildMaxMs) RebuildMaxMs = ms;
            Rebuilds++;
        }

        static bool UpdateTiers(List<Label> pLabels, float scale)
        {
            bool tiers = Tune.LabelSplit.Value > 0f;
            float split = Tune.LabelSplit.Share, step = Time.unscaledDeltaTime / SwapSeconds, height = Screen.height;
            bool moving = false;
            foreach (Label label in pLabels)
            {
                Tier tier = label.Own ?? label.Up;
                if (tier == null || tier.Frame == Time.frameCount) continue;
                tier.Frame = Time.frameCount;
                bool target = !tiers || tier.Em <= 0f;
                if (!target)
                {
                    float share = tier.Em * scale / height;
                    target = tier.Split ? share > split * (1f - SplitGap) : share >= split * (1f + SplitGap);
                }
                tier.Split = target;
                float goal = target ? 1f : 0f;
                if (!tier.Known)
                {
                    tier.Known = true;
                    tier.Mix = goal;
                    continue;
                }
                if (tier.Mix == goal) continue;
                tier.Mix = Mathf.MoveTowards(tier.Mix, goal, step);
                moving = true;
            }
            return moving;
        }

        public static int Rebuilds;
        public static double RebuildMaxMs;
        static int _visible;

        static void BuildGeometry(List<Label> pLabels, Font font, SpriteRenderer source)
        {
            // 先批量请求所有字符进入字体图集；若触发图集重建，则于下一帧再生成一次。
            _rebuilt = false;
            _chars.Clear();
            foreach (Label label in pLabels)
                foreach (Glyph glyph in label.Glyphs) _chars.Append(glyph.C);
            font.RequestCharactersInTexture(_chars.ToString(), FontSize, FontStyle.Normal);

            _vertices.Clear();
            _uvs.Clear();
            _triangles.Clear();
            Sprite sprite = source.sprite;
            float ppu = sprite.pixelsPerUnit;
            Vector2 pivot = sprite.pivot;
            foreach (Label label in pLabels)
            {
                // 整段晕边先于主字绘制，防止后一字的晕边遮挡前一字。
                int n = label.Glyphs.Length;
                if (_infos.Length < n)
                {
                    _infos = new CharacterInfo[n * 2];
                    _hasInfo = new bool[n * 2];
                }
                for (int i = 0; i < n; i++)
                    _hasInfo[i] = font.GetCharacterInfo(label.Glyphs[i].C, out _infos[i], FontSize, FontStyle.Normal) && _infos[i].maxX > _infos[i].minX;
                float spread = label.Em * HaloWidth;
                label.VStart = _vertices.Count;
                foreach (Vector2 offset in Halo) AddGlyphs(label, offset * spread, pivot, ppu);
                label.VMain = _vertices.Count;
                AddGlyphs(label, Vector2.zero, pivot, ppu);
                label.VEnd = _vertices.Count;
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_triangles, 0);
            _material.mainTexture = font.material.mainTexture;
            // 置于拉远后的单位图标（EffectsBack:1）之上、国王/军旗/船只（MapOverlay）之下。
            _renderer.sortingLayerID = SortingLayer.NameToID("EffectsBack");
            _renderer.sortingOrder = 2;
        }

        static void Recolor(List<Label> pLabels, float scale, float opacity, float minShare)
        {
            _colors.Clear();
            for (int i = 0; i < _vertices.Count; i++) _colors.Add(default);
            float height = Screen.height;
            bool tiers = Tune.LabelSplit.Value > 0f;
            _visible = 0;
            foreach (Label label in pLabels)
            {
                if (label.Own != null && !tiers) continue;
                float px = label.Em * scale, share = px / height;
                float fade = Step(FadeInFrom, FadeInTo, px) * (1f - Step(FadeOutFrom, FadeOutTo, Mathf.Max(share, minShare))) * opacity;
                if (label.Own != null) fade *= 1f - Swap(label.Own);
                if (label.Up != null && tiers) fade *= Swap(label.Up);
                if (fade <= 0.01f || label.Color.a == 0) continue;
                _visible++;
                Color32 color = label.Color;
                color.a = (byte)(color.a * fade);
                bool dark = color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f < 128f;
                Color32 halo = dark ? HaloLight : HaloDark;
                halo.a = HaloAlpha(halo.a, fade);
                for (int i = label.VStart; i < label.VMain; i++) _colors[i] = halo;
                for (int i = label.VMain; i < label.VEnd; i++) _colors[i] = color;
            }
            _mesh.SetColors(_colors);
            bool show = _visible > 0;
            if (_renderer.enabled != show) _renderer.enabled = show;
        }

        // 晕边在字身下方叠满 8 层，若与本字同比例淡化，半透明的字身会透出一片晕色；使叠加后的总覆盖率按浓淡的平方衰减
        static byte HaloAlpha(byte pAlpha, float pFade)
        {
            if (pFade >= 1f) return pAlpha;
            float full = 1f - Mathf.Pow(1f - pAlpha / 255f, Halo.Length);
            return (byte)(255f * (1f - Mathf.Pow(1f - full * pFade * pFade, 1f / Halo.Length)));
        }

        static CharacterInfo[] _infos = new CharacterInfo[32];
        static bool[] _hasInfo = new bool[32];

        static void AddGlyphs(Label label, Vector2 pOffset, Vector2 pivot, float ppu)
        {
            float k = label.Em / FontSize, mid = label.Mid * label.Em;
            for (int g = 0; g < label.Glyphs.Length; g++)
            {
                if (!_hasInfo[g]) continue;
                Glyph glyph = label.Glyphs[g];
                CharacterInfo info = _infos[g];
                float half = info.advance * k / 2f;
                float x0 = info.minX * k - half, x1 = info.maxX * k - half, y0 = info.minY * k - mid, y1 = info.maxY * k - mid;
                Vector2 d = glyph.Dir, n = new Vector2(-d.y, d.x), at = glyph.At + pOffset;
                int index = _vertices.Count;
                _vertices.Add(Local(at + d * x0 + n * y0, pivot, ppu));
                _vertices.Add(Local(at + d * x1 + n * y0, pivot, ppu));
                _vertices.Add(Local(at + d * x1 + n * y1, pivot, ppu));
                _vertices.Add(Local(at + d * x0 + n * y1, pivot, ppu));
                _uvs.Add(info.uvBottomLeft);
                _uvs.Add(info.uvBottomRight);
                _uvs.Add(info.uvTopRight);
                _uvs.Add(info.uvTopLeft);
                _triangles.Add(index);
                _triangles.Add(index + 2);
                _triangles.Add(index + 1);
                _triangles.Add(index);
                _triangles.Add(index + 3);
                _triangles.Add(index + 2);
            }
        }

        static float Swap(Tier pTier) => pTier == null ? 1f : Mathf.SmoothStep(0f, 1f, pTier.Mix);

        static float Step(float pFrom, float pTo, float pValue) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pFrom, pTo, pValue));

        public static void Hide()
        {
            if (_renderer != null && _renderer.enabled) _renderer.enabled = false;
            _lastScale = -1f;
            _vertices.Clear();
        }

        static Vector3 Local(Vector2 p, Vector2 pPivot, float pPpu) => new Vector3((p.x - pPivot.x) / pPpu, (p.y - pPivot.y) / pPpu, 0f);

        // 挂载于国界贴图子节点并复用字体材质；热重载时销毁旧节点重建。
        static void Ensure(SpriteRenderer pSource)
        {
            if (_object != null && _parent == pSource.transform && _material != null && _material.shader == _font.material.shader) return;
            if (_object != null) Object.Destroy(_object);
            Transform old = pSource.transform.Find("vd_map_labels");
            if (old != null) Object.Destroy(old.gameObject);
            _object = new GameObject("vd_map_labels") { layer = pSource.gameObject.layer };
            _parent = pSource.transform;
            _object.transform.SetParent(_parent, false);
            _object.transform.localPosition = Vector3.zero;
            _object.transform.localRotation = Quaternion.identity;
            _object.transform.localScale = Vector3.one;
            _mesh = new Mesh { name = "vd_map_labels" };
            _mesh.MarkDynamic();
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _object.AddComponent<MeshRenderer>();
            _material = new Material(_font.material);
            _renderer.sharedMaterial = _material;
            _renderer.enabled = false;
            _lastScale = -1f;
            _vertices.Clear();
        }
    }
}
