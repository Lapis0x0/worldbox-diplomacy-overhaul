using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 翻牌的绘制层：正在翻的地块画成一张张牌，盖在国界贴图上面一层。牌是一块地大小（8×8 格），牌面是这块地翻之前、之后的样子，
    // 一格一像素存在一张图集里。按转过的角度带透视，逐列（上下翻是逐行）画成梯形，转到侧面时暗一些。拉得越远一张牌切得越少
    internal static class FlipOverlay
    {
        const int Zone = BorderGeometry.ZoneSize, AtlasSize = 1024, SlotsPerRow = AtlasSize / Zone, MaxSlots = SlotsPerRow * SlotsPerRow;
        // 透视（视距是牌宽的几倍）、转到侧面时暗多少
        const float Perspective = 2.6f, SideShade = 0.38f;

        static GameObject _object;
        static MeshRenderer _renderer;
        static Mesh _mesh;
        static Texture2D _atlas;
        static Transform _parent;
        static bool _atlasDirty;
        static int _next;

        sealed class Entry
        {
            public int Old, Fresh;
            public Color32[] OldPixels, NewPixels;
            // 预先写好、还没开翻的牌：没画也不收回
            public bool Reserved;
        }

        static readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
        static readonly Stack<int> _free = new Stack<int>();
        static readonly HashSet<int> _touched = new HashSet<int>();
        static readonly List<int> _gone = new List<int>();
        static readonly List<Vector3> _vertices = new List<Vector3>();
        static readonly List<Vector2> _uvs = new List<Vector2>();
        static readonly List<Color32> _colors = new List<Color32>();
        static readonly List<int> _triangles = new List<int>();
        static int _strips = Zone;
        static float _ppu = 1f;
        static Vector2 _pivot;
        static Color _tint = Color.white;

        // 镜头范围（格）：按国界贴图的摆放把镜头两角换成格坐标
        public static Rect CameraView()
        {
            SpriteRenderer source = World.world?.zone_calculator?.sprRnd;
            Camera camera = World.world?.camera;
            if (source?.sprite == null || camera == null) return new Rect(0f, 0f, MapBox.width, MapBox.height);
            Sprite sprite = source.sprite;
            float ppu = sprite.pixelsPerUnit;
            Vector3 a = source.transform.InverseTransformPoint(camera.ViewportToWorldPoint(new Vector3(0f, 0f, 0f)));
            Vector3 b = source.transform.InverseTransformPoint(camera.ViewportToWorldPoint(new Vector3(1f, 1f, 0f)));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x) * ppu + sprite.pivot.x, Mathf.Min(a.y, b.y) * ppu + sprite.pivot.y,
                Mathf.Max(a.x, b.x) * ppu + sprite.pivot.x, Mathf.Max(a.y, b.y) * ppu + sprite.pivot.y);
        }

        // 一帧开始：清空上一帧的牌
        public static void Begin()
        {
            _touched.Clear();
            _vertices.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();
            SpriteRenderer source = World.world?.zone_calculator?.sprRnd;
            Camera camera = World.world?.camera;
            if (source?.sprite != null)
            {
                _ppu = source.sprite.pixelsPerUnit;
                _pivot = source.sprite.pivot;
                _tint = source.color;
            }
            // 一张牌在屏幕上多宽：宽的逐格切成八条，窄的少切几条（看不出透视）
            float pixels = camera == null || camera.orthographicSize <= 0f ? 8f : Screen.height / (2f * camera.orthographicSize) * Zone;
            _strips = pixels >= 24f ? Zone : pixels >= 8f ? 4 : 1;
        }

        // 一批牌排好时预先写进图集：整批只上传一次图集，不在每圈开翻时各传一次。图集满了的留给开翻时再写
        public static void Reserve(int pZone, Color32[] pOld, Color32[] pNew)
        {
            Entry entry = Slot(pZone);
            if (entry == null) return;
            entry.Reserved = true;
            if (!ReferenceEquals(entry.OldPixels, pOld)) Write(entry.Old, entry.OldPixels = pOld);
            if (!ReferenceEquals(entry.NewPixels, pNew)) Write(entry.Fresh, entry.NewPixels = pNew);
        }

        // 一张牌翻完（卡顿时可能一帧都没画过）：解除预留，没在画的下一帧收回
        public static void Done(int pZone)
        {
            if (_entries.TryGetValue(pZone, out Entry entry)) entry.Reserved = false;
        }

        static Entry Slot(int pZone)
        {
            if (_entries.TryGetValue(pZone, out Entry entry)) return entry;
            // 图集满了：这张不画（底下压暗的色块照样翻完）
            if (_free.Count + MaxSlots - _next < 2) return null;
            entry = new Entry { Old = Take(), Fresh = Take() };
            _entries[pZone] = entry;
            return entry;
        }

        // 一张正在翻的牌：pProgress 0~1（过了一半是新样子）；pVertical 绕横轴上下翻；pLift 哪一边先翘起来（+1 坐标大的那边）
        // 牌面按地块里的行优先排（第 ly 行第 lx 格在 ly * 8 + lx）
        public static void Card(int pZone, int pX0, int pY0, Color32[] pOld, Color32[] pNew, float pProgress, bool pVertical, float pLift)
        {
            Entry entry = Slot(pZone);
            if (entry == null) return;
            entry.Reserved = false;
            if (!ReferenceEquals(entry.OldPixels, pOld)) Write(entry.Old, entry.OldPixels = pOld);
            if (!ReferenceEquals(entry.NewPixels, pNew)) Write(entry.Fresh, entry.NewPixels = pNew);
            _touched.Add(pZone);

            float theta = Mathf.PI * Mathf.Clamp01(pProgress);
            bool front = theta < Mathf.PI / 2f;
            float phi = front ? theta : Mathf.PI - theta, c = Mathf.Cos(phi), s = (front ? 1f : -1f) * pLift * Mathf.Sin(phi);
            float focal = Zone * Perspective, cx = pX0 + Zone / 2f, cy = pY0 + Zone / 2f;
            int slot = front ? entry.Old : entry.Fresh, sx = slot % SlotsPerRow * Zone, sy = slot / SlotsPerRow * Zone;
            float light = 1f - SideShade * Mathf.Sin(theta);
            var color = new Color32((byte)(255f * light * _tint.r), (byte)(255f * light * _tint.g), (byte)(255f * light * _tint.b),
                (byte)(255f * _tint.a));
            float width = Zone / (float)_strips;
            for (int j = 0; j < _strips; j++)
            {
                float u0 = -Zone / 2f + j * width, u1 = u0 + width;
                float k0 = focal / (focal - u0 * s), k1 = focal / (focal - u1 * s);
                float at0 = u0 * c * k0, at1 = u1 * c * k1, half0 = Zone * k0 / 2f, half1 = Zone * k1 / 2f;
                int index = _vertices.Count;
                if (pVertical)
                {
                    _vertices.Add(Local(cx - half0, cy + at0));
                    _vertices.Add(Local(cx + half0, cy + at0));
                    _vertices.Add(Local(cx + half1, cy + at1));
                    _vertices.Add(Local(cx - half1, cy + at1));
                    float v0 = (sy + j * width + 0.02f) / AtlasSize, v1 = (sy + (j + 1) * width - 0.02f) / AtlasSize;
                    float uL = (sx + 0.02f) / AtlasSize, uR = (sx + Zone - 0.02f) / AtlasSize;
                    _uvs.Add(new Vector2(uL, v0));
                    _uvs.Add(new Vector2(uR, v0));
                    _uvs.Add(new Vector2(uR, v1));
                    _uvs.Add(new Vector2(uL, v1));
                }
                else
                {
                    _vertices.Add(Local(cx + at0, cy - half0));
                    _vertices.Add(Local(cx + at1, cy - half1));
                    _vertices.Add(Local(cx + at1, cy + half1));
                    _vertices.Add(Local(cx + at0, cy + half0));
                    float ut0 = (sx + j * width + 0.02f) / AtlasSize, ut1 = (sx + (j + 1) * width - 0.02f) / AtlasSize;
                    float vB = (sy + 0.02f) / AtlasSize, vT = (sy + Zone - 0.02f) / AtlasSize;
                    _uvs.Add(new Vector2(ut0, vB));
                    _uvs.Add(new Vector2(ut1, vB));
                    _uvs.Add(new Vector2(ut1, vT));
                    _uvs.Add(new Vector2(ut0, vT));
                }
                for (int n = 0; n < 4; n++) _colors.Add(color);
                _triangles.Add(index);
                _triangles.Add(index + 1);
                _triangles.Add(index + 2);
                _triangles.Add(index);
                _triangles.Add(index + 2);
                _triangles.Add(index + 3);
            }
        }

        // 一帧画完：这帧没翻的牌收回图集位置，上传图集、换网格
        public static void End()
        {
            if (_entries.Count > _touched.Count)
            {
                _gone.Clear();
                foreach (KeyValuePair<int, Entry> pair in _entries)
                    if (!pair.Value.Reserved && !_touched.Contains(pair.Key)) _gone.Add(pair.Key);
                foreach (int id in _gone)
                {
                    _free.Push(_entries[id].Old);
                    _free.Push(_entries[id].Fresh);
                    _entries.Remove(id);
                }
            }
            SpriteRenderer source = World.world?.zone_calculator?.sprRnd;
            if (_vertices.Count == 0 || source?.sprite == null || !source.enabled)
            {
                Hide(false);
                return;
            }
            Ensure(source);
            if (_atlasDirty)
            {
                _atlas.Apply(false);
                _atlasDirty = false;
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
            _renderer.sortingLayerID = source.sortingLayerID;
            _renderer.sortingOrder = source.sortingOrder + 2;
            if (!_renderer.enabled) _renderer.enabled = true;
        }

        // 没有在翻的牌：不画；pRelease 时连图集位置也全收回（换世界、换图层、交还原版）
        public static void Hide(bool pRelease = true)
        {
            if (_renderer != null && _renderer.enabled) _renderer.enabled = false;
            if (!pRelease) return;
            _entries.Clear();
            _free.Clear();
            _next = 0;
        }

        static int Take()
        {
            if (_free.Count > 0) return _free.Pop();
            return _next < MaxSlots ? _next++ : 0;
        }

        static void Write(int pSlot, Color32[] pPixels)
        {
            if (_atlas == null) CreateAtlas();
            _atlas.SetPixels32(pSlot % SlotsPerRow * Zone, pSlot / SlotsPerRow * Zone, Zone, Zone, pPixels);
            _atlasDirty = true;
        }

        static void CreateAtlas()
        {
            _atlas = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, false)
            {
                name = "vd_border_flip", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
        }

        // 格坐标换成国界贴图下的本地坐标
        static Vector3 Local(float pX, float pY) => new Vector3((pX - _pivot.x) / _ppu, (pY - _pivot.y) / _ppu, 0f);

        // 挂在国界贴图下面，用同一种材质（精灵着色器，乘顶点色），换上图集。热重载后旧的节点拆掉重建
        static void Ensure(SpriteRenderer pSource)
        {
            if (_atlas == null) CreateAtlas();
            if (_object != null && _parent == pSource.transform) return;
            if (_object != null) Object.Destroy(_object);
            Transform old = pSource.transform.Find("vd_border_flip");
            if (old != null) Object.Destroy(old.gameObject);
            _object = new GameObject("vd_border_flip") { layer = pSource.gameObject.layer };
            _parent = pSource.transform;
            _object.transform.SetParent(_parent, false);
            _object.transform.localPosition = Vector3.zero;
            _object.transform.localRotation = Quaternion.identity;
            _object.transform.localScale = Vector3.one;
            _mesh = new Mesh { name = "vd_border_flip", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _object.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = new Material(pSource.sharedMaterial) { mainTexture = _atlas };
            _renderer.enabled = false;
        }
    }
}
