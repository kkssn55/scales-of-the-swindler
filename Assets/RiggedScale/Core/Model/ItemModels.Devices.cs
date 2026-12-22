namespace RiggedScale.Core
{
    // 자석과 장치: 자석 넷, 수동 드릴, C4
    public static partial class ItemModels
    {
        static MeshData Magnet() { return Shapes.Box(0.044f, 0.014f, 0.044f, 0.003f, Paint.Of(0.8f, 0.1f, 0.1f, 0f, 0.35f)); }
        static MeshData Electromagnet() { return Shapes.Box(0.040f, 0.030f, 0.040f, 0.003f, Paint.Of(0.85f, 0.42f, 0.14f, 1f, 0.35f)); }
        static MeshData RepelMagnet() { return Shapes.Box(0.044f, 0.014f, 0.044f, 0.003f, Paint.Of(0.15f, 0.25f, 0.8f, 0f, 0.35f)); }
        static MeshData MilitaryMagnet() { return Shapes.Box(0.044f, 0.024f, 0.044f, 0.003f, Paint.Of(0.28f, 0.33f, 0.18f, 0f, 0.6f)); }
        static MeshData Drill() { return Shapes.Box(0.016f, 0.030f, 0.050f, 0.003f, Paint.Steel); }
        static MeshData C4() { return Shapes.Box(0.046f, 0.020f, 0.034f, 0.003f, Paint.Of(0.8f, 0.74f, 0.58f, 0f, 0.7f)); }
    }
}
