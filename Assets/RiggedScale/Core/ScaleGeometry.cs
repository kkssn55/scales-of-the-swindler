namespace RiggedScale.Core
{
    /// <summary>저울 치수 (명세 1.2). 피벗이 원점, 보스 쪽 x가 음수, 플레이어 쪽이 양수.</summary>
    public static class ScaleGeometry
    {
        public const float G = 9.81f;
        public const float Dt = 0.01f;
        public const int MaxCountdownSteps = 330;           // Includes a boss extension. Base physics remains 300 steps.
        public const int Steps = 300;                      // 3.00초

        public const float BeamLength = 0.72f;
        public const float PanCenterX = 0.30f;
        public const float PanDrop = 0.10f;                // 접시 면은 피벗보다 0.10 m 아래
        public const float CellSize = 0.06f;
        public const float LayerHeight = 0.04f;
        public const int Columns = 3;
        public const int Rows = 3;
        public const int Layers = 2;

        public const float BeamSy = -0.10f;                // 빈 저울 S_y (kg·m)
        public const float BeamInertia = 0.186f;           // 빈 저울 관성 (kg·m²)
        public const float AngularDamping = 2.0f;
        public const float MaxAngularVelocity = 3f;        // rad/s
        public const float HingeLimitDeg = 15f;
        public const float SnapHysteresis = 0.012f;        // 칸의 20%

        static readonly float[] Arm = { 0.24f, 0.30f, 0.36f };          // 열 A, B, C
        static readonly float[] LayerY = { -0.08f, -0.04f };            // 1층, 2층 무게중심 높이

        public static float ArmOfColumn(int col) { return Arm[col]; }
        public static float ComHeight(int layer) { return LayerY[layer]; }

        /// <summary>소품의 팔 길이. 가로로 놓은 금괴는 두 열의 평균.</summary>
        public static float ArmOf(int col, int colSpan)
        {
            return colSpan <= 1 ? Arm[col] : (Arm[col] + Arm[col + colSpan - 1]) * 0.5f;
        }

        /// <summary>접시 로컬 좌표에서 소품 중심 (명세 3.4). +x가 바깥쪽, +z가 보스 쪽.</summary>
        public static Vec3f PanLocalCenter(Cell3 cell, int colSpan, int rowSpan)
        {
            float x = (cell.x - 1 + (colSpan - 1) * 0.5f) * CellSize;
            float y = 0.02f + LayerHeight * cell.z;
            float z = (cell.y - 1 + (rowSpan - 1) * 0.5f) * CellSize;
            return new Vec3f(x, y, z);
        }

        public static string CellName(int col, int row) { return "ABC"[col].ToString() + (row + 1); }
    }
}
