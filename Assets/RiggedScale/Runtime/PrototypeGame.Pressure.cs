using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
#if RIGGEDSCALE_COMON
        static bool ContestPresentation => true;
#else
        static bool ContestPresentation => false;
#endif
        Light fallbackKey;
        static readonly Color WarmKey = new Color(1f, .93f, .8f);
        readonly CounterPressure pressure = new CounterPressure();

        void FramePressure(float dt)
        {
            if ((!ContestPresentation && !CaptureDirector.ExposeFilm) || demo || view.atDoor || rc.InFall)
            {
                pressure.Reset();
                return;
            }
#if RIGGEDSCALE_COMON
            if (talk.Visible)
            {
                // The client only reads a validated mood. Wait for playback or
                // the final text-only fallback, not the earlier subtitle paint.
                bool ready = talk.Phase == TalkPhase.Answered && !talkAudio && !talk.Capped;
                pressure.Reply(ready ? talk.Mood : null, VoiceNow);
            }
            else
#endif
            {
                bool verdict = rc.State == DealState.CollapseJudge || rc.State == DealState.Maintenance ||
                    rc.State == DealState.ActSettlement;
                bool steady = rc.State == DealState.Placement && (drag.Active || view.panZoom || editBlend > 0f || view.mouseDown);
                bool frame = !steady && !view.route && !view.coinBook && !DealClock.Rewinding(rc);
                pressure.Table(rc.Suspicion, dt, frame, verdict ? rc.Result : null, rc.SinceVerdict);
            }
            // CPU and economy renderers can normally cache a static portrait.
            if (pressure.Moving) look.Still = 0;
        }

        void KickLens(float age, float amplitude)
        {
            FxShakeM = 0f;
            if (view.reduceMotion || age < 0f || age >= ImpactFx.ShakeSec) return;
            var shake = ImpactFx.ShakeOffset(age, unchecked((uint)seed + (uint)rc.RoundIndex));
            cam.transform.position += amplitude * (cam.transform.right * shake.x + cam.transform.up * shake.y);
            FxShakeM = amplitude * Mathf.Sqrt(shake.x * shake.x + shake.y * shake.y);
        }

        // Colour the key and practicals, never the subtitles or the ledger.
        // LightPlan rebuilds the rig each frame so there is no accumulated tint.
        void RedKey(float age)
        {
            float red = CounterPressure.Red(age, view.reduceMotion);
            if (fallbackKey != null) fallbackKey.color = Color.Lerp(WarmKey, new Color(1f, .095f, .044f), red);
            if (!look.Supported || red <= 0f) return;
            var rig = look.rig;
            rig.KeyColor.x *= 1f + .31f * red;
            rig.KeyColor.y *= 1f - .75f * red;
            rig.KeyColor.z *= 1f - .72f * red;
            for (int i = 0; i < NoirRig.Points; i++)
            {
                rig.PtCol[i].x *= 1f + .95f * red;
                rig.PtCol[i].y *= 1f - .84f * red;
                rig.PtCol[i].z *= 1f - .79f * red;
            }
        }
    }
}
