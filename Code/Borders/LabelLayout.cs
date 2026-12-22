using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 单个连通片的国名排布，纯几何计算。坐标以 Cell×Cell 格的单元为单位；占用数组中 0 表示无主。
    internal static class LabelLayout
    {
        public const int Cell = 4;
        const float LabelShare = 0.5f, LabelMargin = 0.25f, LabelMinEm = 0.6f;
        const float LabelTrack = 0.08f, LabelSpread = 0.8f, LabelTrackMax = 1.2f;
        const float LabelBend = 0.12f, LabelTilt = 0.3f, LabelMaxTilt = 75f;

        static int _gw;
        static int[] _owners;
        static float[] _dist = Array.Empty<float>();
        static int _ox, _oy, _bw, _bh;
        static float _maxDist;
        static float[] _su = new float[256], _sx = new float[256], _sy = new float[256], _ss = new float[256], _sd = new float[256];
        static int _sn;
        static float[] _binD = new float[64], _binV = new float[64];
        static int[] _binN = new int[64];

        struct Fit
        {
            public float Theta, A, B, C, Mid, U0, U1, H, Score, R0, R1;
        }

        public static LabelOverlay.Label Part(List<int> pPart, string pText, float[] pAdvance, float pMinY, float pMaxY,
            int pGridWidth, int[] pOwners, int pMapWidth, int pMapHeight)
        {
            _gw = pGridWidth;
            _owners = pOwners;
            BuildDistance(pPart);
            float ky = pMaxY - pMinY, kw = 0f;
            foreach (float a in pAdvance) kw += a;
            kw += LabelTrack * (pText.Length - 1);

            Fit best = default;
            best.Score = -1f;
            for (int step = -8; step <= 8; step++)
            {
                Fit fit = FitAt(pPart, step * 7.5f * Mathf.Deg2Rad, ky, kw);
                if (fit.Score > best.Score) best = fit;
            }
            if (best.Score <= 0f) return null;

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
                while (k < _sn - 2 && _ss[k + 1] < center) k++;
                float f = _ss[k + 1] > _ss[k] ? Mathf.Clamp01((center - _ss[k]) / (_ss[k + 1] - _ss[k])) : 0f;
                float u = Mathf.Lerp(_su[k], _su[k + 1], f);
                float x = Mathf.Lerp(_sx[k], _sx[k + 1], f), y = Mathf.Lerp(_sy[k], _sy[k + 1], f);
                glyphs[i] = new LabelOverlay.Glyph
                {
                    C = pText[i],
                    At = new Vector2(x * Cell, y * Cell),
                    Dir = Tangent(best, u)
                };
            }
            float cu = (best.U0 + best.U1) / 2f;
            Vector2 c = Point(best, cu);
            int tx = Mathf.Clamp((int)(c.x * Cell), 0, pMapWidth - 1), ty = Mathf.Clamp((int)(c.y * Cell), 0, pMapHeight - 1);
            return new LabelOverlay.Label
            {
                Glyphs = glyphs, Em = h * Cell, Mid = (pMinY + pMaxY) / 2f,
                Tile = tx + ty * pMapWidth, Tile2 = Mathf.Clamp((int)glyphs[0].At.x, 0, pMapWidth - 1) + Mathf.Clamp((int)glyphs[0].At.y, 0, pMapHeight - 1) * pMapWidth
            };
        }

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

        // 从包围盒边界泛洪，将内部完全封闭的湖泊与无主地纳入连通片（不含他国飞地），使中轴穿过内湖。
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
                if (_owners[gx + gy * _gw] == 0) _dist[i] = 1e6f;
            }
        }

        static void Seed(int i)
        {
            if (_reach[i] != 0 || _dist[i] != 0f) return;
            _reach[i] = 1;
            _reachBfs.Push(i);
        }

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
                // 超出最大弯度时锁定 A，对 v - A*t^2 重新线性拟合。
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
            float cu = U(fit, (from + to) / 2f);
            Vector2 dir = Tangent(fit, cu);
            float tilt = Mathf.Abs(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            if (tilt > LabelMaxTilt) return fit;
            fit.Score = lo * (1f - LabelTilt * Mathf.Min(1f, tilt / 60f));
            return fit;
        }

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
    }
}
