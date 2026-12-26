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
        public const float FilmStep = 1f / 24f;
        static int filmFrame;
        static StreamWriter sheet;
        public static float DisplayTime { get { return Film ? filmFrame * FilmStep : Time.unscaledTime; } }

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
            game.FilmLighting();
            Time.captureFramerate = 24;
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
            // Conditions are observed AFTER drawing. Each press takes
            // effect through the ordinary pending input queue next frame.
            int stage = 0, began = 0;
            Mark("cover");
            while (filmFrame < 1200)
            {
                yield return next;
                if (game.HudMissingGlyphs > 0) { Fail("자막 글자가 없습니다."); yield break; }
                pixels.ReadPixels(bounds, 0, 0, false);
                File.WriteAllBytes(Path.Combine(dir, filmFrame.ToString("D4") + ".jpg"), pixels.EncodeToJPG(97));
                filmFrame++;
                int age = filmFrame - began;
                bool acted = false;
                switch (stage)
                {
                    case 0: if (age >= 54) acted = game.FilmTap(HudAct.Enter); break;
                    case 1:
                        if (rc.State == DealState.Placement && rc.StateTime > 0.94f)
                            acted = game.FilmTap(HudAct.Grab, 1);
                        break;
                    case 2: if (age >= 25) acted = game.FilmTap(HudAct.PlaceCell, 2, 0); break;
                    case 3: if (age >= 20) acted = game.FilmTap(HudAct.Grab, 2); break;
                    case 4: if (age >= 15) acted = game.FilmTap(HudAct.TurnItem); break;
                    case 5: if (age >= 18) acted = game.FilmTap(HudAct.PlaceCell, 1, 2); break;
                    case 6: if (age >= 26) acted = game.FilmTap(HudAct.Bell); break;
                    case 7:
                        if (rc.State == DealState.CollapseJudge && rc.StateTime >= 1.18f)
                        {
                            if (rc.Result.outcome != DealOutcome.Collapse) { Fail("첫 거래가 무너지지 않았습니다."); yield break; }
                            acted = game.FilmTap(HudAct.Rewind);
                        }
                        break;
                    case 8:
                        if (rc.State == DealState.Placement && rc.StateTime >= 0.9f)
                            acted = game.FilmTap(HudAct.Grab, 3);
                        break;
                    case 9: if (age >= 19) acted = game.FilmTap(HudAct.PlaceCell, 0, 0); break;
                    case 10: if (age >= 18) acted = game.FilmTap(HudAct.Grab, 4); break;
                    case 11: if (age >= 17) acted = game.FilmTap(HudAct.PlaceCell, 1, 0); break;
                    case 12: if (age >= 22) acted = game.FilmTap(HudAct.Grab, 5); break;
                    case 13: if (age >= 20) acted = game.FilmTap(HudAct.PlaceCell, 0, 0); break;
                    case 14: if (age >= 38) acted = game.FilmTap(HudAct.Bell); break;
                    case 15:
                        if (rc.State == DealState.CollapseJudge && rc.StateTime >= 4.1f)
                        {
                            if (rc.Result.outcome != DealOutcome.Success || rc.Suspicion != 0 || rc.bag.cashG != 520)
                            { Fail("거래 결과가 예상과 다릅니다."); yield break; }
                            acted = game.FilmTap(HudAct.Confirm);
                        }
                        break;
                    case 16: if (rc.State == DealState.Maintenance && age >= 50) acted = game.FilmTap(HudAct.Loot, 0); break;
                    case 17:
                        if (age >= 45 && rc.bag.cashG == 553)
                        {
                            Mark("complete");
                            sheet.Dispose();
                            sheet = null;
                            Destroy(pixels);
                            Application.Quit(0);
                            yield break;
                        }
                        break;
                }
                if (acted)
                {
                    stage++;
                    began = filmFrame;
                    Mark(stage + "\t" + rc.State + "\t" + rc.layout.placed.Count + "\t" + rc.bag.cashG);
                    game.FilmPointer(false);
                }
                else if (age == 6) game.FilmPointer(true);
                if (age > 255) { Fail("진행되지 않는 입력 " + stage + " " + rc.State); yield break; }
            }
            Fail("녹화 프레임 상한을 넘겼습니다.");
        }
    }

    public sealed partial class PrototypeGame
    {
        internal void FilmLighting()
        {
            look.AutoStep = false;
            look.SetStep(0);
            SyncDetails();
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
                if (hit.act != act || !hit.on || (act == HudAct.Grab && hit.a != a)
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
