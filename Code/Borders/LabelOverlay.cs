using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 地图国名的绘制层：挂在国界贴图下面的一张网格（排序层另设，压在小人上、旗帜下），每个字一个四边形，按排好的位置和走向摆放。
    // 字形取游戏当前语言的字体（动态字体，按 FontSize 取字）。标注变了、字体贴图重建、镜头远近变了才重写网格
    internal static class LabelOverlay
    {
        public const int FontSize = 96;
        // 字在屏幕上多高时的浓淡：小于 FadeIn 像素看不清，淡入；占屏幕高度的 Thin 起越大越淡（大字像水印，不压地图），最淡 ThinAlpha。
        // 名字不因为大而消失：太大时要么换成下面一级的名字（远近分级），要么已是最底层、一直在
        const float FadeInFrom = 9f, FadeInTo = 14f, ThinFrom = 0.08f, ThinTo = 0.3f, ThinAlpha = 0.5f;
        // 远近分级：宗藩、联盟的主体名字占屏幕高度超过拆分点（设置项，0 为不分级）的 1 + SplitGap 倍时分开，低于 1 − SplitGap 倍时合回，
        // 两档之间留回差，镜头停在拆分点附近微调不来回切。切换按真实时间用 SwapSeconds 秒交叉淡入淡出，不随镜头远近停在半途
        const float SplitGap = 0.06f, SwapSeconds = 0.3f;

        // 远看的名字的分开状态：它自己和下面一级的名字共用
        public sealed class Tier
        {
            public float Em;        // 远看的名字（最大那片）的字号（格）；排不下名字时为 0，一直分开
            public bool Split;      // 眼下是否分开
            public float Mix;       // 0 显示远看的名字，1 显示下面一级的名字，朝 Split 走
            public bool Known;      // 第一次见到时直接定在目标状态，不播过渡
            public int Frame;       // 这一帧推进过了（一方有几片名字时只推进一次）
        }
        // 晕边：往八个方向各挪字号的 HaloWidth 叠一层反差色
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
            public float Em, Mid;   // 字号（格）、整段字形上下沿的中点（以字号为 1）
            public int Tile, Tile2; // 取颜色的格子：弧线中点、第一个字（中点落在湖上时用）；按格子取，换图层后照样能用
            public Color32 Color;
            public Tier Own;        // 下面还有一级的远看的名字：自己的分开状态，分开后淡出
            public Tier Up;         // 下面一级的名字：所属远看的名字的分开状态，分开后淡入
            public int VStart, VMain, VEnd; // 网格里的顶点范围：晕边、本字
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

        // 量一段字：每个字的步进、整段字形的上下沿（都以字号为 1）。字体缺的字按半个字宽空着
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

        // 字体贴图重建（别处请求了新字）后，原来取的字形坐标作废，要重写网格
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

        // 每帧：标注变了、字体贴图重建时重写网格；镜头远近、贴图浓淡变了只重写顶点色（字的位置和远近无关）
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
            // 一格在屏幕上几像素；国界贴图的浓淡（原版拉远时变浓、夜里变淡）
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
            Recolor(pLabels, scale, opacity);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (ms > RebuildMaxMs) RebuildMaxMs = ms;
            Rebuilds++;
        }

        // 各方的分级状态：按主体名字在屏幕上多大定分开还是合回，过渡按真实时间推进；返回有没有正在过渡的
        static bool UpdateTiers(List<Label> pLabels, float scale)
        {
            bool tiers = Tune.LabelSplit.Value > 0f;
            float split = Tune.LabelSplit.Share, step = Time.unscaledDeltaTime / SwapSeconds, height = Screen.height;
            bool moving = false;
            foreach (Label label in pLabels)
            {
                Tier tier = label.Own ?? label.Up;
                // 一方的几片名字（飞地）和各国的名字共用一个状态，每帧只推进一次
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

        // 开发命令 borders labels 读：重写网格（或顶点色）的次数、最慢一次的耗时
        public static int Rebuilds;
        public static double RebuildMaxMs;
        static int _visible;

        // 全部标注的四边形，不管眼下浓淡；每个标注先八圈晕边、再本字，记下各自的顶点范围
        static void BuildGeometry(List<Label> pLabels, Font font, SpriteRenderer source)
        {
            // 先把要用的字都请求进贴图；请求时贴图若重建，下一帧再写一遍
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
                // 字形每个字只取一次，九遍共用；晕边整段先画，免得后一个字的晕边压住前一个字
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
            // 压在拉远后的小人（EffectsBack 第 1 层的物种图标）上面，国王、军旗、船（MapOverlay）下面
            _renderer.sortingLayerID = SortingLayer.NameToID("EffectsBack");
            _renderer.sortingOrder = 2;
        }

        // 各标注按屏幕上多大定浓淡，写进顶点色；全都看不见时不画
        static void Recolor(List<Label> pLabels, float scale, float opacity)
        {
            _colors.Clear();
            for (int i = 0; i < _vertices.Count; i++) _colors.Add(default);
            float height = Screen.height;
            // 拆分点为 0：不分级，各国的名字一直按自己的大小显示
            bool tiers = Tune.LabelSplit.Value > 0f;
            _visible = 0;
            foreach (Label label in pLabels)
            {
                // 不分级时：不画合用的名字
                if (label.Own != null && !tiers) continue;
                float px = label.Em * scale, share = px / height;
                float fade = Step(FadeInFrom, FadeInTo, px) * Mathf.Lerp(1f, ThinAlpha, Mathf.InverseLerp(ThinFrom, ThinTo, share))
                    * opacity;
                // 远近分级：远看的名字分开后淡出，下面一级的名字分开后淡入；不分级时下面一级一直在
                if (label.Own != null) fade *= 1f - Swap(label.Own);
                if (label.Up != null && tiers) fade *= Swap(label.Up);
                if (fade <= 0.01f) continue;
                _visible++;
                Color32 color = label.Color;
                color.a = (byte)(color.a * fade);
                // 晕边：反差色，压在字下面一圈，地形花的地方也看得清
                bool dark = color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f < 128f;
                Color32 halo = dark ? HaloLight : HaloDark;
                halo.a = (byte)(halo.a * fade);
                for (int i = label.VStart; i < label.VMain; i++) _colors[i] = halo;
                for (int i = label.VMain; i < label.VEnd; i++) _colors[i] = color;
            }
            _mesh.SetColors(_colors);
            bool show = _visible > 0;
            if (_renderer.enabled != show) _renderer.enabled = show;
        }

        // 一段字的四边形，整体挪 pOffset（格）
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

        // 格坐标换成国界贴图下的本地坐标
        static Vector3 Local(Vector2 p, Vector2 pPivot, float pPpu) => new Vector3((p.x - pPivot.x) / pPpu, (p.y - pPivot.y) / pPpu, 0f);

        // 挂在国界贴图下面，用字体自己的材质（按贴图的透明度乘顶点色）。热重载后旧的节点拆掉重建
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
