using System.Collections;
using NUnit.Framework;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiggedScale.Tests
{
    /// <summary>
    /// Play 모드에서 PrototypeGame이 장면을 만들고 R1 기준 해 한 거래를 끝까지 돌리는지 본다.
    /// 드래그, 보스 손, 붕괴 연출, 일시정지가 장면에서 도는지도 본다 (마우스와 IMGUI 화면은 빼고).
    /// 로그에 오류나 예외가 찍히면 테스트가 실패한다.
    /// </summary>
    public class PrototypeGameSmokeTests
    {
        static PrototypeGame FindOrCreate()
        {
            PrototypeGame game = Object.FindFirstObjectByType<PrototypeGame>();
            if (game == null) game = new GameObject("RiggedScale Prototype (test)").AddComponent<PrototypeGame>();
            return game;
        }

        static ItemInstance First(RunController rc, string id)
        {
            foreach (ItemInstance it in rc.bag.items)
                if (it.data.id == id && !rc.layout.IsPlaced(it.uid)) return it;
            Assert.Fail("가방에 없다: " + id);
            return null;
        }

        static void Place(RunController rc, string id, int col, int row, bool rotated)
        {
            string reason;
            Assert.IsTrue(rc.TryPlace(First(rc, id).uid, col, row, rotated, 1, out reason), reason);
        }

        static IEnumerator WaitFor(System.Func<bool> done, float timeoutSec, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!done())
            {
                if (Time.realtimeSinceStartup - start > timeoutSec) Assert.Fail("시간 초과: " + what);
                yield return null;
            }
        }

        IEnumerator PlayR1(bool physx)
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            Assert.IsNotNull(rc, "Start에서 런이 시작돼야 한다");
            Assert.IsNotNull(game.Simulator);
            game.UsePhysX = physx;

            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            // 명세 1.6의 R1 기준 해
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            yield return null;

            string reason;
            int recycledBefore = game.Debris.RecycledCount;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            yield return WaitFor(() => rc.State == DealState.CollapseJudge, 30f, "판정");
            yield return null;
            // 붕괴 연출: 천과 납 두 개가 파편으로 떨어지고, 보스가 가져갈 금괴 두 개는 남는다
            Assert.AreEqual(3, game.Debris.ActiveCount + game.Debris.RecycledCount - recycledBefore, "성사 때 떨어지는 파편 수");
            yield return WaitFor(() => rc.Result != null && rc.Result.committed, 30f, "커밋");

            DealResult r = rc.Result;
            Debug.Log("[PlayMode] R1 " + (physx ? "PhysX" : "해석 적분기") + ": " + r.outcome + ", 도장 구간 "
                + r.windowMinDeg.ToString("+0.000;-0.000") + "° ~ " + r.windowMaxDeg.ToString("+0.000;-0.000") + "°"
                + (physx ? ", 해석 적분기와 최대 차이 " + game.Simulator.MaxDiffDeg.ToString("0.0000") + "°" : ""));
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(300, r.stepsRun);
            Assert.IsFalse(r.usedFallbackSolver);
            Assert.AreEqual(520, rc.bag.cashG);

            Assert.IsTrue(rc.ConfirmResult());
            yield return null;
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.That(game.Simulator.ThetaDeg, Is.EqualTo(0f).Within(1e-3f), "정비에서는 빔이 0°로 돌아와 있다");
            Assert.AreEqual(0, game.Debris.ActiveCount, "판정 화면을 떠나면 파편을 치운다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        static void PlaceR1(RunController rc)
        {
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds) yield return null;
        }

        static Transform Child(PrototypeGame game, string name, int skip = 0)
        {
            foreach (Transform t in game.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != name) continue;
                if (skip-- == 0) return t;
            }
            Assert.Fail("장면에 없다: " + name);
            return null;
        }

        [UnityTest]
        public IEnumerator Intro_BossHandPutsWeightsOnThePan()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            yield return null;

            BossWeight[] weights = rc.Round.weights;
            for (int i = 0; i < weights.Length; i++)
            {
                Vec3f cell = BossChoreography.WeightCell(weights[i]);
                Vector3 pos = Child(game, "Boss Weight", i).localPosition;
                Assert.That(pos.x, Is.EqualTo(cell.x).Within(1e-4f), "추 " + i + "의 x");
                Assert.That(pos.y, Is.EqualTo(cell.y).Within(1e-4f), "추 " + i + "의 y");
                Assert.That(pos.z, Is.EqualTo(cell.z).Within(1e-4f), "추 " + i + "의 z");
            }
            Vector3 hand = Child(game, "Boss Hand R").localPosition;
            Assert.That(hand.x, Is.EqualTo(BossChoreography.RightRest.x).Within(1e-4f), "추를 다 놓으면 오른손은 제자리");
            Assert.IsFalse(Child(game, "Stamp").gameObject.activeSelf, "배치 단계에는 도장을 들고 있지 않다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Drag_PlacesItem_AndIsCancelledWhenPlacementEnds()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");

            ItemInstance bar = First(rc, PrototypeContent.FakeGold);
            string reason;
            Assert.IsTrue(game.Drag.Begin(bar.uid));
            Assert.IsTrue(game.Drag.DropAt(2, 0, out reason), reason);
            yield return null;
            Assert.IsNotNull(GameObject.Find(PrototypeContent.FakeGold + " " + bar.uid), "놓은 금괴가 접시에 보인다");

            // 접시 위 금괴를 다시 집은 채로 거래가 끝난다: 드래그는 취소되고 금괴는 그 자리에 있다
            Assert.IsTrue(game.Drag.Begin(bar.uid));
            Assert.IsTrue(game.Drag.FromPan);
            Assert.IsTrue(rc.Forfeit());
            yield return null;
            Assert.IsFalse(game.Drag.Active);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.AreEqual(0, game.Debris.ActiveCount, "3초가 진행되지 않은 거래는 붕괴하지 않는다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Collapse_DebrisFalls_AndRewindPutsPropsBack()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");

            // 납 없이 금괴만 올린다: 보스 쪽이 무거워 실패한다
            ItemInstance a = First(rc, PrototypeContent.FakeGold);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            ItemInstance b = First(rc, PrototypeContent.FakeGold);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            int cashBefore = rc.bag.cashG;
            int recycledBefore = game.Debris.RecycledCount;
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            yield return WaitFor(() => rc.State == DealState.CollapseJudge, 30f, "판정");
            yield return null;

            DealResult r = rc.Result;
            Assert.AreNotEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(2, game.Debris.ActiveCount + game.Debris.RecycledCount - recycledBefore, "실패하면 올린 것이 전부 떨어진다");
            Assert.IsNull(GameObject.Find(PrototypeContent.FakeGold + " " + a.uid), "파편으로 바뀐 소품은 숨긴다");
            Debug.Log("[PlayMode] 붕괴 연출: " + r.outcome + ", 파편 " + game.Debris.ActiveCount + "개");

            // 되감기: 파편을 치우고 소품이 접시로 돌아온다. 결과는 확정되지 않았다.
            Assert.IsTrue(rc.CanRewind);
            rc.RequestRewind();
            yield return WaitFor(() => rc.State == DealState.Placement, 30f, "되감기 뒤 배치 단계");
            yield return null;
            Assert.AreEqual(0, game.Debris.ActiveCount);
            Assert.AreEqual(2, rc.layout.placed.Count);
            Assert.IsNotNull(GameObject.Find(PrototypeContent.FakeGold + " " + a.uid));
            Assert.IsNotNull(GameObject.Find(PrototypeContent.FakeGold + " " + b.uid));
            Assert.AreEqual(cashBefore, rc.bag.cashG);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Pause_StopsCountdown_AndResumesToSameResult()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            game.IgnoreFocus = true;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            PlaceR1(rc);
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            yield return WaitFor(() => rc.Phase == CountdownPhase.Running && rc.StepIndex >= 60, 30f, "3초 진행");

            // 메뉴로 멈춤
            game.Pause.SetUser(true);
            int step = rc.StepIndex;
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(step, rc.StepIndex, "멈춘 동안에는 스텝이 진행되지 않는다");
            Assert.AreEqual(DealState.Countdown, rc.State);
            game.Pause.SetUser(false);

            // 3초 도중 포커스 상실: 멈췄다가 돌아오면 이어서 진행한다
            yield return null;
            game.Pause.OnFocusChanged(false, rc.State);
            Assert.IsTrue(game.Pause.IsPaused);
            step = rc.StepIndex;
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(step, rc.StepIndex);
            game.Pause.OnFocusChanged(true, rc.State);
            Assert.IsFalse(game.Pause.IsPaused);

            yield return WaitFor(() => rc.Result != null && rc.Result.committed, 30f, "판정과 커밋");
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(300, rc.Result.stepsRun);
            Assert.AreEqual(520, rc.bag.cashG);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator R1_WithAnalyticSolver_Succeeds() { yield return PlayR1(false); }

        [UnityTest]
        public IEnumerator R1_WithPhysX_Succeeds() { yield return PlayR1(true); }
    }
}
