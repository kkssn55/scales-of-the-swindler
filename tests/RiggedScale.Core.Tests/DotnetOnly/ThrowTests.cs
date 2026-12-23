using NUnit.Framework;
using RiggedScale.Balance;

namespace RiggedScale.Core.Tests
{
    /// <summary>
    /// 완화 장치가 꼼수가 되지 않는가: 돈이 넉넉한 사람이 악마를 만나기 전 세 거래를 일부러 져서 얕보여도 더 이기지 못한다.
    /// 돈을 보지 않고 들킨 횟수만 보던 처음 안에서는 신중의 완주가 80%에서 89%로 올랐다.
    /// </summary>
    [TestFixture]
    public sealed class ThrowTests
    {
        [Test]
        public void LosingOnPurpose_NeverPays()
        {
            const int runs = 40;
            PlayerStyle honest = PlayerStyle.Careful(), thrower = PlayerStyle.Careful();
            thrower.throws = new[] { 14, 15, 16 };
            double plain = Survey.Of(honest, runs).ClearPercent, thrown = Survey.Of(thrower, runs).ClearPercent;
            TestContext.Progress.WriteLine("신중 " + plain + "%, R14~R16을 일부러 지면 " + thrown + "%");
            Assert.LessOrEqual(thrown, plain - 20.0, "신중 " + plain + "%, 일부러 지면 " + thrown + "%");
        }
    }
}
