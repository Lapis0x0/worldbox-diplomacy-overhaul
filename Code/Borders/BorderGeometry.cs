using System;

namespace DiplomacyOverhaul.Borders
{
    // 平滑边界几何：采样点经两层值噪声偏移（梯度 < 1，保持连通性不产生碎斑），再对 3×3 地块做二次 B 样条加权（中心权重 0.5625 大于其余之和，保证每块地保留中心区域）。
    internal static class BorderGeometry
    {
        public const int ZoneSize = 8;
        // 偏移后的采样点最远落入邻块并查询其 3×3 邻域，故单格归属最远受两块外影响。
        public const int Reach = 2;

        static float Warp => Tune.Warp.Value;
        const float ScaleLow = 14f, ScaleHigh = 6f, WeightLow = 0.7f, WeightHigh = 0.3f;

        static readonly int[] _candidates = new int[9];
        static readonly float[] _weights = new float[9];

        public static int Owner(int pX, int pY, int[] pZoneSlot, int pZonesX, int pZonesY)
        {
            float px = pX + Warp * (Fbm(pX, pY, 0x2F1) * 2f - 1f);
            float py = pY + Warp * (Fbm(pX, pY, 0x6A7) * 2f - 1f);
            float fx = (px + 0.5f) / ZoneSize, fy = (py + 0.5f) / ZoneSize;
            int zx = (int)Math.Floor(fx), zy = (int)Math.Floor(fy);
            float tx = fx - zx - 0.5f, ty = fy - zy - 0.5f;
            float ax0 = 0.5f * (0.5f - tx) * (0.5f - tx), ax1 = 0.75f - tx * tx, ax2 = 0.5f * (0.5f + tx) * (0.5f + tx);
            float ay0 = 0.5f * (0.5f - ty) * (0.5f - ty), ay1 = 0.75f - ty * ty, ay2 = 0.5f * (0.5f + ty) * (0.5f + ty);
            int count = 0;
            for (int j = -1; j <= 1; j++)
            {
                int y = Clamp(zy + j, pZonesY);
                float wy = j < 0 ? ay0 : j == 0 ? ay1 : ay2;
                for (int i = -1; i <= 1; i++)
                {
                    int slot = pZoneSlot[Clamp(zx + i, pZonesX) + y * pZonesX];
                    float w = wy * (i < 0 ? ax0 : i == 0 ? ax1 : ax2);
                    int k = 0;
                    while (k < count && _candidates[k] != slot) k++;
                    if (k == count)
                    {
                        _candidates[k] = slot;
                        _weights[k] = 0f;
                        count++;
                    }
                    _weights[k] += w;
                }
            }
            int best = _candidates[0];
            float top = _weights[0];
            for (int k = 1; k < count; k++)
            {
                if (_weights[k] > top || _weights[k] == top && _candidates[k] < best)
                {
                    best = _candidates[k];
                    top = _weights[k];
                }
            }
            return best;
        }

        static int Clamp(int pValue, int pCount) => pValue < 0 ? 0 : pValue >= pCount ? pCount - 1 : pValue;

        public static float Fbm(int pX, int pY, int pSeed) =>
            WeightLow * Noise(pX / ScaleLow, pY / ScaleLow, pSeed) + WeightHigh * Noise(pX / ScaleHigh, pY / ScaleHigh, pSeed + 0x51);

        static float Noise(float pX, float pY, int pSeed)
        {
            int ix = (int)Math.Floor(pX), iy = (int)Math.Floor(pY);
            float sx = pX - ix, sy = pY - iy;
            sx = sx * sx * (3f - 2f * sx);
            sy = sy * sy * (3f - 2f * sy);
            float a = Hash(ix, iy, pSeed), b = Hash(ix + 1, iy, pSeed);
            float c = Hash(ix, iy + 1, pSeed), d = Hash(ix + 1, iy + 1, pSeed);
            float top = a + (b - a) * sx, bottom = c + (d - c) * sx;
            return top + (bottom - top) * sy;
        }

        static float Hash(int pX, int pY, int pSeed)
        {
            unchecked
            {
                uint h = (uint)pX * 0x9E3779B1u ^ (uint)pY * 0x85EBCA77u ^ (uint)pSeed * 0xC2B2AE3Du;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
