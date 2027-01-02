using System;
using System.Globalization;

namespace RiggedScale.Core
{
    /// <summary>
    /// 소리의 크기와 간격을 한곳에 둔다. 실제 플레이(PrototypeGame.Fx)와 리플레이의 소리 한 줄(ReplayAudio)이 같은 표를 읽어서
    /// 같은 사건이 양쪽에서 같은 소리, 같은 크기로 난다.
    /// </summary>
    public static class SoundMix
    {
        public const float CoinGapSec = 0.125f;         // 돈이 들어오는 동안 1초에 여덟 번 딸깍
        public const int CoinCount = 16;                // 2초 동안 (리플레이의 돈 구간에서 숫자가 오르는 길이)
        public const float RampSec = 0.003f;            // 소리를 멎게 할 때 끊기지 않게 줄이는 길이

        /// <summary>
        /// 소리마다의 크기 (0~1). 파형 자체의 최대가 0.5~0.95라서, 여기서는 사건의 무게에 맞춰 다시 깎는다:
        /// 도장이 가장 크고 심박이 그다음, 종과 되감기가 그 아래, 소품을 올리고 내리는 소리와 삐걱은 더 아래, 돈 소리는 작게 여러 번.
        /// 도장(0.08초 뒤에도 0.56이 남는다)과 붕괴음은 거래마다 겹치므로, 둘을 더한 가장 큰 순간이 0.95를 넘지 않게 잡았다 (0.94).
        /// </summary>
        public static float Gain(FxSound sound)
        {
            switch (sound)
            {
                case FxSound.Heartbeat: return 0.9f;
                case FxSound.StampImpact: return 0.9f;
                case FxSound.MetalCollapse: return 0.6f;
                case FxSound.CounterSeal: return 0.9f;
                case FxSound.TapeScrub: return 0.9f;
                case FxSound.Warning: return 0.85f;
                case FxSound.Knock: return 0.8f;
                case FxSound.ClothSwish: return 0.8f;
                case FxSound.Place: return 0.8f;
                case FxSound.Remove: return 0.7f;
                case FxSound.BeamCreak: return 0.6f;
                case FxSound.Snap: return 0.5f;
                case FxSound.Bell: return 0.75f;
                case FxSound.WeightDown: return 0.75f;
                case FxSound.Tick: return 0.55f;
                case FxSound.Win: return 0.62f;
                case FxSound.Perfect: return 0.52f;
                case FxSound.Fail: return 0.62f;
                case FxSound.Coin: return 0.5f;
                case FxSound.Gem: return 0.45f;
                case FxSound.Pour: return 0.5f;
                case FxSound.Buy: return 0.7f;
                case FxSound.LockOn: return 0.6f;
                case FxSound.Loot: return 0.75f;
                case FxSound.Pick: return 0.8f;
                case FxSound.Discover: return 0.6f;
                case FxSound.LampOn: return 0.8f;
                case FxSound.Whoosh: return 0.5f;
                case FxSound.Riser: return 0.55f;
                case FxSound.Rain: return 0.07f;        // 배경: 있는 줄 모르게 깔린다
                case FxSound.IceCrack: return 0.52f;
                case FxSound.Lens: return 0.51f;
                case FxSound.CoreTap: return 0.72f;
                case FxSound.ThinWall: return 0.61f;
                case FxSound.Pin: return 0.54f;
                case FxSound.Drip: return 0.56f;
                case FxSound.Wedge: return 0.48f;
                case FxSound.Room: return 0.09f;
                default: return 0.8f;       // 카운터 효과음
            }
        }

        // ───── 높이 ─────

        /// <summary>반음 n개만큼의 재생 속도.</summary>
        public static float Semitones(int n) { return (float)Math.Pow(2.0, n / 12.0); }

        static readonly int[] CoinSteps = { 0, 0, 2, 2, 4, 4, 7, 7, 9, 9, 12, 12, 14, 14, 16, 19 };
        static readonly int[] TickSteps = { 0, 2, 4, 7 }, LockSteps = { 0, 3, 5, 7, 12 };

        /// <summary>돈이 오르는 동안 k번째 금화의 높이. 다섯 음 음계를 따라 두 옥타브 가까이 올라간다.</summary>
        public static float CoinPitch(int k) { return Semitones(CoinSteps[Math.Max(0, Math.Min(CoinSteps.Length - 1, k))]); }

        /// <summary>도장 구간의 index번째(1부터) 똑 소리의 높이.</summary>
        public static float TickPitch(int index) { return Semitones(TickSteps[Math.Max(0, Math.Min(TickSteps.Length - 1, index - 1))]); }

        /// <summary>맞춤 단계(1~5)의 높이. 맞으면 5도, 한가운데면 옥타브 위다.</summary>
        public static float LockPitch(int level) { return Semitones(LockSteps[Math.Max(0, Math.Min(LockSteps.Length - 1, level - 1))]); }

        /// <summary>기세가 오를수록 성사의 화음이 반음씩 올라간다 (다섯 번까지).</summary>
        public static float StreakPitch(int streak) { return Semitones(Math.Max(0, Math.Min(5, streak - 1))); }

        /// <summary>무거운 추일수록 낮게 떨어진다.</summary>
        public static float WeightPitch(float massKg) { return massKg >= 2f ? 0.84f : (massKg >= 1f ? 1f : (massKg >= 0.4f ? 1.18f : 1.4f)); }

        /// <summary>
        /// 같은 소리를 이보다 촘촘히 내지 않는다 (초). 한 프레임에 소품 둘이 놓이거나, 놓기와 옮기기가 겹쳐도 한 번만 난다.
        /// 심박과 돈 소리, 도장 구간의 똑 소리는 박자가 정해져 있어서 막지 않는다. 삐걱은 스텝으로 세는 간격(<see cref="TiltCue.MinGapSteps"/>)이 따로 있어서
        /// 여기서 한 번 더 막지 않는다 (화면 시간으로 또 막으면 프레임이 밀릴 때 리플레이에는 있는 삐걱이 빠진다).
        /// </summary>
        public static float MinGapSec(FxSound sound)
        {
            switch (sound)
            {
                case FxSound.Heartbeat:
                case FxSound.Snap:
                case FxSound.BeamCreak:
                case FxSound.Coin:
                case FxSound.Tick:
                    return 0f;
                case FxSound.Place:
                case FxSound.Remove:
                case FxSound.Gem:
                case FxSound.LockOn:
                    return 0.06f;
                default:
                    return 0.1f;
            }
        }

        /// <summary>가장 큰 순간의 크기: 파형의 최대 × 크기. 균형을 숫자로 보려고 둔다.</summary>
        public static float PeakOf(FxSound sound)
        {
            return FxSynth.Peak(FxSynth.Make(sound)) * Gain(sound);
        }
    }

    /// <summary>같은 소리가 겹쳐 나지 않게 막는 문. 소리마다 마지막으로 낸 시각을 들고 있는다.</summary>
    public sealed class SoundGate
    {
        readonly float[] last = new float[FxSynth.SoundCount];

        public SoundGate() { Reset(); }

        public void Reset()
        {
            for (int i = 0; i < last.Length; i++) last[i] = float.NegativeInfinity;
        }

        /// <summary>지금 내도 되는가. 되면 시각을 적고 true. 시계가 되돌아갔으면(새 판) 낸다.</summary>
        public bool TryPlay(FxSound sound, float now)
        {
            int i = (int)sound;
            float gap = SoundMix.MinGapSec(sound);
            if (gap > 0f && now >= last[i] && now - last[i] < gap) return false;
            last[i] = now;
            return true;
        }
    }

    /// <summary>
    /// 기울기 변화의 소리: 3초 동안 빔이 허용 띠(±3°, 시계공 ±1.2°)의 경계를 안에서 밖으로, 또는 밖에서 안으로 넘는 스텝에 삐걱 소리를 낸다.
    /// 경계 근처에서 떨릴 때 연달아 나지 않게 한 번 낸 뒤 0.25초(25스텝)는 쉰다.
    /// </summary>
    public static class TiltCue
    {
        public const int MinGapSteps = 25;

        public static bool Crosses(float beforeDeg, float nowDeg, float toleranceDeg)
        {
            return (Math.Abs(beforeDeg) <= toleranceDeg) != (Math.Abs(nowDeg) <= toleranceDeg);
        }

        /// <summary>
        /// step에서 삐걱 소리를 내는가. thetaAt은 스텝별 각도, lastCreakStep은 마지막으로 낸 스텝(없으면 음수)이다.
        /// 첫 스텝은 0°에서 출발한 것으로 본다.
        /// </summary>
        public static bool IsCreakStep(float beforeDeg, float nowDeg, float toleranceDeg, int step, int lastCreakStep)
        {
            if (lastCreakStep >= 0 && step - lastCreakStep < MinGapSteps) return false;
            return Crosses(beforeDeg, nowDeg, toleranceDeg);
        }
    }

    /// <summary>소리 크기 설정: 전체 크기와 음소거. 일시정지 메뉴에서 바꾸고 글 한 줄로 저장한다.</summary>
    public sealed class SoundSettings
    {
        public float volume = 1f;       // 0~1
        public bool muted;

        /// <summary>실제로 적용할 크기.</summary>
        public float Effective { get { return muted ? 0f : Clamp(volume); } }

        public void SetVolume(float v) { volume = Clamp(v); }

        /// <summary>일시정지 메뉴의 크기 글. 음소거면 크기 대신 꺼졌다고 적는다.</summary>
        public static string VolumeText(float volume, bool muted)
        {
            if (muted) return "소리 꺼짐";
            return "소리 " + ((int)Math.Round(Clamp(volume) * 100f)).ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>
        /// 음소거일 때 크기 글("소리 꺼짐")의 글자색 (r, g, b, 0~1). 기본 스킨의 글자색(회색)에 곱하지 않고 그대로 쓴다.
        /// 일시정지 패널 바탕(아래 PausePanelRgb)과의 대비가 WCAG 일반 글자 기준 4.5:1을 넘게 골랐다.
        /// </summary>
        public static readonly Vec3f MutedTextRgb = new Vec3f(1f, 0.72f, 0.45f);

        /// <summary>
        /// 일시정지 패널의 바탕색 (r, g, b). 화면을 어둡게 덮은 위에 기본 스킨의 상자를 그린 결과로, PR 12 QA가 스크린샷 53번(800×450)에서 잰 값 (44, 43, 43)을 쓴다.
        /// 글자 바로 옆의 바탕은 (13, 8, 6) 정도로 더 어둡게 재져서, 이 값으로 계산한 대비가 낮게 나오는 쪽(안전한 쪽)이다.
        /// </summary>
        public static readonly Vec3f PausePanelRgb = new Vec3f(44f / 255f, 43f / 255f, 43f / 255f);

        /// <summary>WCAG 2의 상대 휘도 (sRGB 0~1).</summary>
        public static float Luminance(Vec3f rgb)
        {
            return 0.2126f * Linear(rgb.x) + 0.7152f * Linear(rgb.y) + 0.0722f * Linear(rgb.z);
        }

        /// <summary>WCAG 2의 대비 (1~21). 순서는 상관없다.</summary>
        public static float Contrast(Vec3f a, Vec3f b)
        {
            float la = Luminance(a), lb = Luminance(b);
            if (la < lb) { float t = la; la = lb; lb = t; }
            return (la + 0.05f) / (lb + 0.05f);
        }

        static float Linear(float c)
        {
            c = Clamp(c);
            return c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055f) / 1.055f, 2.4f);
        }

        /// <summary>음소거 버튼의 글: 누르면 할 일을 적는다. 지금 상태는 옆의 크기 글이 적는다("소리 꺼짐").</summary>
        public static string MuteButtonText(bool muted) { return muted ? "소리 켜기" : "소리 끄기"; }

        public string ToText()
        {
            return Clamp(volume).ToString("0.00", CultureInfo.InvariantCulture) + (muted ? ",1" : ",0");
        }

        /// <summary>저장한 글에서 되살린다. 깨진 글이면 기본값(크기 1, 음소거 아님).</summary>
        public static SoundSettings FromText(string text)
        {
            var s = new SoundSettings();
            if (string.IsNullOrEmpty(text)) return s;
            string[] parts = text.Split(',');
            float v;
            if (parts.Length != 2 || !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return s;
            if (float.IsNaN(v) || (parts[1] != "0" && parts[1] != "1")) return s;
            s.volume = Clamp(v);
            s.muted = parts[1] == "1";
            return s;
        }

        static float Clamp(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
    }
}
