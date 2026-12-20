using System;

namespace RiggedScale.Core
{
    // 명세 4.1 공용 열거형
    public enum ItemCategory { General, Living, Chemical }      // 최대 내구도 3, 2, 2

    [Flags]
    public enum ItemTag
    {
        None = 0,
        IceHeat = 1,      // [얼음/열]
        Magnetic = 2,     // [자성]
        Living = 4,       // [생물]
        Hollow = 8,       // [속 파내기]
        Conceal = 16      // [은폐/천]
    }

    public enum PhysicsCurve { Constant, MassOverTime, ExtraForce, GridWalk, Cover }
    public enum JudgeMode { StampWindow, WholeCountdown }
    public enum CounterKind { None, HeatLamp, Stethoscope, WoodPlank, HolyFire, SealTopTwoTags }
    public enum MaintenanceEvent { BasicShop, FenceHalfPrice, Intel, ActSettlement }

    /// <summary>환경 기믹 (2단계 명세 2.5). 같은 방에서 토크만 달라진다.</summary>
    public enum EnvKind { None, Basement, Ship }

    /// <summary>
    /// 한 거래에만 걸리는 보정값 (2단계 명세 2.4). DealIntro에서 보스 기억과 환경으로 채우고,
    /// 3초 계산은 이 값만 읽는다. 기본값은 <see cref="None"/>으로 만든다 (배율 1, 소실 없음).
    /// </summary>
    [Serializable]
    public struct RoundMods
    {
        public float meltRateMul;           // 기본 1, 백열등 3, 성화 1.5
        public float magnetForceMul;        // 기본 1, 나무판 0.4
        public float boardMassKg;           // 나무판: 양쪽 접시에 0.40 kg씩. 없으면 0
        public int coverBurnStep;           // 성화 150, 없으면 -1
        public bool smokeDisabled;          // 성화
        public bool ghostRevealed;          // 성화
        public float probeMassKg;           // 청진기 0.10
        public int probeFromStep;           // 100
        public int probeToStep;             // 200
        public ItemTag sealedTags;          // 악마
        public int inspectTraceBonus;       // 검사 강화 +1. 종을 칠 때 저울 위 태그로 정한다
        public EnvKind env;
        public float envT0;                 // 지하실: 전차 시작 시각 (초)
        public float envPhase;              // 밀수선: DealIntro에서 정한 파도 위상 (rad)

        public static RoundMods None
        {
            get
            {
                RoundMods m = default(RoundMods);
                m.meltRateMul = 1f;
                m.magnetForceMul = 1f;
                m.coverBurnStep = -1;
                return m;
            }
        }

        /// <summary>손실 속도 배율만 다른 보정값. 1단계 호출부와 테스트가 쓴다.</summary>
        public static RoundMods Melt(float meltRateMul)
        {
            RoundMods m = None;
            m.meltRateMul = meltRateMul;
            return m;
        }

        /// <summary>청진기가 접시를 누르고 있는 스텝인가.</summary>
        public bool ProbeActive(int step)
        {
            return probeMassKg > 0f && step >= probeFromStep && step < probeToStep;
        }
    }

    /// <summary>접시 칸 (열, 행). x: 열 0~2 (A~C), y: 행 0~2.</summary>
    [Serializable]
    public struct Cell2
    {
        public int x;
        public int y;
        public Cell2(int x, int y) { this.x = x; this.y = y; }
        public override string ToString() { return "(" + x + "," + y + ")"; }
    }

    /// <summary>접시 칸 (열, 행, 층). z: 층 0~1.</summary>
    [Serializable]
    public struct Cell3
    {
        public int x;
        public int y;
        public int z;
        public Cell3(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
        public override string ToString() { return "(" + x + "," + y + "," + z + ")"; }
    }

    [Serializable]
    public struct Vec3f
    {
        public float x;
        public float y;
        public float z;
        public Vec3f(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }

    /// <summary>구간 선형 곡선. Unity의 AnimationCurve를 엔진 없이 대신한다.</summary>
    [Serializable]
    public sealed class Curve
    {
        public float[] times;
        public float[] values;

        public Curve(float[] times, float[] values)
        {
            if (times == null || values == null || times.Length != values.Length || times.Length == 0)
                throw new ArgumentException("곡선에는 같은 수의 시각과 값이 하나 이상 필요하다");
            this.times = times;
            this.values = values;
        }

        public static Curve Constant(float value) { return new Curve(new[] { 0f }, new[] { value }); }

        public static Curve Linear(float t0, float v0, float t1, float v1)
        {
            return new Curve(new[] { t0, t1 }, new[] { v0, v1 });
        }

        public float Evaluate(float t)
        {
            int n = times.Length;
            if (t <= times[0]) return values[0];
            if (t >= times[n - 1]) return values[n - 1];
            for (int i = 1; i < n; i++)
            {
                if (t <= times[i])
                {
                    float span = times[i] - times[i - 1];
                    if (span <= 0f) return values[i];
                    float k = (t - times[i - 1]) / span;
                    return values[i - 1] + (values[i] - values[i - 1]) * k;
                }
            }
            return values[n - 1];
        }
    }

    /// <summary>xorshift32. 라운드 시드와 폭주 결과에 쓴다 (명세 3.6).</summary>
    public struct XorShift32
    {
        public uint state;

        public XorShift32(uint seed) { state = seed != 0 ? seed : 0x9E3779B9u; }

        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>0 이상 1 미만.</summary>
        public float NextFloat() { return (NextUInt() >> 8) * (1f / 16777216f); }
    }

    public static class Money
    {
        /// <summary>금액 × 비율을 올림한다. 0.4f 같은 float 오차로 1G가 더 붙지 않게 먼저 반올림한다.</summary>
        public static int CeilMul(int amountG, float rate)
        {
            double v = Math.Round(amountG * (double)rate, 3);
            return (int)Math.Ceiling(v);
        }

        /// <summary>금액 × 퍼센트 ÷ 100을 정수로 올림한다.</summary>
        public static int CeilPercent(int amountG, int percent)
        {
            long v = (long)amountG * percent;
            return (int)((v + 99) / 100);
        }
    }
}
