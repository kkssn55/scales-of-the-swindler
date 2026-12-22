namespace RiggedScale.Core
{
    // 천과 자루: 천, 융단, 현금 자루
    public static partial class ItemModels
    {
        static MeshData Cloth() { return Shapes.Box(0.124f, 0.003f, 0.124f, 0.001f, Paint.Fuzzy(0.35f, 0.08f, 0.12f)); }
        static MeshData Rug() { return Shapes.Box(0.184f, 0.003f, 0.124f, 0.001f, Paint.Fuzzy(0.45f, 0.12f, 0.3f)); }
        static MeshData CashSack() { return Shapes.Ball(0.020f, 0.017f, 0.020f, 24, Paint.Fuzzy(0.55f, 0.45f, 0.3f)); }
    }
}
