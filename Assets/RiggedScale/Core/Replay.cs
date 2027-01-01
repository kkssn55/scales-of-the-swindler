using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    // 리플레이 내보내기 (2단계 명세 4.1). 15초 컷의 시간표와, 한 거래를 다시 그리는 데 필요한 기록이다.
    // 3초 구간은 되감기 버퍼(스텝별 각도와 소품 프레임)를 그대로 복사해 쓴다. 판정에는 영향이 없다.

    public enum ReplayPart { Placement, Countdown, Stamp, Collapse, Money, Logo, Done }

    /// <summary>리플레이에 나오는 소품 하나. 종을 친 순간의 배치다.</summary>
    public struct ReplayItem
    {
        public int uid;
        public ItemDef def;
        public Cell3 cell;
        public bool rotated;
        public float placedAt;          // 배치 단계가 시작된 뒤 몇 초에 놓았는가 (되감기 전후를 이어 붙인 시계)
        public bool collapses;          // 판정 뒤에 떨어지는가 (성사면 보스가 가져갈 금괴는 남는다)
        public bool thrown;             // 도굴꾼이 던진 것: 보스 접시에 있고, 판정 뒤에도 그 자리다
        public float throwT;            // 던진 것이 보스 접시에 닿는 시각 (3초가 시작된 뒤)
        public float goneAtSec;         // 덮개: 보스가 벗겼으면 0, 탔으면 그 시각. 아니면 아주 큰 값
    }

    /// <summary>
    /// 한 거래의 리플레이 기록. 3초가 진행된 거래의 판정에서 채우고, 커밋에서 돈과 의심을 채우면 <see cref="ready"/>가 된다.
    /// 배열은 처음 한 번만 할당한다.
    /// </summary>
    public sealed class ReplayClip
    {
        public bool ready;                      // 커밋까지 끝나 재생할 수 있다
        public int dealNumber;
        public string bossName;
        public string bossId;                   // 방의 색과 보스의 몸을 고른다
        public uint launchSeed;                 // 파편이 튀는 방향의 시드 (붕괴 연출과 같은 식)
        public readonly List<ReplayItem> items = new List<ReplayItem>(RewindBuffer.MaxItems);
        public BossWeight[] weights = new BossWeight[0];
        public float placementSec;              // 배치에 걸린 시간
        public int steps;                       // 실제로 진행한 스텝 수
        public int countdownSteps;              // 끝까지 가면 몇 스텝인가 (270~330, 시계공 150)
        public bool judgeWholeCountdown;
        public int JudgeStartStep => judgeWholeCountdown ? 0 : stampStartStep;
        public StampReading StampAt(int sampleCount) =>
            new StampReading(thetaDeg, Math.Min(steps, Math.Max(0, sampleCount)), JudgeStartStep, toleranceDeg);

        public int stampStartStep;
        public float toleranceDeg = 3f;         // 허용 띠 (시계공 1.2°). 삐걱 소리를 내는 경계이고, 눈금판의 초록 띠다
        public float collapseDeg = 10f;         // 그 거래의 보스가 무너뜨리는 각도 (눈금판의 붉은 구역이 시작하는 곳)
        public float swingLimitDeg;             // 흔들림 한도가 있는 보스면 그 각도 (밀수선장 6°), 없으면 0
        public readonly float[] thetaDeg = new float[ScaleGeometry.MaxCountdownSteps];
        public readonly ItemFrame[] frames = new ItemFrame[ScaleGeometry.MaxCountdownSteps * RewindBuffer.MaxItems];
        public readonly int[] pointUid = new int[RewindBuffer.MaxItems];
        public readonly bool[] pointDrawn = new bool[RewindBuffer.MaxItems];    // 플레이어 접시의 겉 소품인가 (보스 추, 나무판, 속 아이템은 아니다)
        public int pointCount;
        public DealOutcome outcome;
        public DealGrade grade;                 // 성사의 등급. 금화에 섞이는 루비의 수를 정한다
        public bool stamped;                    // 도장이 찍혔는가 (3초를 끝까지 갔다)
        public float finalDeg;
        public bool clothStripped;
        public int liftStep, guardStep, strikeStep, recallStep;
        public Parry guard;
        public int payoutG, sleightG;
        public int cashBeforeG, cashAfterG;
        public int debtG;
        public int suspicionBefore, suspicionAfter;
        public int barsTaken;

        public float ThetaAt(int step)
        {
            if (steps <= 0) return 0f;
            if (step < 0) step = 0;
            if (step >= steps) step = steps - 1;
            return thetaDeg[step];
        }

        public ItemFrame FrameAt(int step, int point)
        {
            if (step < 0) step = 0;
            if (step >= steps) step = steps - 1;
            return frames[step * RewindBuffer.MaxItems + point];
        }
    }

    /// <summary>
    /// 15초 컷의 시간표 (명세 4.1): 0~3초 배치 4배속, 3~6초 카운트다운, 6~6.5초 도장, 6.5~9초 붕괴 슬로모,
    /// 9~12초 돈이 들어오고 빚 숫자가 줄어드는 UI, 12~15초 로고. 30 fps, 450프레임.
    /// </summary>
    public static class ReplayCut
    {
        public const float PlacementEnd = 3f;
        public const float CountdownEnd = 6f;
        public const float StampEnd = 6.5f;
        public const float CollapseEnd = 9f;
        public const float MoneyEnd = 12f;

        /// <summary>
        /// 리플레이에서 눈금판과 바늘을 그리는가. 배치·카운트다운·도장·붕괴 구간(0~9초)에만 그린다.
        /// 돈 구간(9~12초)과 로고 구간(12~15초)은 돈과 빚, 로고를 보여 주는 자리라 저울을 읽을 일이 없고,
        /// 그대로 두면 붕괴로 기운 바늘과 흐린 구역, 판정 표시가 끝까지 남는다.
        /// </summary>
        public static bool DialShown(float t) { return t < CollapseEnd; }

        /// <summary>리플레이에서 눈금판을 판정 표시로 바꾸는가: 붕괴 구간(6.5~9초)에만. 실제 판정 화면과 같은 표현이다.</summary>
        public static bool DialVerdict(float t) { return t >= StampEnd && t < CollapseEnd; }
        public const float TotalSec = 15f;
        public const float PlacementSpeed = 4f;
        public const int Fps = 30;
        public const int FrameCount = 450;
        public const float MoneyCountSec = 2f;          // 숫자가 2초 동안 움직이고 1초 머문다
        public const float LogoFadeSec = 0.5f;
        public const float Gravity = 9.81f;

        static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }

        public static float FrameTime(int frame) { return frame / (float)Fps; }

        public static ReplayPart PartAt(float t)
        {
            if (t < PlacementEnd) return ReplayPart.Placement;
            if (t < CountdownEnd) return ReplayPart.Countdown;
            if (t < StampEnd) return ReplayPart.Stamp;
            if (t < CollapseEnd) return ReplayPart.Collapse;
            if (t < MoneyEnd) return ReplayPart.Money;
            if (t < TotalSec) return ReplayPart.Logo;
            return ReplayPart.Done;
        }

        /// <summary>그 구간이 시작한 뒤로 흐른 시간 (초).</summary>
        public static float PartTime(float t)
        {
            switch (PartAt(t))
            {
                case ReplayPart.Placement: return t;
                case ReplayPart.Countdown: return t - PlacementEnd;
                case ReplayPart.Stamp: return t - CountdownEnd;
                case ReplayPart.Collapse: return t - StampEnd;
                case ReplayPart.Money: return t - CollapseEnd;
                case ReplayPart.Logo: return t - MoneyEnd;
                default: return t - TotalSec;
            }
        }

        /// <summary>
        /// 배치 구간의 재생 속도. 기본 4배속이고, 배치가 12초보다 길었으면 3초 안에 다 들어가게 더 빨리 돌린다.
        /// </summary>
        public static float PlacementRate(ReplayClip clip)
        {
            float need = clip.placementSec / PlacementEnd;
            return need > PlacementSpeed ? need : PlacementSpeed;
        }

        /// <summary>컷의 t초에 그 소품이 저울에 놓여 있는가. 배치 구간이 끝나면 전부 놓여 있다.</summary>
        public static bool Placed(ReplayClip clip, ReplayItem item, float t)
        {
            if (t >= PlacementEnd) return true;
            return item.placedAt <= t * PlacementRate(clip) + 1e-4f;
        }

        /// <summary>
        /// 던진 소품이 컷의 t초에 있는 자리. 닿기 ThrowView.ReplayArcSec초 전에 화면 오른쪽에서 날아 들어온다. 그 전과, 닿기 전에 저울이 무너진 거래의
        /// 판정 뒤에는 false (보이지 않는다). 3초 구간은 기록한 스텝의 시각을 쓰므로 소품이 닿는 순간과 저울이 기우는 순간이 맞는다.
        /// </summary>
        public static bool Thrown(ReplayClip clip, ReplayItem item, float t, out Vec3f pos, out float turnDeg)
        {
            float sec = t < PlacementEnd ? t - PlacementEnd : StepAt(clip, t) * ScaleGeometry.Dt;
            pos = ThrowView.Fly(ThrowView.FromOffstage, ThrowView.ReplayArcSec, ThrowView.ReplayArcHeight, item.def, item.cell.x, item.cell.y, item.throwT, sec, out turnDeg);
            return sec > item.throwT - (t < CountdownEnd ? ThrowView.ReplayArcSec : 0f);
        }

        /// <summary>
        /// 컷의 t초에 보여 줄 스텝. 3~6초에 기록한 스텝 전부를 고르게 편다 (시계공의 150스텝이나 도중에 무너진 거래도 3초에 맞춘다).
        /// 그 전에는 −1 (아직 3초 전), 그 뒤에는 마지막 스텝.
        /// </summary>
        public static int StepAt(ReplayClip clip, float t)
        {
            if (clip.steps <= 0 || t < PlacementEnd) return -1;
            if (t >= CountdownEnd) return clip.steps - 1;
            int s = (int)((t - PlacementEnd) / (CountdownEnd - PlacementEnd) * clip.steps);
            return s >= clip.steps ? clip.steps - 1 : s;
        }

        /// <summary>스텝 s가 컷에서 나오는 시각 (초).</summary>
        public static float TimeOfStep(ReplayClip clip, int step)
        {
            if (clip.steps <= 0) return PlacementEnd;
            return PlacementEnd + (CountdownEnd - PlacementEnd) * step / clip.steps;
        }

        /// <summary>조여 온 정도 (0~1): 비네트와 시야각. 3초 구간에서 오르고, 도장 뒤 0.3초에 풀린다.</summary>
        public static float Tension(ReplayClip clip, float t)
        {
            if (clip.countdownSteps <= 0 || t < PlacementEnd) return 0f;
            float full = Clamp01(clip.steps / (float)clip.countdownSteps);
            if (t < CountdownEnd) return full * (t - PlacementEnd) / (CountdownEnd - PlacementEnd);
            return full * (1f - Clamp01((t - CountdownEnd) / CountdownFx.RecoverSec));
        }

        /// <summary>컷의 t초에 보여 줄 빔 각도. 도장 구간에서는 마지막 각도에 멈춰 있고, 붕괴 구간에서 0.3배속으로 넘어간다.</summary>
        public static float BeamDeg(ReplayClip clip, float t)
        {
            if (t < PlacementEnd) return 0f;
            if (t < CountdownEnd) return clip.ThetaAt(StepAt(clip, t));
            return CollapsePlan.BeamAngle(clip.finalDeg, CollapseTime(t));
        }

        /// <summary>
        /// 도장의 높이 (안무 좌표): 3초 구간에는 실제 플레이의 그 스텝과 같고, 도장 구간에는 찍은 채로 눌러 두었다가 붕괴 구간에 떼어 올린다.
        /// </summary>
        public static float StampY(ReplayClip clip, float t)
        {
            if (t < CountdownEnd) return BossChoreography.StampY(StepAt(clip, t), clip.stampStartStep, clip.countdownSteps);
            float up = Clamp01((t - StampEnd) / 0.3f);
            return BossChoreography.StampDownY + (BossChoreography.StampUpY - BossChoreography.StampDownY) * up * up * (3f - 2f * up);
        }

        /// <summary>돈 구간에서 금화가 쏟아지기 시작한 뒤의 시각 (판정 화면의 시각으로). 실제 플레이의 폭포를 그대로 쓴다.</summary>
        public static float PourTime(float t) { return t - CollapseEnd + 0.30f; }

        /// <summary>붕괴 연출 쪽에서 흐른 시간: 6.5초부터 0.3배속. 2.5초 동안 0.75초 분량이 흐른다.</summary>
        public static float CollapseTime(float t)
        {
            if (t <= StampEnd) return 0f;
            float end = t < CollapseEnd ? t : CollapseEnd;
            return (end - StampEnd) * ImpactFx.SlowScale;
        }

        /// <summary>도장 구간의 카메라 셰이크 (6초부터 0.3초).</summary>
        public static Vec3f Shake(ReplayClip clip, float t)
        {
            if (t < CountdownEnd) return new Vec3f(0f, 0f, 0f);
            return ImpactFx.ShakeOffset(t - CountdownEnd, clip.launchSeed);
        }

        /// <summary>파편 index가 붕괴 시작 뒤 tau초에 처음 자리에서 옮겨 간 양. 부딪힘 없이 포물선으로 떨어진다.</summary>
        public static Vec3f DebrisOffset(ReplayClip clip, int index, float tau)
        {
            Vec3f v = CollapsePlan.LaunchVelocity(clip.launchSeed, index);
            return new Vec3f(v.x * tau, v.y * tau - 0.5f * Gravity * tau * tau, v.z * tau);
        }

        /// <summary>
        /// 파편 index가 붕괴 시작 뒤 tau초에 있는 자리 (무대 좌표). from에서 포물선으로 튀어 나가 테이블에 두 번 튀고 눕는다.
        /// half는 누웠을 때 높이의 반, turns는 그때까지 돈 바퀴 수 (누울 때 온전한 바퀴가 되어 제 모습으로 눕는다).
        /// </summary>
        public static Vec3f DebrisAt(ReplayClip clip, int index, Vec3f from, float half, float tau, out float turns)
        {
            Vec3f v = CollapsePlan.LaunchVelocity(clip.launchSeed, index), at = from, now = from;
            float floor = StageGeometry.TableY + half, clock = 0f;
            bool found = false;
            for (int hop = 0; hop < 3; hop++)
            {
                float down = at.y > floor ? at.y - floor : 0f, t = tau - clock;
                float land = (v.y + (float)Math.Sqrt(v.y * v.y + 2f * Gravity * down)) / Gravity;      // 이 뜀이 테이블에 닿는 때
                float x = at.x + v.x * land, z = at.z + v.z * land;
                bool table = Math.Abs(x) < RoomParts.TableHalfX && z > RoomParts.TableFrontZ && z < RoomParts.TableBackZ;
                if (!found && (t < land || !table))
                {
                    now = new Vec3f(at.x + v.x * t, at.y + v.y * t - 0.5f * Gravity * t * t, at.z + v.z * t);
                    found = true;
                }
                if (!table)
                {
                    turns = tau * 1.3f;         // 테이블 밖으로 떨어지는 것은 계속 돈다
                    return now;
                }
                at = new Vec3f(x, floor, z);
                v = new Vec3f(v.x * 0.5f, (Gravity * land - v.y) * 0.30f, v.z * 0.5f);
                clock += land;
            }
            float k = Clamp01(tau / clock);
            turns = (1 + index % 2) * k * (2f - k);
            return found ? now : at;
        }

        /// <summary>돈 구간에서 숫자가 움직인 정도 (0~1). 9초에 0, 11초에 1.</summary>
        public static float MoneyProgress(float t)
        {
            float k = Clamp01((t - CollapseEnd) / MoneyCountSec);
            return k * k * (3f - 2f * k);
        }

        /// <summary>돈 구간에 보여 줄 현금.</summary>
        public static int CashShown(ReplayClip clip, float t)
        {
            return clip.cashBeforeG + (int)Math.Round((clip.cashAfterG - clip.cashBeforeG) * (double)MoneyProgress(t));
        }

        /// <summary>
        /// 돈 구간에 보여 줄 "남은 빚": 빚에서 지금 현금을 뺀 값 (0 아래로는 내려가지 않는다).
        /// 빚 자체는 액트 정산에서만 줄어서, 현금이 들어오는 만큼 갚을 돈이 줄어드는 것으로 보여 준다.
        /// </summary>
        public static int DebtLeftShown(ReplayClip clip, float t)
        {
            int left = clip.debtG - CashShown(clip, t);
            return left < 0 ? 0 : left;
        }

        public static float LogoAlpha(float t)
        {
            return Clamp01((t - MoneyEnd) / LogoFadeSec);
        }
    }

    /// <summary>내보낸 폴더(그림 450장과 audio.wav)에 대한 약속: 파일 이름과, 영상 하나로 묶는 ffmpeg 한 줄.</summary>
    public static class ReplayExport
    {
        public const string SoundFile = "audio.wav";
        public const string MovieFile = "replay.mp4";
        public const string NoteFile = "README.txt";

        /// <summary>n번째(1부터) 프레임 그림의 파일 이름.</summary>
        public static string FrameFile(int n)
        {
            return "frame_" + n.ToString("0000", System.Globalization.CultureInfo.InvariantCulture) + ".jpg";
        }

        /// <summary>
        /// 그림과 소리를 영상 하나로 묶는 ffmpeg 명령. frameStep장마다 한 장씩 찍었으면 그만큼 느린 프레임률로 읽는다.
        /// H.264(yuv420p)는 가로세로가 짝수여야 해서, 창 크기가 홀수여도 되게 한 줄씩 채운다 (pad).
        /// JPG는 색 범위가 0~255(전체 범위)인데, 새 ffmpeg(8.x)는 그 범위를 그대로 영상에 넘긴다. 전체 범위 표기를 무시하는
        /// 재생기에서 색이 달라 보이지 않게 영상의 표준 범위(16~235)로 바꿔 쓴다 (scale=out_range=tv).
        /// 소수점은 어느 나라 설정에서도 점으로 쓴다.
        /// </summary>
        public static string FfmpegLine(int frameStep)
        {
            if (frameStep < 1) frameStep = 1;
            string rate = (ReplayCut.Fps / (float)frameStep).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            return "ffmpeg -framerate " + rate + " -i frame_%04d.jpg -i " + SoundFile
                + " -vf \"pad=ceil(iw/2)*2:ceil(ih/2)*2,scale=out_range=tv,format=yuv420p\" -c:v libx264 -pix_fmt yuv420p -c:a aac -shortest " + MovieFile;
        }
    }

    /// <summary>
    /// 리플레이의 소리 한 줄. 실제 플레이에서 나는 소리를 컷의 시간표로 옮긴다: 같은 파형, 같은 크기(<see cref="SoundMix"/>), 같은 규칙이다.
    /// 배치 구간에는 소품이 나타날 때마다 올리는 소리, 3초 구간에는 시작하는 순간 천을 걷는 소리(천이 벗겨진 거래만), 심박과 삐걱,
    /// 차오르는 긴장과 도장 구간이 시작하는 10스텝의 무음, 버티는 똑 소리, 6초에 도장, 6.08초에 붕괴음, 6.16초에 성사의 화음(실패면 내려앉는 화음),
    /// 돈이 들어오는 2초에 쏟아지는 금화와 한 음씩 올라가는 동전, 12초에 낮은 종.
    /// 3초 구간의 소리는 심박 말고는 실제 플레이처럼 1 kHz 로우패스를 거친다.
    /// 검사 0.8초의 소리(경고음, 두드림)는 컷에 그 구간이 없어서 넣지 않는다. 12초의 종은 로고에 붙인 것이라 컷에만 있다.
    /// 컷은 진행한 스텝을 3초에 펴서 보여 주므로(시계공의 150스텝도 3초), 스텝으로 정한 소리의 시각과 무음의 길이도 같이 늘어난다.
    /// 15초를 한 줄로 섞어(모노, 44.1 kHz) 프레임 그림과 따로 WAV 파일로 내보내고, 영상으로 묶을 때 같이 넣는다.
    /// </summary>
    public static class ReplayAudio
    {
        public const float CoinGapSec = SoundMix.CoinGapSec;

        public static float[] Mix(ReplayClip clip)
        {
            float scale;
            return Mix(clip, out scale);
        }

        /// <summary>
        /// scale: 겹친 소리가 0.95를 넘어서 전체를 줄였으면 그 배율, 아니면 1. 크기 표는 늘 겹치는 도장과 붕괴음이 0.95 아래에 들게 잡혀 있어서
        /// 보통은 1이다. 1보다 작으면 내보낸 소리 전체가 표보다 그만큼 작다.
        /// </summary>
        public static float[] Mix(ReplayClip clip, out float scale, System.Func<FxSound, float[]> sample = null)
        {
            if (sample == null) sample = FxSynth.Make;
            var mix = new float[(int)(ReplayCut.TotalSec * FxSynth.SampleRate)];

            // 배치 구간: 소품이 나타나는 순간마다 올리는 소리. 같은 순간에 여럿이면 한 번만 (실제 플레이의 문과 같은 간격)
            float[] place = sample(FxSound.Place);
            float lastPlace = float.NegativeInfinity;
            for (float t = 0f; t < ReplayCut.PlacementEnd; t += 1f / ReplayCut.Fps)
            {
                bool appeared = false;
                for (int i = 0; i < clip.items.Count; i++)
                {
                    ReplayItem item = clip.items[i];
                    float before = t - 1f / ReplayCut.Fps;
                    if (ReplayCut.Placed(clip, item, t) && (before < 0f || !ReplayCut.Placed(clip, item, before))) appeared = true;
                }
                if (appeared && t - lastPlace >= SoundMix.MinGapSec(FxSound.Place))
                {
                    Add(mix, place, t, SoundMix.Gain(FxSound.Place));
                    lastPlace = t;
                }
            }

            // 검사 또는 기습으로 천을 실제로 들춘 스텝에 맞춘다.
            if (clip.clothStripped && clip.steps > 0)
                Add(mix, FxSynth.LowPass(sample(FxSound.ClothSwish), CountdownFx.LowPassHz), ReplayCut.TimeOfStep(clip, clip.liftStep), SoundMix.Gain(FxSound.ClothSwish));

            // 3초 구간: 심박, 그리고 빔이 허용 띠의 경계를 넘을 때의 삐걱 (실제 플레이에서는 심박 말고는 1 kHz 로우패스를 거친다)
            float[] beat = sample(FxSound.Heartbeat);
            float[] creak = FxSynth.LowPass(sample(FxSound.BeamCreak), CountdownFx.LowPassHz);
            int lastCreak = -1;
            for (int s = 0; s < clip.steps; s++)
            {
                if (CountdownFx.IsBeatStep(s, clip.countdownSteps, clip.stampStartStep))
                    Add(mix, beat, ReplayCut.TimeOfStep(clip, s), SoundMix.Gain(FxSound.Heartbeat));
                float before = s == 0 ? 0f : clip.thetaDeg[s - 1];
                if (TiltCue.IsCreakStep(before, clip.thetaDeg[s], clip.toleranceDeg, s, lastCreak))
                {
                    Add(mix, creak, ReplayCut.TimeOfStep(clip, s), SoundMix.Gain(FxSound.BeamCreak));
                    lastCreak = s;
                }
            }
            // 도장 구간이 시작하는 스텝부터 10스텝(실제 플레이의 0.1초)은 모든 소리가 멎는다 (명세 4.1). 끊기지 않게 3 ms에 걸쳐 줄이고 올린다
            if (clip.steps > clip.stampStartStep)
            {
                int quietEnd = Math.Min(clip.steps, clip.stampStartStep + (int)Math.Round(CountdownFx.SilenceSec / ScaleGeometry.Dt));
                Silence(mix, ReplayCut.TimeOfStep(clip, clip.stampStartStep), ReplayCut.TimeOfStep(clip, quietEnd));
            }

            if (clip.stamped) Add(mix, sample(FxSound.StampImpact), ReplayCut.CountdownEnd, SoundMix.Gain(FxSound.StampImpact));
            Add(mix, sample(FxSound.MetalCollapse), ReplayCut.CountdownEnd + ImpactFx.HitStopSec, SoundMix.Gain(FxSound.MetalCollapse));
            // 3초의 긴장: 도장 구간이 시작되는 순간 끊기도록 끝을 맞춘다. 실제 플레이에서는 붕괴로 일찍 끝나면 거기서 멎는다
            float window = ReplayCut.TimeOfStep(clip, clip.stampStartStep), stop = Math.Min(window, ReplayCut.TimeOfStep(clip, clip.steps));
            if (clip.steps > 0) AddUntil(mix, sample(FxSound.Riser), window - FxSynth.RiserSec, stop, SoundMix.Gain(FxSound.Riser));
            // 도장 구간을 띠 안에서 버티는 똑 소리
            var reading = clip.StampAt(clip.steps);
            for (int s = clip.stampStartStep; s < clip.steps; s++)
                if (reading.HeardTick(s, clip.countdownSteps, clip.stampStartStep))
                    Add(mix, FxSynth.Pitched(sample(FxSound.Tick), SoundMix.TickPitch(StampTicks.Index(s, clip.stampStartStep))), ReplayCut.TimeOfStep(clip, s), SoundMix.Gain(FxSound.Tick));

            if (clip.outcome == DealOutcome.Success)
            {
                Add(mix, sample(FxSound.Win), ReplayCut.CountdownEnd + RewardShow.ChordAt, SoundMix.Gain(FxSound.Win));
                if (clip.grade == DealGrade.Perfect) Add(mix, sample(FxSound.Perfect), ReplayCut.CountdownEnd + RewardShow.PerfectAt, SoundMix.Gain(FxSound.Perfect));
            }
            else Add(mix, sample(FxSound.Fail), ReplayCut.CountdownEnd + RewardShow.FailToneAt, SoundMix.Gain(FxSound.Fail));
            if (clip.cashAfterG > clip.cashBeforeG)
            {
                float[] coin = sample(FxSound.Coin);
                for (int k = 0; k < SoundMix.CoinCount; k++)
                    Add(mix, FxSynth.Pitched(coin, SoundMix.CoinPitch(k)), ReplayCut.CollapseEnd + k * SoundMix.CoinGapSec, SoundMix.Gain(FxSound.Coin));
                Add(mix, sample(FxSound.Pour), ReplayCut.CollapseEnd + RewardShow.PourAt - ReplayCut.PourTime(ReplayCut.CollapseEnd), SoundMix.Gain(FxSound.Pour));
            }
            Add(mix, sample(FxSound.CounterSeal), ReplayCut.MoneyEnd, SoundMix.Gain(FxSound.CounterSeal));

            // 겹친 곳이 넘치지 않게 가장 큰 값을 0.95로 맞춘다 (원래 0.95 아래면 그대로)
            float peak = FxSynth.Peak(mix);
            scale = 1f;
            if (peak > 0.95f)
            {
                scale = 0.95f / peak;
                for (int i = 0; i < mix.Length; i++) mix[i] *= scale;
            }
            return mix;
        }

        /// <summary>fromSec부터 toSec까지 0으로 만든다. 양 끝은 RampSec에 걸쳐 줄이고 올린다.</summary>
        static void Silence(float[] mix, float fromSec, float toSec)
        {
            int from = (int)(fromSec * FxSynth.SampleRate), to = (int)(toSec * FxSynth.SampleRate);
            int ramp = (int)(SoundMix.RampSec * FxSynth.SampleRate);
            for (int i = Math.Max(0, from - ramp); i < to + ramp && i < mix.Length; i++)
            {
                float k = 0f;
                if (i < from) k = (from - i) / (float)ramp;
                else if (i >= to) k = (i - to) / (float)ramp;
                mix[i] *= k;
            }
        }

        /// <summary>atSec부터 더하되 untilSec에서 멎는다 (끊기지 않게 RampSec에 걸쳐 줄인다).</summary>
        static void AddUntil(float[] mix, float[] sound, float atSec, float untilSec, float gain)
        {
            int at = (int)(atSec * FxSynth.SampleRate), until = (int)(untilSec * FxSynth.SampleRate);
            int ramp = (int)(SoundMix.RampSec * FxSynth.SampleRate);
            for (int i = Math.Max(0, -at); i < sound.Length && at + i < mix.Length && at + i < until; i++)
                mix[at + i] += gain * sound[i] * Math.Min(1f, (until - at - i) / (float)ramp);
        }

        static void Add(float[] mix, float[] sound, float atSec, float gain)
        {
            int at = (int)(atSec * FxSynth.SampleRate);
            for (int i = 0; i < sound.Length && at + i < mix.Length; i++)
                if (at + i >= 0) mix[at + i] += gain * sound[i];
        }

        /// <summary>16비트 PCM 모노 WAV 파일의 바이트.</summary>
        public static byte[] ToWav(float[] samples, int sampleRate)
        {
            int dataBytes = samples.Length * 2;
            var b = new byte[44 + dataBytes];
            WriteAscii(b, 0, "RIFF");
            WriteInt(b, 4, 36 + dataBytes);
            WriteAscii(b, 8, "WAVE");
            WriteAscii(b, 12, "fmt ");
            WriteInt(b, 16, 16);                // fmt 청크 길이
            WriteShort(b, 20, 1);               // PCM
            WriteShort(b, 22, 1);               // 모노
            WriteInt(b, 24, sampleRate);
            WriteInt(b, 28, sampleRate * 2);    // 초당 바이트
            WriteShort(b, 32, 2);               // 블록 크기
            WriteShort(b, 34, 16);              // 비트
            WriteAscii(b, 36, "data");
            WriteInt(b, 40, dataBytes);
            for (int i = 0; i < samples.Length; i++)
            {
                float v = samples[i];
                if (v > 1f) v = 1f;
                if (v < -1f) v = -1f;
                WriteShort(b, 44 + i * 2, (short)Math.Round(v * 32767f));
            }
            return b;
        }

        static void WriteAscii(byte[] b, int at, string s)
        {
            for (int i = 0; i < s.Length; i++) b[at + i] = (byte)s[i];
        }

        static void WriteInt(byte[] b, int at, int v)
        {
            b[at] = (byte)v;
            b[at + 1] = (byte)(v >> 8);
            b[at + 2] = (byte)(v >> 16);
            b[at + 3] = (byte)(v >> 24);
        }

        static void WriteShort(byte[] b, int at, int v)
        {
            b[at] = (byte)v;
            b[at + 1] = (byte)(v >> 8);
        }
    }
}
