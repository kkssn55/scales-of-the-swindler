using System.Collections;
using NUnit.Framework;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiggedScale.Tests
{
    /// <summary>
    /// Play 모드에서 PrototypeGame이 장면을 만들고 R1 기준 해 한 거래를 끝까지 돌리는지 본다.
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
            Assert.IsTrue(rc.RingBell(out reason), reason);
            yield return WaitFor(() => rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.committed, 30f, "판정과 커밋");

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

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator R1_WithAnalyticSolver_Succeeds() { yield return PlayR1(false); }

        [UnityTest]
        public IEnumerator R1_WithPhysX_Succeeds() { yield return PlayR1(true); }
    }
}
