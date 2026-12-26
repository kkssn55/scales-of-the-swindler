using System.Collections;
using System.Globalization;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class CaptureDirector
    {
        IEnumerator RecordDuel(Texture2D pixels, Rect bounds, WaitForEndOfFrame next)
        {
            var reel = new DuelFilm();
            Mark("rush");
            int pointer = 0;
            while (filmFrame < DuelFilm.MaxFrames)
            {
                yield return next;
                if (game.HudMissingGlyphs != 0) { Fail("한탕 자막 누락"); yield break; }
                var rc = game.Run;
                SaveFrame(pixels, bounds);
                sheet.WriteLine(filmFrame + "\tframe\t" + (rc.Rush == null ? 0 : rc.Rush.Stage + 1) +
                    "\t" + rc.State + "\t" + rc.StepIndex + "\t" + rc.Guard + "\t" + rc.Hand +
                    "\t" + (rc.InFall ? rc.LossKind : Fall.None) + "\t" + (rc.Rush == null ? 0 : rc.Rush.Total));
                // Software rendering can be much slower than real time. Carry
                // the actual pan, fader and stamp gate out with the frame so a
                // 24 fps mix never needs to guess them from wall-clock audio.
                bool weighing = rc.State == DealState.Countdown && rc.Phase == CountdownPhase.Running;
                bool silence = weighing && rc.StepIndex > 0 && CountdownFx.IsSilentStep(rc.StepIndex - 1, rc.StampStartStep);
                float untilStamp = weighing ? (rc.StampStartStep - rc.StepIndex) * ScaleGeometry.Dt : 0f;
                sheet.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "{0}\tmix\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}\t{9}\t{10}\t{11}",
                    filmFrame, CountdownFx.Level(rc), silence ? 1 : 0, untilStamp, rc.State, rc.Phase,
                    rc.bag.cashG, rc.StateTime, rc.CurrentThetaDeg, rc.Threat, rc.LiftStep, rc.RecallStep));
                filmFrame++;
                HudAct action = reel.Next(rc, filmFrame);
                if (action != HudAct.None && game.FilmTap(action))
                {
                    Mark(action.ToString());
                    reel.Tapped(filmFrame, action);
                    game.FilmPointer(false);
                    pointer = 5;
                }
                else if (--pointer == 0) game.FilmPointer(true);
                if (reel.Complete || reel.Error != null)
                {
                    Mark(reel.Complete ? "complete" : "failed");
                    sheet.Dispose();
                    sheet = null;
                    Destroy(pixels);
                    if (reel.Error != null) Fail(reel.Error);
                    else Application.Quit(0);
                    yield break;
                }
            }
            Fail("한탕 녹화 제한 시간 초과");
        }
    }
}
