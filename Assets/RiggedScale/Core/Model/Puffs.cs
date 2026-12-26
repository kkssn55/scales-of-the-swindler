using System;

namespace RiggedScale.Core
{
    /// <summary>흩어지는 것의 종류. 셰이더는 RsPuff 하나고, 여기 표의 값만 다르다.</summary>
    public enum PuffKind { PlaceDust, StampDust, LampDust, Smoke, Fog, Flame, Embers, Glitter, Sparks, Blast, Burn }

    /// <summary>한 종류의 모양: 메시와 셰이더에 넘기는 값 (RsPuff.shader의 설명 참고).</summary>
    public sealed class PuffLook
    {
        public string mesh;
        public Func<MeshData> build;
        public Vec4f color, shape, move;
        public float power = 1f;
        /// <summary>끝없이 피어오르는 것(연기, 불꽃)인가. 아니면 한 번 터지고 사라진다.</summary>
        public bool Loops { get { return shape.w > 0.5f; } }
        /// <summary>한 번 터지는 것이 다 사라지는 시간 (초).</summary>
        public float LifeSec { get { return shape.z * 1.4f; } }
    }

    public static class Puffs
    {
        static readonly PuffLook[] Table = Build();

        public static PuffLook Of(PuffKind kind) { return Table[(int)kind]; }

        static PuffLook[] Build()
        {
            var t = new PuffLook[Enum.GetValues(typeof(PuffKind)).Length];
            // 소품을 놓을 때 접시에서 밀려나는 먼지
            t[(int)PuffKind.PlaceDust] = new PuffLook
            {
                mesh = "puff ring 14", build = () => Ring(14, 0x51u, 1f),
                color = new Vec4f(0.62f, 0.50f, 0.38f, 0.30f), shape = new Vec4f(0.008f, 0.040f, 0.55f, 0f), move = new Vec4f(0.050f, 0.018f, 0f, 1f),
            };
            // 도장을 내리찍을 때 테이블보에서 솟는 먼지
            t[(int)PuffKind.StampDust] = new PuffLook
            {
                mesh = "puff ring 34", build = () => Ring(34, 0x52u, 1f),
                color = new Vec4f(0.66f, 0.52f, 0.42f, 0.42f), shape = new Vec4f(0.014f, 0.085f, 0.95f, 0f), move = new Vec4f(0.150f, 0.050f, 0f, 1f),
            };
            // 등이 켜질 때 갓에서 떨어지는 먼지
            t[(int)PuffKind.LampDust] = new PuffLook
            {
                mesh = "puff disc 26", build = () => Column(26, 0x53u, 0.6f, -0.6f),
                color = new Vec4f(0.80f, 0.64f, 0.46f, 0.34f), shape = new Vec4f(0.006f, 0.060f, 1.7f, 0f), move = new Vec4f(0.060f, -0.050f, 0.055f, 1f),
            };
            // 연막 향: 가린 칸 위에 낮게 깔려 천천히 오른다
            t[(int)PuffKind.Smoke] = new PuffLook
            {
                mesh = "puff slab 46", build = () => Slab(46, 0x54u),
                color = new Vec4f(0.64f, 0.60f, 0.68f, 0.52f), shape = new Vec4f(0.034f, 0.092f, 3.6f, 1f), move = new Vec4f(0.012f, 0.060f, 0f, 1f),
            };
            // 드라이아이스와 냉각 스프레이: 접시 바닥으로 흘러내린다
            t[(int)PuffKind.Fog] = new PuffLook
            {
                mesh = "puff ring 14", build = () => Ring(14, 0x51u, 1f),
                color = new Vec4f(0.80f, 0.88f, 0.96f, 0.34f), shape = new Vec4f(0.012f, 0.052f, 2.4f, 1f), move = new Vec4f(0.042f, -0.010f, 0f, 1f),
            };
            t[(int)PuffKind.Flame] = new PuffLook
            {
                mesh = "puff disc 26", build = () => Column(26, 0x53u, 0.6f, -0.6f),
                color = new Vec4f(1.00f, 0.30f, 0.045f, 0.80f), shape = new Vec4f(0.058f, 0.014f, 0.62f, 1f), move = new Vec4f(0.004f, 0.120f, 0f, 0f), power = 2.6f,
            };
            t[(int)PuffKind.Embers] = new PuffLook
            {
                mesh = "puff spark 16", build = () => Burst(16, 0x55u, 0.9f),
                color = new Vec4f(1.00f, 0.42f, 0.10f, 1f), shape = new Vec4f(0.0034f, 0.0012f, 1.5f, 1f), move = new Vec4f(0.050f, 0.200f, 0f, 0f), power = 6f,
            };
            // 금화가 부딪힐 때 튀는 반짝임
            t[(int)PuffKind.Glitter] = new PuffLook
            {
                mesh = "puff spark 30", build = () => Burst(30, 0x56u, 0.5f),
                color = new Vec4f(1.00f, 0.74f, 0.26f, 1f), shape = new Vec4f(0.0052f, 0.0010f, 0.70f, 0f), move = new Vec4f(0.150f, 0.030f, 0.45f, 0f), power = 7f,
            };
            // 금속이 부딪히는 불티
            t[(int)PuffKind.Sparks] = new PuffLook
            {
                mesh = "puff spark 30", build = () => Burst(30, 0x56u, 0.5f),
                color = new Vec4f(1.00f, 0.52f, 0.16f, 1f), shape = new Vec4f(0.0046f, 0.0008f, 0.42f, 0f), move = new Vec4f(0.220f, 0.020f, 1.60f, 0f), power = 9f,
            };
            t[(int)PuffKind.Blast] = new PuffLook
            {
                mesh = "puff spark 90", build = () => Burst(90, 0x57u, 0.2f),
                color = new Vec4f(1.00f, 0.40f, 0.10f, 0.9f), shape = new Vec4f(0.120f, 0.340f, 1.1f, 0f), move = new Vec4f(0.750f, 0.160f, 0f, 0.25f), power = 3.2f,
            };
            // 천이 타는 자리
            t[(int)PuffKind.Burn] = new PuffLook
            {
                mesh = "puff slab 46", build = () => Slab(46, 0x54u),
                color = new Vec4f(1.00f, 0.32f, 0.06f, 0.85f), shape = new Vec4f(0.052f, 0.010f, 0.60f, 0f), move = new Vec4f(0.010f, 0.110f, 0f, 0f), power = 2.8f,
            };
            return t;
        }

        /// <summary>둘레에서 바깥쪽으로 밀려나는 것. 반지름 1짜리라 물건의 크기가 곧 둘레의 크기다.</summary>
        static MeshData Ring(int count, uint seed, float flat)
        {
            var m = new MeshData();
            var g = Rng(seed);
            for (int i = 0; i < count; i++)
            {
                float a = (i + g.NextFloat() * 0.8f) * V3.Tau / count, r = 0.85f + 0.25f * g.NextFloat();
                Vec3f dir = V3.Of(V3.Cos(a), 0.18f * g.NextFloat() / flat, V3.Sin(a));
                Card(m, V3.Of(V3.Cos(a) * r, 0f, V3.Sin(a) * r), dir, ref g);
            }
            return m;
        }

        /// <summary>반지름 1짜리 원판에서 위아래로 흩어지는 것.</summary>
        static MeshData Column(int count, uint seed, float side, float up)
        {
            var m = new MeshData();
            var g = Rng(seed);
            for (int i = 0; i < count; i++)
            {
                float a = g.NextFloat() * V3.Tau, r = (float)Math.Sqrt(g.NextFloat());
                Card(m, V3.Of(V3.Cos(a) * r, 0.2f * g.NextFloat(), V3.Sin(a) * r), V3.Of(V3.Cos(a) * side, up * g.NextFloat(), V3.Sin(a) * side), ref g);
            }
            return m;
        }

        /// <summary>한 변이 1인 넓은 판에서 고르게 피어오르는 것.</summary>
        static MeshData Slab(int count, uint seed)
        {
            var m = new MeshData();
            var g = Rng(seed);
            int side = (int)Math.Ceiling(Math.Sqrt(count));
            for (int i = 0; i < count; i++)
            {
                float x = ((i % side) + g.NextFloat()) / side - 0.5f, z = ((i / side) + g.NextFloat()) / side - 0.5f, a = g.NextFloat() * V3.Tau;
                Card(m, V3.Of(x, 0f, z), V3.Of(V3.Cos(a), 0.2f, V3.Sin(a)), ref g);
            }
            return m;
        }

        /// <summary>한 점에서 위쪽 반구로 튀는 것. low가 작을수록 옆으로 넓게 퍼진다.</summary>
        static MeshData Burst(int count, uint seed, float low)
        {
            var m = new MeshData();
            var g = Rng(seed);
            for (int i = 0; i < count; i++)
            {
                float a = g.NextFloat() * V3.Tau, y = V3.Mix(low * 0.5f, 1f, g.NextFloat()), s = (float)Math.Sqrt(Math.Max(0f, 1f - y * y));
                Vec3f dir = V3.Of(V3.Cos(a) * s, y, V3.Sin(a) * s);
                Card(m, V3.Mul(dir, 0.15f * g.NextFloat()), dir, ref g);
            }
            return m;
        }

        static XorShift32 Rng(uint seed)
        {
            var g = new XorShift32(seed * 2654435761u);
            g.NextUInt();
            return g;
        }

        /// <summary>사각형 한 장: 네 꼭짓점이 모두 태어나는 자리에 있고, 셰이더가 uv를 보고 벌린다. 제비뽑기 네 개는 재질 칸에 싣는다.</summary>
        static void Card(MeshData m, Vec3f at, Vec3f dir, ref XorShift32 g)
        {
            var pick = new Paint { r = 1f, g = 1f, b = 1f, tint = 1f, metal = g.NextFloat(), rough = g.NextFloat(), glow = g.NextFloat(), cavity = g.NextFloat() };
            Vec3f n = V3.Norm(dir);
            int a = m.Add(at, n, new Vec2f(0f, 0f), pick), b = m.Add(at, n, new Vec2f(0f, 1f), pick);
            int c = m.Add(at, n, new Vec2f(1f, 1f), pick), d = m.Add(at, n, new Vec2f(1f, 0f), pick);
            m.Tri(a, b, c);
            m.Tri(a, c, d);
        }
    }
}
