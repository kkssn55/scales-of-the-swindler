using System;

namespace RiggedScale.Core
{
    /// <summary>선택한 한 수를 놓은 직후의 상태. 숨은 물리 효과와 보스의 검사 결과는 포함하지 않는다.</summary>
    public readonly struct MovePreview
    {
        public readonly Cell3 Cell;
        public readonly PreviewResult Preview;
        public readonly int VisibleBars;
        public readonly bool RemovedSupport;
        public readonly ItemTag Tags;

        internal MovePreview(PanLayout pan, PreviewResult preview, bool removedSupport)
        {
            Cell = pan.placed[pan.placed.Count - 1].cell;
            Preview = preview;
            VisibleBars = pan.VisibleBarCount(false);
            RemovedSupport = removedSupport;
            Tags = pan.TagsOnScale();
        }
    }

    /// <summary>무게중심 프리뷰 (명세 3.5). 정적 평형각만 보여 준다.</summary>
    public struct PreviewResult
    {
        public float theta0;            // θ*(0)
        public float theta15;           // θ*(1.5)
        public float theta30;           // 판정 때의 θ*: 3.0초, 시계공은 1.5초
        public float startKg, finalKg; // net visible pan load, including any melt water taken up by a sponge
        public bool LoadChanges => Math.Abs(startKg - finalKg) >= .005f;
        public float xCom;              // 무게중심 x (m)
        public float bossTorque;        // 보스 쪽 Σ m·|x| (kg·m)
        public float playerTorque0;     // 플레이어 쪽 Σ m·x, 0초 (kg·m)
        public float playerTorque30;    // 판정 때
        public float forceTorque30;     // 자석이 더하거나 빼는 힘의 모멘트 / g (kg·m)
        public float toleranceSx;       // |Sx| 허용치 = |Sy|·tan 3°
        public float kGrav;             // 복원 강성 g·|Sy|
        public float kMag;              // 자석의 음의 강성
        public bool unstable;           // K_mag가 K_grav의 80% 이상
        public bool magnetUncertain;    // 폭주 자석: 정상 극성으로 계산했다 (물음표)
    }

    /// <summary>
    /// θ*(3.0) 자세의 반투명 빔 (명세 3.5의 화면 세 가지 중 셋째). 배치 중에만, 실제 빔(0°에 멈춰 있다) 위에 겹쳐 그린다.
    /// 정적 평형각만 보여 준다: 실제 빔은 이 각도를 넘쳤다가 돌아온다.
    /// </summary>
    public static class PreviewBeam
    {
        public const float Alpha = 0.35f;

        public static bool Visible(DealState state) { return state == DealState.Placement; }

        /// <summary>그릴 각도 (도). 경첩이 막는 ±15° 밖으로는 그리지 않는다.</summary>
        public static float AngleDeg(PreviewResult p)
        {
            float deg = p.theta30;
            if (float.IsNaN(deg)) return 0f;
            if (deg > ScaleGeometry.HingeLimitDeg) return ScaleGeometry.HingeLimitDeg;
            if (deg < -ScaleGeometry.HingeLimitDeg) return -ScaleGeometry.HingeLimitDeg;
            return deg;
        }

        /// <summary>3초의 평형각이 허용 띠 안인가. 안이면 초록빛, 밖이면 붉은빛으로 그린다.</summary>
        public static bool InBand(PreviewResult p, float toleranceDeg)
        {
            return !float.IsNaN(p.theta30) && Math.Abs(p.theta30) <= toleranceDeg;
        }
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
        /// judgeSec은 판정 때까지의 시간이다 (시계공은 1.5초 만에 끝난다: 3초 뒤를 보여 주면 녹는 소품의 무게가 틀린다).
        /// 청진기 하중과 환경 토크(전차, 파도)는 정적 평형각에 넣지 않는다. 그것을 읽어 내는 것이 실력이다.
        /// </summary>
        public static PreviewResult Compute(RoundDef round, PanLayout layout, Bag bag, RunRules rules,
            RoundMods mods, float toleranceDeg, ScaleModel scratch, float judgeSec = 3f)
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
            r.startKg = scratch.PanLoadKg();
            r.xCom = c.MassTotal > 0f ? c.Sx / c.MassTotal : 0f;
            r.bossTorque = boss;
            r.playerTorque0 = c.Sx + boss;
            r.toleranceSx = Math.Abs(c.Sy) * (float)Math.Tan(toleranceDeg * Math.PI / 180.0);
            r.kGrav = ScaleGeometry.G * Math.Abs(c.Sy);
            r.kMag = c.KMag;
            r.unstable = c.KMag >= 0.8f * r.kGrav;
            r.theta15 = scratch.StaticAngleDeg(1.5f, out c);
            // 300스텝의 마지막 힘은 2.99초다. 3초에 꺼지는 전자석은 판정 내내 켜져 있다.
            // 얼음 등 연속 변화량은 원래대로 끝 시각을 쓰고 스위치만 마지막 스텝에서 읽는다.
            float lastStep = Math.Max(0f, judgeSec - ScaleGeometry.Dt);
            r.theta30 = scratch.StaticAngleDeg(judgeSec, lastStep, out c);
            r.finalKg = scratch.PanLoadKg();
            r.playerTorque30 = c.Sx + boss;
            r.forceTorque30 = c.ForceMoment / ScaleGeometry.G;
            r.magnetUncertain = scratch.HasUncertainMagnet();
            scratch.Reset();
            return r;
        }
    }
}
