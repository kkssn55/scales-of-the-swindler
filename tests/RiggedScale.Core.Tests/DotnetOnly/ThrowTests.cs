using NUnit.Framework;
using RiggedScale.Balance;

namespace RiggedScale.Core.Tests
{
    /// <summary>
    /// 완화 장치가 꼼수가 되지 않는가: 일부러 져서 얕보여도 더 이기지 못한다.
    /// 버린 세 안에는 구멍이 있었다. 돈을 보지 않은 안에서는 신중이 R14~R16을 져서 82.5%에서 97.5%로 올랐고,
    /// 최근 열 거래만 센 안에서는 보통이 R9 하나를 져서 1,800판에서 8%p 올랐고,
    /// 1막부터 판 전체를 센 안에서는 보통이 R1 하나를 져서 600판에서 9%p 올랐다 (docs/03-balance.md).
    /// </summary>
    [TestFixture]
    public sealed class ThrowTests
    {
        static double Clear(PlayerStyle style, int runs, params int[] throws)
        {
            style.throws = throws;
            return Survey.Of(style, runs).ClearPercent;
        }

        [Test]
        public void Careful_LosingOnPurpose_NeverPays()
        {
            const int runs = 40;
            double plain = Clear(PlayerStyle.Careful(), runs), thrown = Clear(PlayerStyle.Careful(), runs, 14, 15, 16);
            TestContext.Progress.WriteLine("신중 " + plain + "%, R14~R16을 일부러 지면 " + thrown + "%");
            Assert.LessOrEqual(thrown, plain - 20.0, "신중 " + plain + "%, 일부러 지면 " + thrown + "%");
        }

        /// <summary>600판이면 두 완주율의 차이가 2%p쯤 흔들린다. 구멍이 있던 안은 8%p 넘게 올랐다.</summary>
        [Test]
        public void Ordinary_LosingOneDealOnPurpose_NeverPays()
        {
            const int runs = 600;
            double plain = Clear(PlayerStyle.Ordinary(), runs);
            string all = "보통 " + plain.ToString("0.0") + "%";
            double best = -100;
            foreach (int deal in new[] { 1, 5, 9, 12 })
            {
                double thrown = Clear(PlayerStyle.Ordinary(), runs, deal);
                all += ", R" + deal + "만 일부러 지면 " + thrown.ToString("0.0") + "%";
                if (thrown - plain > best) best = thrown - plain;
            }
            TestContext.Progress.WriteLine(all);
            Assert.LessOrEqual(best, 4.0, all);
        }
    }
}
