using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 성사하면 플레이어의 접시에 쏟아지는 금화와 루비. 지급한 돈이 많을수록 많이, 등급이 높을수록 루비가 많이 섞인다.
    /// 떨어지는 길과 쌓이는 자리는 시드로 정해지는 순수 계산이라 어느 시각이든 바로 그릴 수 있다 (리플레이, 스크린샷).
    /// 접시에 담기는 것은 접시 좌표, 흘러넘친 것은 무대 좌표다. 규칙에는 영향이 없다.
    /// </summary>
    public sealed class Cascade
    {
        public const int MaxCoins = 72, MaxGems = 14;
        public const float FirstSec = 0.42f;        // 판정 화면에서 첫 금화가 떨어지기 시작하는 때
        public const float FallSec = 0.30f;
        public const float FallHeight = 0.50f;
        /// <summary>금화의 배율. 테이블에 놓인 소품보다 커야 접시에 수북이 쌓인다.</summary>
        public const float CoinScale = 1.32f;
        const float CoinR = 0.015f * CoinScale, CoinH = 0.0028f * CoinScale, HeapR = 0.100f;

        public struct Piece
        {
            public bool gem, spilled;
            public float at;            // 떨어지기 시작하는 때
            public float size;          // 루비의 크기 (m), 금화의 배율
            public Vec3f from, hit, rest;
            public float yaw, tiltX, spin;
            public Vec3f axis;
        }

        public readonly Piece[] pieces = new Piece[MaxCoins + MaxGems];
        public int Count { get; private set; }
        public int Coins { get; private set; }
        /// <summary>마지막 조각이 내려앉는 때.</summary>
        public float EndSec { get; private set; }
        uint plannedSeed;
        int plannedG = -1, plannedGems = -1;

        public static int CoinsFor(int payoutG) { return payoutG <= 0 ? 0 : Math.Min(MaxCoins, 28 + payoutG / 16); }

        /// <summary>쏟아지는 데 걸리는 시간: 많을수록 길지만 1초를 넘지 않는다.</summary>
        public static float PourSec(int coins) { return 0.45f + 0.55f * Math.Min(1f, coins / (float)MaxCoins); }

        /// <summary>이 판의 폭포를 계획한다. 같은 값으로 다시 부르면 아무 일도 하지 않는다. gems는 섞을 루비 수.</summary>
        public void Plan(uint seed, int payoutG, int gems)
        {
            gems = Math.Max(0, Math.Min(MaxGems, gems));
            if (plannedSeed == seed && plannedG == payoutG && plannedGems == gems) return;
            plannedSeed = seed;
            plannedG = payoutG;
            plannedGems = gems;
            Coins = CoinsFor(payoutG);
            Count = Coins == 0 ? 0 : Coins + gems;
            EndSec = 0f;
            var rng = new XorShift32(unchecked(seed * 0x9E3779B1u + 0xC01Du));
            rng.NextUInt();
            float pour = PourSec(Coins);
            for (int i = 0; i < Count; i++)
            {
                // 루비는 금화 사이에 고르게 섞는다
                bool gem = gems > 0 && (i + 1) * gems / Count > i * gems / Count;
                var p = new Piece { gem = gem, size = gem ? 0.0165f + 0.0095f * rng.NextFloat() : CoinScale };
                p.at = FirstSec + pour * (i + 0.6f * rng.NextFloat()) / Count;
                float a = rng.NextFloat() * V3.Tau, u = rng.NextFloat();
                p.spilled = i > Count / 4 && rng.NextFloat() < 0.15f;
                float r = HeapR * (float)Math.Sqrt(u) * (1f - 0.38f * i / Count);
                Vec3f at = V3.Of(V3.Cos(a) * r, 0f, V3.Sin(a) * r);
                float top = Support(i, at, gem ? p.size : CoinR);
                at.y = top + (gem ? p.size * 0.42f : CoinH * 0.5f);
                p.hit = p.rest = at;
                float mound = r / HeapR;
                p.yaw = rng.NextFloat() * 360f;
                p.tiltX = gem ? 35f + 70f * rng.NextFloat() : (rng.NextFloat() - 0.5f) * (10f + 34f * V3.Clamp01(top * 60f) * (0.4f + 0.6f * mound));
                p.spin = (0.6f + rng.NextFloat()) * 720f;
                p.axis = V3.Norm(V3.Of(rng.NextFloat() - 0.5f, 0.15f * rng.NextFloat(), rng.NextFloat() - 0.5f + 1e-3f));
                p.from = V3.Of(at.x * 0.45f + (rng.NextFloat() - 0.5f) * 0.03f, FallHeight, at.z * 0.45f + (rng.NextFloat() - 0.5f) * 0.03f);
                if (p.spilled)
                {
                    // 접시의 테를 맞고 테이블로 흘러내린다. 보이는 앞과 바깥쪽으로만
                    float out_ = -2.5f + 3.1f * rng.NextFloat(), far = 0.175f + 0.085f * rng.NextFloat();
                    p.hit = V3.Of(V3.Cos(out_) * 0.138f, 0.020f, V3.Sin(out_) * 0.138f);
                    float x = ScaleGeometry.PanCenterX + V3.Cos(out_) * far, z = V3.Sin(out_) * far;
                    p.rest = V3.Of(x, StageGeometry.TableY + RoomParts.ClothHeight(x, z) + (gem ? p.size * 0.42f : CoinH * 0.8f), z);
                    p.tiltX = gem ? p.tiltX : 4f * (rng.NextFloat() - 0.5f);
                }
                pieces[i] = p;
                EndSec = Math.Max(EndSec, p.at + FallSec + (p.spilled ? SpillSec : 0f));
            }
        }

        const float SpillSec = 0.24f, BounceSec = 0.11f;

        /// <summary>그 자리에 이미 쌓인 것의 높이.</summary>
        float Support(int count, Vec3f at, float radius)
        {
            float top = 0f;
            for (int k = 0; k < count; k++)
            {
                if (pieces[k].spilled) continue;
                Vec3f o = pieces[k].rest;
                float reach = (pieces[k].gem ? pieces[k].size * 0.6f : CoinR) + radius * 0.75f;
                float dx = o.x - at.x, dz = o.z - at.z, d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d >= reach) continue;
                float high = o.y + (pieces[k].gem ? pieces[k].size * 0.30f : CoinH * 0.5f);
                top = Math.Max(top, high - 0.0022f * d / reach);
            }
            return top;
        }

        /// <summary>
        /// 조각 i의 지금 자세. 아직 안 떨어졌으면 false. inPan이면 접시 좌표(접시 바닥의 가운데가 원점), 아니면 무대 좌표다.
        /// panFloor는 지금 접시 바닥의 자리다 (흘러넘친 조각이 접시에서 테이블로 건너갈 때 쓴다).
        /// </summary>
        public bool At(int i, float t, Vec3f panFloor, out Xform pose, out bool inPan)
        {
            Piece p = pieces[i];
            inPan = !p.spilled;
            pose = Xform.Identity;
            float age = t - p.at;
            if (age < 0f) return false;
            Vec3f pos;
            float turn = 0f;
            if (age < FallSec)
            {
                float k = age / FallSec;
                pos = V3.Lerp(p.from, p.hit, k);
                pos.y = p.from.y + (p.hit.y - p.from.y) * k * k;
                turn = p.spin * (1f - k);
                if (p.spilled) pos = V3.Add(pos, panFloor);
            }
            else if (p.spilled)
            {
                float k = V3.Clamp01((age - FallSec) / SpillSec);
                Vec3f from = V3.Add(p.hit, panFloor);
                pos = V3.Lerp(from, p.rest, k);
                pos.y = from.y + (p.rest.y - from.y) * k * k + 0.045f * 4f * k * (1f - k);
                turn = p.spin * 0.8f * (1f - k);
            }
            else
            {
                pos = p.rest;
                float k = (age - FallSec) / BounceSec;
                if (k < 1f) { pos.y += 0.013f * 4f * k * (1f - k); turn = 46f * V3.Sin(k * V3.Tau * 0.5f); }
            }
            pose = Xform.Move(pos) * (turn != 0f ? Around(p.axis, turn) : Xform.Identity) * Xform.RotY(p.yaw) * Xform.RotX(p.tiltX) * Xform.Scale(p.size);
            return true;
        }

        /// <summary>axis를 축으로 deg만큼 돈다 (Unity의 AngleAxis와 같은 방향).</summary>
        static Xform Around(Vec3f a, float deg)
        {
            float c = V3.Cos(deg * V3.Deg), s = V3.Sin(deg * V3.Deg), k = 1f - c;
            return new Xform
            {
                x = V3.Of(c + a.x * a.x * k, a.y * a.x * k + a.z * s, a.z * a.x * k - a.y * s),
                y = V3.Of(a.x * a.y * k - a.z * s, c + a.y * a.y * k, a.z * a.y * k + a.x * s),
                z = V3.Of(a.x * a.z * k + a.y * s, a.y * a.z * k - a.x * s, c + a.z * a.z * k),
            };
        }

        /// <summary>t까지 내려앉은 조각의 비율 (0~1). 화면의 돈이 이만큼 올라간다.</summary>
        public float Landed(float t)
        {
            if (Count == 0) return 1f;
            int n = 0;
            for (int i = 0; i < Count; i++) if (t >= pieces[i].at + FallSec) n++;
            return n / (float)Count;
        }

        /// <summary>from 뒤, to까지 내려앉은 조각 수 (소리를 낼 때).</summary>
        public int LandedBetween(float from, float to, out bool gem)
        {
            int n = 0;
            gem = false;
            for (int i = 0; i < Count; i++)
            {
                float at = pieces[i].at + FallSec;
                if (at <= from || at > to) continue;
                n++;
                if (pieces[i].gem) gem = true;
            }
            return n;
        }

        public const float HeavyDeg = -9f;

        /// <summary>금화가 쌓이면서 플레이어의 접시가 내려간다: 붕괴로 넘어간 각도에서 이 각도까지. 금화가 떨어질 때마다 조금씩 출렁인다.</summary>
        public float BeamDeg(float collapsedDeg, float t)
        {
            if (Count == 0 || t < FirstSec) return collapsedDeg;
            float k = V3.Step(FirstSec + FallSec * 0.6f, Math.Max(FirstSec + FallSec, EndSec), t);
            float sway = 0.9f * V3.Sin((t - FirstSec) * 21f) * V3.Step(FirstSec, FirstSec + 0.25f, t) * (float)Math.Exp(-2.4f * Math.Max(0f, t - EndSec + 0.35f));
            return V3.Mix(collapsedDeg, HeavyDeg, k) + sway * k;
        }
    }
}
