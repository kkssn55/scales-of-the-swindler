using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 장면의 화질을 몇 단계로 그릴지 정한다 (0이 가장 좋다). 계속 느리면 내리고, 잠깐 느렸던 것이면 되돌린다.
    /// 시작 직후는 세지 않는다: 셰이더와 그림을 준비하느라 끊기는 것이지 장치가 느린 것이 아니다.
    /// </summary>
    public sealed class PicturePace
    {
        public const float SlowFrame = 1f / 24f, FastFrame = 1f / 50f, Hitch = 0.5f;
        public const float WarmUpSec = 3f, DownSec = 2f, UpSec = 12f;
        /// <summary>올렸다가 이 안에 다시 느려지면 헛되이 올린 것이다. 그런 일이 두 번이면 더 올리지 않는다: 오르내리며 깜빡이지 않게 한다. 오래 버틴 것은 세지 않는다.</summary>
        public const float HeldSec = 60f;
        public const int Failures = 2;

        // The unattended stills player advances through many frames that
        // never reach a saved image. On CPU only, avoid multisampling those.
        public static int SceneSamples(int requested, bool software, bool gallery, bool betweenShots)
        {
            return software && gallery && betweenShots ? 1 : requested;
        }

        // Some graphics drivers list 4x as their only multisample
        // format. A request for 2x returns 1x there. Bound the extra storage
        // to small scene targets (at most 24 MiB, RGBAHalf + 24/8 depth).
        public static bool ProbeFourSamples(int requested, int supported, int width, int height)
        {
            return requested == 2 && supported < 2 && width > 0 && height > 0
                && (long)width * height <= 512L * 1024;
        }

        float age, slow, fast, sinceRaise = HeldSec;
        int failed, stalled;

        /// <summary>한 프레임이 dt초 걸렸다. 다음에 그릴 단계를 돌려준다. lowest보다 아래로는 내리지 않는다.</summary>
        public int Next(int step, int lowest, float dt)
        {
            // 한 장이 오래 걸릴수록 준비 중인 것이다: 준비 시간은 프레임당 0.1초까지만 센다
            // A hidden WebGL renderer may report only "WebKit WebGL". Four
            // consecutive half-second frames are not a single loading hitch.
            stalled = dt > Hitch ? stalled + 1 : 0;
            if (stalled >= 4 && step < lowest)
            {
                stalled = 0;
                Settle();
                return step + 1;
            }
            if (age < WarmUpSec) { age += Math.Min(dt, 0.1f); return step; }
            if (dt > Hitch) return step;
            slow = Math.Max(0f, slow + (dt > SlowFrame ? dt : -dt * 2f));
            fast = dt < FastFrame ? fast + dt : dt > SlowFrame ? 0f : fast;
            sinceRaise = Math.Min(HeldSec, sinceRaise + dt);
            if (slow > DownSec && step < lowest)
            {
                if (sinceRaise < HeldSec) failed++;
                sinceRaise = HeldSec;
                Settle();
                return step + 1;
            }
            if (fast > UpSec && step > 0 && failed < Failures)
            {
                sinceRaise = 0f;
                Settle();
                return step - 1;
            }
            return step;
        }

        /// <summary>단계가 바뀌었다: 새 단계의 빠르기를 처음부터 잰다.</summary>
        public void Settle() { slow = fast = 0f; }
    }
}
