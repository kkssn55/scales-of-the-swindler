using System;
using System.Globalization;
using System.IO;
using RiggedScale.Core;

namespace RiggedScale.Tools
{
    /// <summary>
    /// 임시 효과음 전부(지금 16개)와 리플레이 소리 두 줄(성사, 붕괴)을 WAV로 쓰고, 파형의 숫자를 표로 찍는다.
    /// CI에는 소리 장치가 없어서 게임 안에서 난 소리를 들을 수 없다. 이 도구는 게임이 쓰는 것과 같은 식으로
    /// 같은 파형을 파일로 만들어, 사람이 재생기로 들어 볼 수 있게 한다.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            string dir = args.Length > 0 ? args[0] : "sound-dump";
            Directory.CreateDirectory(dir);
            int bad = 0;

            Console.WriteLine("소리 | 게임에서의 크기 | 가장 큰 순간(파형 최대 × 크기) | 같은 소리의 최소 간격(초)");
            Console.WriteLine("--- | --- | --- | ---");
            for (int i = 0; i < FxSynth.SoundCount; i++)
            {
                var sound = (FxSound)i;
                Console.WriteLine(sound + " | " + SoundMix.Gain(sound).ToString("0.00", CultureInfo.InvariantCulture)
                    + " | " + SoundMix.PeakOf(sound).ToString("0.000", CultureInfo.InvariantCulture)
                    + " | " + SoundMix.MinGapSec(sound).ToString("0.00", CultureInfo.InvariantCulture));
            }
            Console.WriteLine();
            Console.WriteLine("파일 | 길이(초) | 최대 | RMS | 포화 샘플 | DC | 처음 | 끝 | 가장 센 음(Hz)");
            Console.WriteLine("--- | --- | --- | --- | --- | --- | --- | --- | ---");
            float[] all = new float[0];
            for (int i = 0; i < FxSynth.SoundCount; i++)
            {
                var sound = (FxSound)i;
                float[] b = FxSynth.Make(sound);
                string name = (i + 1).ToString("00", CultureInfo.InvariantCulture) + "-" + sound + ".wav";
                bad += Report(dir, name, b);
                all = Append(all, b, 0.4f);
            }
            bad += Report(dir, "all-sounds-in-order.wav", all);

            // 게임에서 나는 크기 그대로 이은 것: 소리끼리의 크기 균형을 들어 보는 용도
            float[] mixed = new float[0];
            for (int i = 0; i < FxSynth.SoundCount; i++)
            {
                float[] b = FxSynth.Make((FxSound)i);
                float gain = SoundMix.Gain((FxSound)i);
                for (int k = 0; k < b.Length; k++) b[k] *= gain;
                mixed = Append(mixed, b, 0.4f);
            }
            bad += Report(dir, "all-sounds-at-game-volume.wav", mixed);

            ReplayClip ok = PlayR1(true);
            ReplayClip fail = PlayR1(false);
            if (ok == null || fail == null)
            {
                Console.Error.WriteLine("리플레이 기록을 만들지 못했다");
                return 2;
            }
            Console.WriteLine();
            Console.WriteLine("리플레이 성사: 도장 " + ok.stamped + ", 결과 " + ok.outcome + ", 현금 " + ok.cashBeforeG + " → " + ok.cashAfterG);
            Console.WriteLine("리플레이 붕괴: 도장 " + fail.stamped + ", 결과 " + fail.outcome + ", 현금 " + fail.cashBeforeG + " → " + fail.cashAfterG);
            bad += Report(dir, "replay-success.wav", ReplayAudio.Mix(ok));
            bad += Report(dir, "replay-collapse.wav", ReplayAudio.Mix(fail));
            return bad == 0 ? 0 : 1;
        }

        /// <summary>파일을 쓰고 한 줄을 찍는다. 숫자가 아닌 값이나 포화가 있으면 1.</summary>
        static int Report(string dir, string name, float[] b)
        {
            File.WriteAllBytes(Path.Combine(dir, name), ReplayAudio.ToWav(b, FxSynth.SampleRate));
            double sum = 0, sq = 0;
            float peak = 0f;
            int clipped = 0, notFinite = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float v = b[i];
                if (float.IsNaN(v) || float.IsInfinity(v)) { notFinite++; continue; }
                float a = Math.Abs(v);
                if (a > peak) peak = a;
                if (a >= 0.999f) clipped++;
                sum += v;
                sq += (double)v * v;
            }
            float best = 0f, bestHz = 0f;
            int n = Math.Min(b.Length, FxSynth.SampleRate);     // 앞 1초까지
            float[] head = new float[n];
            Array.Copy(b, head, n);
            for (float hz = 40f; hz <= 8000f; hz *= 1.0293f)    // 반음의 절반 간격
            {
                float m = FxSynth.Magnitude(head, hz);
                if (m > best) { best = m; bestHz = hz; }
            }
            CultureInfo c = CultureInfo.InvariantCulture;
            Console.WriteLine(name + " | " + (b.Length / (float)FxSynth.SampleRate).ToString("0.000", c)
                + " | " + peak.ToString("0.000", c)
                + " | " + Math.Sqrt(sq / Math.Max(1, b.Length)).ToString("0.000", c)
                + " | " + clipped
                + " | " + (sum / Math.Max(1, b.Length)).ToString("0.0000", c)
                + " | " + (b.Length > 0 ? b[0] : 0f).ToString("0.000", c)
                + " | " + (b.Length > 0 ? b[b.Length - 1] : 0f).ToString("0.000", c)
                + " | " + bestHz.ToString("0", c));
            return notFinite > 0 || clipped > 0 || b.Length == 0 ? 1 : 0;
        }

        static float[] Append(float[] all, float[] b, float gapSec)
        {
            int gap = (int)(gapSec * FxSynth.SampleRate);
            var r = new float[all.Length + b.Length + gap];
            Array.Copy(all, r, all.Length);
            Array.Copy(b, 0, r, all.Length, b.Length);
            return r;
        }

        /// <summary>첫 거래를 기준 해로 성사시키거나(납 포함), 납 없이 무너뜨려 그 기록을 돌려준다.</summary>
        static ReplayClip PlayR1(bool withLead)
        {
            var rc = new RunController(PrototypeContent.Items(), PrototypeContent.Moneylender(), PrototypeContent.Rules(), 7, null);
            rc.StartRun();
            rc.Tick(3f);
            if (rc.State != DealState.Placement) return null;
            rc.Tick(1f);
            if (withLead && !Place(rc, PrototypeContent.Cloth, "A1", false)) return null;
            rc.Tick(1f);
            if (!Place(rc, PrototypeContent.FakeGold, "C1", false)) return null;
            rc.Tick(1f);
            if (!Place(rc, PrototypeContent.FakeGold, "B3", true)) return null;
            if (withLead)
            {
                rc.Tick(1f);
                if (!Place(rc, PrototypeContent.Lead, "A1", false)) return null;
                rc.Tick(1f);
                if (!Place(rc, PrototypeContent.Lead, "B1", false)) return null;
            }
            string reason;
            if (!rc.RingBell(out reason)) return null;
            for (int i = 0; i < 6000 && !(rc.State == DealState.CollapseJudge && rc.Result.committed); i++)
            {
                rc.Tick(0.01f);
                if (rc.State == DealState.CollapseJudge && !rc.Result.committed) rc.ConfirmResult();
            }
            return rc.LastReplay.ready ? rc.LastReplay : null;
        }

        static bool Place(RunController rc, string id, string cell, bool rotated)
        {
            int col = cell[0] - 'A', row = cell[1] - '1';
            foreach (ItemInstance it in rc.bag.items)
            {
                if (it.data.id != id || rc.layout.IsPlaced(it.uid)) continue;
                string reason;
                return rc.TryPlace(it.uid, col, row, rotated, 1, out reason);
            }
            return false;
        }
    }
}
