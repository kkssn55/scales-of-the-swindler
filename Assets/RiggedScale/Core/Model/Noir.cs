using System;

namespace RiggedScale.Core
{
    public struct Vec4f
    {
        public float x, y, z, w;
        public Vec4f(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public Vec4f(Vec3f v, float w) { x = v.x; y = v.y; z = v.z; this.w = w; }
    }

    /// <summary>한 막의 빛과 색. 방은 그대로 두고 창밖과 등과 필름만 바꾼다.</summary>
    public sealed class NoirMood
    {
        public Vec3f key = V3.Of(1.00f, 0.66f, 0.34f);      // 등의 색
        public float keyPower = 6.2f;                       // 1 m 앞의 밝기
        public Vec3f sky = V3.Of(0.050f, 0.056f, 0.078f);   // 창밖의 하늘
        public Vec3f neon = V3.Of(1.00f, 0.16f, 0.20f);
        public float neonPower = 1.1f;
        public Vec3f city = V3.Of(0.78f, 0.46f, 0.17f);     // 불 켜진 창
        public Vec3f ambUp = V3.Of(0.030f, 0.022f, 0.026f), ambDown = V3.Of(0.018f, 0.010f, 0.012f);
        public Vec3f table = V3.Of(0.115f, 0.042f, 0.038f);  // 테이블이 되비추는 빛
        public Vec3f haze = V3.Of(0.016f, 0.010f, 0.011f);
        public float hazePerM = 0.05f, beam = 0.020f;
        public Vec3f fill = V3.Of(0.26f, 0.175f, 0.095f);     // 카메라 쪽의 반사판
        public Vec3f lift = V3.Of(0.0030f, 0.0014f, 0.0016f), gain = V3.Of(1.04f, 0.985f, 0.90f);
        public float exposure = 0.82f, saturation = 1.02f, contrast = 0.22f, vignette = 0.70f;
    }

    /// <summary>
    /// 한 프레임의 빛. 셰이더의 전역 값과 이름이 같다 (keyPos → _RsKeyPos). NoirLook이 프레임마다 그대로 넘긴다.
    /// </summary>
    public sealed class NoirRig
    {
        public const int Points = 6;
        public const float KeyConeDeg = 41f, KeyCoreDeg = 17f, ShadowFovDeg = 86f;
        public const int ShadowSize = 2048;

        public Vec4f KeyPos, KeyDir, KeyColor, ShadowInfo;
        public readonly Vec4f[] PtPos = new Vec4f[Points], PtCol = new Vec4f[Points];
        public Vec4f WinPos, WinHalf, Sky, Neon, City, AmbUp, AmbDown, Table, Haze, Fill, Clock;
        public Vec4f Lens, Beam, BloomInfo, Grade, Lift, Gain, Fx, Flash, MoteBox, MoteAt;

        /// <summary>밝기를 뺀 기본 값을 채운다. 그다음에 부르는 쪽이 번쩍임이나 초점을 더한다.</summary>
        public void Set(NoirMood m, float clock)
        {
            KeyPos = new Vec4f(StagePlan.BulbAt, 0.050f);
            KeyDir = new Vec4f(0f, -1f, 0f, V3.Cos(KeyConeDeg * V3.Deg));
            KeyColor = new Vec4f(V3.Mul(m.key, m.keyPower), V3.Cos(KeyCoreDeg * V3.Deg));
            ShadowInfo = new Vec4f(1f / ShadowSize, 0.0016f, 2f * (float)Math.Tan(ShadowFovDeg * 0.5f * V3.Deg), .84f);
            for (int i = 0; i < Points; i++) { PtPos[i] = new Vec4f(0f, -50f, 0f, 1f); PtCol[i] = new Vec4f(0f, 0f, 0f, 0f); }
            Point(0, V3.Of(-0.75f, 0.42f, -1.05f), V3.Of(0.115f, 0.080f, 0.062f), 3.0f);        // 카메라 뒤에서 비껴드는 약한 빛
            Point(1, V3.Of(0.75f, 0.40f, 1.05f), V3.Mul(m.neon, 0.34f * m.neonPower), 2.6f);    // 네온이 옆에서 긋는 윤곽
            Point(2, V3.Of(-0.95f, 0.45f, 0.95f), V3.Mul(m.sky, 3.6f), 2.6f);                   // 창의 푸른 윤곽
            WinPos = new Vec4f(0f, (RoomParts.WindowBottom + RoomParts.WindowTop) * 0.5f, StageGeometry.WindowZ, 1.5f);
            WinHalf = new Vec4f(RoomParts.WindowHalfX, (RoomParts.WindowTop - RoomParts.WindowBottom) * 0.5f, 0.10f, 0.62f);
            Sky = new Vec4f(m.sky, 1f);
            Neon = new Vec4f(V3.Mul(m.neon, m.neonPower), 1f);
            City = new Vec4f(m.city, 0f);
            AmbUp = new Vec4f(m.ambUp, 1f);
            AmbDown = new Vec4f(m.ambDown, 1f);
            Table = new Vec4f(m.table, StageGeometry.TableY);
            Haze = new Vec4f(m.haze, m.hazePerM);
            Fill = new Vec4f(m.fill, 0.060f);
            Clock = new Vec4f(clock, 0f, 0f, 0f);
            Lens = new Vec4f(1.32f, 0.16f, 0.018f, 0.050f);
            Beam = new Vec4f(m.beam, 0.62f, 18f, 0f);
            BloomInfo = new Vec4f(1.05f, 0.7f, 0.11f, 0.68f);
            // Keep the film texture below the contrast of fine engraving.
            // Strong colour separation is reserved for the rewind (Fx.x).
            Grade = new Vec4f(m.exposure, m.saturation, m.contrast, 0.006f);
            Lift = new Vec4f(m.lift, m.vignette);
            Gain = new Vec4f(m.gain, 0.0015f);
            Fx = new Vec4f(0f, 1f, 0f, 0f);
            Flash = new Vec4f(1f, 1f, 1f, 1f);
            MoteBox = new Vec4f(0.75f, 0.62f, 0.55f, 0.0042f);
            MoteAt = new Vec4f(0f, 0.08f, 0f, 0f);
        }

        /// <summary>점광원 하나. range를 넘으면 닿지 않는다.</summary>
        public void Point(int i, Vec3f pos, Vec3f color, float range)
        {
            PtPos[i] = new Vec4f(pos, 1f / (range * range));
            PtCol[i] = new Vec4f(color, 0f);
        }
    }
}
