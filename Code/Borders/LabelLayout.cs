using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 单个连通片的国名排布，纯几何计算。坐标以 Cell×Cell 格的单元为单位；占用数组中 0 表示无主。
    internal static class LabelLayout
    {
        public const int Cell = 4;
        const float Share = 0.5f, Margin = 0.25f, MinEm = 0.6f;
        const float Track = 0.08f, Spread = 0.8f, TrackMax = 1.2f;
        // 各处宽度不低于所需的 Floor（字身仍在境内），整段平均缺口不超过 LackMax
        const float Floor = 0.6f, LackMax = 0.08f, LackCost = 1.5f, RoomFloor = 0.85f;
        const float MaxBend = 0.12f, BendStep = 0.08f, BendCost = 0.08f;
        const float MaxTilt = 75f, FreeTilt = 12f, FreeCost = 0.05f, SteepTiltCjk = 35f, SteepTiltLatin = 40f, SteepFactor = 0.55f, MaxTiltFactor = 0.35f;
        const float ShortTilt = 1.5f;
        // 狭长国土沿长轴倾斜时减免倾角扣分：长短轴之比自 LongFrom 起，至 LongFull 全免；长轴过陡时收回
        const float LongFrom = 1.7f, LongFull = 2.3f, AxisFull = 50f, AxisNone = 65f, AxisNear = 30f;
        const float CenterMin = 0.65f, CenterFall = 1.8f;
        const float CloseShare = 0.035f;
        const int CloseMax = 2, SamplesMax = 144;
        const float AngleStep = 7.5f;
        const int AngleSteps = 8, SlicesMin = 5, SlicesMax = 9, Finalists = 3;
        const float CoarseKeep = 0.9f;
        const float KeepBonus = 0.1f, KeepAngle = 20f, KeepShift = 0.4f;
        const float Far = 1e6f, Diagonal = 1.41421f;

        // 一条弧：方向 Angle（度）上以 Mid 为中点、弓高为弦长 Bend 倍的抛物线，V 为中点处的横向偏移
        public struct Arc
        {
            public float Angle, V, Bend;
            public Vector2 Center;
        }

        struct Fit
        {
            public Arc Arc;
            public float H, Score, Length, Pen, Step;
        }

        static int _gw, _ox, _oy, _bw, _bh, _letters;
        static float[] _dist = Array.Empty<float>();
        static byte[] _land = Array.Empty<byte>();
        static readonly Stack<int> _flood = new Stack<int>();
        static readonly List<Vector2> _rim = new List<Vector2>();
        static float _maxDist, _radius, _axis, _relief, _ky, _kw, _stretch;
        static Vector2 _center, _peak;
        static bool _cjk;
        static List<LabelOverlay.Label> _previous;

        static float[] _sx = new float[256], _sy = new float[256], _ss = new float[256], _sd = new float[256], _lack = new float[257];
        static int _sn;
        static float _aimed, _cos, _sin, _u0, _u1, _v0, _v1, _curve;

        static readonly List<Fit> _coarse = new List<Fit>();
        static readonly Comparison<Fit> ByScore = (a, b) => b.Score.CompareTo(a.Score);

        public static LabelOverlay.Label Part(List<int> pPart, string pText, float[] pAdvance, float pMinY, float pMaxY,
            int pGridWidth, int[] pOwners, int pMapWidth, int pMapHeight, List<LabelOverlay.Label> pPrevious)
        {
            _gw = pGridWidth;
            _letters = pText.Length;
            _cjk = IsCjk(pText);
            _ky = pMaxY - pMinY;
            _kw = Track * (_letters - 1);
            foreach (float a in pAdvance) _kw += a;
            _stretch = Mathf.Pow((_kw + (_letters - 1) * TrackMax) / _kw, 0.25f);
            Measure(pPart);
            BuildLand(pPart, pOwners);
            _previous = pPrevious;

            Fit best = Search();
            _previous = null;
            if (best.Score <= 0f) return null;

            Sample(best.Arc, best.Step);
            float gap = _letters > 1 ? Track * best.H + (best.Length - best.H * _kw) / (_letters - 1) : 0f;
            float pen = best.Pen;
            var glyphs = new LabelOverlay.Glyph[_letters];
            for (int i = 0; i < _letters; i++)
            {
                At(pen + pAdvance[i] * best.H / 2f, out Vector2 at, out Vector2 dir);
                pen += pAdvance[i] * best.H + gap;
                glyphs[i] = new LabelOverlay.Glyph { C = pText[i], At = at * Cell, Dir = dir };
            }
            return new LabelOverlay.Label
            {
                Glyphs = glyphs, Em = best.H * Cell, Mid = (pMinY + pMaxY) / 2f, Arc = best.Arc,
                Tile = Tile(best.Arc.Center * Cell, pMapWidth, pMapHeight), Tile2 = Tile(glyphs[0].At, pMapWidth, pMapHeight)
            };
        }

        static int Tile(Vector2 pAt, int pWidth, int pHeight) =>
            Mathf.Clamp((int)pAt.x, 0, pWidth - 1) + Mathf.Clamp((int)pAt.y, 0, pHeight - 1) * pWidth;

        static bool IsCjk(string pText)
        {
            int wide = 0, all = 0;
            foreach (char c in pText)
            {
                if (char.IsWhiteSpace(c)) continue;
                all++;
                if (c >= 0x2E80 && c <= 0x9FFF || c >= 0xAC00 && c <= 0xD7AF || c >= 0xF900 && c <= 0xFAFF) wide++;
            }
            return wide * 2 > all;
        }

        // 质心、均方根半径与各行两端；任意方向上的跨度由各行两端得出，无须再遍历全片
        static int[] _rowMin = Array.Empty<int>(), _rowMax = Array.Empty<int>();

        static void Measure(List<int> pPart)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0;
            foreach (int c in pPart)
            {
                int y = c / _gw, x = c - y * _gw;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                sx += x;
                sy += y;
                sxx += (double)x * x;
                syy += (double)y * y;
                sxy += (double)x * y;
            }
            int rows = maxY - minY + 1;
            if (_rowMin.Length < rows)
            {
                _rowMin = new int[rows * 2];
                _rowMax = new int[rows * 2];
            }
            for (int i = 0; i < rows; i++)
            {
                _rowMin[i] = int.MaxValue;
                _rowMax[i] = int.MinValue;
            }
            foreach (int c in pPart)
            {
                int y = c / _gw, x = c - y * _gw;
                y -= minY;
                if (x < _rowMin[y]) _rowMin[y] = x;
                if (x > _rowMax[y]) _rowMax[y] = x;
            }
            _rim.Clear();
            for (int i = 0; i < rows; i++)
            {
                if (_rowMin[i] > _rowMax[i]) continue;
                _rim.Add(new Vector2(_rowMin[i] + 0.5f, minY + i + 0.5f));
                _rim.Add(new Vector2(_rowMax[i] + 0.5f, minY + i + 0.5f));
            }
            double n = pPart.Count, mx = sx / n, my = sy / n;
            _center = new Vector2((float)mx + 0.5f, (float)my + 0.5f);
            float vx = (float)(sxx / n - mx * mx), vy = (float)(syy / n - my * my), vxy = (float)(sxy / n - mx * my);
            _radius = Mathf.Max(1f, Mathf.Sqrt(Mathf.Max(0f, vx + vy)));
            float half = (vx + vy) / 2f, diff = Mathf.Sqrt((vx - vy) * (vx - vy) / 4f + vxy * vxy);
            float ratio = Mathf.Sqrt((half + diff) / Mathf.Max(0.01f, half - diff));
            _axis = Mathf.Atan2(2f * vxy, vx - vy) / 2f * Mathf.Rad2Deg;
            _relief = Mathf.Clamp01((ratio - LongFrom) / (LongFull - LongFrom)) * Mathf.Clamp01((AxisNone - Mathf.Abs(_axis)) / (AxisNone - AxisFull));
            int pad = CloseMax + 2;
            _ox = minX - pad;
            _oy = minY - pad;
            _bw = maxX - minX + 1 + 2 * pad;
            _bh = rows + 2 * pad;
        }

        const byte Empty = 0, Own = 1, Outside = 2, Foreign = 3, Near = 4, Passed = 5;

        // 片内围合的湖泊与无主地、以及半径内可弥合的河流与小海湾计入国土（不含他国土地），再求各单元到境外的距离
        static void BuildLand(List<int> pPart, int[] pOwners)
        {
            int size = _bw * _bh, gh = pOwners.Length / _gw;
            if (_dist.Length < size)
            {
                _dist = new float[size * 3 / 2];
                _land = new byte[size * 3 / 2];
            }
            for (int y = 0; y < _bh; y++)
            for (int x = 0; x < _bw; x++)
            {
                int gx = x + _ox, gy = y + _oy;
                bool foreign = gx >= 0 && gy >= 0 && gx < _gw && gy < gh && pOwners[gx + gy * _gw] != 0;
                _land[x + y * _bw] = foreign ? Foreign : Empty;
            }
            foreach (int c in pPart)
            {
                int y = c / _gw;
                _land[c - y * _gw - _ox + (y - _oy) * _bw] = Own;
            }
            FloodOutside(size);

            int close = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(pPart.Count) * CloseShare), 1, CloseMax);
            for (int i = 0; i < size; i++) _dist[i] = _land[i] == Own ? 0f : Far;
            Chamfer();
            for (int i = 0; i < size; i++)
            {
                bool near = _land[i] == Outside && _dist[i] <= close + 0.01f;
                if (near) _land[i] = Near;
                _dist[i] = near || _land[i] == Own ? Far : 0f;
            }
            Chamfer();
            for (int i = 0; i < size; i++)
                _dist[i] = _land[i] == Own || _land[i] == Near && _dist[i] > close + 0.01f ? Far : 0f;
            Chamfer();
            _maxDist = 0f;
            for (int i = 0; i < size; i++)
            {
                if (_dist[i] <= _maxDist) continue;
                _maxDist = _dist[i];
                _peak = new Vector2(i % _bw + _ox + 0.5f, i / _bw + _oy + 0.5f);
            }
        }

        // 自包围盒边缘泛洪（可穿过他国土地），未到达的空单元即为围合部分；他国飞地自身不计入
        static void FloodOutside(int pSize)
        {
            Reach(0);
            while (_flood.Count > 0)
            {
                int i = _flood.Pop(), x = i % _bw;
                if (x > 0) Reach(i - 1);
                if (x < _bw - 1) Reach(i + 1);
                if (i >= _bw) Reach(i - _bw);
                if (i + _bw < pSize) Reach(i + _bw);
            }
            for (int i = 0; i < pSize; i++)
                if (_land[i] == Empty) _land[i] = Own;
                else if (_land[i] == Passed) _land[i] = Foreign;
        }

        static void Reach(int i)
        {
            if (_land[i] == Empty) _land[i] = Outside;
            else if (_land[i] == Foreign) _land[i] = Passed;
            else return;
            _flood.Push(i);
        }

        // 倒角距离（1、√2）：数组中 0 为源，其余为到源的距离；最外一圈不参与更新
        static void Chamfer()
        {
            float[] d = _dist;
            int w = _bw;
            for (int y = 1; y < _bh - 1; y++)
            for (int i = y * w + 1, end = i + w - 2; i < end; i++)
            {
                float v = d[i];
                if (v == 0f) continue;
                float a = d[i - 1] + 1f, b = d[i - w] + 1f, c = d[i - w - 1] + Diagonal, e = d[i - w + 1] + Diagonal;
                if (a < v) v = a;
                if (b < v) v = b;
                if (c < v) v = c;
                if (e < v) v = e;
                d[i] = v;
            }
            for (int y = _bh - 2; y >= 1; y--)
            for (int i = y * w + w - 2, end = y * w; i > end; i--)
            {
                float v = d[i];
                if (v == 0f) continue;
                float a = d[i + 1] + 1f, b = d[i + w] + 1f, c = d[i + w + 1] + Diagonal, e = d[i + w - 1] + Diagonal;
                if (a < v) v = a;
                if (b < v) v = b;
                if (c < v) v = c;
                if (e < v) v = e;
                d[i] = v;
            }
        }

        static Fit Search()
        {
            _coarse.Clear();
            _aimed = float.NaN;
            float step = Mathf.Clamp(_maxDist * 0.15f, 0.5f, 2f), fine = Mathf.Clamp(_maxDist * 0.06f, 0.5f, 1f), best = 0f;
            for (int a = -AngleSteps; a <= AngleSteps; a++)
            {
                // 由平到陡依次试探，先得到较高的分数以便剪枝
                float angle = ((a + AngleSteps) % 2 == 0 ? 1 : -1) * ((a + AngleSteps + 1) / 2) * AngleStep;
                Aim(angle);
                float v0 = _v0, v1 = _v1;
                int slices = Mathf.Clamp(Mathf.CeilToInt((v1 - v0) / Mathf.Max(1f, _maxDist * 0.55f)), SlicesMin, SlicesMax);
                for (int s = -2; s < slices; s++)
                {
                    float v = s == -2 ? Across(_center) : s == -1 ? Across(_peak) : v0 + (v1 - v0) * (s + 0.5f) / slices;
                    for (int b = -1; b <= 1; b++)
                        Try(new Arc { Angle = angle, V = v, Bend = b * BendStep }, step, best * CoarseKeep, ref best);
                }
            }
            if (_previous != null)
                foreach (LabelOverlay.Label label in _previous) Try(label.Arc, step, 0f, ref best);

            _coarse.Sort(ByScore);
            Fit top = default;
            int tried = 0;
            for (int i = 0; i < _coarse.Count && tried < Finalists; i++)
            {
                Arc arc = _coarse[i].Arc;
                bool repeat = false;
                for (int j = 0; j < i && !repeat; j++)
                    repeat = Mathf.Abs(_coarse[j].Arc.Angle - arc.Angle) < 0.1f && Mathf.Abs(_coarse[j].Arc.V - arc.V) < 2f;
                if (repeat) continue;
                tried++;
                Fit local = Evaluate(arc, fine, 0f);
                // 逐轮缩小步长，沿三个参数交替改进
                for (float scale = 1f; scale > 0.2f; scale *= 0.5f)
                {
                    Improve(ref local, fine, AngleStep / 2f * scale, 0f, 0f);
                    Improve(ref local, fine, 0f, Mathf.Max(1f, _maxDist * 0.2f) * scale, 0f);
                    Improve(ref local, fine, 0f, 0f, BendStep / 2f * scale);
                }
                if (local.Score > top.Score) top = local;
            }
            return top;
        }

        static void Try(Arc pArc, float pStep, float pFloor, ref float pBest)
        {
            Fit fit = Evaluate(pArc, pStep, pFloor);
            if (fit.Score <= 0f) return;
            _coarse.Add(fit);
            if (fit.Score > pBest) pBest = fit.Score;
        }

        static void Improve(ref Fit pFit, float pStep, float pAngle, float pV, float pBend)
        {
            Arc origin = pFit.Arc;
            for (int side = -1; side <= 1; side += 2)
            {
                Arc arc = origin;
                arc.Angle += side * pAngle;
                arc.V += side * pV;
                arc.Bend = Mathf.Clamp(arc.Bend + side * pBend, -MaxBend, MaxBend);
                // 转动时绕名字中点，避免远离原点的弧整体平移
                if (pAngle != 0f)
                {
                    float shift = arc.V - Across(origin.Center, origin.Angle);
                    arc.V = Across(origin.Center, arc.Angle) + shift;
                }
                Fit fit = Evaluate(arc, pStep, pFit.Score);
                if (fit.Score > pFit.Score) pFit = fit;
            }
        }

        static void Aim(float pAngle)
        {
            if (pAngle == _aimed) return;
            _aimed = pAngle;
            _cos = Mathf.Cos(pAngle * Mathf.Deg2Rad);
            _sin = Mathf.Sin(pAngle * Mathf.Deg2Rad);
            _u0 = _v0 = float.MaxValue;
            _u1 = _v1 = float.MinValue;
            foreach (Vector2 p in _rim)
            {
                float u = p.x * _cos + p.y * _sin, v = Across(p);
                if (u < _u0) _u0 = u;
                if (u > _u1) _u1 = u;
                if (v < _v0) _v0 = v;
                if (v > _v1) _v1 = v;
            }
        }

        static float Across(Vector2 p) => p.y * _cos - p.x * _sin;

        static float Across(Vector2 p, float pAngle) => p.y * Mathf.Cos(pAngle * Mathf.Deg2Rad) - p.x * Mathf.Sin(pAngle * Mathf.Deg2Rad);

        // 得分 = 字号与舒展 × 倾角 × 居中 × 平直 × 缺口 × 沿用；不可能超过 pFloor 的弧提前放弃
        static Fit Evaluate(Arc pArc, float pStep, float pFloor)
        {
            var fit = new Fit { Arc = pArc, Step = pStep };
            float bend = 1f - BendCost * (pArc.Bend / MaxBend) * (pArc.Bend / MaxBend);
            // 弧的两端比中点更斜或更平，剪枝按最平处估计
            float flattest = Mathf.Max(0f, Mathf.Abs(pArc.Angle) - Mathf.Atan(4f * Mathf.Abs(pArc.Bend)) * Mathf.Rad2Deg);
            float limit = Mathf.Max(MinEm, pFloor / (Relieved(TiltFactor(flattest), 1f) * bend * _stretch * (_previous != null && _previous.Count > 0 ? 1f + KeepBonus : 1f)));
            if (Largest(_maxDist) < limit) return fit;
            float widest = Sample(pArc, pStep);
            float hi = Mathf.Min(Largest(widest + 0.5f), _ss[_sn - 1] / _kw);
            if (hi < limit || !Window(limit, out float from, out float to, out float lack)) return fit;
            float lo = limit;
            for (int i = 0; i < 9; i++)
            {
                float h = (lo + hi) / 2f;
                if (Window(h, out float f, out float t, out float l))
                {
                    lo = h;
                    from = f;
                    to = t;
                    lack = l;
                }
                else hi = h;
            }
            float natural = lo * _kw;
            Expand(lo, ref from, ref to);
            float length = _letters > 1 ? Mathf.Clamp((to - from) * Spread, natural, natural + (_letters - 1) * lo * TrackMax) : natural;
            // 落点取可用段中点与质心在弧上投影的折中
            float middle = Mathf.Clamp(((from + to) / 2f + Nearest(_center)) / 2f, from + length / 2f, Mathf.Max(from + length / 2f, to - length / 2f));
            At(middle, out Vector2 at, out Vector2 dir);
            float heading = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, tilt = Mathf.Abs(heading);
            if (tilt > MaxTilt) return fit;
            float off = Vector2.Distance(at, _center) / _radius;
            fit.H = lo;
            fit.Length = length;
            fit.Pen = middle - length / 2f;
            fit.Arc.Center = at;
            fit.Score = lo * Mathf.Pow(length / natural, 0.25f) * Relieved(TiltFactor(tilt), 1f - Mathf.Abs(heading - _axis) / AxisNear) * bend * (1f - LackCost * lack)
                        * (CenterMin + (1f - CenterMin) / (1f + CenterFall * off * off)) * Kept(fit.Arc);
            return fit;
        }

        static float Largest(float pDist) => (pDist - 0.5f - Margin) * 2f * Share / _ky / Floor;

        static float Relieved(float pFactor, float pNear) =>
            Mathf.Max(pFactor, Mathf.Lerp(pFactor, 1f - FreeCost, _relief * Mathf.Clamp01(pNear)));

        static float TiltFactor(float pTilt)
        {
            if (_letters <= 2) pTilt = Mathf.Min(MaxTilt, pTilt * ShortTilt);
            float steep = _cjk ? SteepTiltCjk : SteepTiltLatin;
            if (pTilt <= FreeTilt) return 1f - FreeCost * pTilt / FreeTilt;
            if (pTilt >= steep) return Mathf.Lerp(SteepFactor, MaxTiltFactor, (pTilt - steep) / (MaxTilt - steep));
            float t = (pTilt - FreeTilt) / (steep - FreeTilt);
            return Mathf.Lerp(1f - FreeCost, SteepFactor, t * t);
        }

        // 与上次排布相近的弧加分，避免国土小幅变化时国名在得分相近的方案间跳动
        static float Kept(Arc pArc)
        {
            float bonus = 0f;
            if (_previous != null)
                foreach (LabelOverlay.Label label in _previous)
                {
                    float turn = 1f - Mathf.Abs(pArc.Angle - label.Arc.Angle) / KeepAngle;
                    float shift = 1f - Vector2.Distance(pArc.Center, label.Arc.Center) / (KeepShift * _radius);
                    if (turn > 0f && shift > 0f) bonus = Mathf.Max(bonus, KeepBonus * turn * shift);
                }
            return 1f + bonus;
        }

        // 长度为 h·kw、平均缺口不超限的弧段中，取缺口最小且最靠近质心者
        static bool Window(float pH, out float pFrom, out float pTo, out float pLack)
        {
            float need = pH * _ky / Share / 2f + Margin, want = pH * _kw, best = float.MaxValue;
            pFrom = pTo = pLack = 0f;
            for (int i = 0; i < _sn; i++) _lack[i + 1] = _lack[i] + (_sd[i] < need ? 1f - _sd[i] / need : 0f);
            int start = 0, from = 0;
            for (int to = 0; to < _sn; to++)
            {
                if (_sd[to] < need * Floor)
                {
                    start = from = to + 1;
                    continue;
                }
                while (from < to && _ss[to] - _ss[from + 1] >= want) from++;
                if (from < start || _ss[to] - _ss[from] < want) continue;
                float lack = (_lack[to + 1] - _lack[from]) / (to + 1 - from);
                if (lack > LackMax) continue;
                int mid = (from + to) / 2;
                float dx = _sx[mid] - _center.x, dy = _sy[mid] - _center.y;
                float cost = LackCost * lack + 0.35f * Mathf.Sqrt(dx * dx + dy * dy) / _radius;
                if (cost >= best) continue;
                best = cost;
                pFrom = _ss[from];
                pTo = _ss[to];
                pLack = lack;
            }
            return best < float.MaxValue;
        }

        static void Expand(float pH, ref float pFrom, ref float pTo)
        {
            float need = (pH * _ky / Share / 2f + Margin) * RoomFloor;
            int a = 0, b = _sn - 1;
            while (a < _sn - 1 && _ss[a] < pFrom) a++;
            while (b > 0 && _ss[b] > pTo) b--;
            while (a > 0 && _sd[a - 1] >= need) a--;
            while (b < _sn - 1 && _sd[b + 1] >= need) b++;
            pFrom = _ss[a];
            pTo = _ss[b];
        }

        static float Sample(Arc pArc, float pStep)
        {
            Aim(pArc.Angle);
            float span = Mathf.Max(1f, _u1 - _u0), mid = (_u0 + _u1) / 2f;
            _curve = 4f * pArc.Bend / span;
            _sn = Mathf.Clamp((int)(span / pStep) + 1, 3, SamplesMax);
            if (_sx.Length < _sn)
            {
                int size = _sn * 2;
                _sx = new float[size];
                _sy = new float[size];
                _ss = new float[size];
                _sd = new float[size];
                _lack = new float[size + 1];
            }
            float s = 0f, widest = 0f;
            for (int i = 0; i < _sn; i++)
            {
                float t = _u0 + span * i / (_sn - 1) - mid, u = t + mid, v = pArc.V + _curve * t * t;
                float x = u * _cos - v * _sin, y = u * _sin + v * _cos;
                if (i > 0)
                {
                    float dx = x - _sx[i - 1], dy = y - _sy[i - 1];
                    s += Mathf.Sqrt(dx * dx + dy * dy);
                }
                float d = Clearance(x, y);
                if (d > widest) widest = d;
                _sx[i] = x;
                _sy[i] = y;
                _ss[i] = s;
                _sd[i] = d;
            }
            return widest;
        }

        static float Clearance(float pX, float pY)
        {
            float fx = pX - 0.5f - _ox, fy = pY - 0.5f - _oy;
            if (fx < 0f || fy < 0f || fx >= _bw - 1 || fy >= _bh - 1) return -0.5f;
            int ix = (int)fx, iy = (int)fy, i = ix + iy * _bw;
            float tx = fx - ix, ty = fy - iy;
            float a = _dist[i] + (_dist[i + 1] - _dist[i]) * tx, b = _dist[i + _bw] + (_dist[i + _bw + 1] - _dist[i + _bw]) * tx;
            return a + (b - a) * ty - 0.5f;
        }

        static float Nearest(Vector2 p)
        {
            float best = float.MaxValue, at = 0f;
            for (int i = 0; i < _sn; i++)
            {
                float dx = _sx[i] - p.x, dy = _sy[i] - p.y, d = dx * dx + dy * dy;
                if (d >= best) continue;
                best = d;
                at = _ss[i];
            }
            return at;
        }

        // 弧长 pS 处的位置与切向
        static void At(float pS, out Vector2 pAt, out Vector2 pDir)
        {
            int lo = 0, hi = _sn - 1;
            while (hi - lo > 1)
            {
                int m = (lo + hi) / 2;
                if (_ss[m] <= pS) lo = m;
                else hi = m;
            }
            float f = _ss[hi] > _ss[lo] ? Mathf.Clamp01((pS - _ss[lo]) / (_ss[hi] - _ss[lo])) : 0f;
            pAt = new Vector2(Mathf.Lerp(_sx[lo], _sx[hi], f), Mathf.Lerp(_sy[lo], _sy[hi], f));
            float t = (_u1 - _u0) * ((lo + f) / (_sn - 1) - 0.5f), slope = 2f * _curve * t;
            pDir = new Vector2(_cos - slope * _sin, _sin + slope * _cos).normalized;
        }
    }
}
