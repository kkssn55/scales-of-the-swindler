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
        public float Impulse;       // 이 스텝에 한 번 들어가는 각충격 (N·m·s): 화약, 두꺼비 착지
    }

    /// <summary>
    /// DealIntro에서 소품마다 굴려 둔 폭주 주사위. 되감아도 다시 굴리지 않는다.
    /// flipped는 1단계의 자석 역극성이고, u0~u2는 2단계 소품이 쓰는 0~1 난수다 (겉, 속 1, 속 2).
    /// rolled가 false면 u 값은 쓰지 않는다 (테스트가 flipped만 채워 넘길 때).
    /// </summary>
    [Serializable]
    public struct RampageRoll
    {
        public int uid;
        public bool flipped;        // 자석 역극성 (속 아이템이 있으면 첫 속 아이템 기준)
        public bool rolled;
        public float u0;
        public float u1;
        public float u2;

        public float U(int part) { return part == 0 ? u0 : (part == 1 ? u1 : u2); }
    }

    /// <summary>
    /// 배치된 소품을 빔에 실린 질량 분포로 계산한다 (명세 3.1). 소품은 강체가 아니다.
    /// 얼음 질량, 생물 위치, 자석 힘, 폭발을 t 시점으로 갱신해 Sx, Sy, Iz, 추가 토크, 각충격을 돌려준다.
    /// 겉 소품과 속 아이템은 같은 자리의 점 여러 개로 푼다: 속 아이템마다 자기 곡선과 폭주를 따로 가진다.
    /// 인접 효과(달군 쇳덩이, 냉각 스프레이, 쇠 받침, 염산, 스펀지, 뱀)는 겉 소품끼리만 주고받는다 (2단계 명세 1.3).
    /// </summary>
    public sealed class ScaleModel
    {
        public const int MaxPoints = RewindBuffer.MaxItems;
        public const float LossMulCap = 6f;             // 손실 속도 배율의 상한 (2단계 명세 1.1)
        const int MaxCovers = 6;
        const float Eps = 1e-4f;
        const float Never = float.MaxValue;
        const float Deg2Rad = (float)(Math.PI / 180.0);
        const float Rad2Deg = (float)(180.0 / Math.PI);
        const int Cells = ScaleGeometry.Columns * ScaleGeometry.Rows;

        // 이동 방식
        const byte MoveNone = 0, MoveWalk = 1, MoveBounce = 2, MoveSlide = 3, MoveJump = 4, MoveShift = 5;

        int count;
        float meltRateMul = 1f;
        RoundMods mods = RoundMods.None;
        float lastT;
        int moves;                  // 생물이 칸을 옮긴 횟수
        int movesHeard;             // 그중 전차가 지나가지 않을 때의 횟수 (맹인 감정사)

        // ───── 점 ─────
        readonly ItemInstance[] inst = new ItemInstance[MaxPoints];     // 이 점의 부품 (겉 또는 속). 보스 추, 판, 현금은 null
        readonly int[] uid = new int[MaxPoints];
        readonly int[] owner = new int[MaxPoints];                      // 속 아이템이면 겉 소품의 점 번호
        readonly bool[] boss = new bool[MaxPoints];
        readonly bool[] board = new bool[MaxPoints];
        readonly bool[] core = new bool[MaxPoints];
        readonly bool[] rampage = new bool[MaxPoints];
        readonly float[] baseMass = new float[MaxPoints];
        readonly float[] x0 = new float[MaxPoints];
        readonly float[] y = new float[MaxPoints];
        readonly float[] zRow = new float[MaxPoints];
        readonly float[] curMass = new float[MaxPoints];
        readonly float[] curX = new float[MaxPoints];
        internal bool TouchPan;
        internal int StrikeStep;
        internal float StrikeSpeed;
        readonly float[] meltLost = new float[MaxPoints];               // 이번 Evaluate에서 녹아 없어진 양 (스펀지가 읽는다)

        // 무게 변화
        readonly float[] lossMul = new float[MaxPoints];
        readonly float[] acidRate = new float[MaxPoints];
        readonly float[] zeroAt = new float[MaxPoints];         // 이 시각부터 무게 0 (화약 옆의 얼음)
        readonly float[] blastAt = new float[MaxPoints];        // 화약이 터지는 시각

        // 힘
        readonly float[] f0 = new float[MaxPoints];
        readonly float[] gain = new float[MaxPoints];
        readonly float[] gainMin = new float[MaxPoints];
        readonly float[] gainMax = new float[MaxPoints];
        readonly float[] tOn = new float[MaxPoints];
        readonly float[] tOff = new float[MaxPoints];
        readonly bool[] flipped = new bool[MaxPoints];
        readonly bool[] uncertain = new bool[MaxPoints];                // 폭주로 극성이 뒤집힐 수 있는 자석

        // 각충격
        readonly int[] impStep0 = new int[MaxPoints];                   // 화약: 처음부터 정해진 스텝
        readonly int[] impStep = new int[MaxPoints];                    // 두꺼비: 점프한 스텝
        readonly float[] impJ = new float[MaxPoints];

        // 이동
        readonly byte[] move = new byte[MaxPoints];
        readonly int[] col0 = new int[MaxPoints];
        readonly int[] col = new int[MaxPoints];
        readonly int[] fromCol = new int[MaxPoints];
        readonly int[] row = new int[MaxPoints];
        readonly int[] span = new int[MaxPoints];                       // 열 방향 점유 칸 수
        readonly int[] dir0 = new int[MaxPoints];
        readonly int[] dir = new int[MaxPoints];
        readonly int[] nextEvent = new int[MaxPoints];
        readonly float[] interval = new float[MaxPoints];
        readonly float[] lerpSec = new float[MaxPoints];
        readonly float[] moveStart = new float[MaxPoints];
        readonly float[] moveAt = new float[MaxPoints];                 // 점프, 전진 시각
        readonly bool[] frozen = new bool[MaxPoints];                   // 폭주한 냉각 스프레이 옆의 생물
        readonly bool[] held0 = new bool[MaxPoints];
        readonly bool[] held = new bool[MaxPoints];                     // 뱀 옆 칸에 들어가 멈춘 생물
        readonly bool[] moved = new bool[MaxPoints];                    // 한 번만 움직이는 것 (점프, 전진, 달팽이)

        // 노출과 수량
        readonly bool[] exposable = new bool[MaxPoints];
        readonly bool[] exposed = new bool[MaxPoints];
        readonly bool[] living = new bool[MaxPoints];
        readonly bool[] contraband = new bool[MaxPoints];
        readonly float[] revealAt = new float[MaxPoints];               // 유령 추: 드러나는 시각
        readonly int[] bars = new int[MaxPoints];
        readonly int[] cellMask0 = new int[MaxPoints];                  // 차지한 칸 (1층 기준 9비트)
        readonly int[] cellMask = new int[MaxPoints];
        readonly int[] layer = new int[MaxPoints];

        // 스펀지
        readonly bool[] sponge = new bool[MaxPoints];
        readonly float[] spongeFactor = new float[MaxPoints];
        readonly long[] spongeLinks = new long[MaxPoints];             // 인접한 얼음 점의 비트

        // 덮개와 연막
        int coverCount;
        readonly int[] coverMask = new int[MaxCovers];
        readonly float[] coverBurnAt = new float[MaxCovers];
        readonly int[] coverUid = new int[MaxCovers];
        int smokeCount;
        readonly int[] smokeMask = new int[MaxCovers];
        readonly float[] smokeEndAt = new float[MaxCovers];
        readonly int[] smokeUid = new int[MaxCovers];
        int coveredBits;            // 지금 덮개가 가린 칸
        int smokedBits;             // 지금 연막이 가린 칸
        int snakeHoldBits;          // 뱀 옆 칸
        bool anyBurned;

        readonly int[] occ0 = new int[Cells];
        readonly int[] occ = new int[Cells];
        // 직군: 도굴꾼이 던진 소품은 보스 접시의 격자에서 움직인다
        readonly int[] occB0 = new int[Cells];
        readonly int[] occB = new int[Cells];
        readonly bool[] thrown = new bool[MaxPoints];
        readonly float[] appearAt = new float[MaxPoints];       // 이 시각 전에는 저울에 없다 (던진 소품)
        readonly bool[] burning = new bool[MaxPoints];          // 방화범이 태우는 소품과 그 속
        int landStep = -1;                                      // 던진 소품이 착지하는 스텝

        public int PointCount { get { return count; } }
        public float MeltRateMul { get { return meltRateMul; } }
        public RoundMods Mods { get { return mods; } }

        /// <summary>성화나 폭주한 달군 쇳덩이에 덮개가 탔는가 (마지막 Evaluate 시점).</summary>
        public bool CoverBurned { get { return anyBurned; } }

        /// <summary>생물이 칸을 옮긴 횟수 (마지막 Evaluate 시점까지).</summary>
        public int LivingMoves { get { return moves; } }

        /// <summary>전차 소리에 묻히지 않은 이동 횟수. 지하실이 아니면 LivingMoves와 같다.</summary>
        public int LivingMovesHeard { get { return movesHeard; } }

        Animal hook;
        int hookStart, lidStep, emptyStep;
        internal void Hook(Animal kind, int at)
        {
            hook = kind;
            hookStart = at;
        }
        internal void CloseLid(int at) { lidStep = at; }
        // One escape empties the pan and the case. Keep the brass ballast,
        // but don't remove a loose animal until the first *resumed* solver step.
        // Inspecting the current frame or waiting for a reply changes no mass.
        internal int EmptyCase(int at)
        {
            emptyStep = at;
            float loose = 0f;
            for (int p = 0; p < count; p++)
                if (living[p] && !core[p]) loose += curMass[p];
            return (int)Math.Round(loose * 1000f);
        }

        // The case swings on its own hook. Both solvers, including a repair
        // replay after a non-finite sample, see the same timeline.
        /// <summary>1단계 호출부: 손실 속도 배율만 준다.</summary>
        public void Build(RoundDef round, IList<PlacedItem> placed, Bag bag, RunRules rules,
            RampageRoll[] rolls, float meltRateMul)
        {
            Build(round, placed, bag, rules, rolls, RoundMods.Melt(meltRateMul));
        }

        /// <param name="rolls">DealIntro에서 굴린 폭주 결과. null이면 정상 극성과 설정한 시각 그대로 계산한다 (프리뷰).</param>
        /// <param name="mods">이 거래의 보정값: 카운터와 환경.</param>
        public void Build(RoundDef round, IList<PlacedItem> placed, Bag bag, RunRules rules,
            RampageRoll[] rolls, RoundMods mods)
        {
            Hook(mods.hook, 0);
            lidStep = emptyStep = int.MaxValue;
            TouchPan = false;
            StrikeStep = -1;
            StrikeSpeed = 0;
            count = 0;
            coverCount = 0;
            smokeCount = 0;
            snakeHoldBits = 0;
            this.mods = mods;
            meltRateMul = mods.meltRateMul > 0f ? mods.meltRateMul : 1f;
            for (int i = 0; i < Cells; i++) { occ0[i] = -1; occB0[i] = -1; }
            landStep = -1;

            // 나무판: 양쪽 접시 면에 같은 판을 깐다. 무게는 상쇄되고 무게중심만 내려간다
            if (mods.boardMassKg > 0f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int p = AddPoint();
                    boss[p] = side < 0;
                    board[p] = true;
                    baseMass[p] = mods.boardMassKg;
                    x0[p] = side * ScaleGeometry.PanCenterX;
                    y[p] = -ScaleGeometry.PanDrop;
                }
            }

            if (round.weights != null)
            {
                for (int i = 0; i < round.weights.Length; i++)
                {
                    BossWeight w = round.weights[i];
                    int p = AddPoint();
                    boss[p] = true;
                    baseMass[p] = w.massKg;
                    x0[p] = -ScaleGeometry.ArmOfColumn(w.cell.x);
                    y[p] = ScaleGeometry.ComHeight(0);
                    zRow[p] = (w.cell.y - 1) * ScaleGeometry.CellSize;
                    if (w.cell.x >= 0 && w.cell.x < ScaleGeometry.Columns && w.cell.y >= 0 && w.cell.y < ScaleGeometry.Rows)
                        occB0[Idx(w.cell.x, w.cell.y)] = p;
                }
            }

            // 덮개(천, 융단)가 가리는 칸을 먼저 모은다. 성화가 켜져 있으면 정해진 스텝에 전부 탄다
            for (int i = 0; i < placed.Count; i++)
            {
                ItemDef d = DefOf(bag, placed[i].uid);
                if (d == null || !d.IsCover || coverCount >= MaxCovers) continue;
                Cell3 a = placed[i].cell;
                coverMask[coverCount] = RectMask(a.x, a.y, d.coverSize.x, d.coverSize.y);
                coverUid[coverCount] = placed[i].uid;
                coverBurnAt[coverCount] = mods.coverBurnStep >= 0 ? mods.coverBurnStep * ScaleGeometry.Dt : Never;
                // 방화범이 태우는 덮개는 다 탈 때(2.0초)까지만 가린다
                if (mods.burnUid != 0 && placed[i].uid == mods.burnUid && coverBurnAt[coverCount] > mods.burnSec)
                    coverBurnAt[coverCount] = mods.burnSec;
                coverCount++;
            }

            for (int i = 0; i < placed.Count; i++)
            {
                PlacedItem pl = placed[i];
                ItemDef d = DefOf(bag, pl.uid);
                if (d == null || d.IsCover) continue;
                int cols, rows;
                PanLayout.Footprint(d, pl.rotated, out cols, out rows);
                bool hang = pl.cell.z == PlacedItem.HangLayer;

                int p = AddPoint();
                uid[p] = pl.uid;
                x0[p] = hang ? ScaleGeometry.ArmOfColumn(pl.cell.x) : ScaleGeometry.ArmOf(pl.cell.x, cols);
                zRow[p] = (pl.cell.y - 1 + (rows - 1) * 0.5f) * ScaleGeometry.CellSize;
                col0[p] = pl.cell.x;
                row[p] = pl.cell.y;
                span[p] = cols;
                layer[p] = pl.cell.z;
                dir0[p] = pl.walkDir < 0 ? -1 : 1;
                cellMask0[p] = hang ? 0 : RectMask(pl.cell.x, pl.cell.y, cols, rows);
                if (hang) y[p] = d.hangY;
                else if (d.tall) y[p] = (ScaleGeometry.ComHeight(0) + ScaleGeometry.ComHeight(1)) * 0.5f;
                else y[p] = ScaleGeometry.ComHeight(pl.cell.z);

                if (Bag.IsCashUid(pl.uid))
                {
                    baseMass[p] = bag.CashSackKg(Bag.CashSackIndex(pl.uid), rules);
                }
                else
                {
                    ItemInstance it = bag.Find(pl.uid);
                    SetupPart(p, it, 0, it.core == null, pl, rolls);
                    if (hang && rampage[p]) y[p] = d.rampageHangY;
                    for (int k = 0; k < 2; k++)
                    {
                        ItemInstance c = it.CoreAt(k);
                        if (c == null) continue;
                        int q = AddPoint();
                        uid[q] = pl.uid;
                        owner[q] = p;
                        core[q] = true;
                        x0[q] = x0[p];
                        y[q] = y[p];
                        zRow[q] = zRow[p];
                        layer[q] = layer[p];
                        SetupPart(q, c, k + 1, k == 0, pl, rolls);
                    }
                }

                if (pl.cell.z == 0)
                    for (int c = pl.cell.x; c < pl.cell.x + cols; c++)
                        for (int r = pl.cell.y; r < pl.cell.y + rows; r++)
                            occ0[Idx(c, r)] = p;
            }

            if (mods.burnUid != 0)
                for (int p = 0; p < count; p++)
                    if (uid[p] == mods.burnUid && !boss[p]) burning[p] = true;
            if (mods.throwUid != 0) AddThrown(bag, rolls);

            ApplyBurnAdjacency();
            ApplyAdjacency();
            FinishLossMultipliers();
            Reset();
        }

        /// <summary>
        /// 도굴꾼 (2단계 명세 3.2): 던진 소품은 T에 보스 접시의 그 칸에 생긴다. 그 전에는 무게가 없다.
        /// 생물은 보스 접시의 격자에서 자기 곡선대로 움직이고, 화약과 두꺼비의 각충격은 보스 쪽을 누른다.
        /// 은폐, 노출, 인접 효과는 보스 접시에서 따지지 않는다.
        /// </summary>
        void AddThrown(Bag bag, RampageRoll[] rolls)
        {
            ItemInstance it = bag.Find(mods.throwUid);
            if (it == null) return;
            int c = mods.throwCol, r = mods.throwRow;
            if (c < 0 || c >= ScaleGeometry.Columns || r < 0 || r >= ScaleGeometry.Rows || occB0[Idx(c, r)] >= 0) return;
            var pl = new PlacedItem { uid = it.uid, onBossPan = true, cell = new Cell3(c, r, 0), walkDir = 1 };
            int smokeBefore = smokeCount;
            int p = AddPoint();
            SetupThrownPoint(p, it, c, r);
            SetupPart(p, it, 0, it.core == null, pl, rolls);
            for (int k = 0; k < 2; k++)
            {
                ItemInstance core1 = it.CoreAt(k);
                if (core1 == null) continue;
                int q = AddPoint();
                SetupThrownPoint(q, it, c, r);
                owner[q] = p;
                core[q] = true;
                SetupPart(q, core1, k + 1, k == 0, pl, rolls);
            }
            smokeCount = smokeBefore;                   // 보스 접시의 연막은 아무것도 가리지 않는다
            for (int q = p; q < count; q++)
            {
                exposable[q] = false;
                sponge[q] = false;
                if (inst[q].data.kind == ItemKind.Toad) impJ[q] = -impJ[q];    // 착지가 제 접시(보스 쪽)를 누른다. 화약은 x0의 부호로 이미 맞다
                if (move[q] != MoveNone && q != p) move[q] = MoveNone;
            }
            occB0[Idx(c, r)] = p;
            landStep = (int)Math.Round(mods.throwT / ScaleGeometry.Dt);
        }

        void SetupThrownPoint(int p, ItemInstance it, int c, int r)
        {
            uid[p] = it.uid;
            boss[p] = true;
            thrown[p] = true;
            appearAt[p] = mods.throwT;
            x0[p] = -ScaleGeometry.ArmOfColumn(c);
            y[p] = ScaleGeometry.ComHeight(0);
            zRow[p] = (r - 1) * ScaleGeometry.CellSize;
            col0[p] = c;
            row[p] = r;
            span[p] = 1;
            layer[p] = 0;
            dir0[p] = 1;
            cellMask0[p] = 0;
        }

        /// <summary>
        /// 방화범 (2단계 명세 3.2): 타는 소품 옆의 얼음류는 손실 2배, 옆의 천·융단은 1.5초에 타고, 옆의 화약은 0초에 터진다.
        /// 타는 것이 덮개면 덮개가 가린 칸과 그 둘레가 "옆"이다.
        /// </summary>
        void ApplyBurnAdjacency()
        {
            if (mods.burnUid == 0) return;
            int own = 0, ownLayer = 0;
            bool isCover = false;
            for (int k = 0; k < coverCount; k++)
                if (coverUid[k] == mods.burnUid) { own = coverMask[k]; isCover = true; }
            for (int p = 0; p < count; p++)
                if (burning[p] && !core[p]) { own = cellMask0[p]; ownLayer = layer[p]; }
            if (own == 0) return;                       // 접시 밑 고리의 추: 옆이 없다
            int around = Dilate(own) | own;
            for (int k = 0; k < coverCount; k++)
                if (coverUid[k] != mods.burnUid && (coverMask[k] & around) != 0 && coverBurnAt[k] > mods.burnCoverSec)
                    coverBurnAt[k] = mods.burnCoverSec;
            for (int b = 0; b < count; b++)
            {
                ItemInstance ib = inst[b];
                if (ib == null || core[b] || burning[b] || boss[b] || (cellMask0[b] & around) == 0) continue;
                if (!isCover && layer[b] != ownLayer && !ib.data.tall) continue;
                if (ib.data.meltsFromHeat) lossMul[b] *= 2f;
                if (ib.data.kind == ItemKind.Gunpowder)
                {
                    blastAt[b] = 0f;
                    impStep0[b] = 0;
                }
            }
        }

        int AddPoint()
        {
            if (count >= MaxPoints) throw new InvalidOperationException("저울 위 소품이 " + MaxPoints + "개를 넘었다");
            int p = count++;
            inst[p] = null;
            uid[p] = 0;
            owner[p] = p;
            boss[p] = board[p] = core[p] = rampage[p] = false;
            baseMass[p] = 0f;
            zRow[p] = 0f;
            lossMul[p] = 1f;
            acidRate[p] = 0f;
            zeroAt[p] = Never;
            blastAt[p] = Never;
            f0[p] = 0f;
            gain[p] = 0f;
            gainMin[p] = 1f;
            gainMax[p] = 1f;
            tOn[p] = 0f;
            tOff[p] = Never;
            flipped[p] = uncertain[p] = false;
            impStep0[p] = -1;
            impJ[p] = 0f;
            move[p] = MoveNone;
            col0[p] = row[p] = 0;
            span[p] = 1;
            dir0[p] = 1;
            interval[p] = lerpSec[p] = 0f;
            moveAt[p] = Never;
            frozen[p] = held0[p] = false;
            exposable[p] = living[p] = contraband[p] = false;
            revealAt[p] = 0f;
            bars[p] = 0;
            cellMask0[p] = 0;
            layer[p] = 0;
            sponge[p] = false;
            spongeFactor[p] = 0f;
            spongeLinks[p] = 0L;
            thrown[p] = burning[p] = false;
            appearAt[p] = -1f;
            return p;
        }

        /// <summary>부품 하나(겉 또는 속)의 곡선, 힘, 이동, 폭주를 점에 적는다.</summary>
        void SetupPart(int p, ItemInstance part, int partIndex, bool activePart, PlacedItem pl, RampageRoll[] rolls)
        {
            ItemDef d = part.data;
            inst[p] = part;
            baseMass[p] = d.massCountsOnScale ? part.OwnMassKg : 0f;
            rampage[p] = part.PartRampage;
            contraband[p] = d.contraband;
            bool rolled;
            bool legacyFlip;
            float u = Roll(rolls, pl.uid, partIndex, activePart, out rolled, out legacyFlip);

            // 자석류
            if (d.IsMagnet)
            {
                f0[p] = d.extraForceN;
                gain[p] = d.forceGainPerDeg;
                gainMin[p] = d.forceGainMin;
                gainMax[p] = d.forceGainMax;
                if (rampage[p] && d.rampageFlipChance > 0f)
                {
                    uncertain[p] = true;
                    flipped[p] = legacyFlip || (rolled && u < d.rampageFlipChance);
                }
                if (d.kind == ItemKind.Electromagnet)
                {
                    // 설정 구간 동안만 당긴다. 폭주면 켜지는 시각이 늦다
                    tOn[p] = part.Timer + (rampage[p] ? d.rampageTimerShift : 0f);
                    tOff[p] = part.Timer2;
                }
            }
            else if (d.kind == ItemKind.IronPlate && rampage[p])
            {
                // 스스로 자화되어 당긴다 (각도 이득 포함)
                f0[p] = d.rampageForceN;
                gain[p] = d.forceGainPerDeg;
                gainMin[p] = d.forceGainMin;
                gainMax[p] = d.forceGainMax;
            }

            if (d.kind == ItemKind.Gunpowder)
            {
                // 설정한 시각에 폭발한다. 폭주면 0.5초 빨라지거나 늦어진다 (반반)
                float t = part.Timer;
                if (rampage[p] && rolled) t += u < 0.5f ? -d.rampageTimerShift : d.rampageTimerShift;
                if (t < 0f) t = 0f;
                // 화약 자신의 무게는 터진 뒤에도 접시에 남는 것으로 계산한다 (README '2단계에서 정한 것' 참고)
                blastAt[p] = t;
                impStep0[p] = (int)Math.Round(t / ScaleGeometry.Dt);
                // 자기 접시를 누르는 방향: 플레이어 쪽은 θ가 줄어드는 쪽
                impJ[p] = -d.impulseNms * (x0[p] / ScaleGeometry.PanCenterX);
            }
            if (d.kind == ItemKind.Acid && core[p])
                acidRate[p] = d.acidRatePerSec * (rampage[p] ? 2f : 1f);

            if (core[p]) return;        // 아래는 겉 소품만: 이동, 노출, 수량, 인접 효과의 준비

            living[p] = d.category == ItemCategory.Living;
            bars[p] = d.Bars;
            exposable[p] = d.exposedIfUncovered;
            if (d.kind == ItemKind.Ghost)
            {
                // 투명해서 천 없이도 노출이 아니다. 성화가 켜져 있으면 처음부터, 폭주면 30% 확률로 1.5초에 드러난다
                exposable[p] = true;
                revealAt[p] = Never;
                if (mods.ghostRevealed) revealAt[p] = 0f;
                else if (rampage[p] && rolled && u < d.rampageChance) revealAt[p] = d.rampageRevealSec;
            }
            if (d.kind == ItemKind.Smoke && pl.cell.z == 0 && smokeCount < MaxCovers && !mods.smokeDisabled)
            {
                smokeUid[smokeCount] = pl.uid;
                smokeMask[smokeCount] = RectMask(pl.cell.x - d.smokeRadius, pl.cell.y - d.smokeRadius,
                    2 * d.smokeRadius + 1, 2 * d.smokeRadius + 1);
                smokeEndAt[smokeCount] = rampage[p] ? d.rampageRevealSec : Never;
                smokeCount++;
            }
            if (d.kind == ItemKind.Sponge)
            {
                sponge[p] = true;
                spongeFactor[p] = rampage[p] ? d.rampageAbsorbFactor : d.absorbFactor;
            }

            // 이동하는 생물
            if (pl.cell.z != 0) return;
            if (d.curve == PhysicsCurve.GridWalk)
            {
                move[p] = d.kind == ItemKind.Crab ? MoveBounce : MoveWalk;
                interval[p] = rampage[p] && d.rampageWalkIntervalSec > 0f ? d.rampageWalkIntervalSec : d.walkIntervalSec;
                lerpSec[p] = d.walkLerpSec;
            }
            else if (d.kind == ItemKind.Snail)
            {
                move[p] = MoveSlide;
            }
            else if (d.kind == ItemKind.Toad)
            {
                move[p] = MoveJump;
                lerpSec[p] = d.walkLerpSec;
                moveAt[p] = d.jumpAtSec;
                if (rampage[p] && rolled) moveAt[p] = d.jumpAtSec + (u < 0.5f ? -d.rampageTimerShift : d.rampageTimerShift);
                impJ[p] = -d.impulseNms;
            }
            else if (d.kind == ItemKind.Snake && rampage[p] && span[p] > 1)
            {
                // 폭주: 1.5초에 머리 방향으로 1칸 전진한다. 가로로 놓았을 때만 팔 길이가 바뀐다
                move[p] = MoveShift;
                lerpSec[p] = d.walkLerpSec;
                moveAt[p] = d.rampageRevealSec;
            }
        }

        /// <summary>
        /// 소품 uid의 주사위. rolled면 0~1 난수를 돌려준다. legacyFlip은 1단계식 flipped 값이다.
        /// 프리뷰(rolls가 null)와 주사위가 없는 소품은 아무 폭주 확률도 터지지 않는다.
        /// </summary>
        static float Roll(RampageRoll[] rolls, int itemUid, int partIndex, bool activePart, out bool rolled, out bool legacyFlip)
        {
            rolled = false;
            legacyFlip = false;
            if (rolls == null) return 1f;
            for (int i = 0; i < rolls.Length; i++)
            {
                if (rolls[i].uid != itemUid) continue;
                legacyFlip = activePart && rolls[i].flipped && !rolls[i].rolled;
                rolled = rolls[i].rolled;
                return rolled ? rolls[i].U(partIndex) : 1f;
            }
            return 1f;
        }

        /// <summary>겉 소품끼리의 인접 효과 (같은 층의 상하좌우). 속 아이템은 주지도 받지도 않는다.</summary>
        void ApplyAdjacency()
        {
            for (int a = 0; a < count; a++)
            {
                ItemInstance ia = inst[a];
                if (ia == null || core[a] || cellMask0[a] == 0) continue;
                ItemDef da = ia.data;
                if (da.kind == ItemKind.None) continue;
                int around = Dilate(cellMask0[a]) & ~cellMask0[a];

                if (da.kind == ItemKind.Snake) snakeHoldBits |= around;
                if (da.kind == ItemKind.HotIron && rampage[a])
                {
                    // 인접한 천·융단이 1.5초에 탄다
                    for (int k = 0; k < coverCount; k++)
                        if ((coverMask[k] & (around | cellMask0[a])) != 0 && coverBurnAt[k] > da.rampageRevealSec)
                            coverBurnAt[k] = da.rampageRevealSec;
                }

                for (int b = 0; b < count; b++)
                {
                    ItemInstance ib = inst[b];
                    if (b == a || ib == null || core[b] || (cellMask0[b] & around) == 0 || !SameLayer(a, b)) continue;
                    ItemDef db = ib.data;
                    switch (da.kind)
                    {
                        case ItemKind.HotIron:
                            if (db.meltsFromHeat) lossMul[b] *= 2f;
                            break;
                        case ItemKind.Coolant:
                            if (db.meltsFromHeat) lossMul[b] = -Math.Abs(lossMul[b]);      // 음수로 표시해 두고 마지막에 정리한다
                            if (rampage[a] && living[b]) frozen[b] = true;
                            break;
                        case ItemKind.IronPlate:
                            if (db.IsMagnet) { gain[b] = 0f; gainMin[b] = 1f; gainMax[b] = 1f; }
                            break;
                        case ItemKind.Acid:
                            acidRate[b] += da.acidAuraRatePerSec * (rampage[a] ? 2f : 1f);
                            break;
                        case ItemKind.Sponge:
                            if (db.absorbable) spongeLinks[a] |= 1L << b;
                            break;
                        case ItemKind.Gunpowder:
                            if (db.meltsFromHeat && blastAt[a] < zeroAt[b]) zeroAt[b] = blastAt[a];
                            break;
                        case ItemKind.MilitaryMagnet:
                            if (flipped[a] && db.IsMagnet) flipped[b] = !flipped[b];
                            break;
                    }
                }
            }
            // 뱀 옆 칸에서 시작한 생물은 처음부터 멈춰 있다
            for (int p = 0; p < count; p++)
                held0[p] = move[p] != MoveNone && inst[p].data.kind != ItemKind.Snake && (cellMask0[p] & snakeHoldBits) != 0;
        }

        bool SameLayer(int a, int b)
        {
            if (layer[a] == layer[b]) return true;
            // 대형 틀은 두 층을 다 차지한다
            return (inst[a].data.tall && layer[a] == 0) || (inst[b].data.tall && layer[b] == 0);
        }

        /// <summary>
        /// 손실 속도 배율을 확정한다: 카운터 배율 × 달군 쇳덩이 2배, 상한 6배.
        /// 냉각 스프레이 옆이면 0, 백열등이나 성화가 켜져 있으면 기본 속도(1배)까지만 낮춘다.
        /// </summary>
        void FinishLossMultipliers()
        {
            for (int p = 0; p < count; p++)
            {
                if (inst[p] == null) continue;
                bool cooled = lossMul[p] < 0f;
                float m = Math.Abs(lossMul[p]) * meltRateMul;
                if (m > LossMulCap) m = LossMulCap;
                if (cooled) m = meltRateMul > 1f ? 1f : 0f;
                lossMul[p] = m;
            }
        }

        static ItemDef DefOf(Bag bag, int itemUid)
        {
            if (Bag.IsCashUid(itemUid)) return Bag.CashSackDef;
            ItemInstance it = bag.Find(itemUid);
            return it != null ? it.data : null;
        }

        static int Idx(int c, int r) { return r * ScaleGeometry.Columns + c; }

        /// <summary>칸 사각형의 비트. 접시 밖으로 나간 부분은 잘린다.</summary>
        static int RectMask(int c0, int r0, int cols, int rows)
        {
            int m = 0;
            for (int c = c0; c < c0 + cols; c++)
                for (int r = r0; r < r0 + rows; r++)
                    if (c >= 0 && c < ScaleGeometry.Columns && r >= 0 && r < ScaleGeometry.Rows) m |= 1 << Idx(c, r);
            return m;
        }

        /// <summary>상하좌우로 한 칸 넓힌 비트.</summary>
        static int Dilate(int mask)
        {
            int m = mask;
            for (int i = 0; i < Cells; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                int c = i % ScaleGeometry.Columns, r = i / ScaleGeometry.Columns;
                if (c > 0) m |= 1 << Idx(c - 1, r);
                if (c < ScaleGeometry.Columns - 1) m |= 1 << Idx(c + 1, r);
                if (r > 0) m |= 1 << Idx(c, r - 1);
                if (r < ScaleGeometry.Rows - 1) m |= 1 << Idx(c, r + 1);
            }
            return m;
        }

        /// <summary>t = 0 상태로 되돌린다. 생물이 제자리로 가고, 탄 천과 걷힌 연막이 돌아온다.</summary>
        public void Reset()
        {
            lastT = 0f;
            moves = 0;
            movesHeard = 0;
            Array.Copy(occ0, occ, Cells);
            Array.Copy(occB0, occB, Cells);
            for (int p = 0; p < count; p++)
            {
                col[p] = col0[p];
                fromCol[p] = col0[p];
                dir[p] = dir0[p];
                nextEvent[p] = 1;
                moveStart[p] = -1f;
                impStep[p] = impStep0[p];
                held[p] = held0[p];
                moved[p] = false;
                cellMask[p] = cellMask0[p];
                exposed[p] = false;
            }
            UpdateConcealment(0f);
        }

        public Composite Evaluate(float t, float thetaDeg) => Evaluate(t, thetaDeg, t);

        // The physical solver uses the same time for every effect. The placement
        // preview alone samples on/off switches just before the stamp closes.
        Composite Evaluate(float t, float thetaDeg, float switchTime)
        {
            if (t < lastT - 1e-5f) Reset();
            lastT = t;
            AdvanceMovers(t);
            UpdateConcealment(t);
            int step = (int)Math.Round(t / ScaleGeometry.Dt);

            float sx = 0f, sy = ScaleGeometry.BeamSy, iz = ScaleGeometry.BeamInertia;
            float fm = 0f, mt = 0f, kmag = 0f, impulse = 0f;
            float forceMul = mods.magnetForceMul > 0f ? mods.magnetForceMul : 1f;

            // 청진기: 1.0~2.0초 동안 플레이어 접시 B열을 0.10 kg으로 누른다
            if (hook != Animal.None && step >= hookStart)
            {
                float px = ScaleGeometry.PanCenterX;
                if (step < emptyStep) px += Trick.Sway(hook, step - hookStart, step >= lidStep);
                const float kg = Trick.Kilograms;
                float py = -ScaleGeometry.PanDrop - .044f;
                sx += kg * px;
                sy += kg * py;
                iz += kg * (px * px + py * py);
                mt += kg;
            }
            if (mods.ProbeActive(step))
            {
                float pm = mods.probeMassKg, px = ScaleGeometry.PanCenterX, py = ScaleGeometry.ComHeight(0);
                sx += pm * px;
                sy += pm * py;
                iz += pm * (px * px + py * py);
                mt += pm;
            }

            // 1. 무게와 위치
            for (int p = 0; p < count; p++)
            {
                if (step >= emptyStep && living[p] && !core[p])
                {
                    curMass[p] = meltLost[p] = 0f;
                    continue;
                }
                curMass[p] = MassOf(p, t, out meltLost[p]);
                curX[p] = core[p] ? curX[owner[p]] : XOf(p, t);
            }
            // 2. 스펀지: 인접한 얼음이 녹아 잃은 무게를 흡수한다. 무게가 스펀지의 열로 옮겨 간다
            for (int p = 0; p < count; p++)
            {
                if (!sponge[p] || spongeLinks[p] == 0L) continue;
                float absorbed = 0f;
                for (int q = 0; q < count; q++)
                    if ((spongeLinks[p] & (1L << q)) != 0L) absorbed += meltLost[q];
                curMass[p] += absorbed * spongeFactor[p];
            }
            // 3. 합
            for (int p = 0; p < count; p++)
            {
                if (step >= emptyStep && living[p] && !core[p]) continue;
                float m = curMass[p], x = curX[p];
                sx += m * x;
                sy += m * y[p];
                iz += m * (x * x + y[p] * y[p]);
                mt += m;
                if (f0[p] != 0f && switchTime >= tOn[p] - Eps && switchTime < tOff[p] - Eps && t < zeroAt[p])
                {
                    float g = 1f + gain[p] * thetaDeg;
                    if (g < gainMin[p]) g = gainMin[p];
                    if (g > gainMax[p]) g = gainMax[p];
                    float sign = flipped[p] ? -1f : 1f;
                    fm += x * sign * f0[p] * g * forceMul;                  // 나무판이면 0.4배
                    kmag += x * sign * f0[p] * forceMul * -gain[p] * Rad2Deg;
                }
                if (impStep[p] == step && impJ[p] != 0f) impulse += impJ[p];
                // 도굴꾼: 착지 각충격 m × 속도 × 팔 길이, 보스 쪽이 내려가는 방향(+)
                if (thrown[p] && step == landStep) impulse += m * mods.throwSpeed * Math.Abs(x);
            }

            Composite c;
            c.Sx = sx;
            c.Sy = sy;
            c.Iz = iz;
            c.ForceMoment = fm;
            c.TauExtra = -fm * (float)Math.Cos(thetaDeg * Deg2Rad);
            c.MassTotal = mt;
            c.KMag = kmag;
            if (TouchPan)
            {
                // Finger test: accelerate, reverse, release. A missed parry
                // adds a separate shove. PhysX and the analytic fallback share it.
                float speed = step == 16 || step == 36 ? .16f : step == 26 ? -.32f : 0f;
                if (step == StrikeStep) speed += StrikeSpeed;
                impulse += c.Iz * speed;
            }
            c.Impulse = impulse;
            return c;
        }

        /// <summary>점 하나의 t초 시점 무게. lost는 녹아서 잃은 양이다 (폭발과 염산은 빼고).</summary>
        float MassOf(int p, float t, out float lost)
        {
            lost = 0f;
            ItemInstance it = inst[p];
            if (it == null) return baseMass[p];
            float m = baseMass[p];
            ItemDef d = it.data;
            if (d.curve == PhysicsCurve.MassOverTime)
            {
                Curve c = rampage[p] && d.rampageMassMultiplier != null ? d.rampageMassMultiplier : d.massMultiplier;
                float keep = 1f - (1f - c.Evaluate(t)) * lossMul[p];
                if (keep < 0f) keep = 0f;
                if (keep > 1f) keep = 1f;
                lost = m * (1f - keep);
                m *= keep;
            }
            if (t >= zeroAt[p] - Eps) return 0f;
            if (t < appearAt[p] - Eps) { lost = 0f; return 0f; }       // 아직 던지지 않았다
            if (burning[p])
            {
                // 방화범: m(t) = m0 × max(0, 1 − t ÷ 2)
                float left = mods.burnSec > 0f ? 1f - t / mods.burnSec : 0f;
                m *= left < 0f ? 0f : left;
            }
            if (acidRate[p] > 0f)
            {
                float k = 1f - acidRate[p] * t;
                m *= k < 0f ? 0f : k;
            }
            // 염산이 든 틀: 틀과 염산의 합계가 같은 비율로 준다
            if (!core[p] && it.CoreCount > 0)
            {
                float rate = ShellAcidRate(it);
                if (rate > 0f)
                {
                    float k = 1f - rate * t;
                    m *= k < 0f ? 0f : k;
                }
            }
            return m;
        }

        static float ShellAcidRate(ItemInstance shell)
        {
            float rate = 0f;
            for (int k = 0; k < 2; k++)
            {
                ItemInstance c = shell.CoreAt(k);
                if (c != null && c.data.kind == ItemKind.Acid) rate += c.data.acidRatePerSec * (c.PartRampage ? 2f : 1f);
            }
            return rate;
        }

        void AdvanceMovers(float t)
        {
            for (int p = 0; p < count; p++)
            {
                byte kind = move[p];
                if (kind == MoveNone || frozen[p]) continue;
                if (living[p] && !core[p] && t >= emptyStep * ScaleGeometry.Dt - Eps) continue;
                if (kind == MoveWalk || kind == MoveBounce)
                {
                    if (interval[p] <= 0f) continue;
                    while (true)
                    {
                        float te = nextEvent[p] * interval[p];
                        if (te > t + Eps || te >= ScaleGeometry.Steps * ScaleGeometry.Dt - Eps) break;
                        nextEvent[p]++;
                        if (held[p] || te < appearAt[p] - Eps) continue;        // 멈춰 있거나, 아직 던지지 않았다
                        int nc = col[p] + dir[p];
                        bool blocked = nc < 0 || nc >= ScaleGeometry.Columns || G(p)[Idx(nc, row[p])] >= 0;
                        if (blocked && kind == MoveBounce)
                        {
                            // 게: 막히면 방향을 바꿔 반대쪽으로 간다
                            dir[p] = -dir[p];
                            nc = col[p] + dir[p];
                            blocked = nc < 0 || nc >= ScaleGeometry.Columns || G(p)[Idx(nc, row[p])] >= 0;
                        }
                        // 쥐: 막혔거나 접시 끝이면 이번 이동을 취소하고 다음 주기에 다시 시도한다
                        if (blocked) continue;
                        MoveTo(p, nc, te);
                    }
                }
                else if (kind == MoveJump)
                {
                    if (moved[p] || t < moveAt[p] - Eps) continue;
                    moved[p] = true;
                    if (held[p] || moveAt[p] < appearAt[p] - Eps) continue;
                    // 두꺼비: 가운데 칸의 소품을 넘어 2칸 뛴다. 착지할 칸이 비어 있어야 한다
                    int nc = col[p] + dir[p] * inst[p].data.jumpCells;
                    if (nc < 0 || nc >= ScaleGeometry.Columns || G(p)[Idx(nc, row[p])] >= 0) continue;
                    MoveTo(p, nc, moveAt[p]);
                    impStep[p] = (int)Math.Round(moveAt[p] / ScaleGeometry.Dt);
                }
                else if (kind == MoveShift)
                {
                    if (moved[p] || t < moveAt[p] - Eps) continue;
                    moved[p] = true;
                    // 뱀: 가로로 두 칸을 차지한 채 머리 방향으로 1칸. 새로 들어갈 칸이 비어 있어야 한다
                    int nc = col[p] + dir[p];
                    int entering = dir[p] > 0 ? nc + span[p] - 1 : nc;
                    if (nc < 0 || nc + span[p] > ScaleGeometry.Columns || G(p)[Idx(entering, row[p])] >= 0) continue;
                    for (int c = col[p]; c < col[p] + span[p]; c++) G(p)[Idx(c, row[p])] = -1;
                    for (int c = nc; c < nc + span[p]; c++) G(p)[Idx(c, row[p])] = p;
                    fromCol[p] = col[p];
                    col[p] = nc;
                    moveStart[p] = moveAt[p];
                    cellMask[p] = RectMask(nc, row[p], span[p], 1);
                    CountMove(moveAt[p]);
                }
                else if (kind == MoveSlide)
                {
                    // 달팽이: 3초에 걸쳐 옆 칸으로 간다. 절반(1.5초)을 넘으면 그 칸에 있는 것으로 본다
                    if (moved[p] || held[p] || t < ScaleGeometry.Steps * ScaleGeometry.Dt * 0.5f - Eps) continue;
                    moved[p] = true;
                    int nc = col0[p] + dir[p];
                    if (!SlideAllowed(p)) continue;
                    G(p)[Idx(col[p], row[p])] = -1;
                    G(p)[Idx(nc, row[p])] = p;
                    col[p] = nc;
                    cellMask[p] = 1 << Idx(nc, row[p]);
                    CountMove(ScaleGeometry.Steps * ScaleGeometry.Dt * 0.5f);
                    if (!thrown[p] && (cellMask[p] & snakeHoldBits) != 0) held[p] = true;
                }
            }
        }

        /// <summary>달팽이가 갈 옆 칸이 접시 안이고 처음부터 비어 있는가.</summary>
        bool SlideAllowed(int p)
        {
            int nc = col0[p] + dir0[p];
            return !frozen[p] && !held0[p] && nc >= 0 && nc < ScaleGeometry.Columns && (thrown[p] ? occB0 : occ0)[Idx(nc, row[p])] < 0 && appearAt[p] <= Eps;
        }

        /// <summary>그 점이 움직이는 격자: 던진 소품은 보스 접시, 나머지는 플레이어 접시.</summary>
        int[] G(int p) { return thrown[p] ? occB : occ; }

        void MoveTo(int p, int nc, float te)
        {
            G(p)[Idx(col[p], row[p])] = -1;
            G(p)[Idx(nc, row[p])] = p;
            fromCol[p] = col[p];
            col[p] = nc;
            moveStart[p] = te;
            cellMask[p] = 1 << Idx(nc, row[p]);
            CountMove(te);
            // 뱀 옆 칸에 들어오면 그 칸에 멈춘다
            if (!thrown[p] && (cellMask[p] & snakeHoldBits) != 0) held[p] = true;
        }

        void CountMove(float te)
        {
            moves++;
            if (!InTram(te)) movesHeard++;
        }

        float XOf(int p, float t)
        {
            byte kind = move[p];
            if (kind == MoveNone) return x0[p];
            float side = thrown[p] ? -1f : 1f;         // 보스 접시는 x가 음수다
            if (kind == MoveSlide)
            {
                if (!SlideAllowed(p)) return x0[p];
                float k = t / (ScaleGeometry.Steps * ScaleGeometry.Dt);
                if (k > 1f) k = 1f;
                return x0[p] + side * dir0[p] * ScaleGeometry.CellSize * k;
            }
            float to = side * ScaleGeometry.ArmOf(col[p], span[p]);
            if (moveStart[p] < 0f || lerpSec[p] <= 0f) return to;
            float u = (t - moveStart[p]) / lerpSec[p];
            if (u >= 1f) return to;
            if (u < 0f) u = 0f;
            float from = side * ScaleGeometry.ArmOf(fromCol[p], span[p]);
            return from + (to - from) * u;
        }

        /// <summary>지하실에서 전차가 지나가는 1초 안인가. 그동안 맹인 감정사는 소리를 못 듣는다.</summary>
        public bool InTram(float t)
        {
            return mods.env == EnvKind.Basement && t >= mods.envT0 - Eps && t < mods.envT0 + 1f - Eps;
        }

        /// <summary>
        /// t 시점에 덮개와 연막이 가린 칸을 다시 계산하고, 가려지지 않은 칸의 소품을 노출로 굳힌다.
        /// 한 번 노출된 소품은 다시 가려져도 노출이다.
        /// </summary>
        void UpdateConcealment(float t)
        {
            int covered = 0, smoked = 0;
            anyBurned = false;
            for (int k = 0; k < coverCount; k++)
            {
                if (t >= coverBurnAt[k] - Eps) anyBurned = true;
                else covered |= coverMask[k];
            }
            for (int k = 0; k < smokeCount; k++)
                if (t < smokeEndAt[k] - Eps) smoked |= smokeMask[k];
            coveredBits = covered;
            smokedBits = smoked;
            int concealed = covered | smoked;
            for (int p = 0; p < count; p++)
            {
                if (!exposable[p] || exposed[p] || cellMask[p] == 0 || t < revealAt[p] - Eps) continue;
                if ((cellMask[p] & ~concealed) != 0) exposed[p] = true;         // 한 칸이라도 밖에 나와 있다
            }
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

        /// <summary>정적 평형각 θ*(t) (도). 자석 힘이 각도에 따라 달라서 0에서 시작해 3회 반복 대입한다.</summary>
        public float StaticAngleDeg(float t, out Composite composite) => StaticAngleDeg(t, t, out composite);

        internal float StaticAngleDeg(float t, float switchTime, out Composite composite)
        {
            float th = 0f;
            composite = default(Composite);
            for (int k = 0; k < 3; k++)
            {
                composite = Evaluate(t, th, switchTime);
                th = (float)Math.Atan((composite.Sx + composite.ForceMoment / ScaleGeometry.G) / composite.Sy) * Rad2Deg;
            }
            return th;
        }

        bool SeenNow(int p, bool clothStripped)
        {
            if (!exposable[p] || lastT < revealAt[p] - Eps) return false;
            if (exposed[p]) return true;
            // 보스가 천을 벗겼다: 천 아래의 것은 전부 보인다. 연막 속의 것은 그대로다
            return clothStripped && cellMask[p] != 0 && (cellMask[p] & ~smokedBits) != 0;
        }

        /// <summary>노출된 소품 수. 천이 벗겨졌으면 숨겨야 하는 소품 전부.</summary>
        public int CountExposed(bool clothStripped)
        {
            int n = 0;
            for (int p = 0; p < count; p++) if (SeenNow(p, clothStripped)) n++;
            return n;
        }

        /// <summary>노출된 소품 중 생물의 수 (광신도는 생물 노출을 더 무겁게 본다).</summary>
        public int CountExposedLiving(bool clothStripped)
        {
            int n = 0;
            for (int p = 0; p < count; p++) if (living[p] && !contraband[p] && SeenNow(p, clothStripped)) n++;
            return n;
        }

        /// <summary>노출된 소품 중 밀수품의 수 (개당 +40, 광신도 앞에서는 즉시 파기).</summary>
        public int CountExposedContraband(bool clothStripped)
        {
            int n = 0;
            for (int p = 0; p < count; p++) if (contraband[p] && SeenNow(p, clothStripped)) n++;
            return n;
        }

        /// <summary>
        /// 지금 보이는 금괴 수. 한 칸이라도 덮개나 연막에 가리면 세지 않는다.
        /// 덮개가 탔거나 연막이 걷혔으면 그 아래 금괴도 센다. 대형 틀은 2개다.
        /// </summary>
        public int VisibleBarCount(bool clothStripped)
        {
            int n = 0;
            for (int p = 0; p < count; p++) if (BarVisible(p, clothStripped)) n += bars[p];
            return n;
        }

        /// <summary>그 금괴가 지금 보이는가 (성사 때 보스가 가져갈 금괴).</summary>
        public bool IsBarVisible(int itemUid, bool clothStripped)
        {
            for (int p = 0; p < count; p++)
                if (uid[p] == itemUid && !core[p] && inst[p] != null) return BarVisible(p, clothStripped);
            return false;
        }

        bool BarVisible(int p, bool clothStripped)
        {
            if (bars[p] <= 0) return false;
            int hiding = smokedBits | (clothStripped ? 0 : coveredBits);
            return (cellMask[p] & hiding) == 0;
        }

        /// <summary>
        /// 청진기 탐지: 두 시각 사이에 질량이 변하는 속 아이템의 수 (얼음, 드라이아이스, 염산).
        /// 속이 빈 틀이나 납 심은 소리가 나지 않는다.
        /// </summary>
        public int CountChangingCores(float tFrom, float tTo)
        {
            int n = 0;
            for (int p = 0; p < count; p++)
            {
                if (!core[p]) continue;
                float lost;
                if (Math.Abs(MassOf(p, tFrom, out lost) - MassOf(p, tTo, out lost)) > Eps) n++;
            }
            return n;
        }

        /// <summary>그 덮개가 타는 시각. 타지 않으면 아주 큰 값.</summary>
        public float CoverBurnTimeOf(int coverItemUid)
        {
            for (int k = 0; k < coverCount; k++) if (coverUid[k] == coverItemUid) return coverBurnAt[k];
            return Never;
        }

        /// <summary>그 연막 향의 연기가 걷히는 시각. 끝까지 가면 아주 큰 값, 연기가 없으면 0.</summary>
        public float SmokeEndTimeOf(int smokeItemUid)
        {
            for (int k = 0; k < smokeCount; k++) if (smokeUid[k] == smokeItemUid) return smokeEndAt[k];
            return 0f;
        }

        public bool HasUncertainMagnet()
        {
            for (int p = 0; p < count; p++) if (uncertain[p]) return true;
            return false;
        }

        public int UidOf(int point) { return uid[point]; }
        // Read after Evaluate/StaticAngleDeg. Only merchandise on this pan
        // counts. Board weights, thrown props and the customer's side do not.
        internal float PanLoadKg()
        {
            float kg = 0f;
            for (int i = 0; i < count; ++i)
                if (!boss[i] && !board[i] && !thrown[i]) kg += curMass[i];
            return kg + (hook != Animal.None && lastT >= hookStart * ScaleGeometry.Dt ? Trick.Kilograms : 0f);
        }

        public bool IsBossPoint(int point) { return boss[point]; }
        /// <summary>도굴꾼이 보스 접시에 던진 소품의 점인가.</summary>
        public bool IsThrownPoint(int point) { return thrown[point]; }
        public bool IsBoardPoint(int point) { return board[point]; }

        /// <summary>속 아이템의 점인가. 겉 소품과 같은 uid, 같은 자리에 있고 화면에는 따로 그리지 않는다.</summary>
        public bool IsCorePoint(int point) { return core[point]; }

        /// <summary>마지막 Evaluate 시점의 소품 상태. 빔 로컬 좌표 (x: 피벗에서의 거리, y: 높이, z: 행).</summary>
        public void GetFrame(int point, out ItemFrame frame)
        {
            frame.mass = curMass[point];
            frame.localPos = new Vec3f(curX[point], y[point], zRow[point]);
            byte flags = 0;
            if (inst[point] != null && !core[point] && curMass[point] <= 0f && baseMass[point] > 0f) flags |= ItemFrame.Hidden;
            if (exposed[point]) flags |= ItemFrame.Exposed;
            if (flipped[point]) flags |= ItemFrame.Flipped;
            if (boss[point]) flags |= ItemFrame.Boss;
            if (core[point]) flags |= ItemFrame.Core;
            frame.flags = flags;
        }
    }
}
