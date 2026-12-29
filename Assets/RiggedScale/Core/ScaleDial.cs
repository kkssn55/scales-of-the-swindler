using System;

namespace RiggedScale.Core
{
    /// <summary>눈금판에서 각도가 속한 구역.</summary>
    public enum DialZone { Band, Between, Collapse }

    /// <summary>
    /// 저울의 바늘과 눈금판. 바늘은 피벗에서 위로 뻗어 빔과 함께 돌고, 눈금판은 기둥에 고정돼 있다.
    /// 빔의 왼쪽(보스 쪽)이 내려가면 바늘도 왼쪽으로 기운다: 바늘이 기운 쪽이 무거운 쪽이다.
    /// 눈금판의 구역은 판정에 쓰는 값 그대로다: 허용 띠(±3°, 시계공 ±1.2°), 붕괴(±10°), 경첩이 막는 끝(±15°).
    /// 여기는 자리와 크기만 정하고, 판정과 규칙에는 손대지 않는다.
    /// </summary>
    public static class ScaleDial
    {
        public const float NeedleLength = 0.258f;       // 피벗에서 바늘 끝까지 (m). 3°에 끝이 13.5 mm, 10°에 45 mm 움직인다
        public const float DialRadius = 0.26f;          // 눈금 띠의 안쪽 반지름: 바늘 끝 바로 바깥
        public const float BandThickness = 0.018f;      // 눈금 띠의 두께 (반지름 방향)
        public const float MajorTickLength = 0.014f;    // 0° 눈금의 길이 (띠 바깥으로)
        public const float MinorTickLength = 0.008f;    // 5°마다의 눈금
        public const float PlateMargin = 0.012f;        // 눈금 뒤 어두운 판이 눈금 밖으로 나온 폭
        public const float RangeDeg = ScaleGeometry.HingeLimitDeg;
        public const float TickStepDeg = 5f;            // 눈금은 5°마다
        // 눈금판은 바늘(z −0.012) 바로 뒤에 선다. 카메라가 위에서 내려다봐서, 뒤로 멀수록 화면에서 바늘 끝과 띠가 벌어져 보인다
        public const float DialZ = 0f;

        /// <summary>
        /// 판정 화면에서 눈금판을 판정 표시로 바꾸는가. 3초가 진행된 거래의 판정 화면에서는 붕괴 연출로 빔과 바늘이
        /// 경첩 끝까지 넘어간다(2단계 명세 4.1, 성사여도 재생한다). 그때 구역의 색을 흐리게 하고 판정이 본 마지막 각도에
        /// 흰 표시를 세워, 넘어가는 바늘이 판정처럼 읽히지 않게 한다.
        /// </summary>
        public static bool ShowsVerdict(DealState state, bool countdownRan)
        {
            return state == DealState.CollapseJudge && countdownRan;
        }

        /// <summary>판정 화면에서 구역 색을 흐리게 하는 정도: 원래 색과 어두운 회색을 이 비율로 섞는다.</summary>
        public const float VerdictDim = 0.7f;

        /// <summary>눈금과 띠가 차지하는 가장 바깥 반지름 (0° 눈금의 끝).</summary>
        public const float OuterRadius = DialRadius + BandThickness + MajorTickLength;

        /// <summary>
        /// 각도 deg, 반지름 radius인 점 (피벗 기준). 빔이 도는 방향과 같다: 양수(보스 쪽이 내려감)면 왼쪽(−x)으로 간다.
        /// </summary>
        public static Vec3f Point(float deg, float radius)
        {
            double a = deg * Math.PI / 180.0;
            return new Vec3f((float)(-radius * Math.Sin(a)), (float)(radius * Math.Cos(a)), 0f);
        }

        /// <summary>바늘 끝의 자리.</summary>
        public static Vec3f NeedleTip(float deg) { return Point(Clamp(deg), NeedleLength); }

        /// <summary>바늘 끝이 수평일 때의 자리에서 옆으로 움직인 거리 (m, 부호 없음).</summary>
        public static float TipShift(float deg)
        {
            return (float)(NeedleLength * Math.Abs(Math.Sin(Clamp(deg) * Math.PI / 180.0)));
        }

        public static float Clamp(float deg)
        {
            if (float.IsNaN(deg)) return 0f;
            return deg > RangeDeg ? RangeDeg : (deg < -RangeDeg ? -RangeDeg : deg);
        }

        /// <summary>각도가 속한 구역. 경계는 판정과 같다: 띠는 끝을 포함하고, 붕괴는 그 각도를 넘어야 한다.</summary>
        public static DialZone ZoneOf(float deg, float toleranceDeg, float collapseDeg)
        {
            float a = Math.Abs(deg);
            if (a <= toleranceDeg) return DialZone.Band;
            return a > collapseDeg ? DialZone.Collapse : DialZone.Between;
        }

        /// <summary>fromDeg에서 toDeg까지의 눈금 띠 조각을 곧은 막대로 그릴 때의 가운데 자리, 길이, 기울기.</summary>
        public static Vec3f SegmentCenter(float fromDeg, float toDeg)
        {
            return Point((fromDeg + toDeg) * 0.5f, DialRadius + BandThickness * 0.5f);
        }

        public static float SegmentLength(float fromDeg, float toDeg)
        {
            double half = Math.Abs(toDeg - fromDeg) * 0.5 * Math.PI / 180.0;
            return (float)(2.0 * (DialRadius + BandThickness * 0.5f) * Math.Sin(half));
        }

        /// <summary>눈금의 수 (−15°부터 +15°까지 5°마다 일곱 개)와 i번째 눈금의 각도.</summary>
        public static int TickCount { get { return (int)(2f * RangeDeg / TickStepDeg) + 1; } }
        public static float TickDeg(int i) { return -RangeDeg + i * TickStepDeg; }

        /// <summary>
        /// 화면에서 바늘 끝이 몇 픽셀 움직이는가. 세로 screenHeight 픽셀, 세로 시야각 fovDeg인 화면에서
        /// 카메라와 피벗 사이의 거리로 잰다. 작은 창에서도 읽히는지 숫자로 보려고 둔다.
        /// </summary>
        public static float TipShiftPx(float deg, float screenHeight, float fovDeg)
        {
            float fx = HudLayout.CameraTarget.x - HudLayout.CameraPos.x, fy = HudLayout.CameraTarget.y - HudLayout.CameraPos.y,
                fz = HudLayout.CameraTarget.z - HudLayout.CameraPos.z;
            float len = (float)Math.Sqrt(fx * fx + fy * fy + fz * fz);
            float depth = (-HudLayout.CameraPos.x * fx - HudLayout.CameraPos.y * fy - HudLayout.CameraPos.z * fz) / len;
            float pxPerM = screenHeight * 0.5f / (float)Math.Tan(fovDeg * 0.5 * Math.PI / 180.0) / depth;
            return TipShift(deg) * pxPerM;
        }

        /// <summary>
        /// 피벗 위 radius 높이의 점이 화면 세로의 어디에 보이는가 (0 가운데, 1 위쪽 끝, 1을 넘으면 화면 밖).
        /// 3초의 끝에 카메라가 다가서고 시야각이 좁아져도 눈금이 화면 안에 남는지 숫자로 보려고 둔다.
        /// </summary>
        public static float ScreenHeight01(float radius, float fovDeg, CameraPose view)
        {
            float fy = view.target.y - view.pos.y, fz = view.target.z - view.pos.z;
            float len = (float)Math.Sqrt(fy * fy + fz * fz);
            fy /= len;
            fz /= len;
            // 카메라는 x = 0에서 yz 평면 안으로만 기울어 본다: 위쪽 방향은 (0, fz, −fy)
            float dy = radius - view.pos.y, dz = DialZ - view.pos.z;
            float depth = dy * fy + dz * fz, up = dy * fz - dz * fy;
            return up / depth / (float)Math.Tan(fovDeg * 0.5 * Math.PI / 180.0);
        }
    }

    /// <summary>
    /// 화면 아래 각도 게이지의 글과 방향. 눈금판과 같이 왼쪽이 보스 쪽이 내려가는 쪽(양수 각도)이라, 저울이 기운 방향과 눈금이 가는 방향이 같다.
    /// </summary>
    public static class GaugeText
    {
        public const float RangeDeg = 12f;
        public const string LeftEnd = "◀ 보스 쪽 무거움 12°";
        public const string RightEnd = "12° 내 쪽 무거움 ▶";

        /// <summary>게이지에서의 자리 (−1 왼쪽 끝 ~ +1 오른쪽 끝). 양수 각도는 왼쪽이다.</summary>
        public static float Position(float deg)
        {
            if (float.IsNaN(deg)) return 0f;
            float k = -deg / RangeDeg;
            return k < -1f ? -1f : (k > 1f ? 1f : k);
        }

        /// <summary>지금 각도를 글로: "보스 쪽 ▼ 2.4°", "내 쪽 ▼ 0.8°", 0.05° 안이면 "수평 0.0°".</summary>
        public static string Readout(float deg)
        {
            return Readout(deg, float.PositiveInfinity);
        }

        // Keep a near miss distinguishable from an exact tie at the displayed
        // precision. This is only a label. The judge still uses the raw angle.
        internal static string Magnitude(float deg, float tolerance)
        {
            float a = Math.Abs(deg);
            string num = a.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            if (a > tolerance && num == tolerance.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
                num = ">" + num;
            return num + "°";
        }

        public static string Readout(float deg, float tolerance)
        {
            if (float.IsNaN(deg)) return "수평 0.0°";
            string num = Magnitude(deg, tolerance);
            if (Math.Abs(deg) < 0.05f) return "수평 " + num;
            return (deg > 0f ? "보스 쪽 ▼ " : "내 쪽 ▼ ") + num;
        }
    }

    /// <summary>3초 동안 빔이 양쪽으로 가장 멀리 간 각도. 눈금판에 표시해 흔들린 정도를 읽게 한다.</summary>
    public struct SwingTrack
    {
        public bool any;
        public float minDeg, maxDeg;

        public void Reset() { any = false; minDeg = 0f; maxDeg = 0f; }

        public void Add(float deg)
        {
            if (float.IsNaN(deg)) return;
            if (!any) { any = true; minDeg = deg; maxDeg = deg; return; }
            if (deg < minDeg) minDeg = deg;
            if (deg > maxDeg) maxDeg = deg;
        }

        /// <summary>가장 멀리 간 각도의 크기. 밀수선장의 흔들림 한도(6°)와 견주는 값과 같다.</summary>
        public float MaxAbs { get { return any ? Math.Max(Math.Abs(minDeg), Math.Abs(maxDeg)) : 0f; } }
    }

    /// <summary>무게중심 자: 빔 아래에 놓인 자 위의 점 하나 (1단계 명세 3.5의 x_com).</summary>
    public static class ComRuler
    {
        public const float HalfLength = 0.36f;          // 빔 길이의 절반
        public const float TickStepM = 0.06f;           // 칸 하나의 폭마다 눈금

        /// <summary>점의 x (m). 자 밖으로는 나가지 않는다.</summary>
        public static float DotX(PreviewResult p)
        {
            float x = p.xCom;
            if (float.IsNaN(x)) return 0f;
            return x > HalfLength ? HalfLength : (x < -HalfLength ? -HalfLength : x);
        }

        public static int TickCount { get { return (int)(2f * HalfLength / TickStepM + 0.5f) + 1; } }
        public static float TickX(int i) { return -HalfLength + i * TickStepM; }
    }
}
