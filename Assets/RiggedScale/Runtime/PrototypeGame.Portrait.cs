using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // The lens cuts back to the scale before the last weight lands. The
        // normal camera keeps following the table off screen, including Skip.
        bool FacingDealer
        {
            get
            {
#if RIGGEDSCALE_COMON
                if (talk.Visible) return true;
#endif
                return !view.atDoor && rc.State == DealState.DealIntro &&
                    rc.RoundIndex == 0 && rc.StateTime < rc.DealIntroSec * DealerGaze.FirstLook;
            }
        }

        CameraPose FaceFrame()
        {
            var p = root.InverseTransformPoint(bossBody.transform.TransformPoint(V(DealerGaze.Face)));
#if RIGGEDSCALE_COMON
            if (talk.Visible)
                return DealerGaze.Portrait(rc.boss.id, V3.Of(p.x, p.y, p.z),
                    (float)((VoiceNow - talkOpened) * .95), view.reduceMotion || look.CachesStills);
#endif
            return DealerGaze.Portrait(rc.boss.id, V3.Of(p.x, p.y, p.z),
                rc.StateTime / (rc.DealIntroSec * DealerGaze.FirstLook), view.reduceMotion);
        }

        void KeyPortrait(NoirRig rig)
        {
            Vec3f pivot = camPose.target;
            rig.Beam.x *= .38f;
            rig.Lens = new Vec4f(V3.Dist(camPose.pos, pivot), .161f, .012f, .031f);
            rig.Point(0, V3.Add(pivot, V3.Of(-.21f, .206f, -.24f)), V3.Of(.46f, .328f, .252f), .66f);
            rig.Point(1, V3.Add(pivot, V3.Of(.26f, -.064f, -.232f)), V3.Of(.103f, .063f, .054f), .59f);
            // A narrow rim separates the face from the street without
            // bleaching the cheek, spectacle rims or the captain's cap.
            BossModels.Light(rig, rc.boss.id, .51f);
        }

        void FocusDealer(NoirRig rig)
        {
            if (FacingDealer) { KeyPortrait(rig); return; }
            if (rc.State != DealState.Placement && rc.State != DealState.Countdown && rc.State != DealState.DealIntro) return;
            // Preserve the soft room behind the dealer. The player's pan
            // and the dealer's eyes both need to be sharp during inspection.
            if (editBlend > .01f) return;
            float front = rig.Lens.x - rig.Lens.y;
            Vector3 face = bossBody.transform.TransformPoint(new Vector3(0f, .495f, -.055f));
            float far = Vector3.Dot(cam.transform.forward, face - cam.transform.position);
            far = Mathf.Max(rig.Lens.x + rig.Lens.y, far + .01f);
            rig.Lens.x = (front + far) * .5f;
            rig.Lens.y = (far - front) * .5f;
            rig.Lens.z = .0085f;
            if (rc.State == DealState.Countdown)
            {
                // A narrow reflection under the brim leaves the gaze readable
                // even at maximum lean. Its radius ends before the gold pans.
                rig.Beam.x *= .60f;
                Vector3 p = root.InverseTransformPoint(face);
                rig.Point(1, V3.Of(p.x + .131f, p.y + .018f, p.z - .282f), V3.Of(.142f, .079f, .046f), .463f);
            }
        }
    }
}
