using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Balance;

namespace RiggedScale.Core.Tests
{
    /// <summary>
    /// 난이도의 회귀 검사. tools/BalanceSim의 봇이 진짜 규칙으로 시드가 고정된 200판씩을 끝까지 놀고, 목표 구간(docs/03-balance.md)을 벗어나면 실패한다.
    /// 구간은 수치를 고르기 전에 정했다. 규칙을 바꿔 여기서 걸리면 구간을 넓히지 말고 규칙의 수치를 다시 맞춘다.
    /// 코어 넷으로 1분 반쯤 걸려서 Unity의 EditMode에서는 돌리지 않는다.
    /// </summary>
    [TestFixture]
    public sealed class ClearRateTests
    {
        const int Runs = 200;       // docs/03-balance.md의 표와 같은 판들

        Survey careful, ordinary;

        [OneTimeSetUp]
        public void PlayAll()
        {
            careful = Survey.Of(PlayerStyle.Careful(), Runs);
            ordinary = Survey.Of(PlayerStyle.Ordinary(), Runs);
            TestContext.Progress.WriteLine(careful.Report());
            TestContext.Progress.WriteLine(ordinary.Report());
        }

        [Test]
        public void Ordinary_ClearsOftenEnough()
        {
            Assert.That(ordinary.ClearPercent, Is.InRange(35.0, 50.0), "보통의 완주율");
        }

        [Test]
        public void Careful_IsRewarded_ButNeverSure()
        {
            Assert.That(careful.ClearPercent, Is.InRange(75.0, 90.0), "신중의 완주율");
            Assert.GreaterOrEqual(careful.ClearPercent - ordinary.ClearPercent, 30.0, "생각한 만큼 이긴다");
        }

        /// <summary>어느 거래도 보통에게 벽이 아니다. 예전에는 악마의 봉인을 뜯을 돈이 없어 R17부터 거의 0%였다.</summary>
        [Test]
        public void NoDealIsAWall()
        {
            var walls = new List<string>();
            for (int deal = 1; deal <= 20; deal++) if (ordinary.SuccessPercent(deal) < 5.0) walls.Add("R" + deal + " " + ordinary.SuccessPercent(deal).ToString("0") + "%");
            Assert.IsEmpty(walls, string.Join(", ", walls));
        }

        /// <summary>막이 갈수록 어려워지고, 중간에 갑자기 쉬워지거나 막히지 않는다.</summary>
        [Test]
        public void Ordinary_CurveGoesDown()
        {
            double[] won = Enumerable.Range(1, 5).Select(ordinary.ActSuccessPercent).ToArray();
            string curve = string.Join(" ", won.Select(x => x.ToString("0")));
            for (int a = 1; a < 5; a++) Assert.Less(won[a], won[a - 1] + 2.0, curve);
            Assert.GreaterOrEqual(won[4], 15.0, "악마의 막도 할 만하다: " + curve);
        }

        /// <summary>명세 1.8: 20거래를 다 치르면 25~40분. 사람 손의 시간과 연출 대기를 다 넣는다.</summary>
        [Test]
        public void FullRun_TakesTwentyFiveToFortyMinutes()
        {
            foreach (Survey s in new[] { careful, ordinary })
            {
                double[] m = s.FullRunMinutes;
                Assert.Greater(m.Length, 20, s.style.name);
                Assert.That(m[m.Length / 2], Is.InRange(25.0, 40.0), s.style.name + "의 가운데 값 (분)");
            }
        }

        /// <summary>명세 1.8: 거래당 75~120초. 돈이 없어 바로 포기한 거래는 빼고, 저울에 올린 거래로 본다.</summary>
        [Test]
        public void PlayedDeal_Takes75To120Seconds()
        {
            foreach (Survey s in new[] { careful, ordinary }) Assert.That(s.PlayedDealSec, Is.InRange(75.0, 120.0), s.style.name);
        }

        /// <summary>봇의 셈이 게임과 어긋나면 완주율도 믿을 수 없다: 다 사 놓고 못 놓는 거래가 없어야 한다.</summary>
        [Test]
        public void Bot_NeverMisreadsTheRules()
        {
            foreach (Survey s in new[] { careful, ordinary }) Assert.AreEqual(0, s.runs.Sum(r => r.unplaced), s.style.name);
        }
    }
}
