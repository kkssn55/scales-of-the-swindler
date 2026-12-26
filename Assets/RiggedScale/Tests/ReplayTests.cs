using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>리플레이 내보내기 (2단계 명세 4.1): 15초 컷의 시간표, 한 거래의 기록, 소리 한 줄.</summary>
    public class ReplayTests
    {
        const string FakeGold = PrototypeContent.FakeGold, Ice = PrototypeContent.Ice,
            Lead = PrototypeContent.Lead, Cloth = PrototypeContent.Cloth;

        static RunController AtPlacement()
        {
            var rc = new RunController(PrototypeContent.Items(), PrototypeContent.Moneylender(), PrototypeContent.Rules(), 7, null);
            rc.StartRun();
            rc.Tick(3f);
            Assert.AreEqual(DealState.Placement, rc.State);
            return rc;
        }

        static ItemInstance First(RunController rc, string id, int skip = 0)
        {
            foreach (ItemInstance it in rc.bag.items)
            {
                if (it.data.id != id || rc.layout.IsPlaced(it.uid)) continue;
                if (skip-- == 0) return it;
            }
            Assert.Fail("가방에 없다: " + id);
            return null;
        }

        static ItemInstance Place(RunController rc, string id, string cell, bool rotated = false)
        {
            int col, row;
            Bench.Cell(cell, out col, out row);
            string reason;
            ItemInstance it = First(rc, id);
            Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, 1, out reason), cell + ": " + reason);
            return it;
        }

        /// <summary>R1의 기준 해를 1초에 하나씩 놓는다 (5초).</summary>
        static void PlaceR1Slowly(RunController rc)
        {
            rc.Tick(1f); Place(rc, Cloth, "A1");
            rc.Tick(1f); Place(rc, FakeGold, "C1");
            rc.Tick(1f); Place(rc, FakeGold, "B3", rotated: true);
            rc.Tick(1f); Place(rc, Lead, "A1");
            rc.Tick(1f); Place(rc, Lead, "B1");
        }

        static void Ring(RunController rc)
        {
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
        }

        static void TickUntil(RunController rc, Func<bool> done)
        {
            float t = 0f;
            while (!done())
            {
                rc.Tick(0.01f);
                t += 0.01f;
                Assert.Less(t, 60f, "상태가 넘어가지 않는다: " + rc.State);
            }
        }

        static ReplayClip PlayR1(out RunController rc)
        {
            rc = AtPlacement();
            PlaceR1Slowly(rc);
            Ring(rc);
            RunController run = rc;
            TickUntil(rc, () => run.State == DealState.CollapseJudge && run.Result.committed);
            return rc.LastReplay;
        }

        // ───────────── 시간표 ─────────────

        [Test]
        public void Cut_Is15Seconds_InSixParts()
        {
            Assert.AreEqual(450, ReplayCut.FrameCount);
            Assert.AreEqual(ReplayCut.TotalSec, ReplayCut.FrameCount / (float)ReplayCut.Fps);
            Assert.AreEqual(ReplayPart.Placement, ReplayCut.PartAt(0f));
            Assert.AreEqual(ReplayPart.Placement, ReplayCut.PartAt(2.99f));
            Assert.AreEqual(ReplayPart.Countdown, ReplayCut.PartAt(3f));
            Assert.AreEqual(ReplayPart.Countdown, ReplayCut.PartAt(5.99f));
            Assert.AreEqual(ReplayPart.Stamp, ReplayCut.PartAt(6f));
            Assert.AreEqual(ReplayPart.Collapse, ReplayCut.PartAt(6.5f));
            Assert.AreEqual(ReplayPart.Money, ReplayCut.PartAt(9f));
            Assert.AreEqual(ReplayPart.Logo, ReplayCut.PartAt(12f));
            Assert.AreEqual(ReplayPart.Logo, ReplayCut.PartAt(14.99f));
            Assert.AreEqual(ReplayPart.Done, ReplayCut.PartAt(15f));
            Assert.AreEqual(0.5f, ReplayCut.PartTime(3.5f), 1e-5f);
            Assert.AreEqual(1f, ReplayCut.PartTime(10f), 1e-5f);
            Assert.AreEqual(0f, ReplayCut.FrameTime(0));
            Assert.AreEqual(14.9667f, ReplayCut.FrameTime(449), 1e-3f);
            // 붕괴 구간 2.5초를 0.3배속으로: 0.75초 분량
            Assert.AreEqual(0f, ReplayCut.CollapseTime(6.5f));
            Assert.AreEqual(0.75f, ReplayCut.CollapseTime(9f), 1e-5f);
            Assert.AreEqual(0.75f, ReplayCut.CollapseTime(13f), 1e-5f, "붕괴 구간 뒤로는 더 흐르지 않는다");
            Assert.AreEqual(0f, ReplayCut.LogoAlpha(12f));
            Assert.AreEqual(1f, ReplayCut.LogoAlpha(12.5f), 1e-5f);
        }

        // ───────────── 기록 ─────────────

        [Test]
        public void Clip_IsReady_OnlyAfterTheDealIsCommitted()
        {
            RunController rc = AtPlacement();
            Assert.IsFalse(rc.LastReplay.ready, "아직 3초가 진행된 거래가 없다");
            PlaceR1Slowly(rc);
            Ring(rc);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.IsFalse(rc.Result.committed);
            Assert.IsFalse(rc.LastReplay.ready, "판정 중에는 아직 돈이 정해지지 않았다");
            Assert.AreEqual(300, rc.LastReplay.steps);
            TickUntil(rc, () => rc.Result.committed);
            Assert.IsTrue(rc.LastReplay.ready);
        }

        [Test]
        public void Clip_HoldsThePlacement_TheThreeSeconds_AndTheMoney()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Assert.IsTrue(c.ready);
            Assert.AreEqual(1, c.dealNumber);
            Assert.AreEqual(rc.boss.displayName, c.bossName);
            Assert.AreEqual(DealOutcome.Success, c.outcome);
            Assert.IsTrue(c.stamped);
            Assert.AreEqual(300, c.steps);
            Assert.AreEqual(300, c.countdownSteps);
            Assert.AreEqual(250, c.stampStartStep);
            Assert.AreEqual(5f, c.placementSec, 0.02f, "배치에 5초를 썼다");

            // 종을 친 순간의 소품 다섯: 금괴 둘은 보스가 가져가니 남고, 천과 납 둘은 떨어진다
            Assert.AreEqual(5, c.items.Count);
            int stay = 0, fall = 0;
            float last = -1f;
            foreach (ReplayItem item in c.items)
            {
                if (item.collapses) fall++; else stay++;
                Assert.AreEqual(item.def.id == FakeGold, !item.collapses, item.def.id);
                Assert.GreaterOrEqual(item.placedAt, 0.99f);
                Assert.LessOrEqual(item.placedAt, 5.01f);
                if (item.def.id == Cloth) Assert.AreEqual(1f, item.placedAt, 0.01f, "천을 1초에 놓았다");
                if (item.def.IsCover) Assert.Greater(item.goneAtSec, 100f, "천은 벗겨지지도 타지도 않았다");
                last = Math.Max(last, item.placedAt);
            }
            Assert.AreEqual(2, stay);
            Assert.AreEqual(3, fall);
            Assert.AreEqual(5f, last, 0.01f);
            Assert.AreEqual(rc.Round.weights.Length, c.weights.Length);

            // 3초의 각도는 되감기 버퍼와 같다
            for (int s = 0; s < 300; s += 37) Assert.AreEqual(rc.recorder.ThetaAt(s), c.ThetaAt(s));
            Assert.AreEqual(rc.Result.finalDeg, c.finalDeg);
            Assert.Greater(c.pointCount, 0);

            // 돈: 지급만큼 현금이 늘었다
            Assert.Greater(c.payoutG, 0);
            Assert.AreEqual(rc.Result.payoutG, c.payoutG);
            Assert.AreEqual(c.payoutG, c.cashAfterG - c.cashBeforeG);
            Assert.AreEqual(rc.bag.cashG, c.cashAfterG);
            Assert.AreEqual(rc.DebtG, c.debtG);
            Assert.AreEqual(rc.Suspicion, c.suspicionAfter);
            Assert.AreEqual(2, c.barsTaken);
        }

        [Test]
        public void Clip_Rewind_DropsTheAttempt_AndPlacementTimeGoesOn()
        {
            RunController rc = AtPlacement();
            // 납 없이 금괴만: 실패한다
            rc.Tick(2f);
            Place(rc, FakeGold, "C1");
            Place(rc, FakeGold, "B3", rotated: true);
            Ring(rc);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreNotEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.IsFalse(rc.LastReplay.ready);
            Assert.AreEqual(2, rc.LastReplay.items.Count);

            rc.RequestRewind();
            TickUntil(rc, () => rc.State == DealState.Placement);
            Assert.IsFalse(rc.LastReplay.ready, "되감은 시도는 리플레이로 남지 않는다");

            // 되감은 뒤 1초에 천, 2초에 납 둘: 앞의 2초 뒤로 이어진다
            rc.Tick(1f);
            Place(rc, Cloth, "A1");
            rc.Tick(1f);
            Place(rc, Lead, "A1");
            Place(rc, Lead, "B1");
            Ring(rc);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge && rc.Result.committed);
            ReplayClip c = rc.LastReplay;
            Assert.IsTrue(c.ready);
            Assert.AreEqual(DealOutcome.Success, c.outcome);
            Assert.AreEqual(5, c.items.Count);
            Assert.AreEqual(4f, c.placementSec, 0.03f, "되감기 전 2초와 뒤 2초");
            foreach (ReplayItem item in c.items)
            {
                if (item.def.id == FakeGold) Assert.AreEqual(2f, item.placedAt, 0.02f);
                if (item.def.id == Cloth) Assert.AreEqual(3f, item.placedAt, 0.03f);
                if (item.def.id == Lead) Assert.AreEqual(4f, item.placedAt, 0.03f);
            }
        }

        [Test]
        public void Clip_Forfeit_KeepsTheEarlierReplay()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Assert.IsTrue(c.ready);
            rc.ConfirmResult();
            TickUntil(rc, () => rc.State == DealState.Maintenance);
            Assert.IsTrue(S2.NextWithStock(rc));
            TickUntil(rc, () => rc.State == DealState.Placement);
            Assert.IsTrue(rc.Forfeit());
            TickUntil(rc, () => rc.Result != null && rc.Result.committed);
            Assert.IsTrue(rc.LastReplay.ready, "3초가 없었던 거래는 앞의 리플레이를 덮지 않는다");
            Assert.AreEqual(1, rc.LastReplay.dealNumber);
        }

        [Test]
        public void Clip_BossStripsTheCloth_TheCoverIsGoneFromTheStart()
        {
            RunController rc = AtPlacement();
            PlaceR1Slowly(rc);
            rc.boss.traceUncoverAt = 0;
            Ring(rc);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge && rc.Result.committed);
            ReplayClip c = rc.LastReplay;
            Assert.IsTrue(c.clothStripped);
            foreach (ReplayItem item in c.items)
                if (item.def.IsCover) Assert.AreEqual(0f, item.goneAtSec);
        }

        // ───────────── 컷으로 옮기기 ─────────────

        [Test]
        public void Cut_Placement_Is4x_OrFasterWhenItTookLong()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Assert.AreEqual(4f, ReplayCut.PlacementRate(c), "5초의 배치는 4배속으로 1.25초면 끝난다");
            ReplayItem cloth = c.items.Find(i => i.def.id == Cloth);        // 1초에 놓았다
            Assert.IsFalse(ReplayCut.Placed(c, cloth, 0.2f));
            Assert.IsTrue(ReplayCut.Placed(c, cloth, 0.25f));
            foreach (ReplayItem item in c.items)
            {
                Assert.IsTrue(ReplayCut.Placed(c, item, 1.26f), item.def.id);
                Assert.IsTrue(ReplayCut.Placed(c, item, 3f));
            }

            // 30초 걸린 배치는 10배속: 3초 안에 다 들어간다
            c.placementSec = 30f;
            Assert.AreEqual(10f, ReplayCut.PlacementRate(c), 1e-5f);
            var late = new ReplayItem { placedAt = 29.9f };
            Assert.IsFalse(ReplayCut.Placed(c, late, 2.9f));
            Assert.IsTrue(ReplayCut.Placed(c, late, 2.995f));
        }

        [Test]
        public void Cut_Countdown_SpreadsTheRecordedSteps_Over3Seconds()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Assert.AreEqual(-1, ReplayCut.StepAt(c, 2.9f));
            Assert.AreEqual(0, ReplayCut.StepAt(c, 3f));
            Assert.AreEqual(150, ReplayCut.StepAt(c, 4.5f));
            Assert.AreEqual(299, ReplayCut.StepAt(c, 5.999f));
            Assert.AreEqual(299, ReplayCut.StepAt(c, 8f));
            Assert.AreEqual(4.5f, ReplayCut.TimeOfStep(c, 150), 1e-5f);

            Assert.AreEqual(0f, ReplayCut.BeamDeg(c, 1f));
            Assert.AreEqual(c.ThetaAt(150), ReplayCut.BeamDeg(c, 4.5f));
            Assert.AreEqual(c.finalDeg, ReplayCut.BeamDeg(c, 6.2f), 1e-5f, "도장 구간에서는 마지막 각도에 멈춰 있다");
            Assert.AreEqual(ScaleGeometry.HingeLimitDeg, Math.Abs(ReplayCut.BeamDeg(c, 9f)), 1e-3f, "붕괴 구간이 끝나면 리밋까지 넘어가 있다");

            // 비네트와 시야각: 3초 구간에서 오르고 도장 뒤 0.3초에 풀린다
            Assert.AreEqual(0f, ReplayCut.Tension(c, 2f));
            Assert.AreEqual(0.5f, ReplayCut.Tension(c, 4.5f), 1e-5f);
            Assert.AreEqual(1f, ReplayCut.Tension(c, 6f), 1e-5f);
            Assert.AreEqual(0f, ReplayCut.Tension(c, 6.3f), 1e-5f);

            // 도중에 무너진 거래 (101스텝): 그 101스텝을 3초에 편다
            c.steps = 101;
            Assert.AreEqual(50, ReplayCut.StepAt(c, 4.5f));
            Assert.AreEqual(100, ReplayCut.StepAt(c, 7f));
            Assert.AreEqual(101f / 300f, ReplayCut.Tension(c, 6f), 1e-5f, "거기까지만 조여 왔다");
        }

        [Test]
        public void Cut_Stamp_Shakes_AndDebrisFalls()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Vec3f none = ReplayCut.Shake(c, 5.9f);
            Assert.AreEqual(0f, none.x);
            Vec3f hit = ReplayCut.Shake(c, 6.01f);
            Assert.Greater(Math.Abs(hit.x) + Math.Abs(hit.y), 0f, "6초에 흔들린다");
            Vec3f after = ReplayCut.Shake(c, 6.31f);
            Assert.AreEqual(0f, after.x);
            Assert.AreEqual(0f, after.y);

            Vec3f start = ReplayCut.DebrisOffset(c, 0, 0f);
            Assert.AreEqual(0f, start.x);
            Assert.AreEqual(0f, start.y);
            Vec3f mid = ReplayCut.DebrisOffset(c, 0, 0.1f);
            Assert.Greater(mid.x, 0f, "접시 바깥쪽으로 튄다");
            Assert.Greater(mid.y, 0f, "처음에는 위로 튄다");
            Vec3f end = ReplayCut.DebrisOffset(c, 0, 0.75f);
            Assert.Less(end.y, -1f, "0.75초 뒤에는 테이블 아래로 떨어져 있다");
            Vec3f again = ReplayCut.DebrisOffset(c, 0, 0.1f);
            Assert.AreEqual(mid.x, again.x);
            Vec3f other = ReplayCut.DebrisOffset(c, 1, 0.1f);
            Assert.AreNotEqual(mid.x, other.x, "파편마다 다르게 튄다");
        }

        [Test]
        public void Cut_Money_CashGoesUp_AndDebtLeftGoesDown()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Assert.AreEqual(c.cashBeforeG, ReplayCut.CashShown(c, 9f));
            Assert.AreEqual(c.cashAfterG, ReplayCut.CashShown(c, 11f));
            Assert.AreEqual(c.cashAfterG, ReplayCut.CashShown(c, 12f));
            int cash = ReplayCut.CashShown(c, 9f), left = ReplayCut.DebtLeftShown(c, 9f);
            Assert.AreEqual(c.debtG - c.cashBeforeG, left);
            for (float t = 9f; t <= 12f; t += 0.1f)
            {
                int nowCash = ReplayCut.CashShown(c, t), nowLeft = ReplayCut.DebtLeftShown(c, t);
                Assert.GreaterOrEqual(nowCash, cash);
                Assert.LessOrEqual(nowLeft, left);
                cash = nowCash;
                left = nowLeft;
            }
            Assert.AreEqual(c.debtG - c.cashAfterG, left);
            Console.WriteLine("[리플레이] R1: 현금 " + c.cashBeforeG + " → " + c.cashAfterG + "G, 남은 빚 "
                + (c.debtG - c.cashBeforeG) + " → " + left + "G");

            // 현금이 빚보다 많으면 0에서 멈춘다
            c.cashAfterG = c.debtG + 500;
            Assert.AreEqual(0, ReplayCut.DebtLeftShown(c, 12f));
        }

        // ───────────── 소리 ─────────────

        [Test]
        public void Audio_Mix_Is15Seconds_AndFollowsTheCut()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            float scale;
            float[] mix = ReplayAudio.Mix(c, out scale);
            Assert.AreEqual(15 * FxSynth.SampleRate, mix.Length);
            Assert.LessOrEqual(FxSynth.Peak(mix), 0.951f);
            // 성사한 거래에서는 도장과 붕괴음이 늘 겹친다. 그래도 전체를 줄이지 않아서, 내보낸 소리의 크기가 크기 표 그대로다
            Assert.AreEqual(1f, scale, "도장과 붕괴음이 겹쳐도 0.95를 넘지 않는다");
            Assert.AreEqual(SoundMix.PeakOf(FxSound.Heartbeat), Loudest(mix, 3f, 3.3f), 1e-3f, "첫 심박이 표의 크기 그대로다");
            Assert.AreEqual(SoundMix.PeakOf(FxSound.CounterSeal), Loudest(mix, 12f, 12.8f), 1e-3f, "로고의 종도 그대로다");

            // 배치 구간(0~3초): 1초에 하나씩 놓은 소품 다섯이 4배속으로 0.25초마다 나타나고, 그때마다 올리는 소리가 난다
            Assert.AreEqual(0f, Loudest(mix, 0f, 0.24f), "첫 소품 전에는 조용하다");
            for (int k = 1; k <= 5; k++)
                Assert.Greater(Loudest(mix, 0.25f * k, 0.25f * k + 0.1f), 0.2f, k + "번째 소품을 올리는 소리");
            Assert.AreEqual(0f, Loudest(mix, 1.45f, 2.99f), "다 놓은 뒤에는 조용하다");
            // 3초에 첫 심박, 6초에 도장, 12초에 로고의 종
            Assert.Greater(Loudest(mix, 3f, 3.2f), 0.2f, "첫 심박");
            Assert.Greater(Loudest(mix, 6f, 6.3f), 0.5f, "도장");
            Assert.Greater(Loudest(mix, 12f, 12.3f), 0.2f, "로고");
            // 도장 구간이 시작하는 스텝(250 → 컷의 5.5초)부터 0.1초는 실제 플레이처럼 모든 소리가 멎는다
            Assert.AreEqual(0f, Loudest(mix, 5.5f, 5.6f));
            Assert.Greater(Loudest(mix, 5.36f, 5.45f), 0.02f, "그 앞에는 스텝 235의 박동이 들린다");
            // 돈이 들어오는 9~11초: 딸깍 소리
            Assert.Greater(Loudest(mix, 9f, 9.1f), 0.05f);

            // 실패한 거래: 돈 소리가 없다
            c.cashAfterG = c.cashBeforeG;
            c.stamped = false;
            float[] fail = ReplayAudio.Mix(c, out scale);
            Assert.AreEqual(1f, scale);
            Assert.AreEqual(0f, Loudest(fail, 9.7f, 11.9f), "붕괴음이 끝난 뒤에는 조용하다");
            Assert.Less(Loudest(fail, 6f, 6.07f), 0.05f, "도장이 없으면 6초의 임팩트도 없다 (마지막 심박의 꼬리만 남는다)");
            Assert.Greater(Loudest(fail, 6.08f, 6.4f), 0.2f, "붕괴음은 난다");
        }

        [Test]
        public void Audio_Mix_CreaksWhereTheBeamLeavesTheBand_LikeLivePlay()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Assert.AreEqual(rc.ToleranceDeg, c.toleranceDeg, "허용 띠를 기록해 둔다");
            float[] quiet = ReplayAudio.Mix(c);

            // 스텝 60~119에 5°로 나갔다 돌아온다: 스텝 60(컷의 3.6초)과 120(4.2초)에 삐걱 소리가 더해진다
            for (int s2 = 60; s2 < 120; s2++) c.thetaDeg[s2] = 5f;
            float[] creaky = ReplayAudio.Mix(c);
            Assert.Greater(Difference(quiet, creaky, 3.6f, 3.78f), 0.05f, "띠를 나가는 순간");
            Assert.Greater(Difference(quiet, creaky, 4.2f, 4.38f), 0.05f, "띠로 돌아오는 순간");
            Assert.AreEqual(0f, Difference(quiet, creaky, 3.0f, 3.59f), "그 전은 그대로다");
            Assert.AreEqual(0f, Difference(quiet, creaky, 4.5f, 5.4f), "그 뒤도 그대로다");

            // 경계에서 떨려도 0.25초 안에는 다시 나지 않는다
            for (int s2 = 60; s2 < 120; s2++) c.thetaDeg[s2] = s2 % 2 == 0 ? 5f : 0f;
            float[] jitter = ReplayAudio.Mix(c);
            float[] one = FxSynth.Make(FxSound.BeamCreak);
            float lone = 0f;
            for (int i = 0; i < one.Length; i++) lone = Math.Max(lone, Math.Abs(one[i]));
            Assert.LessOrEqual(Difference(quiet, jitter, 3.6f, 3.84f), lone * SoundMix.Gain(FxSound.BeamCreak) + 1e-3f, "겹쳐 쌓이지 않는다");
        }

        [Test]
        public void Audio_Mix_HasTheClothSnatch_WhenTheBossStrippedTheCloth()
        {
            // 실제 플레이에서는 3초에 들어서는 프레임에 천을 걷는 소리가 난다. 리플레이에도 3초 구간이 시작하는 순간에 있다
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Assert.IsFalse(c.clothStripped, "기준 해는 흔적이 없어 천이 그대로다");
            float[] plain = ReplayAudio.Mix(c);
            c.clothStripped = true;
            float[] stripped = ReplayAudio.Mix(c);
            Assert.AreEqual(0f, Difference(plain, stripped, 0f, 2.999f), "배치 구간은 그대로다");
            Assert.Greater(Difference(plain, stripped, 3f, 3.3f), 0.05f, "3초가 시작하는 순간 천 소리가 더해진다");
            Assert.LessOrEqual(Difference(plain, stripped, 3f, 3.3f), SoundMix.PeakOf(FxSound.ClothSwish) + 1e-3f, "크기는 표를 넘지 않는다 (로우패스를 거쳐 조금 작다)");
            Assert.AreEqual(0f, Difference(plain, stripped, 3.31f, 15f), "천 소리 0.3초가 끝난 뒤는 그대로다");
        }

        [Test]
        public void Clip_RecordsTheDialZones_OfItsOwnDeal()
        {
            RunController rc;
            ReplayClip c = PlayR1(out rc);
            Assert.AreEqual(rc.boss.collapseDeg, c.collapseDeg, "그 거래의 붕괴 각도");
            Assert.AreEqual(0f, c.swingLimitDeg, "고리대금업자에게는 흔들림 한도가 없다");
            Assert.AreEqual(rc.ToleranceDeg, c.toleranceDeg);
        }

        static float Difference(float[] a, float[] b, float fromSec, float toSec)
        {
            float max = 0f;
            int from = (int)(fromSec * FxSynth.SampleRate), to = Math.Min(a.Length, (int)(toSec * FxSynth.SampleRate));
            for (int i = from; i < to; i++) max = Math.Max(max, Math.Abs(a[i] - b[i]));
            return max;
        }

        [Test]
        public void Export_FileNames_AndTheFfmpegLine()
        {
            Assert.AreEqual("frame_0001.jpg", ReplayExport.FrameFile(1));
            Assert.AreEqual("frame_0450.jpg", ReplayExport.FrameFile(ReplayCut.FrameCount));
            string line = ReplayExport.FfmpegLine(1);
            Assert.AreEqual("ffmpeg -framerate 30 -i frame_%04d.jpg -i audio.wav -vf \"pad=ceil(iw/2)*2:ceil(ih/2)*2,scale=out_range=tv,format=yuv420p\" -c:v libx264 -pix_fmt yuv420p -c:a aac -shortest replay.mp4", line);
            // 건너뛰어 찍었으면 그만큼 느리게 읽는다. 소수점은 쉼표를 쓰는 나라 설정에서도 점이다
            System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                // 소수점에 쉼표를 쓰는 설정을 직접 만든다 (ICU가 없는 환경에서는 "de-DE"를 이름으로 만들 수 없다)
                var comma = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
                comma.NumberFormat.NumberDecimalSeparator = ",";
                Assert.AreEqual("7,5", 7.5f.ToString("0.###", comma), "이 설정에서는 소수점이 쉼표다");
                System.Globalization.CultureInfo.CurrentCulture = comma;
                StringAssert.StartsWith("ffmpeg -framerate 7.5 ", ReplayExport.FfmpegLine(4));
                StringAssert.StartsWith("ffmpeg -framerate 30 ", ReplayExport.FfmpegLine(0));
                Assert.AreEqual("frame_0012.jpg", ReplayExport.FrameFile(12));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        static float Loudest(float[] mix, float fromSec, float toSec)
        {
            float max = 0f;
            int a = (int)(fromSec * FxSynth.SampleRate), b = (int)(toSec * FxSynth.SampleRate);
            for (int i = a; i < b && i < mix.Length; i++)
                if (Math.Abs(mix[i]) > max) max = Math.Abs(mix[i]);
            return max;
        }

        [Test]
        public void Audio_Wav_HasA44ByteHeader_And16BitSamples()
        {
            float[] samples = { 0f, 1f, -1f, 0.5f, 2f };
            byte[] wav = ReplayAudio.ToWav(samples, 44100);
            Assert.AreEqual(44 + samples.Length * 2, wav.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
            Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
            Assert.AreEqual("data", System.Text.Encoding.ASCII.GetString(wav, 36, 4));
            Assert.AreEqual(36 + samples.Length * 2, BitConverter.ToInt32(wav, 4));
            Assert.AreEqual(1, BitConverter.ToInt16(wav, 20), "PCM");
            Assert.AreEqual(1, BitConverter.ToInt16(wav, 22), "모노");
            Assert.AreEqual(44100, BitConverter.ToInt32(wav, 24));
            Assert.AreEqual(88200, BitConverter.ToInt32(wav, 28));
            Assert.AreEqual(16, BitConverter.ToInt16(wav, 34));
            Assert.AreEqual(samples.Length * 2, BitConverter.ToInt32(wav, 40));
            Assert.AreEqual(0, BitConverter.ToInt16(wav, 44));
            Assert.AreEqual(32767, BitConverter.ToInt16(wav, 46));
            Assert.AreEqual(-32767, BitConverter.ToInt16(wav, 48));
            Assert.AreEqual(16384, BitConverter.ToInt16(wav, 50), 1);
            Assert.AreEqual(32767, BitConverter.ToInt16(wav, 52), "넘치는 값은 자른다");
        }

        [Test]
        public void Cut_ShowsTheDial_UntilTheMoneyPart_AndTheVerdictOnlyInTheCollapsePart()
        {
            // 눈금판과 바늘은 배치·카운트다운·도장·붕괴(0~9초)에만, 판정 표시는 붕괴 구간(6.5~9초)에만
            Assert.IsTrue(ReplayCut.DialShown(0f));
            Assert.IsTrue(ReplayCut.DialShown(5.9f));
            Assert.IsTrue(ReplayCut.DialShown(8.999f));
            Assert.IsFalse(ReplayCut.DialShown(ReplayCut.CollapseEnd), "돈 구간이 시작하면 숨긴다");
            Assert.IsFalse(ReplayCut.DialShown(10.4f));
            Assert.IsFalse(ReplayCut.DialShown(13.5f), "로고 구간");
            Assert.IsFalse(ReplayCut.DialVerdict(6.1f), "도장 구간에는 아직 판정 표시가 없다");
            Assert.IsTrue(ReplayCut.DialVerdict(ReplayCut.StampEnd));
            Assert.IsTrue(ReplayCut.DialVerdict(8.99f));
            Assert.IsFalse(ReplayCut.DialVerdict(9f));
            Assert.IsFalse(ReplayCut.DialVerdict(13.5f));
            for (float t = 0f; t < ReplayCut.TotalSec; t += 0.25f)
                if (ReplayCut.DialVerdict(t)) Assert.IsTrue(ReplayCut.DialShown(t), "판정 표시는 눈금판이 보일 때만");
            Assert.AreEqual(ReplayPart.Collapse, ReplayCut.PartAt(8.99f));
            Assert.AreEqual(ReplayPart.Money, ReplayCut.PartAt(9f));
        }
    }
}
