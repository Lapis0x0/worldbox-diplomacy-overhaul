using System;

namespace DiplomacyOverhaul
{
    public class Issue
    {
        public PolicyAxis axis;
        public int count = 3;
        public float load = 1f;
        public Func<Kingdom, ParliamentClan, float> lean;

        // 将 [-1, 1] 按档数均分，返回第 pOption 档的区间中心
        public float Center(int pOption) => count <= 1 ? 0f : -1f + (2f * pOption + 1f) / count;
    }
}
