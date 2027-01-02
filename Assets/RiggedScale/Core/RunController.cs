using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    public enum DealState { DealIntro, Placement, Countdown, CollapseJudge, Maintenance, ActSettlement, RunOver, TrueEnding }
    public enum CountdownPhase { Inspection, Running, RewindPlayback }
    public enum DealOutcome { None, Forfeit, Voided, Collapse, BarShortage, Unlevel, Success }

    /// <summary>한 거래의 판정과 커밋 결과 (명세 2.3, 2.4).</summary>
    public sealed class DealResult
    {
        public DealOutcome outcome;
        public bool countdownRan;           // 3초가 진행됐는가 (성사, 수평 실패, 붕괴)
        public bool bellRung;               // 보스가 저울을 봤는가 (위 셋 + 즉시 파기)
        public int stepsRun;
        public float windowMinDeg;
        public float windowMaxDeg;
        public float finalDeg;
        public bool usedFallbackSolver;

        public bool committed;
        public int payoutG;
        public int barsTaken;
        public int brokenCount;
        public readonly List<string> brokenNames = new List<string>();
        public bool knocked;
        public bool clothStripped;
        public int exposedCount;
        public bool lv1;
        public ItemTag tags;
        public bool counterNewlyActive;
        public int suspicionAdded;

        // 2단계
        public bool coverBurned;            // 성화에 천이 탔다
        public int inspectBonus;            // 검사 강화로 더해진 흔적
        public int forgeryTaps;             // 맹인 감정사가 들은 위조품 타격 횟수
        public int probeDetected;           // 청진기가 찾아낸 속 아이템 수
        public bool swung;                  // 밀수선장: 3초 중 흔들림 한도를 넘었다
        public float maxAbsDeg;             // 3초 중 가장 크게 기운 각도
        public bool rewindPenalty;          // 악마: 되감기를 썼다
        public ItemTag newInspectTags;      // 이번 거래로 검사 강화 대상이 된 태그
        public ItemTag newSealedTags;       // 이번 거래로 추가 봉인된 태그
        public int exposedContraband;       // 노출된 밀수품 수 (exposedCount에 포함)
        public bool thrown;                 // 도굴꾼이 던졌다
        public bool burned;                 // 방화범이 태웠다
        public bool suspicionReset;         // 방화범: 의심을 0으로 되돌렸다
        public bool contrabandVoid;         // 광신도: 밀수품이 보여서 그 자리에서 파기됐다
        public int acidCorroded;            // 폭주한 염산이 가방에서 삭인 소품 수
        public int suspicionAfter;
        public bool busted;

        // 보상 (Rewards). 도장이 찍힌 순간에 정해지는 것과, 커밋에서 정해지는 것(재주의 '의심 없음', 기세, 전리품 운)
        public DealGrade grade;
        public DealFeat feats;
        public float worstDeg;              // 도장 구간에서 가장 멀리 기운 각도
        public float missDeg;               // 수평 실패: 허용 띠를 넘은 정도
        public bool nearMiss;               // 아깝게 놓쳤다
        public float swindledKg;            // 넘긴 금괴의 겉무게에서 진짜 무게를 뺀 것
        public int tabPaidG;                // 거래값에서 떼어 갚은 외상
        public bool slipped;                // 저울에서 들켜서 더 얕보이게 됐다
        public int payoutDueG;              // 성사: 커밋에서 받을 돈 (payoutG는 커밋 뒤에 채운다)
        public bool newBossCoin;
        public int sleightG;                // 슬쩍 보너스. 거래 성사 시에만 총액에 포함
        public int streak, lootScore;       // 이 거래까지의 기세, 전리품 운 (0~8)
        public Combo combos, newCombos;

        public void Reset()
        {
            outcome = DealOutcome.None;
            countdownRan = bellRung = usedFallbackSolver = committed = false;
            knocked = clothStripped = lv1 = counterNewlyActive = busted = false;
            stepsRun = payoutG = tabPaidG = barsTaken = brokenCount = exposedCount = suspicionAdded = suspicionAfter = 0;
            windowMinDeg = windowMaxDeg = finalDeg = maxAbsDeg = 0f;
            tags = newInspectTags = newSealedTags = ItemTag.None;
            coverBurned = swung = rewindPenalty = slipped = false;
            inspectBonus = forgeryTaps = probeDetected = exposedContraband = acidCorroded = 0;
            contrabandVoid = thrown = burned = suspicionReset = false;
            brokenNames.Clear();
            grade = DealGrade.None;
            feats = DealFeat.None;
            worstDeg = missDeg = swindledKg = 0f;
            nearMiss = false;
            newBossCoin = false;
            payoutDueG = sleightG = streak = lootScore = 0;
            combos = newCombos = Combo.None;
        }
    }

    public sealed class SettlementResult
    {
        public int debtBeforeG;
        public int debtWithInterestG;
        public int mandatoryG;
        public bool paid;
        public int remainingDebtG;
        public int cashAfterG;
        public int fromStashG;              // 모자라서 빼돌린 돈에서 메운 만큼
        public int overdueCount;
        public int tabG;                // 정산에 얹힌 외상
        public string curse;                // 못 내면 "[녹슨 축]", 두 번째는 "[떨리는 손]"

        // 2단계
        public int actNumber;               // 정산한 액트 (1부터)
        public bool final;                  // 마지막 액트의 정산이다. 다음 액트가 없다
        public bool fullRepay;              // 전액 상환을 요구하는 정산 (액트 5)
        public bool cleared;                // 런 클리어: 마지막 정산을 냈다
        public bool demoEnd;                // 데모의 끝: 풀버전을 안내한다 (2단계 명세 4.2)
        public bool runOver;                // 연체 누적이나 전액 미상환으로 런이 끝났다
        public int suspicionBefore;
        public int suspicionAfter;          // 다음 액트로 이월되는 의심 (절반, 내림)
    }

    public sealed class IntelInfo
    {
        public RoundDef nextRound;
        public bool heatLamp;

        // 2단계
        public string nextBossName;
        public CounterKind counter;         // 다음 거래에 켜져 있는 카운터. 없으면 None
        public ItemTag sealedTags;
        public EnvKind env;
        public float envT0;                 // 지하실: 전차 시각
        public float envPhase;              // 밀수선: 파도 위상
        public int searchLine = -1;         // 예고된 수색이 열 줄 (0~2 행, 3~5 열). 예고가 없으면 -1
        public int inspectorMask;           // 감찰관이 열 두 줄 (비트). 감찰관 예고가 없으면 0
    }

    /// <summary>
    /// 런 한 판의 상태 머신 (명세 2장). DealIntro → Placement → Countdown → Collapse&amp;Judge → Maintenance.
    /// 2단계: 보스(액트)를 여러 명 이어 붙인다. 액트의 마지막 거래 뒤에 정산, 그 뒤 정비를 거쳐 다음 보스로 간다.
    /// 지급, 의심, 내구도는 Commit 한 곳에서만 확정하므로 그 전의 되감기는 부작용이 없다.
    /// 엔진에 의존하지 않는다. 뷰는 매 프레임 Tick(실제 경과 시간)을 호출하고 상태를 읽어 그린다.
    /// 일시정지는 Tick을 호출하지 않는 것으로 처리한다.
    /// </summary>
    public sealed partial class RunController
    {
        public readonly RunRules rules;
        public readonly BossDef[] acts;                 // 액트 순서대로의 보스
        public readonly ItemDef[] catalog;
        public readonly Bag bag = new Bag();
        public readonly PanLayout layout;
        public readonly BossMemory memory = new BossMemory();
#if RIGGEDSCALE_COMON
        internal BossPledge Pledge;
#endif
        public readonly RewindBuffer recorder = new RewindBuffer();

        readonly ScaleModel model = new ScaleModel();
        readonly ScaleModel previewModel = new ScaleModel();
        readonly PanLayout trialPan;
        readonly AnalyticScaleSolver analytic = new AnalyticScaleSolver();
        IScaleSolver primarySolver;
        IScaleSolver activeSolver;
        readonly uint runSeed;
        XorShift32 rng;

        // 디버그 토글 (명세 1.1: 연체 저주는 토글로만)
        public bool debugRustyAxis;
        public bool debugShakyHand;

        public DealState State { get; private set; }
        public CountdownPhase Phase { get; private set; }
        public int ActIndex { get; private set; }
        public int RoundIndex { get; private set; }     // 액트 안에서의 순서 (0부터)
        public RoundMods Mods { get; private set; }     // 이 거래의 카운터와 환경
        public bool EnvIntelKnown { get; private set; } // 첩보로 이 거래의 전차 시각을 정확히 안다
        public int Overdue { get; private set; }        // 의무 상환을 못 낸 횟수
        public bool CurseRustyAxis { get; private set; }
        public bool CurseShakyHand { get; private set; }
        public int Suspicion { get; private set; }
        public int DebtG { get; private set; }
        public int RewindLeft { get; private set; }
        public bool HeatLampOn { get; private set; }
        public bool BarShortageWarning { get; private set; }
        public bool ClothStripped { get; private set; }
        public bool Knocked { get; private set; }
        public int StepIndex { get; private set; }
        public PreviewResult PreviewNow { get; private set; }
        public DealResult Result { get; private set; }
        public SettlementResult Settlement { get; private set; }
        public IntelInfo Intel { get; private set; }
        public MaintenanceEvent CurrentEvent { get; private set; }
        public int CashDiscardedG { get; private set; }
        public RampageRoll[] Rolls { get; private set; }
        public string RunOverReason { get; private set; }

        public event Action<DealState> StateChanged;
        public event Action<string> Log;

        float stateTimer;           // 상태에 들어온 뒤 흐른 시간
        float accumulator;
        float playbackDuration;
        float commitAt;
        bool rewindWindowOpen;
        bool rewindRequested;
        bool usedFallback;
        int traceSumAtBell;
        readonly RoundSnapshot snapshot = new RoundSnapshot();   // 재사용한다. 되감기 왕복 중 할당 없음
        bool hasSnapshot;
        bool actAdvancePending;     // 정산 뒤 정비 중: 정비가 끝나면 다음 액트로 간다
        int intelForDeal;           // 첩보가 알려 준 거래 번호. 없으면 0
        int inspectBonusAtBell;
        bool contrabandVoidNow;
        int toolUses;
        readonly DealResult resultStore = new DealResult();     // 재사용한다

        /// <summary>보스 한 명짜리 런 (1단계 프로토타입, 데모).</summary>
        public RunController(ItemDef[] catalog, BossDef boss, RunRules rules, uint seed, IScaleSolver solver)
            : this(catalog, new[] { boss }, rules, seed, solver)
        {
        }

        /// <summary>보스를 액트 순서대로 이어 붙인 런 (2단계: 5액트 20거래).</summary>
        public RunController(ItemDef[] catalog, BossDef[] acts, RunRules rules, uint seed, IScaleSolver solver)
        {
            if (acts == null || acts.Length == 0) throw new ArgumentException("보스가 한 명 이상 필요하다");
            this.catalog = catalog;
            this.acts = acts;
            trail = new DealOutcome[DealsBefore(acts.Length)];
            this.rules = rules;
            runSeed = seed;
            layout = new PanLayout(bag, rules);
            trialPan = new PanLayout(bag, rules);
            primarySolver = solver ?? analytic;
            Mods = RoundMods.None;
        }

        /// <summary>지금 액트의 보스.</summary>
        // This is fixed when a run starts. Prompt text or an HTTP response
        // cannot install or replace the contest's judgement rules.
        public CounterTable Table { get; private set; }
        public BossDef boss { get { return acts[ActIndex]; } }
        public RoundDef Round { get { return boss.rounds[RoundIndex]; } }
        public float StateTime { get { return stateTimer; } }
        public float MeltRateMul { get { return Mods.meltRateMul; } }
        public bool IsLastAct { get { return ActIndex + 1 >= acts.Length; } }
        public bool IsLastRoundOfAct { get { return RoundIndex + 1 >= boss.rounds.Length; } }

        /// <summary>런 전체에서 몇 번째 거래인가 (1부터). R1~R20.</summary>
        public int DealNumber { get { return DealsBefore(ActIndex) + RoundIndex + 1; } }

        public int TotalDeals { get { return DealsBefore(acts.Length); } }

        int DealsBefore(int act)
        {
            int n = 0;
            for (int i = 0; i < act && i < acts.Length; i++) n += acts[i].rounds.Length;
            return n;
        }

        /// <summary>지금 켜져 있는 Lv.2 카운터. 없으면 None.</summary>
        public CounterKind ActiveCounter
        {
            get { return memory.counterActive ? boss.counter.kind : CounterKind.None; }
        }

        bool RustyAxis { get { return debugRustyAxis || CurseRustyAxis; } }
        public ScaleModel CountdownModel { get { return model; } }

        public void SetSolver(IScaleSolver solver) { primarySolver = solver ?? analytic; }

        public ItemDef FindDef(string id)
        {
            for (int i = 0; i < catalog.Length; i++) if (catalog[i].id == id) return catalog[i];
            if (id == Bag.CompressedGoldDef.id) return Bag.CompressedGoldDef;      // 상점 목록에는 없는 압축 금괴
            return null;
        }

        // ───────────── 런 시작 ─────────────

        public void StartRun()
        {
            bag.items.Clear();
            bag.cashG = rules.startCashG;
            for (int i = 0; i < rules.startItemIds.Length; i++)
            {
                ItemDef d = FindDef(rules.startItemIds[i]);
                if (d != null) bag.Add(d);
            }
            memory.ResetRun();
#if RIGGEDSCALE_COMON
            Pledge = default;
#endif
            bossHistory = default;
            ResetBossRules();
            Array.Clear(trail, 0, trail.Length);
            Table = rules.openInspection && !rules.demo && Rush == null ? new CounterTable(this) : null;
            Suspicion = Table == null ? 0 : CounterTable.OpeningSuspicion;
            DebtG = rules.startDebtG;
            skippedFall = false;
            ActIndex = Rush == null ? 0 : Rush.Stage;
            if (Rush != null) Rush.Load(bag, this);
            RoundIndex = 0;
            Overdue = 0;
            CurseRustyAxis = CurseShakyHand = false;
            actAdvancePending = false;
            intelForDeal = 0;
            toolUses = 0;
            ResetMaintenanceState();
            ResetCycleState();
            ResetRewards();
            ResetMercy();
            Settlement = null;
            RunOverReason = null;
            BeginAct();
            EnterDealIntro();
        }

        // ───────────── DealIntro ─────────────

        void EnterDealIntro()
        {
            bool restored = restoredBossTerms;
            BeginBossDeal();
            if (Table != null) Suspicion = Table.NewDeal(Suspicion, restored);
            bossObservation = default;
            ClearRaid();
            ClearHand();
            layout.Clear();
            Result = null;
            hasSnapshot = false;
            ClothStripped = false;
            Knocked = false;
            StepIndex = 0;
            recorder.Clear();
            RewindLeft = RewindsThisDeal = rules.rewindsPerRound + bonusRewinds;
            dealContempt = ContemptNow;
            bonusRewinds = 0;
            placementBase = 0f;
            lootOffer.Clear();

            // 라운드 시드로 폭주 결과를 미리 굴린다. 되감아도 다시 굴리지 않는다.
            rng = new XorShift32(unchecked(runSeed ^ ((uint)DealNumber * 0x9E3779B9u)));
            var partRng = new XorShift32(unchecked(runSeed * 0x27D4EB2Fu ^ ((uint)DealNumber * 0x165667B1u)));
            var rolls = new RampageRoll[bag.items.Count];
            for (int i = 0; i < rolls.Length; i++)
            {
                ItemInstance it = bag.items[i];
                rolls[i].uid = it.uid;
                float u = rng.NextFloat();
                rolls[i].flipped = u < it.Active.data.rampageFlipChance;
                // 2단계: 부품마다 주사위 하나. 1단계와 같은 결과가 나오도록 곡선의 주인(속이 있으면 첫 속)은 위의 값을 쓴다
                float a = partRng.NextFloat(), b = partRng.NextFloat(), c = partRng.NextFloat();
                rolls[i].rolled = true;
                rolls[i].u0 = it.core == null ? u : a;
                rolls[i].u1 = it.core != null ? u : b;
                rolls[i].u2 = c;
            }
            Rolls = rolls;

            ResetReplayLog();
            ResetJobPlan();
            // 카운터와 환경을 이 거래의 보정값으로 채운다 (2단계 명세 2.4)
            Mods = BuildMods(ActIndex, RoundIndex, memory.counterActive, memory.sealedTags);
            EnvIntelKnown = intelForDeal == DealNumber;
            HeatLampOn = memory.counterActive && boss.counter.kind == CounterKind.HeatLamp;
            layout.SmokeDisabled = Mods.smokeDisabled;
            BarShortageWarning = BarsWithout(Mods.sealedTags) < Round.requiredBars;     // 아직 정비 상태라 BarsReady는 그다음 거래의 봉인을 본다
            RecomputePreview();
            SetState(DealState.DealIntro);
        }

        /// <summary>보스의 Lv.2 카운터만 반영한 보정값 (환경 주사위와 봉인은 뺀 것). 기준 해 탐색 도구도 이것을 쓴다.</summary>
        public static RoundMods CounterMods(BossDef b, bool counterActive)
        {
            RoundMods m = RoundMods.None;
            CounterDef cd = b.counter;
            if (counterActive)
            {
                switch (cd.kind)
                {
                    case CounterKind.HeatLamp:
                        m.meltRateMul = cd.meltRateMul;
                        break;
                    case CounterKind.Stethoscope:
                        m.probeMassKg = cd.probeMassKg;
                        m.probeFromStep = cd.probeFromStep;
                        m.probeToStep = cd.probeToStep;
                        break;
                    case CounterKind.WoodPlank:
                        m.magnetForceMul = cd.magnetForceMul;
                        m.boardMassKg = cd.boardMassKg;
                        break;
                    case CounterKind.HolyFire:
                        m.coverBurnStep = cd.coverBurnStep;
                        m.smokeDisabled = true;
                        m.ghostRevealed = true;
                        if (cd.meltRateMul > 0f) m.meltRateMul = cd.meltRateMul;
                        break;
                }
            }
            return m;
        }

        /// <summary>
        /// 거래 하나의 보정값. 환경 주사위는 가방과 상관없이 거래 번호로만 굴려서,
        /// 첩보가 다음 거래의 전차 시각을 미리 알려 줄 수 있다.
        /// </summary>
        RoundMods BuildMods(int act, int round, bool counterActive, ItemTag sealedTags)
        {
            BossDef b = acts[act];
            RoundMods m = CounterMods(b, counterActive);
            m.sealedTags = sealedTags;
            m.env = b.env;
            var envRng = new XorShift32(unchecked(runSeed * 0x85EBCA6Bu ^ ((uint)(DealsBefore(act) + round + 1) * 0xC2B2AE35u)));
            envRng.NextUInt();
            if (b.env == EnvKind.Basement) m.envT0 = 0.5f * (1 + (int)(envRng.NextUInt() % 4u));           // 0.5, 1.0, 1.5, 2.0초
            else if (b.env == EnvKind.Ship) m.envPhase = (float)(Math.PI / 4.0) * (envRng.NextUInt() % 8u); // 45° 단위 8개
            return m;
        }

        /// <summary>지하실: 전차가 이른 쪽(0.5·1.0초)인가. DealIntro에서는 이것만 알려 준다.</summary>
        public bool TramIsEarly { get { return Mods.envT0 < 1.25f; } }

        /// <summary>액트를 시작할 때: 보스 기억을 비우고, 악마라면 주력 태그를 봉인한다.</summary>
        void BeginAct()
        {
            memory.ResetAct();
            inspectorMask = inspectorKnownMask = 0;
            tidyInspector = false;
            CounterDef cd = boss.counter;
            if (cd.kind == CounterKind.SealTopTwoTags)
            {
                memory.sealedTags = memory.TopTags(cd.sealCount);
                memory.counterActive = true;            // 봉인은 액트 시작부터 걸려 있다
                if (memory.sealedTags != ItemTag.None) Emit(boss.displayName + "의 봉인: " + memory.sealedTags);
            }
            else
            {
                memory.sealedTags = ItemTag.None;
            }
        }

        /// <summary>봉인된 태그가 붙어 접시에 못 올리는 소품인가 (합성품은 합친 태그로 본다). 처음부터 못 올리는 도구는 봉인된 것이 아니다.</summary>
        public bool IsSealed(int uid)
        {
            if (Mods.sealedTags == ItemTag.None || Bag.IsCashUid(uid)) return false;
            ItemInstance it = bag.Find(uid);
            return it != null && it.data.placeable && (it.Tags & Mods.sealedTags) != ItemTag.None;
        }

        /// <summary>
        /// 디버그: 지정한 액트(0부터)의 첫 거래 소개로 건너뛴다. 가방, 현금, 빚, 의심은 그대로 둔다.
        /// 뒤쪽 보스를 바로 확인하려고 쓴다 (임시 화면의 디버그 버튼, 스크린샷 모드).
        /// </summary>
        public void DebugJumpToAct(int act)
        {
            if (act < 0) act = 0;
            if (act >= acts.Length) act = acts.Length - 1;
            ActIndex = act;
            RoundIndex = 0;
            actAdvancePending = false;
            Settlement = null;
            RunOverReason = null;
            BeginAct();
            EnterDealIntro();
        }

        /// <summary>디버그: 의심을 정한다 (0~100). 테스트와 스크린샷 모드가 쓴다.</summary>
        public void DebugSetSuspicion(int percent)
        {
            Suspicion = percent < 0 ? 0 : (percent > 100 ? 100 : percent);
        }

        /// <summary>디버그: 지금 보스의 Lv.2 카운터를 켜고 이 거래를 소개부터 다시 시작한다.</summary>
        public void DebugForceCounter()
        {
            if (boss.counter.kind == CounterKind.None) return;
            memory.counterActive = true;
            EnterDealIntro();
        }

        /// <summary>이 거래의 소개 시간. 막의 첫 거래는 보스가 등장하고, 나머지는 짧게 줄일 수 있다 (rules.dealIntroNextSec).</summary>
        public float DealIntroSec { get { return RoundIndex > 0 && rules.dealIntroNextSec > 0f ? rules.dealIntroNextSec : rules.dealIntroSec; } }

        /// <summary>0.5초 전 입력은 무시한다.</summary>
        public bool SkipIntro()
        {
            if (State != DealState.DealIntro || stateTimer < rules.dealIntroSkipAfterSec) return false;
            EnterPlacement();
            return true;
        }

        // ───────────── Placement ─────────────

        void EnterPlacement()
        {
            RecomputePreview();
            SetState(DealState.Placement);
            ClearRaid();
            if (Rush != null && !Rush.Initialized) ResetRushLayout();
            if (Table != null && DealNumber == 1 && layout.placed.Count == 0)
                LayOutOffer();
            Table?.CheckLine();
        }

        // A lender hands over the first two empty shells and one lump of
        // lead. The remaining 600 g, testimony and release are player inputs.
        void LayOutOffer()
        {
            if (Round.requiredBars != 2 || bag.items.Count < 3) return;
            var a = bag.items[0]; var b = bag.items[1]; var c = bag.items[2];
            if (a.data.id != PrototypeContent.FakeGold || b.data.id != a.data.id ||
                c.data.id != PrototypeContent.Lead) return;
            TryPlace(a.uid, 2, 0, false, 1, out _);
            TryPlace(b.uid, 1, 2, true, 1, out _);
            TryPlace(c.uid, 0, 0, false, 1, out _);
        }

        public float PlacementLimitSec
        {
            get { return Rush != null || Table != null ? 0f : debugShakyHand || CurseShakyHand ? rules.shakyHandLimitSec : Round.placementTimeLimitSec; }
        }

        public bool TryPlace(int uid, int col, int row, bool rotated, int walkDir, out string reason)
        {
            if (State != DealState.Placement || Table?.Held==true) { reason = "배치 단계가 아니다"; return false; }
            if (IsSealed(uid)) { reason = SealedReason; return false; }
            if (!layout.TryPlace(uid, col, row, rotated, walkDir, out reason)) return false;
            NotePlaced(uid);
            ApplyJobPlan();         // 던지기로 한 소품을 제 접시에 올리면 예약이 풀린다
            return true;
        }

        public bool RemoveFromPan(int uid)
        {
            if (State != DealState.Placement) return false;
            if (Table?.Held==true || layout.Remove(uid) == 0) return false;
            ApplyJobPlan();         // 태우기로 한 소품을 내렸으면 불도 꺼진다. 프리뷰도 여기서 다시 계산한다
            return true;
        }

        /// <summary>
        /// 저울 위 소품을 다른 칸으로 옮긴다 (드래그). 옮길 수 없으면 아무것도 바뀌지 않는다.
        /// 가방에 있던 소품이면 그냥 놓는다. 1층 금괴를 옮기면 그 위의 2층 금괴는 가방으로 돌아간다.
        /// </summary>
        public bool TryMove(int uid, int col, int row, bool rotated, int walkDir, out string reason)
        {
            if (State != DealState.Placement || Table?.Held==true) { reason = "배치 단계가 아니다"; return false; }
            if (!layout.IsPlaced(uid)) return TryPlace(uid, col, row, rotated, walkDir, out reason);
            if (!TryDropOnCopy(uid, col, row, rotated, walkDir, out reason)) return false;
            layout.placed.Clear();
            layout.placed.AddRange(trialPan.placed);
            NotePlaced(uid);
            ApplyJobPlan();
            return true;
        }

        // A failed drop or a hover must not invalidate an iterator on the live pan.
        // Reuse the same scratch list across frames. PlacedItem is a value type.
        bool TryDropOnCopy(int uid, int col, int row, bool rotated, int walkDir, out string reason)
        {
            if (State != DealState.Placement || Table?.Held==true) { reason = "배치 단계가 아니다"; return false; }
            if (IsSealed(uid)) { reason = SealedReason; return false; }
            trialPan.SmokeDisabled = layout.SmokeDisabled;
            trialPan.Clear();
            trialPan.placed.AddRange(layout.placed);
            trialPan.Remove(uid);
            return trialPan.TryPlace(uid, col, row, rotated, walkDir, out reason);
        }

        /// <summary>TryMove가 성공할지 미리 본다 (고스트 색). 배치는 바뀌지 않는다.</summary>
        public bool CanMove(int uid, int col, int row, bool rotated, out Cell3 cell, out string reason)
        {
            bool ok = TryDropOnCopy(uid, col, row, rotated, 1, out reason);
            cell = ok ? trialPan.placed[trialPan.placed.Count - 1].cell : new Cell3(col, row, 0);
            return ok;
        }

        // Same legal actions as "return to bag, put a spare in this cell".
        // Used only for teaching the first swap. Never silently drop a support,
        // a reserved prop, another stack or one of the visible gold bars.
        internal bool CanRestoreBalance(int from, int spare)
        {
            if (State != DealState.Placement || Job != JobKind.None || Rush != null ||
                IsSealed(from) || IsSealed(spare) || layout.IsPlaced(spare)) return false;
            int i = layout.IndexOf(from);
            if (i < 0 || bag.Find(spare) == null) return false;
            var old = layout.placed[i];
            if (old.cell.z != 0 || old.onBossPan) return false;
            trialPan.SmokeDisabled = layout.SmokeDisabled;
            trialPan.Clear();
            trialPan.placed.AddRange(layout.placed);
            if (trialPan.Remove(from) != 1 ||
                !trialPan.TryPlace(spare, old.cell.x, old.cell.y, false, 1, out _) ||
                trialPan.VisibleBarCount(false) < Math.Max(VisibleBars, Round.requiredBars)) return false;
            var p = PreviewFor(trialPan, PlanFor(trialPan));
            return !p.magnetUncertain && !p.unstable && PreviewBeam.InBand(p, ToleranceDeg);
        }

        public bool TryPreviewMove(int uid, int col, int row, bool rotated, int walkDir, out MovePreview move, out string reason)
        {
            move = default;
            if (!TryDropOnCopy(uid, col, row, rotated, walkDir, out reason)) return false;
            move = new MovePreview(trialPan, PreviewFor(trialPan, PlanFor(trialPan)), trialPan.placed.Count < layout.placed.Count);
            return true;
        }

        const string SealedReason = "악마가 봉인한 태그의 소품이다";

        /// <summary>지금 보스 눈에 보이는 금괴 수. 3초가 돌았으면 탄 천, 걷힌 연막까지 반영한다.</summary>
        public int VisibleBars
        {
            get { return SimLive ? model.VisibleBarCount(ClothStripped) : layout.VisibleBarCount(ClothStripped); }
        }

        /// <summary>저울 모델이 이번 3초의 상태를 들고 있는가 (3초 중이거나 3초가 돈 뒤의 판정).</summary>
        bool SimLive
        {
            get
            {
                if (recorder.Count <= 0) return false;
                return State == DealState.Countdown || State == DealState.CollapseJudge;
            }
        }

        /// <summary>그 금괴가 지금 보이는가. 성사되면 보스가 가져갈 금괴다.</summary>
        public bool IsBarVisibleNow(int uid)
        {
            if (SimLive) return model.IsBarVisible(uid, ClothStripped);
            int i = layout.IndexOf(uid);
            return i >= 0 && layout.IsVisibleBar(i, ClothStripped);
        }

        /// <summary>
        /// 검사 강화: 카운터 대상이 아닌데 이 액트에서 3회 쓴 태그의 소품이 저울에 있으면 흔적 합 +1.
        /// </summary>
        public int InspectBonusNow
        {
            get { return (layout.TagsOnScale() & memory.inspectTags) != ItemTag.None ? 1 : 0; }
        }

        /// <summary>보스 검사가 볼 흔적 합 (검사 강화 포함).</summary>
        public int TraceSumNow { get { return layout.TraceSum() + InspectBonusNow; } }

        /// <summary>천이 벗겨졌거나 성화에 타서, 숨겼던 것이 다 보이는 상태인가.</summary>
        public bool CoverGone { get { return ClothStripped || model.CoverBurned; } }

        /// <summary>종을 칠 때 센 저울 위 흔적 합. 보스 검사 연출이 읽는다.</summary>
        public int TraceSumAtBell { get { return traceSumAtBell; } }

        /// <summary>종 클릭 검증: 천 밖에 보이는 금괴 수가 요구 수량 이상이어야 한다.</summary>
        public bool CanRingBell(out string reason)
        {
            if (State != DealState.Placement || Table?.Held==true) { reason = "배치 단계가 아니다"; return false; }
            if (Table != null && (Table.Held || Table.Choice < 0 || Table.Now>=Table.Line))
            {
                reason = "먼저 보스에게 답하세요.";
                return false;
            }
            int visible = layout.VisibleBarCount(false);
            if (visible < Round.requiredBars)
            {
                reason = "보이는 금괴가 모자란다 (" + visible + "/" + Round.requiredBars + ")";
                return false;
            }
            if (Rush != null && layout.placed.Count < bag.items.Count)
            {
                reason = "남은 소품을 모두 올려야 해요";
                return false;
            }
            reason = null;
            return true;
        }

        public bool RingBell(out string reason)
        {
            if (!CanRingBell(out reason)) return false;
            BeginCountdown();
            return true;
        }

        public bool Forfeit()
        {
            if (State != DealState.Placement || Table?.CheckLine()==true) return false;
            EnterJudge(DealOutcome.Forfeit);
            return true;
        }

        internal void RecomputePreview()
        {
            Table?.RecheckGoods();
            PreviewNow = PreviewFor(layout, Mods);
        }

        PreviewResult PreviewFor(PanLayout pan, RoundMods mods)
        {
            if (Table != null && !Table.Final) mods.hook = Table.Checkup.Plan;
            return Preview.Compute(Round, pan, bag, rules, mods, ToleranceDeg, previewModel, CountdownSteps * ScaleGeometry.Dt);
        }

        // ───────────── Countdown ─────────────

        void BeginCountdown()
        {
            ClearHand();
            placementBase += stateTimer;
            CloseReplayPlacement();
            int n = layout.placed.Count;
            if (snapshot.placed == null || snapshot.placed.Length != n) snapshot.placed = new PlacedItem[n];
            layout.placed.CopyTo(snapshot.placed);
            snapshot.rngState = rng.state;
            snapshot.rolls = Rolls;
            snapshot.rewindLeft = RewindLeft;
            hasSnapshot = true;
            ApplyJobPlan();
            inspectBonusAtBell = InspectBonusNow;
            traceSumAtBell = layout.TraceSum() + inspectBonusAtBell;
            RoundMods mods = Mods;
            mods.inspectTraceBonus = inspectBonusAtBell;
            Mods = mods;
            Table?.AtBell();
            model.Build(Round, layout.placed, bag, rules, Rolls, Mods);
            if (Table != null)
            {
                model.Hook(Table.Checkup.Plan);
                model.RestOnStop = Table.SupportedAtBell;
            }
            recorder.Clear();
            StepIndex = 0;
            accumulator = 0f;
            usedFallback = false;
            rewindRequested = false;
            ClothStripped = false;
            Knocked = false;
            PrepareRaid();
            Phase = CountdownPhase.Inspection;
            SetState(DealState.Countdown);
        }

        /// <summary>되감기 입력. 다음 Tick에서 스텝이나 커밋보다 먼저 처리한다.</summary>
        public void RequestRewind() { if (Table?.Held!=true) rewindRequested = true; }

        public bool CanRewind
        {
            get
            {
                if (Table?.Held==true || RewindLeft <= 0 || !hasSnapshot) return false;
                if (State == DealState.Countdown) return Phase != CountdownPhase.RewindPlayback;
                if (State == DealState.CollapseJudge)
                    return Result != null && !Result.committed && rewindWindowOpen && (Table != null || stateTimer <= rules.rewindWindowSec);
                return false;
            }
        }

        /// <summary>판정이 난 뒤로 흐른 시간 (초). 판정 화면을 넘겨도 정비까지 이어서 센다: 금화는 이 시각에 맞춰 쏟아지고 쌓여 있는다.</summary>
        public float SinceVerdict { get; private set; }

        public void Tick(float dt)
        {
            if (Table?.CheckLine()==true) { rewindRequested=false; return; }
            if (dt < 0f) dt = 0f;
            if (State == DealState.CollapseJudge || State == DealState.Maintenance || State == DealState.ActSettlement) SinceVerdict += dt;
            switch (State)
            {
                case DealState.DealIntro:
                    stateTimer += dt;
                    if (stateTimer >= DealIntroSec) EnterPlacement();
                    break;

                case DealState.Placement:
                    stateTimer += dt;
                    float limit = PlacementLimitSec;
                    if (limit > 0f && stateTimer >= limit)
                    {
                        // 제한 시간 만료: 수량이 맞으면 강제로 3초, 모자라면 3초 없이 수량 미달 실패
                        if (layout.VisibleBarCount(false) >= Round.requiredBars) BeginCountdown();
                        else EnterJudge(DealOutcome.BarShortage);
                    }
                    break;

                case DealState.Countdown:
                    TickCountdown(dt);
                    break;

                case DealState.CollapseJudge:
                    TickJudge(dt);
                    break;

                case DealState.Maintenance:
                    TickMaintenance(dt);
                    break;

                case DealState.ActSettlement:
                case DealState.RunOver:
                    stateTimer += dt;           // 화면과 카메라가 이 시간으로 움직인다. 규칙은 쓰지 않는다
                    break;

                case DealState.TrueEnding:
                    stateTimer += dt;
                    TickEnding(dt);
                    break;
            }
            rewindRequested = false;
        }

        void TickCountdown(float dt)
        {
            if (rewindRequested && CanRewind)
            {
                StartRewindPlayback();
                return;
            }

            stateTimer += dt;
            switch (Phase)
            {
                case CountdownPhase.Inspection:
                    if (stateTimer < rules.inspectionSec) return;
                    // 보스 검사: 저울 위 흔적 합
                    if (Table == null && traceSumAtBell >= boss.traceVoidAt)
                    {
                        EnterJudge(DealOutcome.Voided);
                        return;
                    }
                    if (traceSumAtBell >= boss.traceUncoverAt) ClothStripped = true;
                    else if (traceSumAtBell >= boss.traceKnockAt) Knocked = true;
                    QuietHand = boss.noExposure || model.CountExposed(ClothStripped) == 0;
                    activeSolver = primarySolver;
                    activeSolver.Begin(model, RustyAxis ? rules.rustyAxisInertiaMul : 1f);
                    accumulator = 0f;
                    Phase = CountdownPhase.Running;
                    break;

                case CountdownPhase.Running:
                    // 벽시계가 아니라 스텝 수로 진행한다. 한 프레임에 최대 5스텝.
                    accumulator += dt;
                    int budget = 5;
                    while (accumulator >= ScaleGeometry.Dt - 1e-6f && StepIndex < CountdownSteps && budget-- > 0)
                    {
                        accumulator -= ScaleGeometry.Dt;
                        float th = StepOnce();
                        if (Table != null)
                        {
                            Table.SampleCheck(th);
                            if (Table.CheckLine()) { accumulator=0; return; }
                        }
                        if (Math.Abs(th) >= boss.collapseDeg)
                        {
                            EnterJudge(DealOutcome.Collapse);
                            return;
                        }
                        // 광신도: 밀수품이 눈에 띄면 그 자리에서 거래를 파기한다
                        if (Table == null && boss.voidOnExposedContraband && model.CountExposedContraband(ClothStripped) > 0)
                        {
                            contrabandVoidNow = true;
                            EnterJudge(DealOutcome.Voided);
                            return;
                        }
                    }
                    if (StepIndex >= CountdownSteps)
                        EnterJudge(Table != null ? DealOutcome.Unlevel : JudgeAfterCountdown());
                    break;

                case CountdownPhase.RewindPlayback:
                    if (stateTimer >= playbackDuration) FinishRewind();
                    break;
            }
        }

        float StepOnce()
        {
            ResolveRaid();
            float th = activeSolver.Step(StepIndex);
            if (float.IsNaN(th) || float.IsInfinity(th))
            {
                // 스냅샷 상태에서 해석 적분기로 같은 3초를 다시 계산한다
                Emit("각도가 NaN이 되어 해석 적분기로 다시 계산한다 (스텝 " + StepIndex + ")");
                usedFallback = true;
                activeSolver = analytic;
                analytic.Begin(model, RustyAxis ? rules.rustyAxisInertiaMul : 1f);
                th = 0f;
                for (int s = 0; s <= StepIndex; s++)
                {
                    th = analytic.Step(s);
                    recorder.Capture(s, th, model);
                }
            }
            else
            {
                recorder.Capture(StepIndex, th, model);
            }
            StepIndex++;
            return th;
        }

        public int JudgeStartStep => boss.judgeMode == JudgeMode.StampWindow ? StampStartStep : 0;
        public StampReading CurrentStamp => recorder.ReadStamp(JudgeStartStep, ToleranceDeg);

        internal void ExposeCounter()
        {
            if (Table==null || Table.Final || Table.Now<Table.Line || !Table.Spent) return;
            EnterJudge(DealOutcome.Voided);
        }

        internal void StopCounter()
        {
            if (Table != null && Table.CanStop) EnterJudge(DealOutcome.Success);
        }

        DealOutcome JudgeAfterCountdown()
        {
            bool exposed = !boss.noExposure && model.CountExposed(ClothStripped) != 0;
            // A suspicious nudge and actual evidence are different. A merchant
            // who catches us hiding a weight will not hand over any gold.
            if (Guard == Parry.Beaten && exposed) return DealOutcome.Voided;
            if (Rush != null && (Guard == Parry.Beaten || exposed)) return DealOutcome.Voided;
            if (model.VisibleBarCount(ClothStripped) < Round.requiredBars) return DealOutcome.BarShortage;
            return CurrentStamp.Missed ? DealOutcome.Unlevel : DealOutcome.Success;
        }

        void StartRewindPlayback()
        {
            // 기록을 5배속으로 거꾸로 재생한다 (최대 0.6초). 재생은 뷰에만 적용된다.
            playbackDuration = Math.Min(0.6f, recorder.Count * ScaleGeometry.Dt / 5f);
            ClearHand();
            Phase = CountdownPhase.RewindPlayback;
            Result = null;
            SetState(DealState.Countdown);
        }

        /// <summary>되감기 재생의 길이 (초, 최대 0.6). 연출이 끝의 0.1초를 찾는 데 쓴다.</summary>
        public float RewindPlaybackSec { get { return playbackDuration; } }

        /// <summary>되감기 재생 중 뷰가 보여 줄 스텝 번호.</summary>
        public int PlaybackStep
        {
            get
            {
                if (recorder.Count == 0) return 0;
                int back = (int)(stateTimer * 5f / ScaleGeometry.Dt);
                int s = recorder.Count - 1 - back;
                return s < 0 ? 0 : s;
            }
        }

        void FinishRewind()
        {
            layout.Restore(snapshot.placed);
            rng.state = snapshot.rngState;
            Rolls = snapshot.rolls;
            RewindLeft = Math.Max(0, snapshot.rewindLeft - 1);       // 전리품으로 하나 더 받은 거래에서는 한 번이 남는다
            ClothStripped = false;
            Knocked = false;
            StepIndex = 0;
            recorder.Clear();
            model.Reset();
            Table?.Attempt();
            EnterPlacement();
        }

        /// <summary>뷰가 그릴 현재 빔 각도 (도).</summary>
        public float CurrentThetaDeg
        {
            get
            {
                if (State == DealState.Countdown)
                {
                    if (Phase == CountdownPhase.RewindPlayback) return recorder.ThetaAt(PlaybackStep);
                    if (Phase == CountdownPhase.Running && recorder.Count > 0) return recorder.ThetaAt(recorder.Count - 1);
                    return 0f;
                }
                if (State == DealState.CollapseJudge && Result != null && Result.countdownRan && recorder.Count > 0)
                    return recorder.ThetaAt(recorder.Count - 1);
                return 0f;
            }
        }

        // ───────────── Collapse&Judge ─────────────

        void EnterJudge(DealOutcome outcome)
        {
            DealResult r = resultStore;
            r.Reset();
            if (Table != null)
            {
                outcome = Table.Seal(outcome);
                r.suspicionAfter = Table.Now;
                r.suspicionAdded = Table.Now - Suspicion;
                r.busted = Table.Stamp == InspectionStamp.Expose;
            }
            r.outcome = outcome;
            r.countdownRan = outcome == DealOutcome.Success || outcome == DealOutcome.Unlevel || outcome == DealOutcome.Collapse
                || (outcome == DealOutcome.BarShortage && recorder.Count > 0)
                || (outcome == DealOutcome.Voided && recorder.Count > 0);
            r.contrabandVoid = outcome == DealOutcome.Voided && contrabandVoidNow;
            contrabandVoidNow = false;
            r.bellRung = r.countdownRan || outcome == DealOutcome.Voided && (Table==null || State==DealState.Countdown);
            r.stepsRun = recorder.Count;
            r.usedFallbackSolver = usedFallback;
            r.knocked = Knocked;
            r.clothStripped = ClothStripped;
            if (recorder.Count > 0)
            {
                r.finalDeg = recorder.ThetaAt(recorder.Count - 1);
                int start = Math.Min(JudgeStartStep, recorder.Count - 1);
                float min = float.MaxValue, max = float.MinValue;
                for (int s = start; s < recorder.Count; s++)
                {
                    float th = recorder.ThetaAt(s);
                    if (th < min) min = th;
                    if (th > max) max = th;
                }
                r.windowMinDeg = min;
                r.windowMaxDeg = max;
            }
            r.coverBurned = r.countdownRan && model.CoverBurned;
            r.exposedCount = r.countdownRan && !boss.noExposure ? model.CountExposed(ClothStripped) : 0;
            r.exposedContraband = r.exposedCount > 0 ? model.CountExposedContraband(ClothStripped) : 0;
            r.inspectBonus = r.bellRung ? inspectBonusAtBell : 0;
            float maxAbs = 0f;
            for (int s = 0; s < recorder.Count; s++)
            {
                float a = Math.Abs(recorder.ThetaAt(s));
                if (a > maxAbs) maxAbs = a;
            }
            r.maxAbsDeg = maxAbs;
            if (Table != null && r.countdownRan) r.windowMinDeg = r.windowMaxDeg = r.finalDeg;
            JudgeRewards(r);
            Result = r;
            SinceVerdict = 0f;
            if (r.countdownRan) CaptureReplay(r);

            bool failed = outcome == DealOutcome.Unlevel || outcome == DealOutcome.Collapse || outcome == DealOutcome.Voided;
            rewindWindowOpen = Rush == null && failed && RewindLeft > 0 && hasSnapshot;
            if (outcome == DealOutcome.Forfeit) commitAt = 0f;
            else commitAt = rewindWindowOpen ? rules.rewindWindowSec : rules.collapseShowSec;
            SetState(DealState.CollapseJudge);
            if (Rush != null || (Table != null && (!rewindWindowOpen || r.busted))) Commit();
        }

        void TickJudge(float dt)
        {
            // 되감기와 자동 커밋이 같은 프레임이면 되감기가 우선이다. 커밋 뒤에는 받지 않는다.
            if (rewindRequested && CanRewind)
            {
                StartRewindPlayback();
                return;
            }
            stateTimer += dt;
            if (Rush != null || Table != null) return;
            if (!Result.committed && stateTimer >= commitAt) Commit();
            if (Result.committed && ((DuelsEnabled && Result.busted) || stateTimer >= commitAt + rules.resultAutoSec))
                AdvanceAfterResult();
        }

        /// <summary>결과 패널 확인. 아직 커밋 전이면 커밋하고 넘어간다.</summary>
        public bool ConfirmResult()
        {
            if (Rush != null || State != DealState.CollapseJudge) return false;
            if (!Result.committed) Commit();
            AdvanceAfterResult();
            return true;
        }

        void Commit()
        {
            DealResult r = Result;
            BeginReplayCommit();
            PlacedItem[] onScale = layout.Snapshot();

            // 1. 성사면 지급하고, 천 밖의 금괴를 속 아이템째 가방에서 제거한다
            var handed = new List<int>();
            if (r.outcome == DealOutcome.Success)
            {
                r.payoutG = r.payoutDueG;
                r.tabPaidG = Math.Min(TabG, r.payoutG);
                TabG -= r.tabPaidG;
                bag.cashG += r.payoutG - r.tabPaidG;
                if (Table != null)
                {
                    Table.Repaid = Math.Min(Math.Min(CounterTable.Repayment, DebtG), r.payoutG - r.tabPaidG);
                    DebtG -= Table.Repaid;
                    bag.cashG -= Table.Repaid;
                }
                for (int i = 0; i < onScale.Length; i++)
                    if (model.IsBarVisible(onScale[i].uid, ClothStripped)) handed.Add(onScale[i].uid);
                for (int i = 0; i < handed.Count; i++) r.barsTaken += bag.Find(handed[i]).data.Bars;      // 대형 틀은 2개
            }

            // 저울을 본 거래라면 이번 거래의 태그를 기록한다 (빈 금괴 틀은 태그 없음)
            r.tags = r.bellRung ? layout.TagsOnScale() : ItemTag.None;
            if (r.bellRung && Table != null && Table.Card.Kind != TrickKind.None) r.tags |= Table.Card.Tag;

            for (int i = 0; i < handed.Count; i++) bag.Remove(handed[i]);

            // 직군: 3초가 진행됐으면 던진 소품과 태운 소품은 돌아오지 않는다
            if (r.countdownRan && throwUid != 0) { r.thrown = true; bag.Remove(throwUid); }
            if (r.countdownRan && burnUid != 0) { r.burned = true; bag.Remove(burnUid); }

            // 2. 3초가 진행된 거래라면 저울에 올렸던 소품의 내구도를 1씩 깎는다
            // 3. 내구도 0인 소품을 제거한다
            int added = 0;
            if (r.countdownRan)
            {
                for (int i = 0; i < onScale.Length; i++)
                {
                    ItemInstance it = bag.Find(onScale[i].uid);
                    if (it == null) continue;           // 보스가 가져간 금괴, 현금 자루
                    it.CommitUse();
                    if (!it.IsBroken) continue;
                    r.brokenCount++;
                    r.brokenNames.Add(it.DisplayName);
                    bag.Remove(it.uid);
                }
                added += r.brokenCount * boss.breakAdd;
            }

            // 3-1. 폭주한 염산(내구도 1)은 가방에서 양옆 칸의 소품을 삭인다: 내구도 −1, 1 밑으로는 내려가지 않는다
            for (int i = 0; i < bag.items.Count; i++)
            {
                ItemInstance acid = bag.items[i];
                if (acid.data.kind != ItemKind.Acid || !acid.PartRampage) continue;
                for (int k = i - 1; k <= i + 1; k += 2)
                {
                    if (k < 0 || k >= bag.items.Count) continue;
                    ItemInstance n = bag.items[k];
                    if (n.data.kind == ItemKind.Acid || n.data.noWear || n.durability <= 1) continue;     // 압축 금괴는 삭지 않는다
                    n.durability--;
                    r.acidCorroded++;
                }
            }

            // 4. Standard contracts retain their original item charges.
            // An open ledger already fixed the exact amount on the stop frame.
            if (Table == null)
            {
                if (r.knocked && r.bellRung) added += KnockAddNow;
                if (r.countdownRan) added += RaidPenalty;
                if (r.exposedCount > 0)
                {
                    // 밀수품은 개당 +40. 광신도는 노출된 위조품도 더 무겁게 본다
                    int forged = boss.exposedForgeryAdd > 0 ? model.CountExposedForgery(ClothStripped) : 0;
                    added += (r.exposedCount - forged - r.exposedContraband) * boss.exposedAddPerItem
                        + forged * boss.exposedForgeryAdd + r.exposedContraband * boss.exposedContrabandAdd;
                }
                switch (r.outcome)
                {
                    case DealOutcome.Forfeit: added += boss.forfeitAdd; break;
                    case DealOutcome.Collapse: added += FailAddNow(true); break;
                    case DealOutcome.Voided:
                        // Direct discovery has already charged the inspection and
                        // every exposed prop. Do not add the generic failure again.
                        if (Guard != Parry.Beaten || r.exposedCount == 0 || r.contrabandVoid) added += FailAddNow(false);
                        break;
                    case DealOutcome.BarShortage:
                    case DealOutcome.Unlevel: added += FailAddNow(false); break;
                }
                if (RepeatedTags(r.tags) != ItemTag.None)
                {
                    r.lv1 = true;
                    added += RepeatAddNow(boss);
                }

                // 4-1. 보스 고유 의심 조건 (2단계 명세 2.1)
                if (r.countdownRan)
                {
                    if (boss.forgeryTapAdd > 0)
                    {
                        r.forgeryTaps = model.CountAudibleFakes(r.stepsRun);
                        added += r.forgeryTaps * boss.forgeryTapAdd;
                    }
                    if (Mods.probeMassKg > 0f && r.stepsRun > Mods.probeFromStep)
                    {
                        r.probeDetected = ProbeDetections(r.stepsRun);
                        added += r.probeDetected * boss.counter.probeDetectAdd;
                    }
                    if (boss.swingAdd > 0 && r.maxAbsDeg > boss.swingLimitDeg)
                    {
                        r.swung = true;
                        added += boss.swingAdd;
                    }
                }
                if (r.thrown) added += ThrowSuspicionAdd;              // 도굴꾼: 투척 1회에 +10, 맹인 감정사는 +20
                if (PendingRewindAdd > 0)
                {
                    r.rewindPenalty = true;
                    added += PendingRewindAdd;
                }
                added = Terms.SuspicionAdded(added, boss.suspicionMulPercent, r.tags);
            }

            // 5. 보스 기억: 액트 누적 3회가 된 태그는 다음 거래부터 카운터, 봉인 또는 검사 강화
            CounterDef cd = boss.counter;
            for (int bit = 0; bit < memory.usesInAct.Length; bit++)
            {
                ItemTag tag = (ItemTag)(1 << bit);
                if ((r.tags & tag) == ItemTag.None) continue;
                memory.usesInAct[bit]++;
                memory.dealsInRun[bit]++;
                memory.lastDealInRun[bit] = DealNumber;
                if (memory.usesInAct[bit] < boss.lv2UsesInAct) continue;
                if (cd.kind == CounterKind.SealTopTwoTags)
                {
                    // 악마: 액트 안에서 3회 쓴 태그를 추가로 봉인한다 (최대 3종). 넘치면 검사 강화
                    if (((memory.sealedTags | memory.freedTags) & tag) != ItemTag.None) continue;
                    if (BossMemory.CountTags(memory.sealedTags) < cd.sealMax)
                    {
                        memory.sealedTags |= tag;
                        r.newSealedTags |= tag;
                        continue;
                    }
                }
                else if (tag == cd.triggerTag && cd.kind != CounterKind.None)
                {
                    if (!memory.counterActive)
                    {
                        memory.counterActive = true;
                        r.counterNewlyActive = true;
                    }
                    continue;
                }
                if ((memory.inspectTags & tag) == ItemTag.None)
                {
                    memory.inspectTags |= tag;
                    r.newInspectTags |= tag;
                }
            }
            memory.lastRoundTags = r.tags;
            NoteSlip(r);

            if (Table != null)
                Suspicion = r.suspicionAfter;
            else
            {
                // 6. 의심 100% 검사. 지급은 유지한다.
                r.suspicionAdded = added;
                // 방화범: 3초를 끝까지 진행했으면 의심을 0으로 되돌린 뒤 이번 거래의 증가분만 더한다
                if (r.burned && r.stepsRun >= CountdownSteps)
                {
                    r.suspicionReset = true;
                    Suspicion = 0;
                }
                Suspicion = Math.Min(100, Suspicion + added);
                r.suspicionAfter = Suspicion;
                r.busted = Suspicion >= 100;
            }
            r.committed = true;
            trail[DealNumber - 1] = r.outcome;
            CommitRewards(r);
            RecordBossState();
            if (Rush != null) Rush.Settle(r, Guard);
            FinishReplay(r);
            layout.Clear();
            ResetJobPlan();         // 직군의 예약은 거래와 함께 끝난다
            ApplyJobPlan();
            RecomputePreview();
            Emit("거래 " + DealNumber + " 커밋: " + r.outcome + ", 지급 " + r.payoutG + "G, 의심 " +
                (Table == null ? "+" + added : ClaimScore.Signed(r.suspicionAdded)) + " → " +
                Suspicion + (Table == null ? "%" : "/" + Table.Line));
        }

        /// <summary>
        /// 청진기가 대고 있는 1초(스텝 100~200) 중 실제로 들은 구간에서 질량이 변한 속 아이템 수.
        /// 전차가 지나가는 동안은 못 듣는다. 붕괴로 일찍 끝났으면 거기까지만 듣는다.
        /// </summary>
        int ProbeDetections(int stepsRun)
        {
            float from = Mods.probeFromStep * ScaleGeometry.Dt;
            float to = Math.Min(Mods.probeToStep, stepsRun) * ScaleGeometry.Dt;
            if (Mods.env == EnvKind.Basement)
            {
                float tram0 = Mods.envT0, tram1 = Mods.envT0 + 1f;
                if (tram0 <= from + 1e-4f && tram1 >= to - 1e-4f) return 0;         // 내내 전차 소리
                if (tram0 <= from + 1e-4f) from = Math.Min(to, tram1);              // 앞쪽이 묻혔다
                else if (tram0 < to) to = tram0;                                     // 뒤쪽이 묻혔다
            }
            return to - from > 1e-4f ? model.CountChangingCores(from, to) : 0;
        }

        void AdvanceAfterResult()
        {
            if (Result.busted)
            {
                RunOverReason = Table == null ? "의심 100%: 적발" : "의심 " + Table.Now + " / 검사선 " + Table.Line + " · 적발";
                SetState(DealState.RunOver);
                return;
            }
            if (Round.eventAfter == MaintenanceEvent.ActSettlement || IsLastRoundOfAct)
            {
                DoSettlement();
                return;
            }
            EnterMaintenance(Round.eventAfter, Round.intelAfter);
        }

        // ───────────── Maintenance ─────────────

        /// <summary>장물아비가 와 있는가 (진열 6칸, 그중 3칸이 반값).</summary>
        public bool FenceOpen
        {
            get { return State == DealState.Maintenance && CurrentEvent == MaintenanceEvent.FenceHalfPrice; }
        }

        /// <summary>
        /// 첩보: 다음 거래의 보스 추 배치, 카운터 여부, 전차 시각 (2단계 명세 3.4).
        /// 다음 거래가 다음 액트의 첫 거래일 수도 있다. 마지막 거래 뒤에는 없다.
        /// </summary>
        IntelInfo BuildIntel()
        {
            int act = ActIndex, round = RoundIndex + 1;
            bool sameAct = round < boss.rounds.Length;
            if (!sameAct)
            {
                act++;
                round = 0;
                if (act >= acts.Length) return null;
            }
            BossDef next = acts[act];
            bool counterOn = sameAct ? memory.counterActive : next.counter.kind == CounterKind.SealTopTwoTags;
            ItemTag seals = NextSealedTags;
            RoundMods m = BuildMods(act, round, counterOn, seals);
            intelForDeal = DealsBefore(act) + round + 1;
            return new IntelInfo
            {
                nextRound = next.rounds[round],
                heatLamp = counterOn && next.counter.kind == CounterKind.HeatLamp,
                nextBossName = next.displayName,
                counter = counterOn ? next.counter.kind : CounterKind.None,
                sealedTags = seals,
                env = m.env,
                envT0 = m.envT0,
                envPhase = m.envPhase
            };
        }

        public float MaintenanceTimeLeft
        {
            get
            {
                if (State != DealState.Maintenance) return 0f;
                float limit = MaintPhase == MaintenancePhase.Tidy ? rules.searchTidySec
                    : MaintPhase == MaintenancePhase.SearchResult ? rules.searchResultSec : rules.maintenanceSec;
                return Math.Max(0f, limit - stateTimer);
            }
        }

        /// <summary>기본 상점의 가격. 늘 정가다. 할인은 장물아비 진열(fenceSlots)의 세 칸에만 붙는다.</summary>
        public int PriceOf(ItemDef def)
        {
            return def.priceG;
        }

        /// <summary>
        /// 기본 상점에 나와 있는 소품인가. 밀수품은 기본 상점에서 팔지 않고, 장물아비 진열의 밀수품 칸에만 나온다.
        /// </summary>
        public bool IsOnSale(ItemDef def)
        {
            return def != null && def.sold && !def.contraband;
        }

        public bool CanBuy(string itemId, out string reason)
        {
            ItemDef def = FindDef(itemId);
            if (!ShopOpen || def == null) { reason = State == DealState.Maintenance ? SearchBusy : "정비 단계가 아니다"; return false; }
            if (!IsOnSale(def)) { reason = def.contraband ? "장물아비만 파는 밀수품이다" : "팔지 않는 소품이다"; return false; }
            return CanPay(PriceOf(def), def, out reason, true);
        }

        public bool TryBuy(string itemId, out string reason)
        {
            if (!CanBuy(itemId, out reason)) return false;
            ItemDef def = FindDef(itemId);
            Pay(PriceOf(def));                  // 결제 직후 현금 자루 칸 수는 cashG에서 다시 계산된다
            bag.Add(def);
            Did(MaintAction.Buy);
            return true;
        }

        const string SearchBusy = "수색 중에는 자리 바꾸기와 버리기만 할 수 있다";

        public bool CanRepair(int uid, out string reason)
        {
            ItemInstance it = bag.Find(uid);
            if (!ShopOpen || it == null) { reason = State == DealState.Maintenance ? SearchBusy : "정비 단계가 아니다"; return false; }
            if (it.IsContraband) { reason = "밀수품은 수리할 수 없다"; return false; }
            if (it.data.noWear) { reason = "닳지 않는 소품이다"; return false; }      // 압축 금괴: 제 값을 풀어 제 수리비를 낼 수 없다
            if (!it.CanRepair) { reason = "내구도가 최대"; return false; }
            return CanPay(it.RepairCostG, null, out reason, true);
        }

        public bool TryRepair(int uid, out string reason)
        {
            if (!CanRepair(uid, out reason)) return false;
            ItemInstance it = bag.Find(uid);
            Pay(it.RepairCostG);
            it.Repair();
            Did(MaintAction.Repair);
            return true;
        }

        /// <summary>속 채우기 합성. 정비에서만 하고 분해할 수 없다. 가방 2칸이 1칸으로 준다.</summary>
        public bool TryCombine(int shellUid, int coreUid, out string reason)
        {
            ItemInstance shell = bag.Find(shellUid);
            ItemInstance core = bag.Find(coreUid);
            if (!ShopOpen || shell == null || core == null) { reason = State == DealState.Maintenance ? SearchBusy : "정비 단계가 아니다"; return false; }
            if (shell.Slots > 0 && shell.CoreCount >= shell.Slots) { reason = "이미 속이 찬 틀"; return false; }
            if (!shell.TryInsertCore(core)) { reason = "합성할 수 없는 조합"; return false; }
            bag.Remove(coreUid);
            Did(MaintAction.Combine);
            reason = null;
            return true;
        }

        /// <summary>가방에서 쓸 수 있는 도구(드릴, 광택제)를 찾는다. 없으면 null.</summary>
        public ItemInstance FindTool(ItemKind kind)
        {
            for (int i = 0; i < bag.items.Count; i++)
                if (bag.items[i].data.kind == kind && bag.items[i].durability > 0) return bag.items[i];
            return null;
        }

        public bool CanHollow(int targetUid, out string reason)
        {
            ItemInstance target = bag.Find(targetUid);
            if (!ShopOpen || target == null) { reason = State == DealState.Maintenance ? SearchBusy : "정비 단계가 아니다"; return false; }
            if (FindTool(ItemKind.Drill) == null) { reason = "수동 드릴이 없다"; return false; }
            if (!target.data.canHollow) { reason = "속을 팔 수 없는 소품이다"; return false; }
            if (target.hollowed) { reason = "이미 속을 팠다"; return false; }
            if (target.data.kind == ItemKind.Compressed)
            {
                // 파낸 금 400G가 현금으로 돌아온다. 넣을 칸이 없으면 거부한다 (넘친 현금은 정비가 끝날 때 버려진다)
                int refund = target.data.cashValueG - (int)Math.Round(target.data.cashValueG * ItemInstance.HollowMassFactor);
                int cashAfter = bag.cashG + refund;
                float weight = bag.ItemWeightKg - target.OwnMassKg * (1f - ItemInstance.HollowMassFactor);     // 파낸 만큼 가벼워진다
                if (bag.ItemSlots + Bag.CashSlots(cashAfter, rules) > rules.bagSlots
                    || weight + cashAfter / (float)rules.cashPerSlotG > rules.bagMaxKg + 1e-4f)
                { reason = "돌려받을 " + refund + "G를 넣을 칸이 없다"; return false; }
            }
            reason = null;
            return true;
        }

        /// <summary>
        /// 속 파내기 (2단계 명세 1.3): 무게 × 0.6, 속 1칸, 흔적 +1, [속 파내기] 태그. 되돌릴 수 없다.
        /// 드릴 내구도가 1 깎이고, 폭주한 드릴(내구도 1)로 파면 흔적이 +2다. 내구도 0이 된 드릴은 부서진다.
        /// </summary>
        public bool TryHollow(int targetUid, out string reason)
        {
            if (!CanHollow(targetUid, out reason)) return false;
            ItemInstance target = bag.Find(targetUid);
            ItemInstance drill = FindTool(ItemKind.Drill);
            target.hollowed = true;
            target.trace += drill.PartRampage ? 2 : 1;
            // 압축 금괴를 파면 파낸 금 400G가 현금으로 돌아오고, 남은 금괴의 값은 600G가 된다
            if (target.data.kind == ItemKind.Compressed) bag.cashG += target.data.cashValueG - target.CashValueG;
            UseTool(drill);
            Did(MaintAction.Hollow);
            return true;
        }

        public bool CanPolish(int targetUid, out string reason)
        {
            ItemInstance target = bag.Find(targetUid);
            if (!ShopOpen || target == null) { reason = State == DealState.Maintenance ? SearchBusy : "정비 단계가 아니다"; return false; }
            if (FindTool(ItemKind.Polish) == null) { reason = "광택제가 없다"; return false; }
            if (target.polished) { reason = "이미 광택제를 썼다"; return false; }
            if (target.TraceTotal <= 0) { reason = "지울 흔적이 없다"; return false; }
            reason = null;
            return true;
        }

        /// <summary>
        /// 광택제: 소품 1개의 흔적 −1, 소품당 1회. 폭주한 광택제(내구도 1)는 50% 확률로 흔적이 줄지 않는다.
        /// 실패해도 그 소품에는 다시 쓸 수 없다. worked가 false면 헛일이었다.
        /// </summary>
        public bool TryPolish(int targetUid, out bool worked, out string reason)
        {
            worked = false;
            if (!CanPolish(targetUid, out reason)) return false;
            ItemInstance target = bag.Find(targetUid);
            ItemInstance polish = FindTool(ItemKind.Polish);
            worked = true;
            if (polish.PartRampage)
            {
                var toolRng = new XorShift32(unchecked(runSeed * 0x2545F491u ^ ((uint)(DealNumber * 131 + (++toolUses)) * 0x9E3779B9u)));
                worked = toolRng.NextFloat() >= polish.data.rampageChance;
            }
            target.polished = true;
            if (worked)
            {
                if (target.trace > 0) target.trace--;
                else if (target.core != null && target.core.trace > 0) target.core.trace--;
                else if (target.core2 != null && target.core2.trace > 0) target.core2.trace--;
            }
            UseTool(polish);
            Did(worked ? MaintAction.Polish : MaintAction.PolishWasted);
            return true;
        }

        void UseTool(ItemInstance tool)
        {
            tool.durability--;
            if (tool.durability <= 0) bag.Remove(tool.uid);
        }

        /// <summary>
        /// 화약의 T, 전자석의 T_on·T_off를 정한다 (0.5초 단위). 배치와 정비에서 바꿀 수 있다.
        /// part: 0은 겉 소품, 1·2는 속 아이템. 전자석은 켜는 시각이 끄는 시각보다 빨라야 한다.
        /// </summary>
        public bool TrySetTimer(int uid, int part, float t, float t2, out string reason)
        {
            ItemInstance it = bag.Find(uid);
            if (State != DealState.Placement && State != DealState.Maintenance) { reason = "지금은 바꿀 수 없다"; return false; }
            ItemInstance target = it == null ? null : (part == 0 ? it : it.CoreAt(part - 1));
            if (target == null || !target.data.hasTimer) { reason = "시각을 정하는 소품이 아니다"; return false; }
            ItemDef d = target.data;
            t = SnapTimer(t);
            if (t < d.timerMin - 1e-4f || t > d.timerMax + 1e-4f) { reason = d.timerMin + "~" + d.timerMax + "초 사이여야 한다"; return false; }
            if (d.hasTimer2)
            {
                t2 = SnapTimer(t2);
                if (t2 > ScaleGeometry.Steps * ScaleGeometry.Dt + 1e-4f || t2 <= t + 1e-4f) { reason = "끄는 시각은 켜는 시각보다 늦어야 한다"; return false; }
                target.timer2 = t2;
            }
            target.timer = t;
            if (State == DealState.Placement) RecomputePreview();
            reason = null;
            return true;
        }

        static float SnapHalf(float t) { return (float)Math.Round(t * 2f) / 2f; }

        /// <summary>
        /// 정비를 끝내고 다음 거래로 간다. 수색 정리 중이었으면 그 자리에서 수색을 받고 넘어간다
        /// (수색에서 의심이 100%가 되면 런이 끝난다).
        /// </summary>
        public bool NextDeal()
        {
            if (State != DealState.Maintenance) return false;
            if (MaintPhase == MaintenancePhase.Tidy)
            {
                RunSearch();
                if (State != DealState.Maintenance) return true;
            }
            return EndMaintenance();
        }

        bool EndMaintenance()
        {
            // 수색으로 압수된 물건까지 반영한 뒤, 현금 폐기·막 전환·저장보다 먼저 검사한다.
            if (MissingNextBars > 0) return false;
            // 정비를 마치면 넘친 만큼 현금을 폐기한다
            if (bag.Overflowing(rules))
            {
                CashDiscardedG = bag.DiscardOverflowCash(rules);
                Emit("가방이 넘쳐 현금 " + CashDiscardedG + "G를 버렸다");
            }
            if (actAdvancePending)
            {
                // 정산 뒤 정비가 끝났다: 다음 보스의 첫 거래로
                actAdvancePending = false;
                ActIndex++;
                RoundIndex = 0;
                BeginAct();
            }
            else
            {
                RoundIndex++;
            }
            EnterDealIntro();
            return true;
        }

        // ───────────── 액트 정산 ─────────────

        void DoSettlement()
        {
            var s = new SettlementResult();
            s.actNumber = ActIndex + 1;
            s.final = IsLastAct;
            s.fullRepay = boss.fullRepay;
            s.debtBeforeG = DebtG;
            s.debtWithInterestG = DebtG + Money.CeilPercent(DebtG, rules.compoundPercent);
            // 마지막 보스는 빚 전액을, 그 전에는 25%를 받아 간다
            s.tabG = TabG;
            s.mandatoryG = (s.fullRepay ? s.debtWithInterestG : Money.CeilPercent(s.debtWithInterestG, rules.mandatoryPercent)) + s.tabG;
            // 압축 금괴도 1,000G 단위로 풀어 낸다. 그래도 모자라면 빼돌린 돈에서 메운다
            s.paid = FundsG + StashG >= s.mandatoryG;
            if (s.paid)
            {
                s.fromStashG = Math.Max(0, s.mandatoryG - FundsG);
                StashG -= s.fromStashG;
                Pay(s.mandatoryG - s.fromStashG);
                s.remainingDebtG = s.debtWithInterestG + s.tabG - s.mandatoryG;
            }
            else
            {
                s.remainingDebtG = s.debtWithInterestG + s.tabG;
                if (s.fullRepay)
                {
                    s.runOver = true;
                    RunOverReason = (s.tabG > 0 ? "빚과 외상 " : "빚 ") + s.mandatoryG.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + "G를 다 갚지 못했다";
                }
                else
                {
                    // 연체: 1번째 [녹슨 축], 2번째 [떨리는 손], 3번째에 런 종료. 저주는 런이 끝날 때까지 남는다
                    Overdue++;
                    s.overdueCount = Overdue;
                    if (Overdue >= rules.overdueRunOverAt)
                    {
                        s.runOver = true;
                        RunOverReason = "의무 상환을 " + Overdue + "번 못 냈다";
                    }
                    else if (Overdue == 1)
                    {
                        s.curse = "[녹슨 축]";
                        CurseRustyAxis = true;
                    }
                    else
                    {
                        s.curse = "[떨리는 손]";
                        CurseShakyHand = true;
                    }
                }
            }
            s.cleared = s.final && s.paid;
            s.demoEnd = rules.demo && s.final;
            s.cashAfterG = bag.cashG;
            s.suspicionBefore = Suspicion;
            s.suspicionAfter = rules.halveSuspicionBetweenActs ? Suspicion / 2 : Suspicion;
            DebtG = s.remainingDebtG;
            TabG = 0;           // 갚았거나, 못 갚아서 빚에 얹혔다
            Settlement = s;
            SetState(DealState.ActSettlement);
        }

        /// <summary>정산 화면에서 다음 액트로 갈 수 있는가. 마지막 액트이거나 런이 끝났으면 못 간다.</summary>
        public bool CanContinueAfterSettlement
        {
            get { return State == DealState.ActSettlement && Settlement != null && !Settlement.final && !Settlement.runOver; }
        }

        /// <summary>
        /// 정산을 확인하고 넘어간다. 의심은 절반(내림)만 이월하고, 장물아비 정비를 거친 뒤 다음 보스의 첫 거래로 간다.
        /// 액트 마지막 거래 뒤의 장물아비는 정산 다음에 온다 (2단계 명세 3.4).
        /// </summary>
        public bool ContinueAfterSettlement()
        {
            if (!CanContinueAfterSettlement) return false;
            Suspicion = Settlement.suspicionAfter;
            actAdvancePending = true;
            EnterMaintenance(MaintenanceEvent.FenceHalfPrice, Round.intelAfter);
            BeginInspectorIfDue();          // 2회차부터 액트 2와 4의 정산 직후
            return true;
        }

        void SetState(DealState next)
        {
            State = next;
            stateTimer = 0f;
            var handler = StateChanged;
            if (handler != null) handler(next);
        }

        void Emit(string message)
        {
            var handler = Log;
            if (handler != null) handler(message);
        }
    }
}
