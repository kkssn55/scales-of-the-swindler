namespace RiggedScale.Core
{
    // 생물: 쥐, 게, 달팽이, 두꺼비, 뱀
    public static partial class ItemModels
    {
        static MeshData Rat() { return Shapes.Ball(0.018f, 0.014f, 0.024f, 24, Paint.Fuzzy(0.45f, 0.38f, 0.33f)); }
        static MeshData Crab() { return Shapes.Ball(0.022f, 0.012f, 0.018f, 24, Paint.Of(0.85f, 0.25f, 0.15f, 0f, 0.35f)); }
        static MeshData Snail() { return Shapes.Ball(0.018f, 0.016f, 0.018f, 24, Paint.Of(0.75f, 0.6f, 0.4f, 0f, 0.35f)); }
        static MeshData Toad() { return Shapes.Ball(0.022f, 0.016f, 0.020f, 24, Paint.Of(0.35f, 0.5f, 0.22f, 0f, 0.45f)); }
        static MeshData Snake() { return Shapes.Ball(0.020f, 0.014f, 0.052f, 24, Paint.Of(0.5f, 0.65f, 0.2f, 0f, 0.4f)); }
    }
}
