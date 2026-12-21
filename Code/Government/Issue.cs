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
        // 改革新增档（存储值 count、count + 1）位于两端档外侧一个档距
        public float Center(int pOption)
        {
            if (count <= 1) return 0f;
            if (pOption == count) return -1f - 1f / count;
            if (pOption == count + 1) return 1f + 1f / count;
            return -1f + (2f * pOption + 1f) / count;
        }
    }
}
