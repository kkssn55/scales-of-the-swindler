using System;
using System.Collections;
using System.Globalization;
using System.IO;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    // Optional offline recording. -rs-capture <empty folder> -rs-film
    // uses the actual HUD and fixed 24 fps presentation time. The solver,
    // rewinds, deal rules, offers and inventory are the release versions.
    public sealed partial class CaptureDirector
    {
        public static readonly bool Film = Requested && Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-film") >= 0;
        // Only the requested, save-free opening take. Regular shot lists and duel reels keep their timing.
        internal static readonly bool ExposeFilm = Film && Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-expose") >= 0 &&
            Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-duel") < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-bosses") < 0;
        internal static readonly bool InspectionFilm = Film &&
            Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-verdict") >= 0;
        public const float FilmStep = 1f / OpeningFilm.Fps;
        static int filmFrame;
        static StreamWriter sheet;
        public static float DisplayTime { get { return Film ? filmFrame * FilmStep : PlayerTime.Display; } }

        public static void FilmCue(AudioClip clip, float gain, float pitch)
        {
            if (!Film || sheet == null || clip == null) return;
            sheet.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0}\tsound\t{1}\t{2}\t{3}", filmFrame, clip.name, gain, pitch));
        }

        static void Mark(string text)
        {
            sheet.WriteLine(filmFrame + "\tshot\t" + text);
            sheet.Flush();
            Debug.Log("[필름] " + filmFrame + " " + text);
        }

        // Uses the first round's starting items. A failed wager is rewound,
        // so both configurations are played in the same uninterrupted deal.
        IEnumerator RecordFilm()
        {
            while (game == null || game.Run == null)
            {
                game = FindFirstObjectByType<PrototypeGame>();
                yield return null;
            }
            game.IgnoreFocus = true;
            bossFilm = Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-bosses") >= 0;
            if (bossFilm) game.NewRun();  // no cover, separate from the opening recording
            game.FilmLighting();
            Time.captureFramerate = OpeningFilm.Fps;
            while (game.HudIconsWaiting > 0) yield return null;
            if (File.Exists(Path.Combine(dir, "timeline.tsv")))
            {
                Fail("이미 녹화한 폴더입니다. 빈 폴더를 지정하세요.");
                yield break;
            }
            var rc = game.Run;
            filmFrame = 0;
            sheet = new StreamWriter(Path.Combine(dir, "timeline.tsv"));
            var pixels = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var bounds = new Rect(0, 0, Screen.width, Screen.height);
            var next = new WaitForEndOfFrame();
            if (InspectionFilm)
            {
                yield return RecordCounter(rc,pixels,bounds,next);
                yield break;
            }
            if (bossFilm)
            {
                yield return RecordBosses(rc, pixels, bounds, next);
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-duel") >= 0)
            {
                yield return RecordDuel(pixels, bounds, next);
                yield break;
            }
            // Conditions are observed AFTER drawing. Each press takes
            // effect through the ordinary pending input queue next frame.
            var film = new OpeningFilm();
            Func<HudAct, int, int, bool> tap = game.FilmTap;
            Mark(ExposeFilm ? "expose" : "cover");
            // The optional contest reel starts at the click. Keep sound cues on the recorded clock.
            const int coverFrames = 54; // OpeningFilm stage 0, at 24 fps.
            int edit = ExposeFilm ? coverFrames : 0;
            if (ExposeFilm)
            {
                if (!film.Advance(edit, rc, tap))
                {
                    sheet.Dispose();
                    sheet = null;
                    Destroy(pixels);
                    Fail("첫 거래를 열 수 없습니다.");
                    yield break;
                }
                yield return null; // Drain the click before saving frame zero.
            }
            bool opening = ExposeFilm;
            while (filmFrame < OpeningFilm.MaxFrames)
            {
                yield return next;
                if (opening && !game.InExpose)
                {
                    opening = false;
                    Mark("counter\t" + rc.State + "\t" + rc.layout.placed.Count + "\t" + rc.bag.cashG);
                }
                if (game.HudMissingGlyphs > 0) { Fail("자막 글자가 없습니다."); yield break; }
                SaveFrame(pixels, bounds);
                filmFrame++;
                if (film.Advance(filmFrame + edit, rc, tap))
                {
                    Mark(film.Stage + "\t" + rc.State + "\t" + rc.layout.placed.Count + "\t" + rc.bag.cashG);
                    game.FilmPointer(film.Stage == 18);
                }
                else if (film.Age(filmFrame + edit) == 6) game.FilmPointer(true);
                if (film.Error != null || film.Complete)
                {
                    if (film.Complete) Mark("complete");
                    sheet.Dispose();
                    sheet = null;
                    Destroy(pixels);
                    if (film.Error != null) Fail(film.Error);
                    else Application.Quit(0);
                    yield break;
                }
            }
            Fail("녹화 프레임 상한을 넘겼습니다.");
        }

        IEnumerator RecordCounter(RunController r, Texture2D pixels, Rect bounds, WaitForEndOfFrame end)
        {
            var args = Environment.GetCommandLineArgs();
            var take = Array.IndexOf(args,"-rs-caught") >= 0 ? CounterTake.Expose :
                Array.IndexOf(args,"-rs-inspect") >= 0 ? CounterTake.Excuse :
                Array.IndexOf(args,"-rs-watch") >= 0 ? CounterTake.Watch : CounterTake.Guard;
            int index = Array.IndexOf(args,"-rs-item");
            var card = TrickKind.Lead;
            if (index >= 0 && index+1 < args.Length &&
                Enum.TryParse<TrickKind>(args[index+1],true,out var option) && Trick.Of(option).Kind!=TrickKind.None)
                card=option;
            var film = new CounterFilm(take,card);
            Func<HudAct,int,int,bool> tap = (act,a,b) =>
            {
                bool used = game.FilmTap(act,a,b);
                if (used) Mark("press\t" + act + "\t" + a);
                return used;
            };
            Mark("counter\t" + take);
            var t = r.Table;
            string error = null;
            using (var numbers = new StreamWriter(Path.Combine(dir,"numbers.tsv")))
            {
                numbers.WriteLine("frame\tstate\tstage\tstep\tgoal\tgold\trisk\tline\tgrams\texcuses\tasking\tresume\tchoice\tcard\tstamp\tdebt\tcash\toutcome\tcheck\tuntil\tprotect\thits\tadded\tpull\tangle\tlimit");
                while (filmFrame < OpeningFilm.MaxFrames)
                {
                    yield return end;
                    if (game.HudMissingGlyphs > 0 || t == null)
                    {
                        error = "누락된 글자 또는 판정 화면";
                        break;
                    }
                    SaveFrame(pixels,bounds);
                    numbers.WriteLine(string.Join("\t",filmFrame,r.State,film.Stage,r.StepIndex,
                        t.Goal,t.Value,t.Now,t.Line,t.WeightG,t.Left,t.Asking,t.Resuming,
                        t.Choice,t.Card.Kind,t.Stamp,r.DebtG,r.bag.cashG,r.Result?.outcome.ToString() ?? "-",
                        t.Checkup.Warning,t.Checkup.Until,t.Checkup.Plan.ProtectedAt,t.Checkup.Strikes,t.Checkup.Added,
                        t.PullG,r.CurrentThetaDeg.ToString("F3",CultureInfo.InvariantCulture),t.Peak));
                    filmFrame++;
                    if (film.Advance(filmFrame,r,tap))
                    {
                        numbers.Flush();
                        game.FilmPointer(false);
                    }
                    else if (film.Age(filmFrame) == 6) game.FilmPointer(true);
                    if (film.Complete || film.Error != null) break;
                }
            }
            if (film.Complete) Mark("complete");
            sheet.Dispose();
            sheet = null;
            Destroy(pixels);
            if (!film.Complete) Fail(error ?? film.Error ?? "거래 녹화 프레임 상한");
            else Application.Quit(0);
        }

        void SaveFrame(Texture2D pixels, Rect bounds)
        {
            if (filmFrame == 0 || filmFrame % OpeningFilm.Fps == 0)
                Debug.Log("[필름 화질] " + filmFrame + "  " + Screen.width + "x" + Screen.height
                    + "  단계 " + game.LookStep + "  MSAA " + game.LookSamples);
            pixels.ReadPixels(bounds, 0, 0, false);
            File.WriteAllBytes(Path.Combine(dir, filmFrame.ToString("D4") + ".jpg"), pixels.EncodeToJPG(97));
        }

        // Optional staged close-ups. Reuse the actual gallery setups (shots
        // 10–16), including their counters. Never read or write a player save.
        bool bossFilm, bossScenesDone;

        IEnumerator PlayBossScenes(RunController rc)
        {
            yield return Stage2(game, rc);
            bossScenesDone = true;
        }

        IEnumerator RecordBosses(RunController rc, Texture2D pixels, Rect bounds, WaitForEndOfFrame next)
        {
            Mark("bosses");
            StartCoroutine(PlayBossScenes(rc));
            while (!bossScenesDone && filmFrame < 900)
            {
                yield return next;
                if (game.HudMissingGlyphs > 0) { Fail("보스 장면의 자막 글자가 없습니다."); yield break; }
                // Preserve absolute frame numbers for syncing the effect cues.
                // Leave the gaps between these clips out of the image sequence.
                if (rc.ActIndex >= 1 && (rc.State == DealState.DealIntro || rc.State == DealState.Placement
                    || (rc.State == DealState.Countdown && rc.Phase == CountdownPhase.Running)))
                {
                    SaveFrame(pixels, bounds);
                    sheet.WriteLine(filmFrame + "\tframe\t" + (rc.ActIndex + 1) + "\t" + rc.State + "\t"
                        + rc.StepIndex + "\t" + (int)rc.Mods.sealedTags + "\t" + rc.layout.placed.Count);
                }
                filmFrame++;
            }
            bool complete = bossScenesDone && rc.ActIndex == 4 && BossMemory.CountTags(rc.Mods.sealedTags) == 2;
            Mark(complete ? "complete" : "incomplete");
            sheet.Dispose();
            sheet = null;
            Destroy(pixels);
            if (complete) Application.Quit(0);
            else Fail("보스 촬영에서 5막의 두 봉인을 확인하지 못했습니다.");
        }
    }

    public sealed partial class PrototypeGame
    {
        internal void FilmLighting()
        {
            SetPicture(1, false);
            FilmPointer(true);
        }

        internal void FilmPointer(bool hide)
        {
            Vector2 at = hide ? new Vector2(-1f, -1f) : pointer;
            PointerOverride = new Vector3(at.x, Screen.height - at.y, 0f);
        }

        internal bool FilmTap(HudAct act, int a = 0, int b = 0)
        {
            foreach (var hit in hud.g.hits)
            {
                if (hit.act != act || !hit.on || (act == HudAct.Restock && hit.id != PrototypeContent.FakeGold)
                    || ((act == HudAct.Grab || act == HudAct.Testimony || act == HudAct.TrickCard || act == HudAct.Protect) && hit.a != a)
                    || (act == HudAct.PlaceCell && (hit.a != a || hit.b != b)) || (act == HudAct.Loot && hit.a != a)) continue;
                var at = new Vector2(hit.x + hit.w * 0.5f, hit.y + hit.h * 0.5f);
                if (!hud.g.At(at.x, at.y).Same(hit)) continue;
                pointer = at * hudScale;
                PointerDown(pointer, 0);
                PointerUp(pointer);
                return true;
            }
            return false;
        }
    }
}
