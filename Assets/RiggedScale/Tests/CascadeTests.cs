using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>쏟아지는 금화: 돈만큼, 접시와 테이블 위에만, 하나도 빠짐없이 떨어진다.</summary>
    public class CascadeTests
    {
        static readonly int[] Payouts = { 60, 220, 330, 440, 550, 900, 2000, 5000 };
        const float CoinR = 0.015f * Cascade.CoinScale;

        static Cascade New(uint seed, int payoutG, int gems)
        {
            var c = new Cascade();
            c.Plan(seed, payoutG, gems);
            return c;
        }

        [Test]
        public void EveryPiece_LandsInThePanOrOnTheTable()
        {
            int inPan = 0, spilled = 0;
            for (uint seed = 1; seed <= 40; seed++)
                foreach (int payout in Payouts)
                {
                    Cascade c = New(seed * 977u, payout, (int)(seed % 15u));
                    for (int i = 0; i < c.Count; i++)
                    {
                        Cascade.Piece p = c.pieces[i];
                        string who = "시드 " + seed + ", " + payout + "G, 조각 " + i;
                        if (p.spilled)
                        {
                            float cloth = StageGeometry.TableY + RoomParts.ClothHeight(p.rest.x, p.rest.z);
                            Assert.GreaterOrEqual(p.rest.y, cloth, who + ": 테이블을 뚫는다");
                            Assert.Less(p.rest.y, cloth + 0.015f, who + ": 테이블에서 떠 있다");
                            Assert.IsTrue(Math.Abs(p.rest.x) < RoomParts.ClothHalfX && p.rest.z > RoomParts.ClothFrontZ && p.rest.z < RoomParts.ClothBackZ, who + ": 테이블보 밖이다");
                            spilled++;
                            continue;
                        }
                        float r = (float)Math.Sqrt(p.rest.x * p.rest.x + p.rest.z * p.rest.z) + (p.gem ? p.size * 0.5f : CoinR);
                        Assert.LessOrEqual(r, StageGeometry.PanRimR, who + ": 접시의 테를 넘는다");
                        Assert.GreaterOrEqual(p.rest.y, 0f, who + ": 접시 바닥을 뚫는다");
                        Assert.Less(p.rest.y, 0.12f, who + ": 더미 위에 떠 있다");
                        inPan++;
                    }
                }
            Assert.Greater(inPan, spilled * 4, "거의 다 접시에 담긴다");
            Assert.Greater(spilled, 100, "조금은 흘러넘친다");
        }

        [Test]
        public void SpilledCoins_LieOutsideTheStandAndThePan()
        {
            for (uint seed = 1; seed <= 200; seed++)
            {
                Cascade c = New(seed, 2000, 6);
                for (int i = 0; i < c.Count; i++)
                {
                    Cascade.Piece p = c.pieces[i];
                    if (!p.spilled) continue;
                    Assert.Greater(Math.Sqrt(p.rest.x * p.rest.x + p.rest.z * p.rest.z), 0.121f, "시드 " + seed + ", 조각 " + i + ": 받침 속에 들어가 있다");
                    float dx = p.rest.x - ScaleGeometry.PanCenterX;
                    Assert.Greater(Math.Sqrt(dx * dx + p.rest.z * p.rest.z), StageGeometry.PanRimR, "시드 " + seed + ", 조각 " + i + ": 접시 밑에 숨는다");
                }
            }
        }

        [Test]
        public void Pieces_FallWithoutJumps_AndNeverUnderTheTable()
        {
            const float dt = 1f / 60f;
            Cascade c = New(20261220u, 900, Cascade.MaxGems);
            foreach (float deg in new[] { 0f, Cascade.HeavyDeg })
            {
                Vec3f floor = StagePlan.PanFloor(1, deg);
                Xform pan = StagePose.Pan(1, deg) * Xform.Move(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f);
                for (int i = 0; i < c.Count; i++)
                {
                    bool was = false;
                    Vec3f last = V3.Zero;
                    for (float t = 0f; t < c.EndSec + 0.3f; t += dt)
                    {
                        Xform at;
                        bool inPan, on = c.At(i, t, floor, out at, out inPan);
                        Assert.IsTrue(on || !was, "떨어지던 조각이 사라진다");
                        if (!on) continue;
                        Vec3f p = inPan ? pan.Point(at.t) : at.t;
                        Assert.Greater(p.y, StageGeometry.TableY, "조각 " + i + ", " + t + "초: 테이블 밑으로 간다");
                        if (was) Assert.Less(V3.Dist(p, last), 0.075f, "조각 " + i + ", " + t + "초: 순간 이동한다");
                        was = true;
                        last = p;
                    }
                    Assert.IsTrue(was, "조각 " + i + ": 한 번도 보이지 않는다");
                }
            }
        }

        [Test]
        public void Landed_RisesFromZeroToOne_AndEachPieceSoundsOnce()
        {
            foreach (int payout in Payouts)
                foreach (float dt in new[] { 1f / 60f, 1f / 30f, 0.11f })
                {
                    Cascade c = New(77u, payout, 8);
                    int heard = 0;
                    float last = 0f, from = 0f;
                    bool gem = false;
                    Assert.AreEqual(0f, c.Landed(0f));
                    for (float t = dt; from <= c.EndSec; t += dt)
                    {
                        float now = c.Landed(t);
                        Assert.GreaterOrEqual(now, last, "화면의 돈이 줄어든다");
                        bool ruby;
                        heard += c.LandedBetween(from, t, out ruby);
                        gem |= ruby;
                        Assert.AreEqual(now, heard / (float)c.Count, 1e-4f, "들린 만큼 돈이 오른다");
                        last = now;
                        from = t;
                    }
                    Assert.AreEqual(1f, last, payout + "G: 끝까지 다 내려앉는다");
                    Assert.AreEqual(c.Count, heard, payout + "G: 조각마다 한 번씩 소리가 난다");
                    Assert.IsTrue(gem, "루비가 떨어지는 소리도 난다");
                }
        }

        [Test]
        public void MoreMoney_MakesMoreCoins_AndTheRequestedGems()
        {
            int last = 0;
            for (int payout = 0; payout <= 3000; payout += 20)
            {
                Cascade c = New(5u, payout, 6);
                Assert.GreaterOrEqual(c.Coins, last);
                Assert.LessOrEqual(c.Coins, Cascade.MaxCoins);
                last = c.Coins;
            }
            Assert.AreEqual(Cascade.MaxCoins, last);
            Assert.Greater(Cascade.CoinsFor(550), Cascade.CoinsFor(220) + 10, "막의 첫 거래와 마지막 거래의 더미가 다르게 보인다");
            Assert.AreEqual(0, New(5u, 0, 6).Count, "돈이 없으면 아무것도 쏟아지지 않는다");
            foreach (int payout in Payouts)
                for (int gems = -1; gems <= Cascade.MaxGems + 2; gems++)
                {
                    Cascade c = New(9u, payout, gems);
                    int n = 0;
                    for (int i = 0; i < c.Count; i++) if (c.pieces[i].gem) n++;
                    Assert.AreEqual(Math.Max(0, Math.Min(Cascade.MaxGems, gems)), n, payout + "G, 루비 " + gems);
                    Assert.AreEqual(c.Coins + n, c.Count);
                }
        }

        [Test]
        public void SameSeed_GivesTheSamePour_AndAnotherSeedDoesNot()
        {
            Cascade a = New(31u, 440, 8), b = New(1u, 5000, 14), other = New(32u, 440, 8);
            b.Plan(31u, 440, 8);            // 더 큰 더미를 그렸던 것을 다시 써도 같다
            Assert.AreEqual(a.Count, b.Count);
            Assert.AreEqual(a.EndSec, b.EndSec);
            float apart = 0f;
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a.pieces[i], b.pieces[i], "조각 " + i);
                apart += V3.Dist(a.pieces[i].rest, other.pieces[i].rest);
            }
            Assert.Greater(apart / a.Count, 0.02f, "시드가 다르면 다르게 쌓인다");
        }

        [Test]
        public void ThePan_SinksUnderTheGold_InsideTheHinge()
        {
            Cascade c = New(3u, 900, 4);
            for (float collapsed = -15f; collapsed <= 15f; collapsed += 5f)
            {
                float last = c.BeamDeg(collapsed, 0f);
                Assert.AreEqual(collapsed, last, "금화가 떨어지기 전에는 그대로다");
                for (float t = 0f; t < c.EndSec + 3f; t += 1f / 60f)
                {
                    float now = c.BeamDeg(collapsed, t);
                    Assert.LessOrEqual(Math.Abs(now), ScaleGeometry.HingeLimitDeg + 1e-3f, "경첩을 넘는다");
                    Assert.Less(Math.Abs(now - last), 1.5f, collapsed + "°, " + t + "초: 빔이 튄다");
                    last = now;
                }
                Assert.AreEqual(Cascade.HeavyDeg, last, 0.05f, "금화의 무게로 내려가 멎는다");
            }
        }

        [Test]
        public void ThePour_EndsBeforeTheResultCloses()
        {
            RunRules rules = PrototypeContent.Rules();
            foreach (int payout in Payouts)
                Assert.Less(New(11u, payout, Cascade.MaxGems).EndSec, rules.collapseShowSec + rules.resultAutoSec - 0.3f, payout + "G: 다 떨어지기 전에 결과 화면이 닫힌다");
        }
    }

    /// <summary>흩어지는 것: 붕괴의 파편(ReplayCut.DebrisAt)과 먼지, 연기(Puffs).</summary>
    public class ScatterTests
    {
        [Test]
        public void Debris_BouncesOnTheTable_AndLiesDown()
        {
            const float half = 0.018f, floor = -0.455f + half;
            var from = V3.Of(0.30f, -0.25f, 0f);
            int stayed = 0;
            for (uint seed = 1; seed <= 20; seed++)
                for (int index = 0; index < 12; index++)
                {
                    var clip = new ReplayClip { launchSeed = seed };
                    float turns;
                    Vec3f last = ReplayCut.DebrisAt(clip, index, from, half, 0f, out turns);
                    Assert.Less(V3.Dist(from, last), 1e-4f, "제자리에서 튀어 나간다");
                    Assert.AreEqual(0f, turns, 1e-5f);
                    for (float t = 1f / 120f; t < 3f; t += 1f / 120f)
                    {
                        Vec3f p = ReplayCut.DebrisAt(clip, index, from, half, t, out turns);
                        string who = "시드 " + seed + ", 파편 " + index + ", " + t.ToString("0.00") + "초";
                        Assert.IsFalse(float.IsNaN(p.x + p.y + p.z + turns) || float.IsInfinity(p.x + p.y + p.z + turns), who + ": 셀 수 없는 값");
                        bool table = Math.Abs(p.x) < RoomParts.TableHalfX && p.z > RoomParts.TableFrontZ && p.z < RoomParts.TableBackZ;
                        if (table) Assert.GreaterOrEqual(p.y, floor - 1e-4f, who + ": 테이블을 뚫는다");
                        Assert.Less(V3.Dist(p, last), 0.06f, who + ": 순간 이동한다");
                        last = p;
                    }
                    if (Math.Abs(last.y - floor) > 1e-3f) continue;
                    stayed++;
                    Assert.AreEqual((float)Math.Round(turns), turns, 1e-3f, "제 모습으로 눕는다");
                }
            Assert.Greater(stayed, 200, "거의 다 테이블에 남는다");
        }

        [Test]
        public void Debris_ThatMissesTheTable_KeepsFalling()
        {
            var clip = new ReplayClip { launchSeed = 4u };
            float turns;
            var from = V3.Of(RoomParts.TableHalfX + 0.1f, -0.1f, 0f);
            float last = 9f;
            for (float t = 0.3f; t < 2f; t += 0.05f)
            {
                float y = ReplayCut.DebrisAt(clip, 0, from, 0.018f, t, out turns).y;
                Assert.Less(y, last);
                last = y;
            }
            Assert.IsTrue(CollapsePlan.ShouldRecycle(last), "결국 치워진다");
        }

        [Test]
        public void EveryPuff_HasAMesh_AColour_AndAnEnd()
        {
            foreach (PuffKind kind in Enum.GetValues(typeof(PuffKind)))
            {
                PuffLook look = Puffs.Of(kind);
                Assert.IsNotNull(look, kind + ": 표에 없다");
                Assert.IsFalse(string.IsNullOrEmpty(look.mesh), kind + ": 메시 이름이 없다");
                MeshData m = look.build();
                Assert.Greater(m.pos.Count, 0, kind.ToString());
                Assert.AreEqual(0, m.tri.Count % 3);
                Assert.IsTrue(look.color.x >= 0f && look.color.y >= 0f && look.color.z >= 0f && look.color.w > 0f && look.power > 0f, kind + ": 색");
                Assert.IsTrue(look.shape.x > 0f && look.shape.y > 0f, kind + ": 크기");
                Assert.That(look.LifeSec, Is.InRange(0.1f, 8f), kind + ": 사라지는 시간");
            }
            foreach (PuffKind kind in new[] { PuffKind.Smoke, PuffKind.Fog, PuffKind.Flame, PuffKind.Embers }) Assert.IsTrue(Puffs.Of(kind).Loops, kind + "은(는) 계속 피어오른다");
            foreach (PuffKind kind in new[] { PuffKind.PlaceDust, PuffKind.StampDust, PuffKind.Sparks, PuffKind.Blast }) Assert.IsFalse(Puffs.Of(kind).Loops, kind + "은(는) 한 번 터지고 사라진다");
        }
    }
}
