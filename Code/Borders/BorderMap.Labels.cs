using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 地图国名：王国、联盟图层上，每个国家（联盟、宗藩）的名字沿国土的走向写在地图上，取代原版都城上的名牌。
    // 按显示的归属（含攻城推进、并入的空洞）在 4×4 格的网格上找每一方的主体，拟合一条贴着国土中轴的弧线，字号取放得下的最大值。
    // 两级：远看一方一个名字（行省并进宗主，联盟成员并进联盟）；拉近到这个名字太大时，它淡出、里面各国的名字淡入
    internal static partial class BorderMap
    {
        const int LabelCell = 4;
        const float LabelInterval = 0.5f, LabelIdle = 2f;
        // 字高至多占当地宽度的 LabelShare，另留 LabelMargin 格（网格）的边；字号下限（网格）
        const float LabelShare = 0.5f, LabelMargin = 0.25f, LabelMinEm = 0.6f;
        // 字距：至少 LabelTrack 个字宽；放得开时把字摊开到可用长度的 LabelSpread，每个字之间至多再加 LabelTrackMax 个字宽
        const float LabelTrack = 0.08f, LabelSpread = 0.8f, LabelTrackMax = 1.2f;
        // 弧线的弓高至多是弦长的 LabelBend；字的走向偏离水平越多越扣分
        const float LabelBend = 0.12f, LabelTilt = 0.3f, LabelMaxTilt = 75f;
        // 飞地：至少有主体的 LabelPart、且不少于 LabelMinPart 格（网格）才单独标；一方至多标这么多处
        const float LabelPart = 0.4f;
        const int LabelMinPart = 8, LabelMaxParts = 3;

        sealed class LabelEnt
        {
            public object Key;
            public int Tick, Id, Count, LastCount = -1;
            public float LaidAt;
            public ulong Hash, LastHash;
            public string Name;
            public bool Split, LastSplit;   // 这一方里不止一个国家：拉近后分开标
            public LabelEnt Parent;         // 分开标的国家所属的一方
            public readonly LabelOverlay.Tier Tier = new LabelOverlay.Tier();   // 这一方的远近分级状态（重排后保留）
            public readonly List<int> Cells = new List<int>();
            public readonly List<LabelOverlay.Label> Labels = new List<LabelOverlay.Label>();
        }

        // 一方（远看）、一方里的各国（拉近）
        static readonly Dictionary<object, LabelEnt> _labelEnts = new Dictionary<object, LabelEnt>(), _nationEnts = new Dictionary<object, LabelEnt>();
        static readonly List<LabelOverlay.Label> _labels = new List<LabelOverlay.Label>();
        static readonly List<object> _labelGone = new List<object>();
        static readonly List<List<int>> _parts = new List<List<int>>();
        static readonly Stack<int> _labelBfs = new Stack<int>();
        static int[] _cellMark = Array.Empty<int>(), _cellOwner = Array.Empty<int>(), _cellNationId = Array.Empty<int>();
        static object[] _cellNation = Array.Empty<object>();
        static readonly Vector2Int[] LabelProbes = { new Vector2Int(2, 2), new Vector2Int(1, 1), new Vector2Int(3, 1), new Vector2Int(1, 3), new Vector2Int(3, 3) };
        static int _gw, _gh, _labelTick, _markStamp;
        static float _labelAt, _labelIdleAt;
        static bool _labelDirty;
        static bool _labelsChanged;

        // 开发命令 borders labels 读：最近一次刷新的耗时、重排了几处
        public static double LabelMs, LabelMaxMs, LayoutMaxMs;
        public static string LayoutMaxName;
        public static int LabelLayouts;

        static bool LabelLayer => Labeled(_layer);

        static bool Labeled(MetaTypeAsset pAsset) => pAsset != null && (pAsset.id == "kingdom" || pAsset.id == "alliance");

        // 原版都城名牌在这一图层上是否让给地图国名。按「平滑边界会接手这个图层」判断，不等它真的接手：
        // 原版同一帧里先画国界、再处理按键换图层、最后更新名牌，换图层那一帧平滑边界还没接手新图层，等它会让原版名牌闪一帧
        public static bool LabelsCover(MetaTypeAsset pAsset) =>
            Tune.MapLabels.On && Enabled && Settings.BordersEnabled && Labeled(pAsset) && Handles(pAsset);

        static void ClearLabels()
        {
            _labelEnts.Clear();
            _nationEnts.Clear();
            _labels.Clear();
            _labelAt = _labelIdleAt = 0f;
            _labelsChanged = true;
            LabelOverlay.Hide();
        }

        // 每帧（接手着图层时）：每 0.5 秒对一遍各方的版图，变了的重排；然后按镜头远近画
        static void UpdateLabels(float pNow)
        {
            if (!Tune.MapLabels.On || !LabelLayer)
            {
                LabelOverlay.Hide();
                return;
            }
            // 国界有重画（归属、颜色、攻城推进）时每 0.5 秒对一遍；没动静时每 2 秒对一遍（改名、换政体）
            if (pNow >= _labelAt && (_labelDirty || pNow >= _labelIdleAt))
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
            if (_cellMark.Length != _gw * _gh)
            {
                _cellMark = new int[_gw * _gh];
                _markStamp = 0;
            }
            // 每格取中心一格显示归哪一方；各方是城时（阵营视图里不结盟的国家）按城的国家算
            if (_labelKey.Length < _metas.Count)
            {
                _labelKey = new object[_metas.Count * 2];
                _labelKeyTick = new int[_metas.Count * 2];
            }
            if (_cellOwner.Length != _gw * _gh)
            {
                _cellOwner = new int[_gw * _gh];
                _cellNationId = new int[_gw * _gh];
                _cellNation = new object[_gw * _gh];
            }
            else
            {
                Array.Clear(_cellOwner, 0, _cellOwner.Length);
                Array.Clear(_cellNationId, 0, _cellNationId.Length);
            }
            int ids = 0;
            object lastKey = null;
            LabelEnt ent = null;
            for (int cy = 0; cy < _gh; cy++)
            for (int cx = 0; cx < _gw; cx++)
            {
                // 整块地没有一格有主（海、荒地）：跳过
                int[] owners = _zoneOwners[cx * LabelCell / BorderGeometry.ZoneSize + cy * LabelCell / BorderGeometry.ZoneSize * _zonesX];
                if (owners == null || owners.Length == 0) continue;
                // 取格心；格心落在河上、无主地上时再看四角，细河不把国土切开
                int t = -1, m = 0;
                for (int probe = 0; probe < LabelProbes.Length && m == 0; probe++)
                {
                    int tx = Math.Min(cx * LabelCell + LabelProbes[probe].x, _w - 1), ty = Math.Min(cy * LabelCell + LabelProbes[probe].y, _h - 1);
                    t = tx + ty * _w;
                    m = MetaAt(t);
                }
                if (m == 0) continue;
                if (_labelKeyTick[m] != _labelTick)
                {
                    _labelKeyTick[m] = _labelTick;
                    _labelKey[m] = LabelKey(m, t);
                }
                object key = _labelKey[m];
                if (key == null) continue;
                if (!ReferenceEquals(key, lastKey))
                {
                    lastKey = key;
                    if (!_labelEnts.TryGetValue(key, out ent)) _labelEnts[key] = ent = new LabelEnt { Key = key };
                    if (ent.Tick != _labelTick)
                    {
                        ent.Tick = _labelTick;
                        ent.Id = ++ids;
                        ent.Count = 0;
                        ent.Hash = 14695981039346656037UL;
                        ent.Split = false;
                        ent.Cells.Clear();
                    }
                }
                int cell = cx + cy * _gw;
                _cellOwner[cell] = ent.Id;
                ent.Cells.Add(cell);
                ent.Count++;
                ent.Hash = (ent.Hash ^ (ulong)cell) * 1099511628211UL;
                // 这一格实际是哪个国家
                object nation = (object)KingdomAt(t) ?? key;
                _cellNation[cell] = nation;
                if (!ReferenceEquals(nation, key)) ent.Split = true;
            }

            // 不止一个国家的一方：按国家再分一遍
            ids = 0;
            foreach (LabelEnt realm in _labelEnts.Values)
            {
                if (realm.Tick != _labelTick || !realm.Split) continue;
                object lastNation = null;
                LabelEnt part = null;
                foreach (int cell in realm.Cells)
                {
                    object nation = _cellNation[cell];
                    if (!ReferenceEquals(nation, lastNation))
                    {
                        lastNation = nation;
                        if (!_nationEnts.TryGetValue(nation, out part)) _nationEnts[nation] = part = new LabelEnt { Key = nation };
                        if (part.Tick != _labelTick)
                        {
                            part.Tick = _labelTick;
                            part.Id = ++ids;
                            part.Count = 0;
                            part.Hash = 14695981039346656037UL;
                            part.Cells.Clear();
                        }
                        part.Parent = realm;
                    }
                    _cellNationId[cell] = part.Id;
                    part.Cells.Add(cell);
                    part.Count++;
                    part.Hash = (part.Hash ^ (ulong)cell) * 1099511628211UL;
                }
            }

            LabelLayouts = 0;
            _layoutUntil = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(LabelBudgetMs / 1000.0 * System.Diagnostics.Stopwatch.Frequency);
            Relayout(_labelEnts, _cellOwner, pNow);
            Relayout(_nationEnts, _cellNationId, pNow);
            foreach (LabelEnt realm in _labelEnts.Values)
            {
                if (realm.Split == realm.LastSplit) continue;
                realm.LastSplit = realm.Split;
                _labelsChanged = true;
            }
            if (_labelsChanged)
            {
                _labels.Clear();
                foreach (LabelEnt e in _labelEnts.Values)
                {
                    // 分级看这一方最大那片的名字
                    e.Tier.Em = e.Labels.Count > 0 ? e.Labels[0].Em : 0f;
                    foreach (LabelOverlay.Label label in e.Labels)
                    {
                        label.Split = e.Split;
                        label.Child = false;
                        label.Tier = e.Split ? e.Tier : null;
                        _labels.Add(label);
                    }
                }
                // 各国的名字跟着所属一方的分级状态淡入
                foreach (LabelEnt e in _nationEnts.Values)
                    foreach (LabelOverlay.Label label in e.Labels)
                    {
                        label.Split = false;
                        label.Child = true;
                        label.Tier = e.Parent?.Tier;
                        _labels.Add(label);
                    }
            }
            // 颜色跟着这一方的墨线（换色、拉近只画边时会变）
            foreach (LabelOverlay.Label label in _labels)
            {
                Color32 color = LabelColor(label.Meta);
                if (Same(color, label.Color)) continue;
                label.Color = color;
                _labelsChanged = true;
            }
        }

        // 每次刷新重排至多花这么多毫秒
        const double LabelBudgetMs = 4.0;
        static long _layoutUntil;

        // 去掉没了的，版图、名字变了的重排；pOwners 是这一级每格归谁的编号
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
                // 一次排不完（换图层、读档后全部重排）：超出预算的留到下一帧接着排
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

        // 一方标在谁的名下：各方是城时（阵营视图里不结盟的国家）按城的国家；附庸涂成宗主色时（行省）并进宗主
        static object[] _labelKey = new object[1];
        static int[] _labelKeyTick = new int[1];

        static object LabelKey(int m, int t)
        {
            object key = _isCity[m] ? KingdomAt(t) : (object)_metas[m];
            if (!(key is Kingdom k)) return key;
            Kingdom root = Vassals.Root(k);
            if (root != k && root.isAlive() && _metaOf.TryGetValue(root, out int rm) && _key[rm] == _key[m]) return root;
            return k;
        }

        // 版图变了要不要重排：攻城推进、边境易手时一点点变，每次都重排字会跳。
        // 面积变了 LabelRedo 以上、有字压到了别国的地上（湖面、无主地不算），当场重排；小变动攒着，过 LabelStale 秒再排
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
                    // 一方里的国家：压到了别的一方的地上
                    if (e.Parent != null && _cellOwner[c] != 0 && _cellOwner[c] != e.Parent.Id) return true;
                }
            return false;
        }

        static bool LabelAlive(object pKey) => pKey is Kingdom k ? k.isAlive() : pKey is IMetaObject meta && meta.isAlive();

        static string LabelName(object pKey) => pKey is Kingdom k ? Government.DisplayName(k) : (pKey as IMetaObject)?.name ?? "";

        // 字色：按这一方显示出来的底色（颜色键，含附庸配色）取反差，中等偏暗的底色用浅字，亮的用深字
        const float LabelLightBelow = 105f;

        static Color32 LabelColor(int m)
        {
            if (m <= 0 || m >= _key.Length || _key[m] < 0) return Clear;
            int key = _key[m];
            var tone = new Color32((byte)(key >> 16), (byte)(key >> 8), (byte)key, 255);
            bool light = tone.r * 0.2126f + tone.g * 0.7152f + tone.b * 0.0722f < LabelLightBelow;
            Color32 color = light ? Color32.Lerp(tone, InkLight, 0.9f) : Color32.Lerp(tone, InkDark, 0.82f);
            color.a = 250;
            return color;
        }

        // 一方的标注：八邻相连的每一片，主体必标，够大的飞地另标
        static void LayoutLabels(LabelEnt e)
        {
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
                LabelOverlay.Label label = LayoutPart(part, text, advance, minY, maxY);
                if (label != null) e.Labels.Add(label);
            }
        }

        // ---------- 一片国土上的弧线 ----------

        // 这一片的距离场（网格，到片外最近一格的距离）：外扩一圈的包围盒里
        static float[] _dist = Array.Empty<float>();
        static int _ox, _oy, _bw, _bh;
        static float _maxDist;
        // 一条弧线上的采样：u、x、y、弧长、到边界的距离
        static float[] _su = new float[256], _sx = new float[256], _sy = new float[256], _ss = new float[256], _sd = new float[256];
        static int _sn;
        static float[] _binD = new float[64], _binV = new float[64];
        static int[] _binN = new int[64];

        struct Fit
        {
            public float Theta, A, B, C, Mid, U0, U1, H, Score, R0, R1;
        }

        static LabelOverlay.Label LayoutPart(List<int> pPart, string pText, float[] pAdvance, float pMinY, float pMaxY)
        {
            BuildDistance(pPart);
            float ky = pMaxY - pMinY, kw = 0f;
            foreach (float a in pAdvance) kw += a;
            kw += LabelTrack * (pText.Length - 1);

            // 走向：水平上下 60° 内每 7.5° 试一条，取字号（按倾斜扣分后）最大的
            Fit best = default;
            best.Score = -1f;
            for (int step = -8; step <= 8; step++)
            {
                Fit fit = FitAt(pPart, step * 7.5f * Mathf.Deg2Rad, ky, kw);
                if (fit.Score > best.Score) best = fit;
            }
            if (best.Score <= 0f) return null;

            // 重新采样选中的弧线，在可用的一段里居中排字
            Sample(best);
            int n = pText.Length;
            float h = best.H, natural = h * kw, room = best.R1 - best.R0;
            float length = n > 1 ? Mathf.Clamp(room * LabelSpread, natural, natural + (n - 1) * h * LabelTrackMax) : natural;
            float gap = n > 1 ? LabelTrack * h + (length - natural) / (n - 1) : 0f;
            float pen = (best.R0 + best.R1) / 2f - length / 2f;
            var glyphs = new LabelOverlay.Glyph[n];
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                float center = pen + pAdvance[i] * h / 2f;
                pen += pAdvance[i] * h + gap;
                // 弧长 → 采样点
                while (k < _sn - 2 && _ss[k + 1] < center) k++;
                float f = _ss[k + 1] > _ss[k] ? Mathf.Clamp01((center - _ss[k]) / (_ss[k + 1] - _ss[k])) : 0f;
                float u = Mathf.Lerp(_su[k], _su[k + 1], f);
                float x = Mathf.Lerp(_sx[k], _sx[k + 1], f), y = Mathf.Lerp(_sy[k], _sy[k + 1], f);
                glyphs[i] = new LabelOverlay.Glyph
                {
                    C = pText[i],
                    At = new Vector2(x * LabelCell, y * LabelCell),
                    Dir = Tangent(best, u)
                };
            }
            // 颜色取弧线中点所在格显示的一方
            float cu = (best.U0 + best.U1) / 2f;
            Vector2 c = Point(best, cu);
            int tx = Mathf.Clamp((int)(c.x * LabelCell), 0, _w - 1), ty = Mathf.Clamp((int)(c.y * LabelCell), 0, _h - 1);
            int meta = MetaAt(tx + ty * _w);
            if (meta == 0) meta = MetaAt(Mathf.Clamp((int)glyphs[0].At.x, 0, _w - 1) + Mathf.Clamp((int)glyphs[0].At.y, 0, _h - 1) * _w);
            return new LabelOverlay.Label { Glyphs = glyphs, Em = h * LabelCell, Mid = (pMinY + pMaxY) / 2f, Meta = meta, Color = LabelColor(meta) };
        }

        // 倒角距离（1、√2）：片内的格到最近一格片外的距离，格心到格心
        static void BuildDistance(List<int> pPart)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (int c in pPart)
            {
                int x = c % _gw, y = c / _gw;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            _ox = minX - 1;
            _oy = minY - 1;
            _bw = maxX - minX + 3;
            _bh = maxY - minY + 3;
            int size = _bw * _bh;
            if (_dist.Length < size) _dist = new float[Math.Max(size, _dist.Length * 2)];
            Array.Clear(_dist, 0, size);
            foreach (int c in pPart) _dist[c % _gw - _ox + (c / _gw - _oy) * _bw] = 1e6f;
            FillEnclosed(size);
            const float D = 1.41421f;
            for (int y = 1; y < _bh - 1; y++)
            for (int x = 1; x < _bw - 1; x++)
            {
                int i = x + y * _bw;
                if (_dist[i] == 0f) continue;
                float d = _dist[i];
                d = Math.Min(d, _dist[i - 1] + 1f);
                d = Math.Min(d, _dist[i - _bw] + 1f);
                d = Math.Min(d, _dist[i - _bw - 1] + D);
                d = Math.Min(d, _dist[i - _bw + 1] + D);
                _dist[i] = d;
            }
            _maxDist = 0f;
            for (int y = _bh - 2; y >= 1; y--)
            for (int x = _bw - 2; x >= 1; x--)
            {
                int i = x + y * _bw;
                if (_dist[i] == 0f) continue;
                float d = _dist[i];
                d = Math.Min(d, _dist[i + 1] + 1f);
                d = Math.Min(d, _dist[i + _bw] + 1f);
                d = Math.Min(d, _dist[i + _bw + 1] + D);
                d = Math.Min(d, _dist[i + _bw - 1] + D);
                _dist[i] = d;
                if (d > _maxDist) _maxDist = d;
            }
        }

        // 片内围住的湖、无主地算进片里（别国的飞地不算）：从包围盒的边往里灌，灌不到的空格就是围住的
        static byte[] _reach = Array.Empty<byte>();
        static readonly Stack<int> _reachBfs = new Stack<int>();

        static void FillEnclosed(int pSize)
        {
            if (_reach.Length < pSize) _reach = new byte[_dist.Length];
            Array.Clear(_reach, 0, pSize);
            for (int x = 0; x < _bw; x++)
            {
                Seed(x);
                Seed(x + (_bh - 1) * _bw);
            }
            for (int y = 0; y < _bh; y++)
            {
                Seed(y * _bw);
                Seed(_bw - 1 + y * _bw);
            }
            while (_reachBfs.Count > 0)
            {
                int i = _reachBfs.Pop(), x = i % _bw;
                if (x > 0) Seed(i - 1);
                if (x < _bw - 1) Seed(i + 1);
                if (i >= _bw) Seed(i - _bw);
                if (i + _bw < pSize) Seed(i + _bw);
            }
            for (int i = 0; i < pSize; i++)
            {
                if (_reach[i] != 0 || _dist[i] != 0f) continue;
                int gx = i % _bw + _ox, gy = i / _bw + _oy;
                if (_cellOwner[gx + gy * _gw] == 0) _dist[i] = 1e6f;
            }
        }

        static void Seed(int i)
        {
            if (_reach[i] != 0 || _dist[i] != 0f) return;
            _reach[i] = 1;
            _reachBfs.Push(i);
        }

        // 网格坐标（格心是 +0.5）处到这一片边界的距离：距离场双线性插值，减去半格
        static float Clearance(float pX, float pY)
        {
            float fx = pX - 0.5f - _ox, fy = pY - 0.5f - _oy;
            if (fx < 0f || fy < 0f || fx >= _bw - 1 || fy >= _bh - 1) return 0f;
            int ix = (int)fx, iy = (int)fy;
            float tx = fx - ix, ty = fy - iy;
            int i = ix + iy * _bw;
            float d = Mathf.Lerp(Mathf.Lerp(_dist[i], _dist[i + 1], tx), Mathf.Lerp(_dist[i + _bw], _dist[i + _bw + 1], tx), ty);
            return d - 0.5f;
        }

        // 一个走向上的弧线：沿 u 每一列取离边界最远的格（中轴），按宽度加权拟合 v = A t² + B t + C（t = u − Mid），
        // 弓高超过弦长的 LabelBend 就压平；再找放得下的最大字号
        static Fit FitAt(List<int> pPart, float pTheta, float pKy, float pKw)
        {
            var fit = new Fit { Theta = pTheta, Score = -1f };
            float cos = Mathf.Cos(pTheta), sin = Mathf.Sin(pTheta);
            float u0 = float.MaxValue, u1 = float.MinValue;
            foreach (int c in pPart)
            {
                float x = c % _gw + 0.5f, y = c / _gw + 0.5f, u = x * cos + y * sin;
                if (u < u0) u0 = u;
                if (u > u1) u1 = u;
            }
            int bins = (int)(u1 - u0) + 1;
            if (_binD.Length < bins)
            {
                _binD = new float[bins * 2];
                _binV = new float[bins * 2];
                _binN = new int[bins * 2];
            }
            Array.Clear(_binD, 0, bins);
            Array.Clear(_binV, 0, bins);
            Array.Clear(_binN, 0, bins);
            foreach (int c in pPart)
            {
                int gx = c % _gw, gy = c / _gw;
                float x = gx + 0.5f, y = gy + 0.5f, u = x * cos + y * sin, v = -x * sin + y * cos;
                int b = Math.Min(bins - 1, (int)(u - u0));
                float d = _dist[gx - _ox + (gy - _oy) * _bw];
                if (d > _binD[b] + 0.01f)
                {
                    _binD[b] = d;
                    _binV[b] = v;
                    _binN[b] = 1;
                }
                else if (d > _binD[b] - 0.01f)
                {
                    _binV[b] += v;
                    _binN[b]++;
                }
            }
            // 加权最小二乘
            float mid = (u0 + u1) / 2f;
            double s0 = 0, s1 = 0, s2 = 0, s3 = 0, s4 = 0, r0 = 0, r1 = 0, r2 = 0;
            int used = 0;
            for (int b = 0; b < bins; b++)
            {
                if (_binN[b] == 0) continue;
                double t = u0 + b + 0.5f - mid, v = _binV[b] / _binN[b], w = _binD[b] * _binD[b];
                s0 += w; s1 += w * t; s2 += w * t * t; s3 += w * t * t * t; s4 += w * t * t * t * t;
                r0 += w * v; r1 += w * v * t; r2 += w * v * t * t;
                used++;
            }
            if (used == 0 || s0 <= 0) return fit;
            double a = 0, bb = 0, cc = r0 / s0;
            if (used >= 2)
            {
                double det2 = s0 * s2 - s1 * s1;
                if (Math.Abs(det2) > 1e-9)
                {
                    bb = (s0 * r1 - s1 * r0) / det2;
                    cc = (r0 * s2 - s1 * r1) / det2;
                }
            }
            if (used >= 3)
            {
                // [s4 s3 s2][a]   [r2]
                // [s3 s2 s1][b] = [r1]
                // [s2 s1 s0][c]   [r0]
                double det = s4 * (s2 * s0 - s1 * s1) - s3 * (s3 * s0 - s1 * s2) + s2 * (s3 * s1 - s2 * s2);
                if (Math.Abs(det) > 1e-9)
                {
                    a = (r2 * (s2 * s0 - s1 * s1) - s3 * (r1 * s0 - s1 * r0) + s2 * (r1 * s1 - s2 * r0)) / det;
                    bb = (s4 * (r1 * s0 - s1 * r0) - r2 * (s3 * s0 - s1 * s2) + s2 * (s3 * r0 - r1 * s2)) / det;
                    cc = (s4 * (s2 * r0 - r1 * s1) - s3 * (s3 * r0 - r1 * s2) + r2 * (s3 * s1 - s2 * s2)) / det;
                }
            }
            float span = Math.Max(1f, u1 - u0), maxA = 4f * LabelBend / span;
            if (Math.Abs(a) > maxA)
            {
                // 压平：固定 A，对 v − A t² 重新拟合直线
                a = Math.Sign(a) * maxA;
                double q0 = r0 - a * s2, q1 = r1 - a * s3, det2 = s0 * s2 - s1 * s1;
                if (Math.Abs(det2) > 1e-9)
                {
                    bb = (s0 * q1 - s1 * q0) / det2;
                    cc = (q0 * s2 - s1 * q1) / det2;
                }
                else
                {
                    bb = 0;
                    cc = q0 / s0;
                }
            }
            fit.A = (float)a;
            fit.B = (float)bb;
            fit.C = (float)cc;
            fit.Mid = mid;
            fit.U0 = u0;
            fit.U1 = u1;
            Sample(fit);

            // 最大字号：二分，放得下 = 有一段连续的弧，长度够排下这段字，且处处离边界够远
            float hi = (_maxDist - 0.5f - LabelMargin) / (pKy / LabelShare / 2f);
            if (hi < LabelMinEm || !Room(LabelMinEm, pKy, pKw, out _, out _)) return fit;
            float lo = LabelMinEm;
            for (int i = 0; i < 16; i++)
            {
                float h = (lo + hi) / 2f;
                if (Room(h, pKy, pKw, out _, out _)) lo = h;
                else hi = h;
            }
            Room(lo, pKy, pKw, out float from, out float to);
            fit.H = lo;
            fit.R0 = from;
            fit.R1 = to;
            // 倾斜扣分：按这一段中点处字的走向
            float cu = U(fit, (from + to) / 2f);
            Vector2 dir = Tangent(fit, cu);
            float tilt = Mathf.Abs(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            if (tilt > LabelMaxTilt) return fit;
            fit.Score = lo * (1f - LabelTilt * Mathf.Min(1f, tilt / 60f));
            return fit;
        }

        // 字号 h 时最长的一段够远的弧：返回是否排得下
        static bool Room(float pH, float pKy, float pKw, out float pFrom, out float pTo)
        {
            float need = pH * pKy / LabelShare / 2f + LabelMargin, want = pH * pKw;
            pFrom = pTo = 0f;
            float best = -1f;
            int start = -1;
            for (int i = 0; i <= _sn; i++)
            {
                bool ok = i < _sn && _sd[i] >= need;
                if (ok && start < 0) start = i;
                if (ok || start < 0) continue;
                float run = _ss[i - 1] - _ss[start];
                if (run > best)
                {
                    best = run;
                    pFrom = _ss[start];
                    pTo = _ss[i - 1];
                }
                start = -1;
            }
            return best >= want;
        }

        // 每半格采一个点
        static void Sample(Fit pFit)
        {
            int count = Math.Max(2, (int)((pFit.U1 - pFit.U0) * 2f) + 1);
            if (_su.Length < count)
            {
                int size = count * 2;
                _su = new float[size];
                _sx = new float[size];
                _sy = new float[size];
                _ss = new float[size];
                _sd = new float[size];
            }
            _sn = count;
            float s = 0f;
            for (int i = 0; i < count; i++)
            {
                float u = Mathf.Lerp(pFit.U0, pFit.U1, i / (float)(count - 1));
                Vector2 p = Point(pFit, u);
                if (i > 0) s += Vector2.Distance(p, new Vector2(_sx[i - 1], _sy[i - 1]));
                _su[i] = u;
                _sx[i] = p.x;
                _sy[i] = p.y;
                _ss[i] = s;
                _sd[i] = Clearance(p.x, p.y);
            }
        }

        static Vector2 Point(Fit pFit, float pU)
        {
            float t = pU - pFit.Mid, v = pFit.A * t * t + pFit.B * t + pFit.C;
            float cos = Mathf.Cos(pFit.Theta), sin = Mathf.Sin(pFit.Theta);
            return new Vector2(pU * cos - v * sin, pU * sin + v * cos);
        }

        static Vector2 Tangent(Fit pFit, float pU)
        {
            float slope = 2f * pFit.A * (pU - pFit.Mid) + pFit.B;
            float cos = Mathf.Cos(pFit.Theta), sin = Mathf.Sin(pFit.Theta);
            return new Vector2(cos - slope * sin, sin + slope * cos).normalized;
        }

        // 弧长 → u（按当前的采样）
        static float U(Fit pFit, float pS)
        {
            for (int i = 1; i < _sn; i++)
            {
                if (_ss[i] < pS) continue;
                float f = _ss[i] > _ss[i - 1] ? (pS - _ss[i - 1]) / (_ss[i] - _ss[i - 1]) : 0f;
                return Mathf.Lerp(_su[i - 1], _su[i], f);
            }
            return pFit.U1;
        }

        // 开发命令 borders labels：各处标注的字、字号（格）、在屏幕上多高、位置
        public static IEnumerable<string> DescribeLabels()
        {
            Camera camera = World.world?.camera;
            float scale = camera == null ? 0f : Screen.height / (2f * camera.orthographicSize);
            yield return $"  labels={_labels.Count} layouts={LabelLayouts} refresh={LabelMs:F2}ms max={LabelMaxMs:F2}ms on={Tune.MapLabels.On} layer={_layer?.id}";
            yield return $"  slowest layout {LayoutMaxMs:F2}ms {LayoutMaxName}; mesh rebuilds={LabelOverlay.Rebuilds} max={LabelOverlay.RebuildMaxMs:F2}ms";
            LabelMaxMs = LayoutMaxMs = LabelOverlay.RebuildMaxMs = 0;
            LabelOverlay.Rebuilds = 0;
            foreach (LabelEnt e in _labelEnts.Values)
            {
                foreach (string line in Describe(e, "", scale)) yield return line;
                foreach (LabelEnt part in _nationEnts.Values)
                    if (part.Parent == e)
                        foreach (string line in Describe(part, "  └ ", scale)) yield return line;
            }
        }

        static IEnumerable<string> Describe(LabelEnt e, string pPrefix, float pScale)
        {
            foreach (LabelOverlay.Label label in e.Labels)
            {
                LabelOverlay.Glyph first = label.Glyphs[0], last = label.Glyphs[label.Glyphs.Length - 1];
                yield return $"  {pPrefix}{e.Name} cells={e.Count} em={label.Em:F1} px={label.Em * pScale:F0}{(e.Split ? " split" : "")} from=({first.At.x:F0},{first.At.y:F0}) to=({last.At.x:F0},{last.At.y:F0}) color={label.Color}";
            }
        }
    }

    // 王国图层：原版都城名牌让给地图国名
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
