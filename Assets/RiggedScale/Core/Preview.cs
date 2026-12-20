using System;

namespace RiggedScale.Core
{
    /// <summary>무게중심 프리뷰 (명세 3.5). 정적 평형각만 보여 준다.</summary>
    public struct PreviewResult
    {
        public float theta0;            // θ*(0)
        public float theta15;           // θ*(1.5)
        public float theta30;           // θ*(3.0)
        public float xCom;              // 무게중심 x (m)
        public float bossTorque;        // 보스 쪽 Σ m·|x| (kg·m)
        public float playerTorque0;     // 플레이어 쪽 Σ m·x, 0초 (kg·m)
        public float playerTorque30;    // 3초
        public float toleranceSx;       // |Sx| 허용치 = |Sy|·tan 3°
        public float kGrav;             // 복원 강성 g·|Sy|
        public float kMag;              // 자석의 음의 강성
        public bool unstable;           // K_mag가 K_grav의 80% 이상
        public bool magnetUncertain;    // 폭주 자석: 정상 극성으로 계산했다 (물음표)
    }

    public static class Preview
    {
        public static PreviewResult Compute(RoundDef round, PanLayout layout, Bag bag, RunRules rules,
            float meltRateMul, float toleranceDeg, ScaleModel scratch)
        {
            return Compute(round, layout, bag, rules, RoundMods.Melt(meltRateMul), toleranceDeg, scratch);
        }

        /// <summary>
        /// 카운터까지 반영한 프리뷰: 백열등·성화의 손실 배율, 나무판의 판 무게와 자석 0.4배.
        /// 청진기 하중과 환경 토크(전차, 파도)는 정적 평형각에 넣지 않는다. 그것을 읽어 내는 것이 실력이다.
        /// </summary>
        public static PreviewResult Compute(RoundDef round, PanLayout layout, Bag bag, RunRules rules,
            RoundMods mods, float toleranceDeg, ScaleModel scratch)
        {
            // 자석 폭주는 정상 극성으로 계산한다. 얼음 폭주는 실제 곡선을 쓴다.
            mods.probeMassKg = 0f;
            mods.coverBurnStep = -1;
            mods.env = EnvKind.None;
            scratch.Build(round, layout.placed, bag, rules, null, mods);

            float boss = 0f;
            if (round.weights != null)
                for (int i = 0; i < round.weights.Length; i++)
                    boss += round.weights[i].massKg * ScaleGeometry.ArmOfColumn(round.weights[i].cell.x);

            PreviewResult r = default(PreviewResult);
            Composite c;
            r.theta0 = scratch.StaticAngleDeg(0f, out c);
            r.xCom = c.MassTotal > 0f ? c.Sx / c.MassTotal : 0f;
            r.bossTorque = boss;
            r.playerTorque0 = c.Sx + boss;
            r.toleranceSx = Math.Abs(c.Sy) * (float)Math.Tan(toleranceDeg * Math.PI / 180.0);
            r.kGrav = ScaleGeometry.G * Math.Abs(c.Sy);
            r.kMag = c.KMag;
            r.unstable = c.KMag >= 0.8f * r.kGrav;
            r.theta15 = scratch.StaticAngleDeg(1.5f, out c);
            r.theta30 = scratch.StaticAngleDeg(3.0f, out c);
            r.playerTorque30 = c.Sx + boss;
            r.magnetUncertain = scratch.HasUncertainMagnet();
            scratch.Reset();
            return r;
        }
    }
}
