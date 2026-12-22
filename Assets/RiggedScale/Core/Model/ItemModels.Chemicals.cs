namespace RiggedScale.Core
{
    // 얼음과 약품: 얼음, 드라이아이스, 냉각 스프레이, 화약, 염산, 연막 향, 광택제, 스펀지
    public static partial class ItemModels
    {
        static MeshData Ice() { return Shapes.Box(0.044f, 0.034f, 0.044f, 0.004f, Paint.Clear(0.62f, 0.86f, 1f, 0.08f)); }
        static MeshData DryIce() { return Shapes.Box(0.044f, 0.032f, 0.044f, 0.004f, Paint.Of(0.9f, 0.95f, 1f, 0f, 0.8f)); }
        static MeshData Coolant() { return Shapes.Box(0.022f, 0.036f, 0.022f, 0.004f, Paint.Of(0.15f, 0.5f, 0.85f, 0.6f, 0.3f)); }
        static MeshData Gunpowder() { return Shapes.Box(0.034f, 0.032f, 0.034f, 0.004f, Paint.Of(0.35f, 0.2f, 0.1f, 0f, 0.6f)); }
        static MeshData Acid() { return Shapes.Box(0.026f, 0.036f, 0.026f, 0.004f, Paint.Clear(0.65f, 0.95f, 0.15f, 0.05f)); }
        static MeshData Smoke() { return Shapes.Box(0.026f, 0.030f, 0.026f, 0.004f, Paint.OldBrass); }
        static MeshData Polish() { return Shapes.Box(0.030f, 0.020f, 0.030f, 0.004f, Paint.Of(0.95f, 0.9f, 0.7f, 0f, 0.4f)); }
        static MeshData Sponge() { return Shapes.Box(0.046f, 0.024f, 0.036f, 0.004f, Paint.Fuzzy(0.95f, 0.8f, 0.3f)); }
    }
}
