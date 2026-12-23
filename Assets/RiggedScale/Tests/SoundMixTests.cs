using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>사운드 통합: 소리의 크기 표, 겹침을 막는 문, 기울기 변화의 삐걱, 크기 설정.</summary>
    public class SoundMixTests
    {
        [Test]
        public void Gains_KeepTheBigMomentsLoudest_AndNothingOverFullScale()
        {
            float heart = SoundMix.PeakOf(FxSound.Heartbeat), stamp = SoundMix.PeakOf(FxSound.StampImpact);
            for (int i = 0; i < FxSynth.SoundCount; i++)
            {
                var s = (FxSound)i;
                float gain = SoundMix.Gain(s), peak = SoundMix.PeakOf(s);
                Console.WriteLine("[소리] " + s + ": 크기 " + gain.ToString("0.00") + ", 가장 큰 순간 " + peak.ToString("0.000"));
                Assert.Greater(gain, 0f, s.ToString());
                Assert.LessOrEqual(gain, 1f, s.ToString());
                Assert.LessOrEqual(peak, 0.951f, s + ": 넘치지 않는다");
                Assert.LessOrEqual(peak, stamp + 1e-4f, s + ": 도장보다 크지 않다");
                if (FxSynth.IsLoop(s)) Assert.LessOrEqual(peak, 0.1f, s + ": 배경 소리는 있는 줄 모르게 작다");
                else Assert.GreaterOrEqual(peak, 0.25f, s + ": 묻힐 만큼 작지 않다");
            }
            // 소품을 올리고 내리는 소리와 삐걱은 심박 아래, 내리는 소리는 올리는 소리 아래, 돈 소리는 가장 작은 쪽
            Assert.Less(SoundMix.PeakOf(FxSound.Place), heart);
            Assert.Less(SoundMix.PeakOf(FxSound.Remove), SoundMix.PeakOf(FxSound.Place));
            Assert.Less(SoundMix.PeakOf(FxSound.BeamCreak), SoundMix.PeakOf(FxSound.Place));
            Assert.Less(SoundMix.PeakOf(FxSound.Snap), SoundMix.PeakOf(FxSound.Remove));
            // 도장과 붕괴음은 거래마다 겹친다 (도장 0.08초 뒤에 붕괴음). 둘을 더해도 0.95를 넘지 않는다
            float[] stampWave = FxSynth.Make(FxSound.StampImpact), collapseWave = FxSynth.Make(FxSound.MetalCollapse);
            int offset = (int)(ImpactFx.HitStopSec * FxSynth.SampleRate);
            float together = 0f;
            for (int i = 0; i < offset + collapseWave.Length; i++)
            {
                float v = (i < stampWave.Length ? stampWave[i] * SoundMix.Gain(FxSound.StampImpact) : 0f)
                    + (i >= offset ? collapseWave[i - offset] * SoundMix.Gain(FxSound.MetalCollapse) : 0f);
                together = Math.Max(together, Math.Abs(v));
            }
            Console.WriteLine("[소리] 도장과 붕괴음이 겹친 가장 큰 순간: " + together.ToString("0.000"));
            Assert.LessOrEqual(together, 0.95f);
            Assert.Greater(stamp, heart, "도장이 심박보다 크다");
            // 리플레이의 돈 구간: 2초 동안 0.125초마다 열여섯 번
            Assert.AreEqual(ReplayCut.MoneyCountSec, SoundMix.CoinCount * SoundMix.CoinGapSec, 1e-6f);
        }

        [Test]
        public void NewSounds_AreDistinct_AndTheCreakSurvivesTheLowPass()
        {
            float[] place = FxSynth.Make(FxSound.Place), remove = FxSynth.Make(FxSound.Remove), creak = FxSynth.Make(FxSound.BeamCreak);
            // 올리기는 낮고(150 Hz 근처) 내리기는 높다(600 Hz 근처)
            Assert.Greater(FxSynth.BandShare(place, 20f, 400f), 0.6f);
            Assert.Greater(FxSynth.BandShare(remove, 400f, 4000f), 0.6f);
            Assert.Less(remove.Length, place.Length, "내리는 소리가 더 짧다");
            // 올리기는 두드림 3연타와 다르다: 한 번이고 짧다
            Assert.Less(place.Length, FxSynth.Make(FxSound.Knock).Length / 2);
            // 삐걱은 3초 동안 1 kHz 로우패스를 거친다: 그 뒤에도 절반 넘게 남는다
            float before = FxSynth.Peak(creak), after = FxSynth.Peak(FxSynth.LowPass(creak, CountdownFx.LowPassHz));
            Console.WriteLine("[소리] 삐걱: 로우패스 전 " + before.ToString("0.000") + ", 뒤 " + after.ToString("0.000"));
            Assert.Greater(after, 0.5f * before);
            Assert.AreEqual(0f, creak[0]);
            Assert.Less(Math.Abs(creak[creak.Length - 1]), 0.01f);
        }

        [Test]
        public void TheWin_StacksUpWithoutClipping()
        {
            // 성사의 1초: 도장, 붕괴음, 화음, 완벽의 뜀음, 쏟아지는 금화, 올라가는 동전이 겹친다
            foreach (int streak in new[] { 1, 6 })
            {
                var mix = new float[3 * FxSynth.SampleRate];
                Put(mix, FxSound.StampImpact, 0f, 1f);
                Put(mix, FxSound.MetalCollapse, ImpactFx.HitStopSec, 1f);
                Put(mix, FxSound.Win, RewardShow.ChordAt, SoundMix.StreakPitch(streak));
                Put(mix, FxSound.Perfect, RewardShow.PerfectAt, SoundMix.StreakPitch(streak));
                Put(mix, FxSound.Pour, RewardShow.PourAt, 1f);
                for (int k = 0; k < SoundMix.CoinCount; k++) Put(mix, FxSound.Coin, RewardShow.CoinAt(k), SoundMix.CoinPitch(k));
                float peak = FxSynth.Peak(mix);
                Console.WriteLine("[소리] 완벽한 성사(기세 " + streak + ")의 가장 큰 순간: " + peak.ToString("0.000"));
                Assert.LessOrEqual(peak, 0.98f);
            }
        }

        static void Put(float[] mix, FxSound sound, float at, float pitch)
        {
            float[] b = FxSynth.Pitched(FxSynth.Make(sound), pitch);
            int s0 = (int)(at * FxSynth.SampleRate);
            for (int i = 0; i < b.Length && s0 + i < mix.Length; i++) mix[s0 + i] += b[i] * SoundMix.Gain(sound);
        }

        [Test]
        public void Pitches_OnlyClimb()
        {
            for (int k = 1; k < SoundMix.CoinCount; k++) Assert.GreaterOrEqual(SoundMix.CoinPitch(k), SoundMix.CoinPitch(k - 1));
            Assert.AreEqual(1f, SoundMix.CoinPitch(0), 1e-6f);
            for (int level = 2; level <= LockOn.DeadCenter; level++) Assert.Greater(SoundMix.LockPitch(level), SoundMix.LockPitch(level - 1));
            Assert.AreEqual(2f, SoundMix.LockPitch(LockOn.DeadCenter), 1e-5f, "한가운데는 옥타브 위");
            for (int i = 2; i <= 4; i++) Assert.Greater(SoundMix.TickPitch(i), SoundMix.TickPitch(i - 1));
            Assert.AreEqual(SoundMix.StreakPitch(6), SoundMix.StreakPitch(20), "기세의 높이는 다섯 번에서 멎는다");
            float[] coin = FxSynth.Make(FxSound.Coin), up = FxSynth.Pitched(coin, 2f);
            Assert.AreEqual(coin.Length / 2, up.Length, 1);
            Assert.AreEqual(FxSynth.Peak(coin), FxSynth.Peak(up), 0.15f);
        }

        [Test]
        public void Pour_IsBright_AndTheLoopsJoinSmoothly()
        {
            // 기준 영상의 금화 소리는 에너지의 9할이 4 kHz 위에 있다
            float[] pour = FxSynth.Make(FxSound.Pour), low = FxSynth.LowPass(FxSynth.LowPass(FxSynth.LowPass(pour, 4000f), 4000f), 4000f);
            double all = 0, dull = 0;
            for (int i = 0; i < pour.Length; i++) { all += pour[i] * pour[i]; dull += low[i] * low[i]; }
            Console.WriteLine("[소리] 쏟아지는 금화: 4 kHz 아래 " + (100.0 * dull / all).ToString("0") + "%");
            Assert.Less(dull / all, 0.35);
            foreach (FxSound sound in new[] { FxSound.Rain, FxSound.Room })
            {
                float[] b = FxSynth.Make(sound);
                double sum = 0, step = 0;
                for (int i = 1; i < b.Length; i++) { sum += b[i] * b[i]; step += Math.Abs(b[i] - b[i - 1]); }
                Assert.Less(Math.Abs(b[0] - b[b.Length - 1]), 12.0 * step / b.Length, sound + ": 이음매가 튀지 않는다");
                Console.WriteLine("[소리] " + sound + ": 게임에서의 rms " + (Math.Sqrt(sum / b.Length) * SoundMix.Gain(sound)).ToString("0.0000"));
            }
        }

        [Test]
        public void Gate_BlocksTheSameSoundInQuickSuccession_ButNotTheBeat()
        {
            var gate = new SoundGate();
            Assert.IsTrue(gate.TryPlay(FxSound.Place, 10f));
            Assert.IsFalse(gate.TryPlay(FxSound.Place, 10f), "같은 프레임에 둘을 놓아도 한 번");
            Assert.IsFalse(gate.TryPlay(FxSound.Place, 10.05f));
            Assert.IsTrue(gate.TryPlay(FxSound.Remove, 10.05f), "다른 소리는 막지 않는다");
            Assert.IsTrue(gate.TryPlay(FxSound.Place, 10.07f), "0.06초가 지나면 다시 난다");
            // 심박과 돈 소리는 박자가 정해져 있어서 막지 않는다
            Assert.IsTrue(gate.TryPlay(FxSound.Heartbeat, 1f));
            Assert.IsTrue(gate.TryPlay(FxSound.Heartbeat, 1f));
            Assert.IsTrue(gate.TryPlay(FxSound.Snap, 1f));
            Assert.IsTrue(gate.TryPlay(FxSound.Snap, 1.01f));
            // 도장은 0.1초 안에 두 번 나지 않는다
            Assert.IsTrue(gate.TryPlay(FxSound.StampImpact, 5f));
            Assert.IsFalse(gate.TryPlay(FxSound.StampImpact, 5.05f));
            // 시계가 되돌아가면(새 판) 낸다
            Assert.IsTrue(gate.TryPlay(FxSound.StampImpact, 0.5f));
            gate.Reset();
            Assert.IsTrue(gate.TryPlay(FxSound.Place, 0.5f));
        }

        [Test]
        public void TiltCue_CreaksOnlyWhenTheBandEdgeIsCrossed()
        {
            Assert.IsTrue(TiltCue.Crosses(2.9f, 3.1f, 3f), "안에서 밖으로");
            Assert.IsTrue(TiltCue.Crosses(-3.2f, -2.8f, 3f), "밖에서 안으로");
            Assert.IsFalse(TiltCue.Crosses(1f, 2.9f, 3f));
            Assert.IsFalse(TiltCue.Crosses(4f, 9f, 3f));
            Assert.IsFalse(TiltCue.Crosses(3f, 2f, 3f), "띠의 끝은 안이다");
            Assert.IsTrue(TiltCue.Crosses(1.1f, 1.3f, 1.2f), "시계공의 띠");

            Assert.IsTrue(TiltCue.IsCreakStep(2.9f, 3.1f, 3f, 40, -1));
            Assert.IsFalse(TiltCue.IsCreakStep(3.1f, 2.9f, 3f, 50, 40), "0.25초 안에는 다시 나지 않는다");
            Assert.IsTrue(TiltCue.IsCreakStep(3.1f, 2.9f, 3f, 65, 40));
            Assert.AreEqual(25, TiltCue.MinGapSteps, "0.25초");
            // 삐걱의 간격은 스텝으로만 센다. 화면 시간의 문으로 한 번 더 막으면 프레임이 밀릴 때 리플레이에 있는 삐걱이 빠진다
            Assert.AreEqual(0f, SoundMix.MinGapSec(FxSound.BeamCreak));
            var gate = new SoundGate();
            Assert.IsTrue(gate.TryPlay(FxSound.BeamCreak, 1f));
            Assert.IsTrue(gate.TryPlay(FxSound.BeamCreak, 1.01f), "같은 프레임에 처리한 두 스텝의 삐걱도 문이 막지 않는다");
        }

        [Test]
        public void TiltCue_ReferenceSolutionStaysQuiet_AndAFailingLoadCreaks()
        {
            Assert.AreEqual(0, Creaks(true), "기준 해는 3초 내내 띠 안이라 삐걱 소리가 없다");
            Assert.GreaterOrEqual(Creaks(false), 1, "납을 뺀 배치는 띠를 넘어간다");
        }

        /// <summary>첫 거래를 기준 해(납 포함)나 납 없이 돌려, 3초의 기록에서 삐걱 소리가 몇 번 나는지 센다.</summary>
        static int Creaks(bool withLead)
        {
            var rc = new RunController(PrototypeContent.Items(), PrototypeContent.Moneylender(), PrototypeContent.Rules(), 7, null);
            rc.StartRun();
            rc.Tick(3f);
            Put(rc, PrototypeContent.FakeGold, 2, 0, false);
            Put(rc, PrototypeContent.FakeGold, 1, 2, true);
            if (withLead)
            {
                Put(rc, PrototypeContent.Cloth, 0, 0, false);
                Put(rc, PrototypeContent.Lead, 0, 0, false);
                Put(rc, PrototypeContent.Lead, 1, 0, false);
            }
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            for (int i = 0; i < 6000 && rc.State != DealState.CollapseJudge; i++) rc.Tick(0.01f);
            int count = 0, last = -1;
            for (int s = 0; s < rc.recorder.Count; s++)
            {
                float was = s == 0 ? 0f : rc.recorder.ThetaAt(s - 1);
                if (!TiltCue.IsCreakStep(was, rc.recorder.ThetaAt(s), rc.ToleranceDeg, s, last)) continue;
                count++;
                last = s;
            }
            return count;
        }

        static void Put(RunController rc, string id, int col, int row, bool rotated)
        {
            foreach (ItemInstance it in rc.bag.items)
            {
                if (it.data.id != id || rc.layout.IsPlaced(it.uid)) continue;
                string reason;
                Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, 1, out reason), id + ": " + reason);
                return;
            }
            Assert.Fail("가방에 없다: " + id);
        }

        [Test]
        public void Settings_RoundTrip_AndSurviveBrokenText()
        {
            var s = new SoundSettings();
            Assert.AreEqual(1f, s.Effective);
            s.SetVolume(0.35f);
            Assert.AreEqual(0.35f, s.Effective, 1e-6f);
            s.muted = true;
            Assert.AreEqual(0f, s.Effective, "음소거면 크기와 무관하게 0");
            Assert.AreEqual("0.35,1", s.ToText());

            SoundSettings back = SoundSettings.FromText(s.ToText());
            Assert.AreEqual(0.35f, back.volume, 1e-6f);
            Assert.IsTrue(back.muted);
            back.muted = false;
            Assert.AreEqual(0.35f, back.Effective, 1e-6f, "음소거를 풀면 그 크기로 돌아온다");

            s.SetVolume(7f);
            Assert.AreEqual(1f, s.volume);
            s.SetVolume(-1f);
            Assert.AreEqual(0f, s.volume);

            foreach (string broken in new[] { null, "", "abc", "0.5", "0.5,2", "NaN,0", "0.5,0,1" })
            {
                SoundSettings d = SoundSettings.FromText(broken);
                Assert.AreEqual(1f, d.volume, "깨진 글: " + broken);
                Assert.IsFalse(d.muted);
            }
        }

        [Test]
        public void PauseMenu_SoundTexts_SayTheStateInWords()
        {
            // 음소거는 체크 상자 대신 누르면 할 일을 적은 버튼이고, 상태는 옆의 크기 글이 적는다 (어두운 패널에서 체크 상자의 윤곽이 잘 안 보였다)
            Assert.AreEqual("소리 끄기", SoundSettings.MuteButtonText(false));
            Assert.AreEqual("소리 켜기", SoundSettings.MuteButtonText(true));
            Assert.AreEqual("소리 100%", SoundSettings.VolumeText(1f, false));
            Assert.AreEqual("소리 35%", SoundSettings.VolumeText(0.35f, false));
            Assert.AreEqual("소리 0%", SoundSettings.VolumeText(-1f, false));
            Assert.AreEqual("소리 꺼짐", SoundSettings.VolumeText(0.35f, true), "음소거면 크기 대신 꺼졌다고 적는다");
        }

        [Test]
        public void PauseMenu_MutedText_MeetsTheContrastGuideline()
        {
            // WCAG 2의 식이 맞는지: 흰색과 검은색은 21:1, 같은 색은 1:1
            Assert.AreEqual(21f, SoundSettings.Contrast(new Vec3f(1f, 1f, 1f), new Vec3f(0f, 0f, 0f)), 1e-3f);
            Assert.AreEqual(1f, SoundSettings.Contrast(SoundSettings.PausePanelRgb, SoundSettings.PausePanelRgb), 1e-6f);
            // PR 12의 글자: 기본 스킨의 회색에 곱해져 화면에서 (175, 109, 63)으로 나왔고, 패널 바탕 (44, 43, 43)과의 대비가 4.5:1에 못 미쳤다
            float before = SoundSettings.Contrast(new Vec3f(175f / 255f, 109f / 255f, 63f / 255f), SoundSettings.PausePanelRgb);
            Console.WriteLine("[소리] '소리 꺼짐' 대비: 전 " + before.ToString("0.00") + ":1");
            Assert.Less(before, 4.5f);
            // 이제 글자색을 직접 준다. 그 색 그대로면 4.5:1을 넉넉히 넘고, 글자 가장자리가 패널과 섞여 70%로 흐려져도 넘는다
            float now = SoundSettings.Contrast(SoundSettings.MutedTextRgb, SoundSettings.PausePanelRgb);
            Vec3f o = SoundSettings.MutedTextRgb, p = SoundSettings.PausePanelRgb;
            var faded = new Vec3f(p.x + (o.x - p.x) * 0.7f, p.y + (o.y - p.y) * 0.7f, p.z + (o.z - p.z) * 0.7f);
            float fadedContrast = SoundSettings.Contrast(faded, SoundSettings.PausePanelRgb);
            Console.WriteLine("[소리] '소리 꺼짐' 대비: 지금 " + now.ToString("0.00") + ":1, 70%로 흐려져도 " + fadedContrast.ToString("0.00") + ":1");
            Assert.GreaterOrEqual(now, 4.5f);
            Assert.GreaterOrEqual(fadedContrast, 4.5f);
            // 주황빛은 남는다: 빨강이 가장 세고 파랑이 가장 약하다
            Assert.Greater(o.x, o.y);
            Assert.Greater(o.y, o.z);
        }
    }
}
