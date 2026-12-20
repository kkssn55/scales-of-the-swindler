using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>t 시점의 질량 분포 요약 (명세 3.5).</summary>
    public struct Composite
    {
        public float Sx;            // Σ m·x (kg·m)
        public float Sy;            // -0.10 + Σ m·y (kg·m)
        public float Iz;            // 0.186 + Σ m·(x² + y²)
        public float TauExtra;      // 자석 토크 (N·m)
        public float ForceMoment;   // Σ x·F (N·m), cosθ를 곱하기 전
        public float MassTotal;     // 보스 추 + 소품 (kg)
        public float KMag;          // 자석의 음의 강성 (N·m/rad)
    }

    [Serializable]
    public struct RampageRoll
    {
        public int uid;
        public bool flipped;        // 자석 역극성
    }

    /// <summary>
    /// 배치된 소품을 빔에 실린 질량 분포로 계산한다 (명세 3.1). 소품은 강체가 아니다.
    /// 얼음 질량, 쥐 위치, 자석 힘을 t 시점으로 갱신해 Sx, Sy, Iz, 추가 토크를 돌려준다.
    /// </summary>
    public sealed class ScaleModel
    {
        public const int MaxPoints = RewindBuffer.MaxItems;
        const float Eps = 1e-4f;
        const float Deg2Rad = (float)(Math.PI / 180.0);
        const float Rad2Deg = (float)(180.0 / Math.PI);

        int count;
        float meltRateMul = 1f;
        RoundMods mods = RoundMods.None;
        float lastT;
        bool burned;                // 성화: 천이 타서 사라졌는가
        int moves;                  // 생물이 칸을 옮긴 횟수
        int movesHeard;             // 그중 전차가 지나가지 않을 때의 횟수 (맹인 감정사)

        readonly ItemInstance[] inst = new ItemInstance[MaxPoints];
        readonly int[] uid = new int[MaxPoints];
        readonly bool[] boss = new bool[MaxPoints];
        readonly bool[] board = new bool[MaxPoints];
        readonly bool[] living = new bool[MaxPoints];
        readonly bool[] flipped = new bool[MaxPoints];
        readonly float[] fixedMass = new float[MaxPoints];
        readonly float[] x0 = new float[MaxPoints];
        readonly float[] y = new float[MaxPoints];
        readonly float[] zRow = new float[MaxPoints];
        readonly float[] curMass = new float[MaxPoints];
        readonly float[] curX = new float[MaxPoints];

        // 쥐
        readonly bool[] walker = new bool[MaxPoints];
        readonly int[] col0 = new int[MaxPoints];
        readonly int[] col = new int[MaxPoints];
        readonly int[] fromCol = new int[MaxPoints];
        readonly int[] row = new int[MaxPoints];
        readonly int[] dir = new int[MaxPoints];
        readonly int[] nextEvent = new int[MaxPoints];
        readonly float[] interval = new float[MaxPoints];
        readonly float[] lerpSec = new float[MaxPoints];
        readonly float[] moveStart = new float[MaxPoints];
        readonly bool[] exposable = new bool[MaxPoints];
        readonly bool[] exposed0 = new bool[MaxPoints];
        readonly bool[] exposed = new bool[MaxPoints];

        readonly int[] occ0 = new int[ScaleGeometry.Columns * ScaleGeometry.Rows];
        readonly int[] occ = new int[ScaleGeometry.Columns * ScaleGeometry.Rows];
        readonly bool[] covered0 = new bool[ScaleGeometry.Columns * ScaleGeometry.Rows];
        readonly bool[] covered = new bool[ScaleGeometry.Columns * ScaleGeometry.Rows];

        public int PointCount { get { return count; } }
        public float MeltRateMul { get { return meltRateMul; } }
        public RoundMods Mods { get { return mods; } }

        /// <summary>성화에 천이 탔는가 (마지막 Evaluate 시점).</summary>
        public bool CoverBurned { get { return burned; } }

        /// <summary>생물이 칸을 옮긴 횟수 (마지막 Evaluate 시점까지).</summary>
        public int LivingMoves { get { return moves; } }

        /// <summary>전차 소리에 묻히지 않은 이동 횟수. 지하실이 아니면 LivingMoves와 같다.</summary>
        public int LivingMovesHeard { get { return movesHeard; } }

        /// <summary>1단계 호출부: 손실 속도 배율만 준다.</summary>
        public void Build(RoundDef round, IList<PlacedItem> placed, Bag bag, RunRules rules,
            RampageRoll[] rolls, float meltRateMul)
        {
            Build(round, placed, bag, rules, rolls, RoundMods.Melt(meltRateMul));
        }

        /// <param name="rolls">DealIntro에서 굴린 폭주 결과. null이면 정상 극성으로 계산한다 (프리뷰).</param>
        /// <param name="mods">이 거래의 보정값: 카운터와 환경.</param>
        public void Build(RoundDef round, IList<PlacedItem> placed, Bag bag, RunRules rules,
            RampageRoll[] rolls, RoundMods mods)
        {
            count = 0;
            this.mods = mods;
            meltRateMul = mods.meltRateMul > 0f ? mods.meltRateMul : 1f;
            for (int i = 0; i < occ0.Length; i++) { occ0[i] = -1; covered0[i] = false; }

            // 나무판: 양쪽 접시 면에 같은 판을 깐다. 무게는 상쇄되고 무게중심만 내려간다
            if (mods.boardMassKg > 0f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int p = AddPoint();
                    boss[p] = side < 0;
                    board[p] = true;
                    uid[p] = 0;
                    fixedMass[p] = mods.boardMassKg;
                    x0[p] = side * ScaleGeometry.PanCenterX;
                    y[p] = -ScaleGeometry.PanDrop;
                    zRow[p] = 0f;
                }
            }

            if (round.weights != null)
            {
                for (int i = 0; i < round.weights.Length; i++)
                {
                    BossWeight w = round.weights[i];
                    int p = AddPoint();
                    boss[p] = true;
                    uid[p] = 0;
                    fixedMass[p] = w.massKg;
                    x0[p] = -ScaleGeometry.ArmOfColumn(w.cell.x);
                    y[p] = ScaleGeometry.ComHeight(0);
                    zRow[p] = (w.cell.y - 1) * ScaleGeometry.CellSize;
                }
            }

            // 천이 덮은 칸을 먼저 모은다
            for (int i = 0; i < placed.Count; i++)
            {
                ItemDef d = DefOf(bag, placed[i].uid);
                if (d == null || !d.IsCover) continue;
                Cell3 a = placed[i].cell;
                for (int c = a.x; c < a.x + d.coverSize.x && c < ScaleGeometry.Columns; c++)
                    for (int r = a.y; r < a.y + d.coverSize.y && r < ScaleGeometry.Rows; r++)
                        covered0[Idx(c, r)] = true;
            }

            for (int i = 0; i < placed.Count; i++)
            {
                PlacedItem pl = placed[i];
                ItemDef d = DefOf(bag, pl.uid);
                if (d == null || d.IsCover) continue;
                int cols, rows;
                PanLayout.Footprint(d, pl.rotated, out cols, out rows);

                int p = AddPoint();
                uid[p] = pl.uid;
                x0[p] = ScaleGeometry.ArmOf(pl.cell.x, cols);
                y[p] = ScaleGeometry.ComHeight(pl.cell.z);
                zRow[p] = (pl.cell.y - 1 + (rows - 1) * 0.5f) * ScaleGeometry.CellSize;
                col0[p] = pl.cell.x;
                row[p] = pl.cell.y;

                if (Bag.IsCashUid(pl.uid))
                {
                    fixedMass[p] = bag.CashSackKg(Bag.CashSackIndex(pl.uid), rules);
                }
                else
                {
                    ItemInstance it = bag.Find(pl.uid);
                    inst[p] = it;
                    flipped[p] = it.IsRampage && it.Active.data.rampageFlipChance > 0f && Flipped(rolls, pl.uid);
                    exposable[p] = it.data.exposedIfUncovered;
                    exposed0[p] = exposable[p] && !covered0[Idx(pl.cell.x, pl.cell.y)];
                    living[p] = it.data.category == ItemCategory.Living;
                    ItemDef active = it.Active.data;
                    if (!it.IsFilled && active.curve == PhysicsCurve.GridWalk)
                    {
                        walker[p] = true;
                        dir[p] = pl.walkDir < 0 ? -1 : 1;
                        interval[p] = it.IsRampage && active.rampageWalkIntervalSec > 0f
                            ? active.rampageWalkIntervalSec : active.walkIntervalSec;
                        lerpSec[p] = active.walkLerpSec;
                    }
                }

                if (pl.cell.z == 0)
                    for (int c = pl.cell.x; c < pl.cell.x + cols; c++)
                        for (int r = pl.cell.y; r < pl.cell.y + rows; r++)
                            occ0[Idx(c, r)] = p;
            }
            Reset();
        }

        int AddPoint()
        {
            if (count >= MaxPoints) throw new InvalidOperationException("저울 위 소품이 " + MaxPoints + "개를 넘었다");
            int p = count++;
            inst[p] = null;
            boss[p] = false;
            board[p] = false;
            living[p] = false;
            flipped[p] = false;
            fixedMass[p] = 0f;
            walker[p] = false;
            exposable[p] = false;
            exposed0[p] = false;
            return p;
        }

        static ItemDef DefOf(Bag bag, int itemUid)
        {
            if (Bag.IsCashUid(itemUid)) return Bag.CashSackDef;
            ItemInstance it = bag.Find(itemUid);
            return it != null ? it.data : null;
        }

        static bool Flipped(RampageRoll[] rolls, int itemUid)
        {
            if (rolls == null) return false;
            for (int i = 0; i < rolls.Length; i++) if (rolls[i].uid == itemUid) return rolls[i].flipped;
            return false;
        }

        static int Idx(int c, int r) { return r * ScaleGeometry.Columns + c; }

        /// <summary>t = 0 상태로 되돌린다. 쥐가 제자리로 간다.</summary>
        public void Reset()
        {
            lastT = 0f;
            burned = false;
            moves = 0;
            movesHeard = 0;
            Array.Copy(occ0, occ, occ0.Length);
            Array.Copy(covered0, covered, covered0.Length);
            for (int p = 0; p < count; p++)
            {
                col[p] = col0[p];
                fromCol[p] = col0[p];
                nextEvent[p] = 1;
                moveStart[p] = -1f;
                exposed[p] = exposed0[p];
            }
        }

        public Composite Evaluate(float t, float thetaDeg)
        {
            if (t < lastT - 1e-5f) Reset();
            lastT = t;
            AdvanceWalkers(t);
            BurnCovers(t);

            float sx = 0f, sy = ScaleGeometry.BeamSy, iz = ScaleGeometry.BeamInertia;
            float fm = 0f, mt = 0f, kmag = 0f;
            float forceMul = mods.magnetForceMul > 0f ? mods.magnetForceMul : 1f;

            // 청진기: 1.0~2.0초 동안 플레이어 접시 B열을 0.10 kg으로 누른다
            if (mods.ProbeActive((int)Math.Round(t / ScaleGeometry.Dt)))
            {
                float pm = mods.probeMassKg, px = ScaleGeometry.PanCenterX, py = ScaleGeometry.ComHeight(0);
                sx += pm * px;
                sy += pm * py;
                iz += pm * (px * px + py * py);
                mt += pm;
            }
            for (int p = 0; p < count; p++)
            {
                ItemInstance it = inst[p];
                float m = it != null ? it.MassAt(t, meltRateMul) : fixedMass[p];
                float x = walker[p] ? WalkerX(p, t) : x0[p];
                curMass[p] = m;
                curX[p] = x;
                sx += m * x;
                sy += m * y[p];
                iz += m * (x * x + y[p] * y[p]);
                mt += m;
                if (it != null)
                {
                    float f = it.ExtraForceN(thetaDeg, flipped[p]) * forceMul;     // 나무판이면 0.4배
                    if (f != 0f)
                    {
                        ItemDef d = it.Active.data;
                        fm += x * f;
                        kmag += x * (flipped[p] ? -1f : 1f) * d.extraForceN * forceMul * -d.forceGainPerDeg * Rad2Deg;
                    }
                }
            }

            Composite c;
            c.Sx = sx;
            c.Sy = sy;
            c.Iz = iz;
            c.ForceMoment = fm;
            c.TauExtra = -fm * (float)Math.Cos(thetaDeg * Deg2Rad);
            c.MassTotal = mt;
            c.KMag = kmag;
            return c;
        }

        void AdvanceWalkers(float t)
        {
            for (int p = 0; p < count; p++)
            {
                if (!walker[p] || interval[p] <= 0f) continue;
                while (true)
                {
                    float te = nextEvent[p] * interval[p];
                    if (te > t + Eps || te >= ScaleGeometry.Steps * ScaleGeometry.Dt - Eps) break;
                    nextEvent[p]++;
                    int nc = col[p] + dir[p];
                    // 막혔거나 접시 끝이면 이번 이동을 취소하고 다음 주기에 다시 시도한다
                    if (nc < 0 || nc >= ScaleGeometry.Columns || occ[Idx(nc, row[p])] >= 0) continue;
                    occ[Idx(col[p], row[p])] = -1;
                    occ[Idx(nc, row[p])] = p;
                    fromCol[p] = col[p];
                    col[p] = nc;
                    moveStart[p] = te;
                    moves++;
                    if (!InTram(te)) movesHeard++;
                    // 천 밖 빈칸으로 나가면 노출
                    if (exposable[p] && !covered[Idx(nc, row[p])]) exposed[p] = true;
                }
            }
        }

        /// <summary>지하실에서 전차가 지나가는 1초 안인가. 그동안 맹인 감정사는 소리를 못 듣는다.</summary>
        public bool InTram(float t)
        {
            return mods.env == EnvKind.Basement && t >= mods.envT0 - Eps && t < mods.envT0 + 1f - Eps;
        }

        /// <summary>성화: 정해진 스텝에 천이 타서 사라지고, 그때부터 숨겼던 소품이 전부 드러난다.</summary>
        void BurnCovers(float t)
        {
            if (burned || mods.coverBurnStep < 0 || t < mods.coverBurnStep * ScaleGeometry.Dt - Eps) return;
            burned = true;
            for (int i = 0; i < covered.Length; i++) covered[i] = false;
            for (int p = 0; p < count; p++) if (exposable[p]) exposed[p] = true;
        }

        /// <summary>
        /// 환경 토크 (2단계 명세 2.5). 스텝 루프의 tau에 더한다.
        /// 지하실: 전차가 지나가는 1초 동안 0.4 × sin(2π(t − t0)) N·m.
        /// 밀수선: 바닥이 φ(t) = 2° × sin(2πt ÷ 4 + ψ)만큼 기운 중력 토크에서 평지 중력 토크를 뺀 값.
        /// </summary>
        public float EnvTorque(float t, Composite c, float thetaRad)
        {
            switch (mods.env)
            {
                case EnvKind.Basement:
                {
                    float u = t - mods.envT0;
                    return (u >= 0f && u < 1f) ? TramTorqueNm * (float)Math.Sin(2.0 * Math.PI * u) : 0f;
                }
                case EnvKind.Ship:
                {
                    float phi = FloorTiltRad(t, mods.envPhase);
                    return -ScaleGeometry.G * (c.Sx * ((float)Math.Cos(thetaRad + phi) - (float)Math.Cos(thetaRad))
                                             - c.Sy * ((float)Math.Sin(thetaRad + phi) - (float)Math.Sin(thetaRad)));
                }
                default:
                    return 0f;
            }
        }

        public const float TramTorqueNm = 0.4f;
        public const float ShipTiltDeg = 2f;
        public const float ShipPeriodSec = 4f;

        /// <summary>밀수선 바닥 기울기 φ(t) (rad).</summary>
        public static float FloorTiltRad(float t, float phase)
        {
            return ShipTiltDeg * Deg2Rad * (float)Math.Sin(2.0 * Math.PI * t / ShipPeriodSec + phase);
        }

        float WalkerX(int p, float t)
        {
            float to = ScaleGeometry.ArmOfColumn(col[p]);
            if (moveStart[p] < 0f || lerpSec[p] <= 0f) return to;
            float k = (t - moveStart[p]) / lerpSec[p];
            if (k >= 1f) return to;
            if (k < 0f) k = 0f;
            float from = ScaleGeometry.ArmOfColumn(fromCol[p]);
            return from + (to - from) * k;
        }

        /// <summary>정적 평형각 θ*(t) (도). 자석 힘이 각도에 따라 달라서 0에서 시작해 3회 반복 대입한다.</summary>
        public float StaticAngleDeg(float t, out Composite composite)
        {
            float th = 0f;
            composite = default(Composite);
            for (int k = 0; k < 3; k++)
            {
                composite = Evaluate(t, th);
                th = (float)Math.Atan((composite.Sx + composite.ForceMoment / ScaleGeometry.G) / composite.Sy) * Rad2Deg;
            }
            return th;
        }

        /// <summary>노출된 소품 수. 천이 벗겨졌으면 숨겨야 하는 소품 전부.</summary>
        public int CountExposed(bool clothStripped)
        {
            int n = 0;
            for (int p = 0; p < count; p++)
                if (exposable[p] && (clothStripped || exposed[p])) n++;
            return n;
        }

        /// <summary>노출된 소품 중 생물의 수 (광신도는 생물 노출을 더 무겁게 본다).</summary>
        public int CountExposedLiving(bool clothStripped)
        {
            int n = 0;
            for (int p = 0; p < count; p++)
                if (exposable[p] && living[p] && (clothStripped || exposed[p])) n++;
            return n;
        }

        /// <summary>
        /// 청진기 탐지: 두 시각 사이에 질량이 변하는 속 아이템의 수 (얼음 심 금괴).
        /// 속이 빈 틀이나 납 심은 소리가 나지 않는다.
        /// </summary>
        public int CountChangingCores(float tFrom, float tTo)
        {
            int n = 0;
            for (int p = 0; p < count; p++)
            {
                ItemInstance it = inst[p];
                if (it == null || it.core == null) continue;
                if (Math.Abs(it.CoreMassAt(tFrom, meltRateMul) - it.CoreMassAt(tTo, meltRateMul)) > Eps) n++;
            }
            return n;
        }

        public bool HasUncertainMagnet()
        {
            for (int p = 0; p < count; p++)
            {
                ItemInstance it = inst[p];
                if (it != null && it.IsRampage && it.Active.data.rampageFlipChance > 0f) return true;
            }
            return false;
        }

        public int UidOf(int point) { return uid[point]; }
        public bool IsBossPoint(int point) { return boss[point]; }
        public bool IsBoardPoint(int point) { return board[point]; }

        /// <summary>마지막 Evaluate 시점의 소품 상태. 빔 로컬 좌표 (x: 피벗에서의 거리, y: 높이, z: 행).</summary>
        public void GetFrame(int point, out ItemFrame frame)
        {
            frame.mass = curMass[point];
            frame.localPos = new Vec3f(curX[point], y[point], zRow[point]);
            byte flags = 0;
            if (inst[point] != null && curMass[point] <= 0f) flags |= ItemFrame.Hidden;
            if (exposed[point]) flags |= ItemFrame.Exposed;
            if (flipped[point]) flags |= ItemFrame.Flipped;
            if (boss[point]) flags |= ItemFrame.Boss;
            frame.flags = flags;
        }
    }
}
