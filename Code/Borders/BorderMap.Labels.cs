using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    internal static partial class BorderMap
    {
        const int LabelCell = LabelLayout.Cell;
        const float LabelInterval = 0.5f, LabelIdle = 2f;
        const float LabelPart = 0.4f;
        const int LabelMinPart = 8, LabelMaxParts = 3;

        sealed class LabelEnt
        {
            public object Key;
            public int Tick, Id, Count, LastCount = -1;
            // 所辖任一单元的显示归属，供名字压在无主地上时取色
            public int Meta;
            public float LaidAt;
            public ulong Hash, LastHash;
            public string Name;
            public bool HasInner, LastHasInner;
            public LabelEnt Outer;
            public readonly LabelOverlay.Tier Tier = new LabelOverlay.Tier();
            public readonly List<int> Cells = new List<int>();
            public readonly List<LabelOverlay.Label> Labels = new List<LabelOverlay.Label>();
        }

        static Dictionary<object, LabelEnt> _outerNames = new Dictionary<object, LabelEnt>(), _innerNames = new Dictionary<object, LabelEnt>();
        static readonly Dictionary<string, (Dictionary<object, LabelEnt> outer, Dictionary<object, LabelEnt> inner)> _labelSets =
            new Dictionary<string, (Dictionary<object, LabelEnt>, Dictionary<object, LabelEnt>)>();
        static readonly List<LabelOverlay.Label> _labels = new List<LabelOverlay.Label>();
        static readonly List<object> _labelGone = new List<object>();
        static readonly List<List<int>> _parts = new List<List<int>>();
        static readonly Stack<int> _labelBfs = new Stack<int>();
        static int[] _cellMark = Array.Empty<int>(), _cellOwner = Array.Empty<int>(), _cellInnerId = Array.Empty<int>(), _cellMeta = Array.Empty<int>();
        static object[] _cellInner = Array.Empty<object>();
        static readonly Vector2Int[] LabelProbes = { new Vector2Int(2, 2), new Vector2Int(1, 1), new Vector2Int(3, 1), new Vector2Int(1, 3), new Vector2Int(3, 3) };
        static int _gw, _gh, _labelTick, _markStamp;
        static float _labelAt, _labelIdleAt;
        static bool _labelDirty;
        static bool _labelsChanged;

        public static double LabelMs, LabelMaxMs, LayoutMaxMs;
        public static string LayoutMaxName;
        public static int LabelLayouts;

        static bool LabelLayer => Labeled(_layer);

        static bool Labeled(MetaTypeAsset pAsset) => pAsset != null && (pAsset.id == "kingdom" || pAsset.id == "alliance");

        // 按“平滑边界将接管该图层”提前判定：原版同帧顺序为画国界、切图层、更新名牌，等待实际接管会导致切换当帧原版名牌闪烁。
        public static bool LabelsCover(MetaTypeAsset pAsset) =>
            Tune.MapLabels.On && Enabled && Settings.BordersEnabled && Labeled(pAsset) && Handles(pAsset);

        static void Owners(int m, int t, out object pOuter, out object pInner)
        {
            Kingdom kingdom = KingdomAt(t);
            // 无人城市归入原版中立王国，原版照常涂色但不挂名牌
            if (kingdom != null && kingdom.isNeutral())
            {
                pOuter = pInner = null;
                return;
            }
            if (_layer.id == "alliance")
            {
                Kingdom root = kingdom == null ? null : Vassals.Root(kingdom);
                pOuter = _metas[m];
                pInner = (object)root ?? pOuter;
                return;
            }
            pOuter = _outerKey[m];
            pInner = (object)kingdom ?? pOuter;
        }

        static object[] _outerKey = new object[1];
        static int[] _outerKeyTick = new int[1];

        static object OuterKey(int m, int t)
        {
            object key = _isCity[m] ? KingdomAt(t) : (object)_metas[m];
            if (!(key is Kingdom k)) return key;
            Kingdom root = Vassals.Root(k);
            if (root != k && root.isAlive() && _metaOf.TryGetValue(root, out int rm) && _key[rm] == _key[m]) return root;
            return k;
        }

        static void KeepLabels()
        {
            string id = _layer?.id ?? "";
            if (!_labelSets.TryGetValue(id, out var set))
                _labelSets[id] = set = (new Dictionary<object, LabelEnt>(), new Dictionary<object, LabelEnt>());
            _outerNames = set.outer;
            _innerNames = set.inner;
            _labels.Clear();
            _labelAt = _labelIdleAt = 0f;
            _labelsChanged = true;
        }

        static void ClearLabels()
        {
            foreach (var set in _labelSets.Values)
            {
                set.outer.Clear();
                set.inner.Clear();
            }
            _outerNames.Clear();
            _innerNames.Clear();
            _labels.Clear();
            _labelAt = _labelIdleAt = 0f;
            _labelsChanged = true;
            LabelOverlay.Hide();
        }

        // 原版已切换图层但国界仍按旧图层渲染的过渡帧跳过网格刷新，避免采集过渡色。
        static bool LabelsDue(float pNow) =>
            Tune.MapLabels.On && LabelLayer && pNow >= _labelAt && (_labelDirty || pNow >= _labelIdleAt)
            && World.world.getCachedMapMetaAsset() == _layer;

        static void UpdateLabels(float pNow)
        {
            if (!Tune.MapLabels.On || !LabelLayer)
            {
                LabelOverlay.Hide();
                return;
            }
            if (LabelsDue(pNow))
            {
                _labelAt = pNow + LabelInterval;
                _labelIdleAt = pNow + LabelIdle;
                _labelDirty = false;
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                RefreshLabels(pNow);
                LabelMs = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (LabelMs > LabelMaxMs) LabelMaxMs = LabelMs;
            }
            LabelOverlay.Draw(_labels, _labelsChanged);
            _labelsChanged = false;
        }

        static void RefreshLabels(float pNow)
        {
            _labelTick++;
            _gw = (_w + LabelCell - 1) / LabelCell;
            _gh = (_h + LabelCell - 1) / LabelCell;
            int cells = _gw * _gh;
            if (_cellMark.Length != cells)
            {
                _cellMark = new int[cells];
                _markStamp = 0;
            }
            if (_cellOwner.Length != cells)
            {
                _cellOwner = new int[cells];
                _cellInnerId = new int[cells];
                _cellMeta = new int[cells];
                _cellInner = new object[cells];
            }
            else
            {
                Array.Clear(_cellOwner, 0, cells);
                Array.Clear(_cellInnerId, 0, cells);
            }
            if (_outerKey.Length < _metas.Count)
            {
                _outerKey = new object[_metas.Count * 2];
                _outerKeyTick = new int[_metas.Count * 2];
            }

            int ids = 0;
            object lastKey = null;
            LabelEnt ent = null;
            for (int cy = 0; cy < _gh; cy++)
            for (int cx = 0; cx < _gw; cx++)
            {
                int[] owners = _zoneOwners[cx * LabelCell / BorderGeometry.ZoneSize + cy * LabelCell / BorderGeometry.ZoneSize * _zonesX];
                if (owners == null || owners.Length == 0) continue;
                // 格心落于河道或无主地时依次探测四角，避免细河切裂领土连通性。
                int t = -1, m = 0;
                for (int probe = 0; probe < LabelProbes.Length && m == 0; probe++)
                {
                    int tx = Math.Min(cx * LabelCell + LabelProbes[probe].x, _w - 1), ty = Math.Min(cy * LabelCell + LabelProbes[probe].y, _h - 1);
                    t = tx + ty * _w;
                    m = MetaAt(t);
                }
                if (m == 0) continue;
                if (_outerKeyTick[m] != _labelTick)
                {
                    _outerKeyTick[m] = _labelTick;
                    _outerKey[m] = OuterKey(m, t);
                }
                Owners(m, t, out object outer, out object inner);
                if (outer == null) continue;
                if (!ReferenceEquals(outer, lastKey))
                {
                    lastKey = outer;
                    ent = Touch(_outerNames, outer, ref ids);
                }
                int cell = cx + cy * _gw;
                _cellMeta[cell] = m;
                Add(ent, cell, _cellOwner);
                _cellInner[cell] = inner;
                if (!ReferenceEquals(inner, outer)) ent.HasInner = true;
            }

            ids = 0;
            foreach (LabelEnt outer in _outerNames.Values)
            {
                if (outer.Tick != _labelTick || !outer.HasInner) continue;
                object last = null;
                LabelEnt part = null;
                foreach (int cell in outer.Cells)
                {
                    object inner = _cellInner[cell];
                    if (!ReferenceEquals(inner, last))
                    {
                        last = inner;
                        part = Touch(_innerNames, inner, ref ids);
                        part.Outer = outer;
                    }
                    Add(part, cell, _cellInnerId);
                }
            }

            LabelLayouts = 0;
            _layoutUntil = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(LabelBudgetMs / 1000.0 * System.Diagnostics.Stopwatch.Frequency);
            Relayout(_outerNames, _cellOwner, pNow);
            Relayout(_innerNames, _cellInnerId, pNow);
            foreach (LabelEnt outer in _outerNames.Values)
            {
                if (outer.HasInner == outer.LastHasInner) continue;
                outer.LastHasInner = outer.HasInner;
                _labelsChanged = true;
            }
            if (_labelsChanged)
            {
                _labels.Clear();
                foreach (LabelEnt e in _outerNames.Values)
                {
                    e.Tier.Em = e.Labels.Count > 0 ? e.Labels[0].Em : 0f;
                    foreach (LabelOverlay.Label label in e.Labels)
                    {
                        label.Own = e.HasInner ? e.Tier : null;
                        label.Up = null;
                        _labels.Add(label);
                    }
                }
                foreach (LabelEnt e in _innerNames.Values)
                    foreach (LabelOverlay.Label label in e.Labels)
                    {
                        label.Own = null;
                        label.Up = e.Outer?.Tier;
                        _labels.Add(label);
                    }
            }
            Retint(_outerNames);
            Retint(_innerNames);
        }

        static void Retint(Dictionary<object, LabelEnt> pEnts)
        {
            foreach (LabelEnt e in pEnts.Values)
                foreach (LabelOverlay.Label label in e.Labels)
                {
                    Color32 color = LabelColor(label, e.Meta);
                    if (Same(color, label.Color)) continue;
                    label.Color = color;
                    _labelsChanged = true;
                }
        }

        static LabelEnt Touch(Dictionary<object, LabelEnt> pEnts, object pKey, ref int pIds)
        {
            if (!pEnts.TryGetValue(pKey, out LabelEnt e)) pEnts[pKey] = e = new LabelEnt { Key = pKey };
            if (e.Tick == _labelTick) return e;
            e.Tick = _labelTick;
            e.Id = ++pIds;
            e.Count = 0;
            e.Hash = 14695981039346656037UL;
            e.HasInner = false;
            e.Cells.Clear();
            return e;
        }

        static void Add(LabelEnt e, int pCell, int[] pOwners)
        {
            pOwners[pCell] = e.Id;
            if (e.Count == 0) e.Meta = _cellMeta[pCell];
            e.Cells.Add(pCell);
            e.Count++;
            e.Hash = (e.Hash ^ (ulong)pCell) * 1099511628211UL;
        }

        const double LabelBudgetMs = 4.0;
        static long _layoutUntil;

        static void Relayout(Dictionary<object, LabelEnt> pEnts, int[] pOwners, float pNow)
        {
            _labelGone.Clear();
            foreach (KeyValuePair<object, LabelEnt> pair in pEnts)
            {
                LabelEnt e = pair.Value;
                if (e.Tick != _labelTick || !LabelAlive(e.Key))
                {
                    _labelGone.Add(pair.Key);
                    continue;
                }
                string name = LabelName(e.Key);
                if (name == e.Name && !Drifted(e, pOwners, pNow)) continue;
                if (System.Diagnostics.Stopwatch.GetTimestamp() > _layoutUntil)
                {
                    _labelAt = 0f;
                    _labelDirty = true;
                    continue;
                }
                e.LastCount = e.Count;
                e.LastHash = e.Hash;
                e.LaidAt = pNow;
                e.Name = name;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                LayoutLabels(e);
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (ms > LayoutMaxMs)
                {
                    LayoutMaxMs = ms;
                    LayoutMaxName = name + " cells=" + e.Count;
                }
                LabelLayouts++;
                _labelsChanged = true;
            }
            foreach (object key in _labelGone) pEnts.Remove(key);
            if (_labelGone.Count > 0) _labelsChanged = true;
        }

        // 面积变化超阈值或文字侵入他国领土时立即重排；微小边境变动延迟 LabelStale 秒再排，避免攻城期间文字跳动。
        const float LabelRedo = 0.03f, LabelStale = 10f;

        static bool Drifted(LabelEnt e, int[] pOwners, float pNow)
        {
            if (e.Hash == e.LastHash && e.Count == e.LastCount) return false;
            if (e.LastCount < 0 || Math.Abs(e.Count - e.LastCount) > Math.Max(4, e.LastCount * LabelRedo) || pNow - e.LaidAt >= LabelStale) return true;
            foreach (LabelOverlay.Label label in e.Labels)
                foreach (LabelOverlay.Glyph glyph in label.Glyphs)
                {
                    int cx = (int)(glyph.At.x / LabelCell), cy = (int)(glyph.At.y / LabelCell);
                    if (cx < 0 || cy < 0 || cx >= _gw || cy >= _gh) return true;
                    int c = cx + cy * _gw, owner = pOwners[c];
                    if (owner != 0 && owner != e.Id) return true;
                    if (e.Outer != null && _cellOwner[c] != 0 && _cellOwner[c] != e.Outer.Id) return true;
                }
            return false;
        }

        static bool LabelAlive(object pKey) => pKey is Kingdom k ? k.isAlive() : pKey is IMetaObject meta && meta.isAlive();

        static string LabelName(object pKey) => pKey is Kingdom k ? Government.DisplayName(k) : (pKey as IMetaObject)?.name ?? "";

        const float LabelLightBelow = 105f;

        // 名字可跨越围合的湖泊与荒地，弧线中点与首字下方可能均无主，此时取该方任一单元的颜色
        static Color32 LabelColor(LabelOverlay.Label pLabel, int pMeta)
        {
            int m = MetaAt(pLabel.Tile);
            if (m == 0) m = MetaAt(pLabel.Tile2);
            if (m == 0) m = pMeta;
            if (m <= 0 || m >= _key.Length || _key[m] < 0) return Clear;
            int key = _key[m];
            var tone = new Color32((byte)(key >> 16), (byte)(key >> 8), (byte)key, 255);
            bool light = tone.r * 0.2126f + tone.g * 0.7152f + tone.b * 0.0722f < LabelLightBelow;
            Color32 color = light ? Color32.Lerp(tone, InkLight, 0.9f) : Color32.Lerp(tone, InkDark, 0.82f);
            color.a = 250;
            return color;
        }

        static readonly List<LabelOverlay.Label> _previousLabels = new List<LabelOverlay.Label>();

        static void LayoutLabels(LabelEnt e)
        {
            _previousLabels.Clear();
            _previousLabels.AddRange(e.Labels);
            e.Labels.Clear();
            string text = e.Name?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(text) || !LabelOverlay.Measure(text, out float[] advance, out float minY, out float maxY)) return;

            int member = ++_markStamp, seen = ++_markStamp;
            foreach (int cell in e.Cells) _cellMark[cell] = member;
            int parts = 0;
            foreach (int start in e.Cells)
            {
                if (_cellMark[start] != member) continue;
                if (parts == _parts.Count) _parts.Add(new List<int>());
                List<int> part = _parts[parts++];
                part.Clear();
                _cellMark[start] = seen;
                _labelBfs.Push(start);
                while (_labelBfs.Count > 0)
                {
                    int c = _labelBfs.Pop();
                    part.Add(c);
                    int x = c % _gw, y = c / _gw;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= _gw || ny >= _gh) continue;
                        int n = nx + ny * _gw;
                        if (_cellMark[n] != member) continue;
                        _cellMark[n] = seen;
                        _labelBfs.Push(n);
                    }
                }
            }
            _parts.Sort(0, parts, Comparer<List<int>>.Create((a, b) => b.Count.CompareTo(a.Count)));
            int largest = parts > 0 ? _parts[0].Count : 0;
            for (int i = 0; i < parts && e.Labels.Count < LabelMaxParts; i++)
            {
                List<int> part = _parts[i];
                if (i > 0 && (part.Count < LabelMinPart || part.Count < largest * LabelPart)) break;
                LabelOverlay.Label label = LabelLayout.Part(part, text, advance, minY, maxY, _gw, _cellOwner, _w, _h, _previousLabels);
                if (label == null) continue;
                label.Color = LabelColor(label, e.Meta);
                e.Labels.Add(label);
            }
        }

        public static IEnumerable<string> DescribeLabels()
        {
            Camera camera = World.world?.camera;
            float scale = camera == null ? 0f : Screen.height / (2f * camera.orthographicSize);
            yield return $"  labels={_labels.Count} layouts={LabelLayouts} refresh={LabelMs:F2}ms max={LabelMaxMs:F2}ms on={Tune.MapLabels.On} layer={_layer?.id}";
            yield return $"  slowest layout {LayoutMaxMs:F2}ms {LayoutMaxName}; mesh rebuilds={LabelOverlay.Rebuilds} max={LabelOverlay.RebuildMaxMs:F2}ms";
            LabelMaxMs = LayoutMaxMs = LabelOverlay.RebuildMaxMs = 0;
            LabelOverlay.Rebuilds = 0;
            foreach (LabelEnt e in _outerNames.Values)
            {
                foreach (string line in Describe(e, "", scale)) yield return line;
                foreach (LabelEnt part in _innerNames.Values)
                    if (part.Outer == e)
                        foreach (string line in Describe(part, "  └ ", scale)) yield return line;
            }
        }

        // 该国各处国名取色所用的格子，供开发命令使用
        internal static IEnumerable<int> LabelTiles(Kingdom pKingdom)
        {
            foreach (Dictionary<object, LabelEnt> ents in new[] { _outerNames, _innerNames })
                if (ents.TryGetValue(pKingdom, out LabelEnt e))
                    foreach (LabelOverlay.Label label in e.Labels)
                    {
                        yield return label.Tile;
                        yield return label.Tile2;
                    }
        }

        static IEnumerable<string> Describe(LabelEnt e, string pPrefix, float pScale)
        {
            foreach (LabelOverlay.Label label in e.Labels)
            {
                LabelOverlay.Glyph first = label.Glyphs[0], last = label.Glyphs[label.Glyphs.Length - 1];
                yield return $"  {pPrefix}{e.Name} cells={e.Count} em={label.Em:F1} px={label.Em * pScale:F0}{(e.HasInner ? " +inner" : "")} from=({first.At.x:F0},{first.At.y:F0}) to=({last.At.x:F0},{last.At.y:F0}) color={label.Color}";
            }
        }
    }

    [HarmonyPatch(typeof(NameplateLibrary), "actionKingdom")]
    static class Patch_MapLabelsKingdomPlates
    {
        static bool Prefix()
        {
            if (!Safety.On(Sys.Interface)) return true;
            try { return !BorderMap.LabelsCover(MetaTypeLibrary.kingdom); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, "地图国名·王国名牌", e);
                return true;
            }
        }
    }
}
