using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 平滑边界渲染：接管的图层跳过原版逐块巡检，仅改变渲染轮廓，地块实际归属与逻辑仍按原版区块执行。
    internal static partial class BorderMap
    {
        const ushort Water = ushort.MaxValue;
        const byte EdgeNone = 0, EdgeInner = 1, EdgeOuter = 2, EdgeFront = 3;
        const float ScanInterval = 0.1f, PaintInterval = 0.05f;
        const int WaterAuditParts = 50;

        static ZoneCalculator _calc;
        static TileZone[,] _map;
        static int _w, _h, _zonesX, _zonesY;

        static City[] _zoneCity = Array.Empty<City>();
        static int[] _zoneSlot = Array.Empty<int>();
        static int[][] _zoneOwners = Array.Empty<int[]>();
        static ushort[] _tile = Array.Empty<ushort>();
        static byte[] _edge = Array.Empty<byte>();

        static readonly List<City> _slots = new List<City> { null };
        static readonly Dictionary<City, int> _slotOf = new Dictionary<City, int>();
        static readonly List<HashSet<int>> _slotZones = new List<HashSet<int>> { null };
        static int[] _slotMeta = new int[1];
        static object[] _slotKingdom = new object[1];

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
        public static bool NoLift;

        public static int Builds, Calls, Recolored;
        public static double TotalMs, MaxMs, WholeMs;

        public static void Init()
        {
            WorldCache.OnClear(Reset);
            Tune.Warp.changed = Reset;
            Tune.LabelSplit.changed = () => _labelsChanged = true;
            Tune.SiegeLine.changed = Tune.FrontLine.changed = Tune.ProvinceLine.changed = () => _whole = true;
        }

        public static void Reset()
        {
            _calc = null;
            _map = null;
            _owned = false;
            _layer = null;
            _option = -1;
            ClearFlips();
            LabelOverlay.Hide();
        }

        // 原版按城取归属的图层；流体模式按单位统计，不接管。
        static readonly HashSet<string> CityLayers = new HashSet<string>
            { "city", "kingdom", "culture", "religion", "language", "clan", "family", "subspecies" };
        static readonly Dictionary<MetaTypeAsset, MetaZoneGetMetaSimple> _custom = new Dictionary<MetaTypeAsset, MetaZoneGetMetaSimple>();

        public static void Register(MetaTypeAsset pAsset, MetaZoneGetMetaSimple pOf) => _custom[pAsset] = pOf;

        static bool Handles(MetaTypeAsset pAsset) =>
            pAsset != null && (_custom.ContainsKey(pAsset) ||
            CityLayers.Contains(pAsset.id) && pAsset.getZoneOptionState() <= 1 && !pAsset.isMetaZoneOptionSelectedFluid());

        static bool CityLayer => _layer != null && _layer.map_mode == MetaType.City;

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
            // 读档期间若处于接管状态则双侧均不绘制，避免原版半途写入脏像素。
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
            // 王国与城市销毁后 data、asset 即为空，国名须在 Remap 之后刷新，到期时不走快速返回。
            if (!_whole && _reshape.Count == 0 && now < _paintAt && !LabelsDue(now))
            {
                if (Animate(now)) _calc.updatePixels();
                UpdateLabels(now);
                return true;
            }
            _paintAt = now + PaintInterval;

            foreach (int id in _reshape) Shape(id);
            _reshape.Clear();
            Remap();
            // UpdateSieges 清除攻守方已灭亡的攻城，须先于读取攻城记录的 UpdateWars。
            UpdateSieges();
            UpdateWars();
            Recolor();
            // 空洞判定依赖颜色键，须在 Recolor 之后执行并重算受影响块及周围两圈几何。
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
            ClearLabels();
            _whole = true;
            _scanAt = _paintAt = 0f;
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
            KeepLabels();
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
                // 城市槽位（ushort）耗尽时触发下帧全图重建。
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

        static void Shape(int pZone)
        {
            TileZone zone = _calc.getZone(pZone % _zonesX, pZone / _zonesX);
            if (zone == null) return;
            int[] old = _zoneOwners[pZone];
            if (old != null)
                foreach (int slot in old) _slotZones[slot].Remove(pZone);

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

        static MetaZoneGetMetaSimple LayerGetter =>
            _custom.TryGetValue(_layer, out MetaZoneGetMetaSimple getter) ? getter : AssetManager.meta_type_library.getZoneDelegate(_layer);

        static int AnchoredMeta(MetaZoneGetMetaSimple pGetter, TileZone pAnchor)
        {
            int meta = MetaOf(pGetter(pAnchor));
            if (meta != 0 && _metaAnchor[meta] == null) _metaAnchor[meta] = pAnchor;
            return meta;
        }

        static void Remap()
        {
            MetaZoneGetMetaSimple getter = LayerGetter;
            Array.Clear(_metaAnchor, 0, _metaAnchor.Length);
            for (int slot = 1; slot < _slots.Count; slot++)
            {
                City city = _slots[slot];
                int meta = 0;
                object kingdom = null;
                if (city != null && !city.isRekt() && city.zones.Count > 0)
                {
                    meta = AnchoredMeta(getter, city.zones[0]);
                    kingdom = city.kingdom;
                }
                if (meta == _slotMeta[slot] && ReferenceEquals(kingdom, _slotKingdom[slot])) continue;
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

        static void Recolor()
        {
            // 取色时将原版 outline_animation 临时置零，避免悬停/选中脉动触发每帧全片重涂闪烁；高亮改由 _lift 处理。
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
                    // 颜色键取未清除填充时的底色，拉近只画边时也不变。
                    fill = color.getColorBorderInsideAlpha32();
                    Color32 edge = color.getColorMainSecond32();
                    _calc.checkFadeAndSelectionColors(anchor, ref fill, ref edge, 0f, meta, _layer, meta.isFavorite());
                    Color32 tone = fill;
                    key = tone.r << 16 | tone.g << 8 | tone.b;
                    if (clear)
                    {
                        // 原版拉近后不再调用高亮绘制，_lift 停留在最后悬停的一方，此时不得据其提亮。
                        fill = Clear;
                        ink = Color32.Lerp(edge, InkDark, 0.3f);
                        ink.a = edge.a;
                        inner = ink;
                        inner.a = (byte)(edge.a * 0.6f);
                    }
                    else
                    {
                        if (tone.r * 0.2126f + tone.g * 0.7152f + tone.b * 0.0722f >= 40f)
                        {
                            ink = Color32.Lerp(InkDark, edge, 0.1f);
                            ink.a = edge.a;
                        }
                        else
                        {
                            ink = Color32.Lerp(tone, InkLight, 0.45f);
                            ink.a = (byte)(edge.a * 0.85f);
                        }
                        rim = Color32.Lerp(tone, edge, 0.5f);
                        rim.a = (byte)Math.Min(edge.a, fill.a + (cities ? 80 : 60));
                        if (_lift[m] != LiftNone && !NoLift) fill = Lift(fill, _lift[m] == LiftSelf ? _liftColor : _enemyColor);
                        bool bright = fill.r * 0.2126f + fill.g * 0.7152f + fill.b * 0.0722f >= 40f;
                        inner = bright ? Color32.Lerp(fill, InkDark, 0.5f) : Color32.Lerp(fill, InkLight, 0.3f);
                        inner.a = (byte)(edge.a * (bright ? 1f : 0.85f));
                    }
                }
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

        static Color32 Lift(Color32 pFill, Color32 pTarget)
        {
            byte alpha = pFill.a;
            Color32 lifted = Color32.Lerp(pFill, pTarget, 0.3f);
            lifted.a = (byte)Math.Min(255, alpha + 40);
            return lifted;
        }

        const byte LiftNone = 0, LiftSelf = 1, LiftEnemy = 2;
        static byte[] _lift = new byte[1];
        static int _hover;
        static Kingdom _hoverKingdom, _focus;
        static bool _enemies;
        static float _liftAt;
        static Color32 _liftColor = new Color32(255, 255, 255, 255), _enemyColor = new Color32(255, 40, 40, 255);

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

        public static TileZone Shown(TileZone pZone, MetaTypeAsset pAsset) =>
            Owns(pAsset) ? DisplayedZone(World.world.getMouseTilePosCachedFrame()) ?? pZone : pZone;

        public static WorldTile Shown(WorldTile pTile) =>
            Owns(World.world?.getCachedMapMetaAsset()) ? DisplayedZone(pTile)?.centerTile ?? pTile : pTile;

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
            if (a != null && b != null && a != b && EnemyLayer && Tune.FrontLine.On && AtWar(a, b)) return EdgeFront;
            bool within = nm != 0 && (_key[nm] == _key[m] || _isCity[m] && _isCity[nm] && a == b);
            // 同色版图内界仅在编号较小一侧绘制单格细线，避免双格重叠；关闭省界时同国城界照常绘制。
            if (within) return m < nm && (a == b || Tune.ProvinceLine.On) ? EdgeInner : EdgeNone;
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

        static bool NextToOuter(int m, int x, int y, int t) =>
            x + 1 < _w && Outer(m, t + 1) || x > 0 && Outer(m, t - 1) ||
            y + 1 < _h && Outer(m, t + _w) || y > 0 && Outer(m, t - _w);

        static bool Outer(int m, int t) => _edge[t] >= EdgeOuter && MetaAt(t) == m;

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

    [HarmonyPatch]
    static class Patch_SmoothBorderClick
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectCity));
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectKingdom));
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectCulture));
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectReligion));
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectLanguage));
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectClan));
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectFamily));
            yield return AccessTools.Method(typeof(ActionLibrary), nameof(ActionLibrary.inspectSubspecies));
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
