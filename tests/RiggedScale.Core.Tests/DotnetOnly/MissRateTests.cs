using System.Linq;
using NUnit.Framework;
using RiggedScale.Balance;

namespace RiggedScale.Core.Tests
{
    /// <summary>
    /// "보통은 첫 시도에 42%를 빗나간다"는 사람을 재지 않은 가정이다. 그 가정이 30%나 50%로 틀려도 난이도가 목표 근처에 머무는지 지킨다.
    /// 규칙은 봇의 확률을 모른다: 들킨 횟수, 가진 돈과 빚, 의심만 본다 (RunController.Mercy).
    /// 구간은 완화 장치의 수치를 고르기 전에 정했다 (docs/03-balance.md). 걸리면 구간을 넓히지 말고 규칙의 수치를 다시 맞춘다.
    /// 묶음 12의 규칙에서는 71 / 45.5 / 23.5%라서 이 검사가 실패한다.
    /// </summary>
    [TestFixture]
    public sealed class MissRateTests
    {
        const int Runs = 200;       // ClearRateTests와 같은 판들
        static readonly double[] Miss = { 0.30, 0.42, 0.50 };

        Survey[] played;

        [OneTimeSetUp]
        public void PlayAll()
        {
            played = Miss.Select(m =>
            {
                PlayerStyle s = PlayerStyle.Ordinary();
                s.missFirst = m;
                s.missAgain = m * 55 / 42;
                return Survey.Of(s, Runs);
            }).ToArray();
            for (int i = 0; i < Miss.Length; i++) TestContext.Progress.WriteLine(Line(i));
        }

        string Line(int i)
        {
            Survey s = played[i];
            return "빗나갈 확률 " + (Miss[i] * 100).ToString("0") + "%: 완주 " + s.ClearPercent.ToString("0.0") + "%, 5막 성사 " + s.ActSuccessPercent(5).ToString("0.0") + "%, R19 " + s.SuccessPercent(19).ToString("0.0") + "%";
        }

        string All { get { return string.Join("\n", Miss.Select((m, i) => Line(i))); } }

        [Test]
        public void AnyMissRate_StaysNearTheTarget()
        {
            foreach (Survey s in played) Assert.That(s.ClearPercent, Is.InRange(30.0, 55.0), All);
        }

        /// <summary>격차는 20%p 안. 그래도 덜 빗나가는 사람이 더 못 이기면 안 된다: 완화가 실력을 뒤집는 것이다.</summary>
        [Test]
        public void MissRate_MattersALittle_ButNeverTheWrongWay()
        {
            double[] c = played.Select(s => s.ClearPercent).ToArray();
            Assert.LessOrEqual(c.Max() - c.Min(), 20.0, All);
            Assert.GreaterOrEqual(c[0], c[2], All);
        }

        [Test]
        public void TheDevilsAct_IsPlayable()
        {
            foreach (Survey s in played) Assert.GreaterOrEqual(s.ActSuccessPercent(5), 30.0, All);
            Assert.GreaterOrEqual(played[1].SuccessPercent(19), 20.0, All);
        }

        [Test]
        public void Bot_NeverMisreadsTheRules()
        {
            foreach (Survey s in played) Assert.AreEqual(0, s.runs.Sum(r => r.unplaced), All);
        }
    }
}
