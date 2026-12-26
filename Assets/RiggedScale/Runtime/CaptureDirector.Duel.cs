using System.Collections;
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
