namespace RiggedScale.Core
{
    // 보스의 도구: 도장, 봉인, 계약서, 나무판, 청진기, 백열등, 성화, 등불, 알전구
    public static partial class PropModels
    {
        /// <summary>도장. 원점은 찍는 면의 가운데이고 손잡이가 +y로 선다. 높이 약 0.09.</summary>
        static MeshData MakeStamp() { return Shapes.Rod(V3.Zero, V3.Of(0f, 0.09f, 0f), 0.016f, 24, Paint.Wood); }

        /// <summary>종이에 찍힌 붉은 밀랍 봉인. 원점은 바닥의 가운데, 지름 약 0.05, 두께 0.006.</summary>
        static MeshData MakeSealMark() { return Shapes.Rod(V3.Zero, V3.Of(0f, 0.006f, 0f), 0.025f, 32, Paint.Of(0.5f, 0.03f, 0.03f, 0f, 0.35f)); }

        /// <summary>테이블에 펼쳐 둔 계약서. 원점은 가운데 바닥, 약 0.15 × 0.21 (x × z).</summary>
        static MeshData MakeContract() { return Shapes.Box(0.15f, 0.001f, 0.21f, 0f, Paint.Of(0.80f, 0.70f, 0.50f, 0f, 0.8f)); }

        /// <summary>접시 바닥에 까는 나무판 (밀수선장의 규칙). 원점은 가운데, 0.196 × 0.006 × 0.196 상자 안.</summary>
        static MeshData MakeBoard() { return Shapes.Box(0.196f, 0.006f, 0.196f, 0.002f, Paint.Wood); }

        /// <summary>청진기의 머리와 앞쪽으로 늘어진 관. 원점은 머리의 바닥 가운데, 지름 약 0.034.</summary>
        static MeshData MakeStethoscope() { return Shapes.Rod(V3.Zero, V3.Of(0f, 0.012f, 0f), 0.017f, 24, Paint.Steel); }

        /// <summary>탁상용 백열등. 원점은 받침 바닥의 가운데, 높이 약 0.30. 전구는 (0, 0.24, −0.06) 근처에서 −z 아래를 비춘다.</summary>
        static MeshData MakeHeatLamp() { return Shapes.Rod(V3.Zero, V3.Of(0f, 0.30f, 0f), 0.01f, 12, Paint.Iron); }

        /// <summary>성화를 담은 놋쇠 화로. 원점은 바닥 가운데, 지름 약 0.09, 높이 약 0.07. 불꽃은 따로 그린다.</summary>
        static MeshData MakeHolyFire() { return Shapes.Rod(V3.Zero, V3.Of(0f, 0.05f, 0f), 0.04f, 24, Paint.OldBrass); }

        /// <summary>배의 등불. 원점은 매단 고리이고 아래(−y)로 0.16쯤 내려온다.</summary>
        static MeshData MakeCabinLamp() { return Shapes.Rod(V3.Of(0f, -0.16f, 0f), V3.Zero, 0.03f, 16, Paint.OldBrass); }

        /// <summary>지하실의 알전구. 원점은 소켓이고 아래로 0.07쯤, 위로는 전선 0.6.</summary>
        static MeshData MakeBasementBulb() { return Shapes.Ball(0.02f, 0.03f, 0.02f, 16, Paint.Of(1f, 0.9f, 0.6f, 0f, 0.3f).Glow(6f)); }
    }
}
