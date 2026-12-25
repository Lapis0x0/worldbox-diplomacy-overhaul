namespace DiplomacyOverhaul
{
    public static class KingdomExtensions
    {
        // 人口归零的城市由原版移交中立王国，其 isCiv 同样为 true。
        // 经城市、邻接关系取得的王国须以此判定；World.world.kingdoms 不含中立王国，遍历时无需使用
        public static bool IsRealm(this Kingdom k) => k != null && k.isAlive() && k.isCiv() && !k.isNeutral();
    }
}
