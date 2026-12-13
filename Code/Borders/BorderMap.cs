using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 平滑边界：接手的图层由这里整张画，不走原版逐块巡检。只改画法，地块归属、征税、占领照旧按块。
    // 三层数据各自只在变的时候算：
    //   几何（每格属于哪座城）：每 0.1 秒比一遍各块地的城，变了的块连同周围两圈重算（BorderGeometry）
    //   映射（城 → 图层上的一方）：每次上色前按原版取归属的函数对一遍各城
    //   颜色（一方的填充、描边）：原版颜色加原版的选中、淡出规则，变了只重涂这一方的块
    // 水面不归任何城、不画边，国界贴着海岸走。描边：外界一格墨线、内侧一格浅带，城市图层同国城界画虚线
    internal static partial class BorderMap
    {
        const ushort Water = ushort.MaxValue;
        // 优先级从低到高：同一版图里的虚线、外界墨线、交战双方之间的战线
        const byte EdgeNone = 0, EdgeInner = 1, EdgeOuter = 2, EdgeFront = 3;
        const float ScanInterval = 0.1f, PaintInterval = 0.05f;
        // 每次扫描顺带核对这么多分之一的地块的水陆（地形变了的地方慢慢跟上）
        const int WaterAuditParts = 50;

        static ZoneCalculator _calc;
        static TileZone[,] _map;
        static int _w, _h, _zonesX, _zonesY;

        // 各块：上次看到的城、它的编号、块里各格出现过哪些编号
        static City[] _zoneCity = Array.Empty<City>();
        static int[] _zoneSlot = Array.Empty<int>();
        static int[][] _zoneOwners = Array.Empty<int[]>();
        // 各格：属于哪个编号（0 无主，Water 水面）、边的种类
        static ushort[] _tile = Array.Empty<ushort>();
        static byte[] _edge = Array.Empty<byte>();

        // 城的编号：只增不减，换世界时清空
        static readonly List<City> _slots = new List<City> { null };
        static readonly Dictionary<City, int> _slotOf = new Dictionary<City, int>();
        static readonly List<HashSet<int>> _slotZones = new List<HashSet<int>> { null };
        static int[] _slotMeta = new int[1];
        static object[] _slotKingdom = new object[1];

        // 当前图层上的各方与颜色，换图层时清空
        static readonly List<IMetaObject> _metas = new List<IMetaObject> { null };
        static readonly Dictionary<IMetaObject, int> _metaOf = new Dictionary<IMetaObject, int>();
        static Color32[] _fill = new Color32[1], _ink = new Color32[1], _inner = new Color32[1], _rim = new Color32[1];
        static bool[] _metaChanged = new bool[1], _keyChanged = new bool[1], _isCity = new bool[1];
        static int[] _key = new int[1];
        static TileZone[] _metaAnchor = new TileZone[1];

        static readonly HashSet<int> _reshape = new HashSet<int>(), _edgeDirty = new HashSet<int>(), _paintDirty = new HashSet<int>();
        static readonly List<int> _scratch = new List<int>(9);

        static MetaTypeAsset _layer;
        static int _option = -1;
        static bool _owned, _whole, _paintedWhole;
        static float _scanAt, _paintAt;
        static int _auditCursor;

        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 InkDark = new Color32(16, 23, 29, 255), InkLight = new Color32(235, 233, 214, 255);
        static readonly Color32 FrontRed = new Color32(226, 64, 52, 255);

        public static bool Enabled = true;
        // 开发命令 borders lift off：截图时不画悬停、外交高亮
        public static bool NoLift;

        // 开发命令 borders stats 读：每次上色的耗时、整张重画的耗时、重算几何的块数
        public static int Builds, Calls, Recolored;
        public static double TotalMs, MaxMs, WholeMs;

        // 设置面板：弯曲幅度变了要整张重算几何；战线、省界、攻城线的开关变了整张重画；版图连片的开关变了重找空洞
        public static void Init()
        {
            Tune.Warp.changed = Reset;
            Tune.FrontLine.changed = Tune.ProvinceLine.changed = Tune.SiegeLine.changed = () => _whole = true;
            Tune.FillHoles.changed = () => _holesDirty = true;
            Tune.LabelTiers.changed = Tune.LabelSplit.changed = () => _labelsChanged = true;
        }

        // 读档、新建世界前
        public static void Reset()
        {
            _calc = null;
            _map = null;
            _owned = false;
            _layer = null;
            _option = -1;
        }

        // 原版按城取归属的图层：城、城的国家；国家或城的文化、宗教、语言、王族、（城主或国王的）家族、主体物种。流体档按单位统计，不接手
        static readonly HashSet<string> CityLayers = new HashSet<string>
            { "city", "kingdom", "culture", "religion", "language", "clan", "family", "subspecies" };
        // 模组自己按城取归属的图层（阵营视图、集团视图）：地块 → 图层上的一方，只看地块的城
        static readonly Dictionary<MetaTypeAsset, MetaZoneGetMetaSimple> _custom = new Dictionary<MetaTypeAsset, MetaZoneGetMetaSimple>();

        public static void Register(MetaTypeAsset pAsset, MetaZoneGetMetaSimple pOf) => _custom[pAsset] = pOf;

        static bool Handles(MetaTypeAsset pAsset) =>
            pAsset != null && (_custom.ContainsKey(pAsset) ||
            CityLayers.Contains(pAsset.id) && pAsset.getZoneOptionState() <= 1 && !pAsset.isMetaZoneOptionSelectedFluid());

        static bool CityLayer => _layer != null && _layer.map_mode == MetaType.City;

        // 返回 true 表示这一帧由平滑边界画好了，跳过原版
        public static bool Draw(ZoneCalculator pCalc)
        {
            if (!Enabled)
            {
                Abandon(pCalc);
                return false;
            }
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            _paintedWhole = false;
            bool drawn = DrawInner(pCalc);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            Calls++;
            TotalMs += ms;
            if (ms > MaxMs) MaxMs = ms;
            if (_paintedWhole) WholeMs = ms;
            return drawn;
        }

        static bool DrawInner(ZoneCalculator pCalc)
        {
            // 读档中：接手着就两边都不画，免得原版画进一半
            if (pCalc?.pixels == null || pCalc.map == null || World.world?.map_stats == null || SmoothLoader.isLoading()) return _owned;
            MetaTypeAsset asset = pCalc._mode_asset;
            if (!Handles(asset))
            {
                if (_owned && _calc == pCalc) Release(pCalc);
                return false;
            }
            Ensure(pCalc);
            int option = asset.getZoneOptionState();
            if (!_owned || asset != _layer || option != _option)
            {
                if (!_owned) TakeOver(pCalc);
                _layer = asset;
                _option = option;
                ResetMetas();
                _whole = true;
            }

            float now = Time.unscaledTime;
            if (now >= _scanAt)
            {
                _scanAt = now + ScanInterval;
                Scan();
            }
            if (!_whole && _reshape.Count == 0 && now < _paintAt)
            {
                if (Animate(now)) _calc.updatePixels();
                UpdateLabels(now);
                return true;
            }
            _paintAt = now + PaintInterval;

            foreach (int id in _reshape) Shape(id);
            _reshape.Clear();
            Remap();
            UpdateWars();
            UpdateSieges();
            Recolor();
            // 空洞按颜色键判定，颜色定了才能找；并入变了的块连同周围两圈重算几何
            FindHoles();
            foreach (int id in _reshape) Shape(id);
            _reshape.Clear();
            if (_whole)
            {
                for (int id = 0; id < _zoneSlot.Length; id++)
                {
                    _edgeDirty.Add(id);
                    _paintDirty.Add(id);
                }
                _whole = false;
                _paintedWhole = true;
            }
            foreach (int id in _edgeDirty) Edges(id);
            _edgeDirty.Clear();
            CaptureOldFaces();
            bool changed = false;
            foreach (int id in _paintDirty) changed |= Paint(id);
            if (changed) _labelDirty = true;
            if (_flips.Count > 0 || _flipCities.Count > 0) PlanFlips(now, _paintDirty);
            _paintDirty.Clear();
            changed |= Animate(now);
            if (changed) _calc.updatePixels();
            UpdateLabels(now);
            return true;
        }

        // 系统停用时：交还原版
        public static void Abandon(ZoneCalculator pCalc)
        {
            if (!_owned || pCalc != _calc) return;
            try { Release(pCalc); }
            catch (Exception e) { Debug.LogError("[外交大修] 平滑边界交还原版时出错：" + e); }
            _owned = false;
        }

        static void TakeOver(ZoneCalculator pCalc)
        {
            pCalc.clearCurrentDrawnZones(false);
            pCalc._to_clean_up.Clear();
            Array.Clear(pCalc.pixels, 0, pCalc.pixels.Length);
            pCalc.updatePixels();
            _owned = true;
        }

        // 换到不接手的图层：清掉自己画的，所有块的重画记号作废，原版下一轮整张重画
        static void Release(ZoneCalculator pCalc)
        {
            ClearFlips();
            LabelOverlay.Hide();
            _owned = false;
            _layer = null;
            _option = -1;
            Array.Clear(pCalc.pixels, 0, pCalc.pixels.Length);
            pCalc.updatePixels();
            foreach (TileZone zone in pCalc.zones) zone.resetRenderHelpers();
            pCalc.clearCurrentDrawnZones(true);
        }

        static void Ensure(ZoneCalculator pCalc)
        {
            if (_calc == pCalc && ReferenceEquals(_map, pCalc.map) && _tile.Length == pCalc.pixels.Length) return;
            _calc = pCalc;
            _map = pCalc.map;
            _w = MapBox.width;
            _h = MapBox.height;
            _zonesX = pCalc.zones_total_x;
            _zonesY = pCalc.zones_total_y;
            int zones = _zonesX * _zonesY;
            _zoneCity = new City[zones];
            _zoneSlot = new int[zones];
            _zoneOwners = new int[zones][];
            ResetHoles(zones);
            _tile = new ushort[pCalc.pixels.Length];
            _edge = new byte[pCalc.pixels.Length];
            _cap = new ushort[pCalc.pixels.Length];
            ResetSieges();
            _slots.Clear();
            _slots.Add(null);
            _slotOf.Clear();
            _slotZones.Clear();
            _slotZones.Add(null);
            _slotMeta = new int[64];
            _slotKingdom = new object[64];
            _reshape.Clear();
            _edgeDirty.Clear();
            _paintDirty.Clear();
            ResetMetas();
            _whole = true;
            _scanAt = _paintAt = 0f;
            // 先全部标成要重算：Scan 比对之前各块都还没有城
            for (int id = 0; id < zones; id++) _reshape.Add(id);
        }

        static void ResetMetas()
        {
            _metas.Clear();
            _metas.Add(null);
            _metaOf.Clear();
            Array.Clear(_slotMeta, 0, _slotMeta.Length);
            Array.Clear(_lift, 0, _lift.Length);
            ClearSieges();
            ClearFlips();
            ClearLabels();
            _hover = 0;
            _liftAt = 0f;
            _holesDirty = true;
        }

        static int SlotOf(City pCity)
        {
            if (pCity == null) return 0;
            if (_slotOf.TryGetValue(pCity, out int slot)) return slot;
            slot = _slots.Count;
            if (slot >= Water)
            {
                // 编号用尽（极长的局）：下一帧整张重建
                _calc = null;
                return 0;
            }
            _slots.Add(pCity);
            _slotOf[pCity] = slot;
            _slotZones.Add(new HashSet<int>());
            if (slot >= _slotMeta.Length)
            {
                Array.Resize(ref _slotMeta, _slotMeta.Length * 2);
                Array.Resize(ref _slotKingdom, _slotKingdom.Length * 2);
            }
            return slot;
        }

        static int MetaOf(IMetaObject pMeta)
        {
            if (pMeta == null || !pMeta.isAlive()) return 0;
            if (_metaOf.TryGetValue(pMeta, out int index)) return index;
            index = _metas.Count;
            _metas.Add(pMeta);
            _metaOf[pMeta] = index;
            if (index >= _fill.Length)
            {
                int size = Math.Max(index + 1, _fill.Length * 2);
                Array.Resize(ref _fill, size);
                Array.Resize(ref _ink, size);
                Array.Resize(ref _inner, size);
                Array.Resize(ref _rim, size);
                Array.Resize(ref _key, size);
                Array.Resize(ref _metaChanged, size);
                Array.Resize(ref _keyChanged, size);
                Array.Resize(ref _lift, size);
                Array.Resize(ref _isCity, size);
                Array.Resize(ref _metaAnchor, size);
            }
            _fill[index] = _ink[index] = _inner[index] = _rim[index] = Clear;
            _key[index] = int.MinValue;
            _isCity[index] = pMeta is City;
            return index;
        }

        // 各块的城变了：连同周围两圈重算几何
        static void Scan()
        {
            List<TileZone> zones = _calc.zones;
            for (int i = 0; i < zones.Count; i++)
            {
                TileZone zone = zones[i];
                City city = zone.city;
                if (city != null && city.isRekt()) city = null;
                if (ReferenceEquals(city, _zoneCity[zone.id])) continue;
                _zoneCity[zone.id] = city;
                SetZoneSlot(zone.id, SlotOf(city));
                MarkAround(zone.x, zone.y, BorderGeometry.Reach, _reshape);
            }
            // 水陆：轮流核对一部分块
            int count = Math.Max(1, zones.Count / WaterAuditParts);
            for (int i = 0; i < count; i++)
            {
                if (_auditCursor >= zones.Count) _auditCursor = 0;
                TileZone zone = zones[_auditCursor++];
                foreach (WorldTile tile in zone.tiles)
                {
                    if (IsWater(tile) == (_tile[tile.data.tile_id] == Water)) continue;
                    _reshape.Add(zone.id);
                    break;
                }
            }
        }

        static void MarkAround(int pX, int pY, int pReach, HashSet<int> pSet)
        {
            for (int dy = -pReach; dy <= pReach; dy++)
            {
                int y = pY + dy;
                if (y < 0 || y >= _zonesY) continue;
                for (int dx = -pReach; dx <= pReach; dx++)
                {
                    int x = pX + dx;
                    if (x >= 0 && x < _zonesX) pSet.Add(x + y * _zonesX);
                }
            }
        }

        static bool IsWater(WorldTile pTile)
        {
            TileTypeBase type = pTile.Type;
            return type != null && (type.ocean || type.liquid && !type.lava);
        }

        // 重算一块地里每格的归属
        static void Shape(int pZone)
        {
            TileZone zone = _calc.getZone(pZone % _zonesX, pZone / _zonesX);
            if (zone == null) return;
            int[] old = _zoneOwners[pZone];
            if (old != null)
                foreach (int slot in old) _slotZones[slot].Remove(pZone);

            // 周围两圈都是同一座城（并入的空洞按并给的城算）：不用投票
            int uniform = _zoneVote[pZone];
            for (int dy = -BorderGeometry.Reach; dy <= BorderGeometry.Reach && uniform >= 0; dy++)
            for (int dx = -BorderGeometry.Reach; dx <= BorderGeometry.Reach; dx++)
            {
                int x = Mathf.Clamp(zone.x + dx, 0, _zonesX - 1), y = Mathf.Clamp(zone.y + dy, 0, _zonesY - 1);
                if (_zoneVote[x + y * _zonesX] == uniform) continue;
                uniform = -1;
                break;
            }

            _scratch.Clear();
            bool land = false;
            foreach (WorldTile tile in zone.tiles)
            {
                int t = tile.data.tile_id;
                if (IsWater(tile))
                {
                    _tile[t] = Water;
                    continue;
                }
                land = true;
                int slot = uniform >= 0 ? uniform : BorderGeometry.Owner(tile.x, tile.y, _zoneVote, _zonesX, _zonesY);
                _tile[t] = (ushort)slot;
                if (slot != 0 && !_scratch.Contains(slot)) _scratch.Add(slot);
            }
            if (land != _zoneLand[pZone])
            {
                _zoneLand[pZone] = land;
                _holesDirty = true;
            }
            int[] owners = _scratch.ToArray();
            ReshapedSieges(pZone, old, owners);
            _zoneOwners[pZone] = owners;
            foreach (int slot in owners) _slotZones[slot].Add(pZone);
            MarkAround(zone.x, zone.y, 1, _edgeDirty);
            MarkAround(zone.x, zone.y, 1, _paintDirty);
            Builds++;
        }

        // 城 → 图层上的一方；换了一方的城，它的块连同四周重判边、重涂
        static void Remap()
        {
            if (!_custom.TryGetValue(_layer, out MetaZoneGetMetaSimple getter)) getter = AssetManager.meta_type_library.getZoneDelegate(_layer);
            // 各方取颜色时用的地块（原版的选中规则和附庸配色按地块取国家）：每次重新挑
            Array.Clear(_metaAnchor, 0, _metaAnchor.Length);
            for (int slot = 1; slot < _slots.Count; slot++)
            {
                City city = _slots[slot];
                int meta = 0;
                object kingdom = null;
                if (city != null && !city.isRekt() && city.zones.Count > 0)
                {
                    TileZone anchor = city.zones[0];
                    meta = MetaOf(getter(anchor));
                    kingdom = city.kingdom;
                    if (meta != 0 && _metaAnchor[meta] == null) _metaAnchor[meta] = anchor;
                }
                if (meta == _slotMeta[slot] && ReferenceEquals(kingdom, _slotKingdom[slot])) continue;
                // 城换了国家、显示的一方也变了：翻牌
                if (Tune.Flip.On && meta != _slotMeta[slot] && _slotMeta[slot] != 0 && meta != 0 && _slotKingdom[slot] != null && !ReferenceEquals(kingdom, _slotKingdom[slot]))
                    NoteFlip(slot, city, kingdom as Kingdom);
                _slotMeta[slot] = meta;
                _slotKingdom[slot] = kingdom;
                _holesDirty = true;
                foreach (int id in _slotZones[slot])
                {
                    MarkAround(id % _zonesX, id / _zonesX, 1, _edgeDirty);
                    MarkAround(id % _zonesX, id / _zonesX, 1, _paintDirty);
                }
            }
        }

        // 各方的颜色：原版颜色，经原版的选中、淡出规则（以及挂在那里的附庸配色）；变了的一方重涂它的块
        static void Recolor()
        {
            // 原版让悬停、选中的一方描边在原色和黑色之间脉动（按 outline_animation 插值，只在这一处读）。
            // 这里的颜色是静态调色板，浅带、墨线、省界都取自描边色：取色时把脉动定在 0，
            // 否则这一方每次上色都变色、整片重涂，看上去整块版图在闪。悬停和外交高亮另由提亮标出
            float pulse = _calc.outline_animation;
            _calc.outline_animation = 0f;
            try { RecolorMetas(); }
            finally { _calc.outline_animation = pulse; }
            for (int slot = 1; slot < _slots.Count; slot++)
            {
                int m = _slotMeta[slot];
                if (_keyChanged[m])
                {
                    _holesDirty = true;
                    foreach (int id in _slotZones[slot])
                    {
                        MarkAround(id % _zonesX, id / _zonesX, 1, _edgeDirty);
                        MarkAround(id % _zonesX, id / _zonesX, 1, _paintDirty);
                    }
                }
                else if (_metaChanged[m])
                    foreach (int id in _slotZones[slot]) _paintDirty.Add(id);
            }
        }

        static void RecolorMetas()
        {
            bool clear = _calc._cached_should_be_clear_color;
            bool cities = CityLayer;
            for (int m = 1; m < _metas.Count; m++)
            {
                _metaChanged[m] = false;
                IMetaObject meta = _metas[m];
                TileZone anchor = _metaAnchor[m];
                Color32 fill = Clear, ink = Clear, inner = Clear, rim = Clear;
                int key = -1;
                if (meta != null && meta.isAlive() && anchor?.city != null)
                {
                    ColorAsset color = meta.getColor();
                    // 拉近时原版清掉填充只留边：先按不清的取色，颜色键和墨线的深浅都按它
                    fill = color.getColorBorderInsideAlpha32();
                    Color32 edge = color.getColorMainSecond32();
                    _calc.checkFadeAndSelectionColors(anchor, ref fill, ref edge, 0f, meta, _layer, meta.isFavorite());
                    Color32 tone = fill;
                    key = tone.r << 16 | tone.g << 8 | tone.b;
                    if (clear) fill = Clear;
                    if (tone.r * 0.2126f + tone.g * 0.7152f + tone.b * 0.0722f >= 40f)
                    {
                        // 墨线：深色，带一点本方的颜色
                        ink = Color32.Lerp(InkDark, edge, 0.1f);
                        ink.a = edge.a;
                    }
                    else
                    {
                        // 底色暗到压住深色墨线：用提亮的本色
                        ink = Color32.Lerp(tone, InkLight, 0.45f);
                        ink.a = (byte)(edge.a * 0.85f);
                    }
                    if (clear)
                    {
                        // 拉近只画边：深色墨线会埋进山地和森林，改用压暗的原版描边色
                        ink = Color32.Lerp(edge, InkDark, 0.3f);
                        ink.a = edge.a;
                        inner = ink;
                        inner.a = (byte)(edge.a * 0.6f);
                    }
                    // 内侧浅带带出原版描边色（附庸的描边是宗主色）
                    rim = Color32.Lerp(tone, edge, 0.5f);
                    rim.a = (byte)Math.Min(edge.a, fill.a + (cities ? 80 : 60));
                    // 悬停、外交神力选中的一方提亮，敌国泛红（原版是按块叠方片）
                    if (_lift[m] != LiftNone && !NoLift) fill = Lift(fill, _lift[m] == LiftSelf ? _liftColor : _enemyColor, clear);
                    // 省界：按（提亮之后的）填充取对比色，亮的压暗一半，暗的提亮三成，比国界淡、不带浅带
                    if (!clear)
                    {
                        bool bright = fill.r * 0.2126f + fill.g * 0.7152f + fill.b * 0.0722f >= 40f;
                        inner = bright ? Color32.Lerp(fill, InkDark, 0.5f) : Color32.Lerp(fill, InkLight, 0.3f);
                        inner.a = (byte)(edge.a * (bright ? 1f : 0.85f));
                    }
                }
                // 颜色键变了（如附庸并成行省）：和邻居之间是实线还是虚线要重判
                _keyChanged[m] = key != _key[m];
                _key[m] = key;
                if (Same(fill, _fill[m]) && Same(ink, _ink[m]) && Same(inner, _inner[m]) && Same(rim, _rim[m])) continue;
                _fill[m] = fill;
                _ink[m] = ink;
                _inner[m] = inner;
                _rim[m] = rim;
                _metaChanged[m] = true;
                Recolored++;
            }
        }

        static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;

        static Color32 Lift(Color32 pFill, Color32 pTarget, bool pClear)
        {
            if (pClear)
            {
                pTarget.a = 60;
                return pTarget;
            }
            byte alpha = pFill.a;
            Color32 lifted = Color32.Lerp(pFill, pTarget, 0.3f);
            lifted.a = (byte)Math.Min(255, alpha + 40);
            return lifted;
        }

        // ---------- 悬停、点击按显示的轮廓 ----------

        // 高亮：原版按块叠方片的几处（悬停、外交神力选中的王国、它们的敌国）都改成上色时提亮这一方的格子。
        // 输入（悬停的一方和它所在的国家、外交神力选中的国家、高亮敌国开关）变了才重算；战争会变，另外每秒对一遍
        const byte LiftNone = 0, LiftSelf = 1, LiftEnemy = 2;
        static byte[] _lift = new byte[1];
        static int _hover;
        static Kingdom _hoverKingdom, _focus;
        static bool _enemies;
        static float _liftAt;
        static Color32 _liftColor = new Color32(255, 255, 255, 255), _enemyColor = new Color32(255, 40, 40, 255);

        // 开发命令 borders probe：一行格子的显示归属、边的种类、贴图颜色，只列变化处
        public static IEnumerable<string> Probe(int pX, int pY, int pLength)
        {
            string last = null;
            for (int x = pX; x < pX + pLength && x < _w; x++)
            {
                int t = x + pY * _w;
                int m = MetaAt(t);
                string line = $"meta={(m == 0 ? "-" : _metas[m]?.name)} edge={_edge[t]} px={_calc.pixels[t]}";
                if (line == last) continue;
                last = line;
                yield return $"  x={x} {line}";
            }
        }

        public static string EdgeCounts
        {
            get
            {
                var n = new int[4];
                foreach (byte e in _edge) n[e]++;
                return $"inner={n[EdgeInner]} outer={n[EdgeOuter]} front={n[EdgeFront]}";
            }
        }

        public static string HoverName => _hover > 0 && _hover < _metas.Count ? _metas[_hover]?.name + " focus=" + _focus?.name : "-";

        public static bool Owns(MetaTypeAsset pAsset) => _owned && pAsset != null && pAsset == _layer;

        // 原版 drawCursorZones 每帧调：记下鼠标所在格显示归属的一方；返回 true 表示原版的方片不用画
        public static bool Highlight(QuantumSpriteAsset pAsset)
        {
            if (!Owns(World.world?.getCachedMapMetaAsset()))
            {
                _hover = 0;
                _hoverKingdom = null;
                return false;
            }
            int meta = 0;
            Kingdom kingdom = null;
            if (!World.world.isBusyWithUI() && InputHelpers.mouseSupported && Zones.showMapBorders())
            {
                WorldTile tile = World.world.getMouseTilePosCachedFrame();
                if (tile != null && (uint)tile.data.tile_id < (uint)_tile.Length)
                {
                    meta = MetaAt(tile.data.tile_id);
                    kingdom = KingdomAt(tile.data.tile_id);
                }
            }
            _liftColor = pAsset.color;
            _enemyColor = pAsset.color_2;
            UpdateLift(meta, kingdom, _focus, PlayerConfig.optionBoolEnabled("highlight_kingdom_enemies"));
            return true;
        }

        // 原版 drawSelectedKingdomZones 每帧调（外交神力选中了王国时叠方片）：记下这个国家；返回 true 表示原版的方片不用画
        public static bool HighlightSelected()
        {
            Kingdom focus = World.world.isSelectedPower("relations") ? SelectedMetas.selected_kingdom : null;
            if (!Owns(World.world?.getCachedMapMetaAsset()))
            {
                _focus = null;
                return false;
            }
            UpdateLift(_hover, _hoverKingdom, focus, _enemies);
            return true;
        }

        static void UpdateLift(int pHover, Kingdom pHoverKingdom, Kingdom pFocus, bool pEnemies)
        {
            float now = Time.unscaledTime;
            if (pHover == _hover && pHoverKingdom == _hoverKingdom && pFocus == _focus && pEnemies == _enemies && now < _liftAt) return;
            _hover = pHover;
            _hoverKingdom = pHoverKingdom;
            _focus = pFocus;
            _enemies = pEnemies;
            _liftAt = now + 1f;
            Array.Clear(_lift, 0, _lift.Length);
            if (pHover > 0 && pHover < _lift.Length) _lift[pHover] = LiftSelf;
            // 外交神力：选中的国家连同它的敌国；悬停：原版只在城市、王国、联盟图层上标敌国，且要开着高亮敌国
            Kingdom enemiesOf = pFocus != null && pFocus.isAlive() ? pFocus
                : pEnemies && pHoverKingdom != null && pHoverKingdom.isAlive() && EnemyLayer ? pHoverKingdom : null;
            if (pFocus == null && enemiesOf == null) return;
            for (int slot = 1; slot < _slots.Count; slot++)
            {
                int m = _slotMeta[slot];
                if (m == 0 || !(_slotKingdom[slot] is Kingdom kingdom) || !kingdom.isAlive()) continue;
                if (kingdom == pFocus) _lift[m] = LiftSelf;
                else if (enemiesOf != null && _lift[m] == LiftNone && kingdom.isEnemy(enemiesOf)) _lift[m] = LiftEnemy;
            }
        }

        static bool EnemyLayer => _layer != null && (_layer.id == "city" || _layer.id == "kingdom" || _layer.id == "alliance");

        // 模组自己的图层的提示、点击：按显示的轮廓换地块（地格）；不接手时原样返回
        public static TileZone Shown(TileZone pZone, MetaTypeAsset pAsset) =>
            Owns(pAsset) ? DisplayedZone(World.world.getMouseTilePosCachedFrame()) ?? pZone : pZone;

        public static WorldTile Shown(WorldTile pTile) =>
            Owns(World.world?.getCachedMapMetaAsset()) ? DisplayedZone(pTile)?.centerTile ?? pTile : pTile;

        // 鼠标所在格显示归 A 城、地块却属于 B 城时：A 城离这一格最近的一块地，原版的提示和点击按它取；不用换时返回 null
        public static TileZone DisplayedZone(WorldTile pTile)
        {
            if (!_owned || pTile?.zone == null || _calc == null || (uint)pTile.data.tile_id >= (uint)_tile.Length) return null;
            int c = _tile[pTile.data.tile_id];
            if (c == 0 || c == Water) return null;
            City city = _slots[c];
            TileZone zone = pTile.zone;
            if (city == null || zone.city == city) return null;
            TileZone best = null;
            int bestDistance = int.MaxValue;
            // 并入的空洞（地块无主）里离城可能更远：多找几圈
            int reach = zone.city == null ? HoleReach : BorderGeometry.Reach;
            for (int dy = -reach; dy <= reach; dy++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                TileZone near = _calc.getZone(zone.x + dx, zone.y + dy);
                int distance = dx * dx + dy * dy;
                if (near?.city != city || distance >= bestDistance) continue;
                best = near;
                bestDistance = distance;
            }
            return best;
        }

        // 开发命令 borders palette：当前图层各方的颜色
        public static IEnumerable<string> DescribePalette()
        {
            for (int m = 1; m < _metas.Count; m++)
            {
                IMetaObject meta = _metas[m];
                if (meta == null || !meta.isAlive()) continue;
                ColorAsset color = meta.getColor();
                yield return $"  {meta.name} fill={_fill[m]} ink={_ink[m]} rim={_rim[m]} inside={color.getColorBorderInsideAlpha32()} main2={color.getColorMainSecond32()}";
            }
        }

        // 每格边的种类：四邻有归别方的就是外界；同一片版图里的分界是内界（只在编号小的一侧画一格虚线）
        static void Edges(int pZone)
        {
            int x0 = pZone % _zonesX * BorderGeometry.ZoneSize, y0 = pZone / _zonesX * BorderGeometry.ZoneSize;
            for (int y = y0; y < y0 + BorderGeometry.ZoneSize && y < _h; y++)
            for (int x = x0; x < x0 + BorderGeometry.ZoneSize && x < _w; x++)
            {
                int t = x + y * _w;
                int c = _tile[t];
                byte edge = EdgeNone;
                int m = MetaAt(t);
                if (m != 0)
                {
                    edge = Classify(t, m, x + 1 < _w ? t + 1 : -1);
                    if (edge < EdgeFront) edge = Math.Max(edge, Classify(t, m, x > 0 ? t - 1 : -1));
                    if (edge < EdgeFront) edge = Math.Max(edge, Classify(t, m, y + 1 < _h ? t + _w : -1));
                    if (edge < EdgeFront) edge = Math.Max(edge, Classify(t, m, y > 0 ? t - _w : -1));
                }
                _edge[t] = edge;
            }
        }

        static byte Classify(int t, int m, int pNeighbor)
        {
            if (pNeighbor < 0 || _tile[pNeighbor] == Water) return EdgeNone;
            int nm = MetaAt(pNeighbor);
            if (nm == m) return EdgeNone;
            Kingdom a = KingdomAt(t), b = KingdomAt(pNeighbor);
            // 交战双方相接（城市、王国、联盟图层）：战线
            if (a != null && b != null && a != b && EnemyLayer && Tune.FrontLine.On && AtWar(a, b)) return EdgeFront;
            // 同国的两座城（各方就是城本身时）、颜色相同的两方（附庸配色把行省涂成宗主色）：同一片版图里的分界
            bool within = nm != 0 && (_key[nm] == _key[m] || _isCity[m] && _isCity[nm] && a == b);
            if (within) return m < nm && Tune.ProvinceLine.On ? EdgeInner : EdgeNone;
            return EdgeOuter;
        }

        static bool Paint(int pZone)
        {
            Color32[] pixels = _calc.pixels;
            int x0 = pZone % _zonesX * BorderGeometry.ZoneSize, y0 = pZone / _zonesX * BorderGeometry.ZoneSize;
            bool changed = false;
            for (int y = y0; y < y0 + BorderGeometry.ZoneSize && y < _h; y++)
            for (int x = x0; x < x0 + BorderGeometry.ZoneSize && x < _w; x++)
            {
                int t = x + y * _w;
                Color32 color = Clear;
                {
                    int m = MetaAt(t);
                    if (m != 0)
                    {
                        byte edge = _edge[t];
                        if (edge == EdgeFront)
                        {
                            color = FrontRed;
                            color.a = _ink[m].a;
                        }
                        else if (edge == EdgeOuter) color = _ink[m];
                        // 省界：一格实线，不带浅带
                        else if (edge == EdgeInner) color = _inner[m];
                        else if (NextToOuter(m, x, y, t)) color = _rim[m];
                        else color = _fill[m];
                    }
                }
                if (Same(pixels[t], color)) continue;
                pixels[t] = color;
                changed = true;
            }
            return changed;
        }

        // 紧挨着同一方外界墨线的一格：内侧浅带
        static bool NextToOuter(int m, int x, int y, int t) =>
            x + 1 < _w && Outer(m, t + 1) || x > 0 && Outer(m, t - 1) ||
            y + 1 < _h && Outer(m, t + _w) || y > 0 && Outer(m, t - _w);

        static bool Outer(int m, int t) => _edge[t] >= EdgeOuter && MetaAt(t) == m;

        // 一格显示归哪一方：攻城中被吃下的格子归进攻方，其余归所在的城对应的一方
        static int MetaAt(int t)
        {
            int c = _tile[t];
            if (c == 0 || c == Water) return 0;
            int siege = _cap[t];
            return siege != 0 ? _sieges[siege - 1].Meta : _slotMeta[c];
        }

        static Kingdom KingdomAt(int t)
        {
            int c = _tile[t];
            if (c == 0 || c == Water) return null;
            int siege = _cap[t];
            return siege != 0 ? _sieges[siege - 1].By : _slotKingdom[c] as Kingdom;
        }
    }

    // 接手的图层跳过原版的逐块巡检
    [HarmonyPatch(typeof(ZoneCalculator), "redrawZones")]
    static class Patch_SmoothBorders
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix(ZoneCalculator __instance)
        {
            if (!Safety.On(Sys.Interface) || !Settings.BordersEnabled)
            {
                BorderMap.Abandon(__instance);
                return true;
            }
            try { return !BorderMap.Draw(__instance); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, "平滑边界", e);
                BorderMap.Abandon(__instance);
                return true;
            }
        }
    }

    // 悬停高亮：接手的图层按轮廓提亮，不画原版的整块方片
    [HarmonyPatch(typeof(QuantumSpriteLibrary), "drawCursorZones")]
    static class Patch_SmoothBorderHighlight
    {
        static bool Prefix(QuantumSpriteAsset pAsset)
        {
            if (!Safety.On(Sys.Interface)) return true;
            try { return !BorderMap.Highlight(pAsset); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, "平滑边界·悬停高亮", e);
                return true;
            }
        }
    }

    // 外交神力选中王国的高亮：同上
    [HarmonyPatch(typeof(QuantumSpriteLibrary), "drawSelectedKingdomZones")]
    static class Patch_SmoothBorderSelected
    {
        static bool Prefix()
        {
            if (!Safety.On(Sys.Interface)) return true;
            try { return !BorderMap.HighlightSelected(); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, "平滑边界·外交神力高亮", e);
                return true;
            }
        }
    }

    // 悬停提示：按鼠标所在格显示的归属取城
    [HarmonyPatch(typeof(MetaTypeLibrary), "checkCursorTooltipDefault")]
    static class Patch_SmoothBorderTooltip
    {
        static void Prefix(ref TileZone pTile, MetaTypeAsset pAsset)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                if (!BorderMap.Owns(pAsset)) return;
                TileZone shown = BorderMap.DisplayedZone(World.world.getMouseTilePosCachedFrame());
                if (shown != null) pTile = shown;
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "平滑边界·悬停提示", e); }
        }
    }

    // 点击地图打开城市、王国窗口：同上
    [HarmonyPatch]
    static class Patch_SmoothBorderClick
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectCity));
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectKingdom));
        }

        static void Prefix(ref WorldTile pTile)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                if (!BorderMap.Owns(World.world?.getCachedMapMetaAsset())) return;
                TileZone shown = BorderMap.DisplayedZone(pTile);
                if (shown != null) pTile = shown.centerTile;
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "平滑边界·点击", e); }
        }
    }
}
