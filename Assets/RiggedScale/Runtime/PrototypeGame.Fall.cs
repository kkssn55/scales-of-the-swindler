using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // Two short first-person shots. Use the same hands, full-resolution
        // meshes, bokeh and shoulder rig as the table. No video decoder.
        Transform pistol, muzzle, pit, lava, cinders, chainL, chainR;
        AudioClip gunSound, chainSound;
        Fall shot;
        float shotTime = -1f;

        Transform FallProp(string id, Transform parent, System.Func<MeshData> make)
        {
            return look.Make(id, parent, MeshBank.Get("collection-" + id, make), Skin.Painted, false).transform;
        }

        void OpenShot(bool abyss)
        {
            if (abyss && pit == null)
            {
                pit = Group("Shaft", root);
                pit.localPosition = new Vector3(0f, -6.2f, 0f);
                FallProp("Basalt", pit, Downfall.Furnace);
                lava = FallProp("Molten", pit, Downfall.Lake);
                cinders = FallProp("Ash", pit, Downfall.Ash);
                chainL = FallProp("Chain", pit, Downfall.Chain);
                chainR = FallProp("Chain", pit, Downfall.Chain);
            }
            if (!abyss && pistol == null)
            {
                pistol = FallProp("Debt collector", root, Downfall.Pistol);
                muzzle = FallProp("Muzzle", pistol, Downfall.Flash);
                muzzle.localPosition = new Vector3(0, .085f, -.224f);
            }
            if (abyss && chainSound == null) chainSound = CollectionClip(true);
            if (!abyss && gunSound == null) gunSound = CollectionClip(false);
            if (pit != null) pit.gameObject.SetActive(abyss);
            if (pistol != null) pistol.gameObject.SetActive(!abyss);
            shotTime = -1f;
        }

        static AudioClip CollectionClip(bool chain)
        {
            float[] wave = FxSynth.CollectionSound(chain);
            AudioClip clip = AudioClip.Create(chain ? "collection-chain" : "collection-gun", wave.Length, 1, FxSynth.SampleRate, false);
            clip.SetData(wave, 0);
            return clip;
        }

        void CollectSound(AudioClip clip)
        {
            if (worldSource == null || clip == null) return;
            worldSource.PlayOneShot(clip, .80f);
            CaptureDirector.FilmCue(clip, .80f, 1f);
        }

        void CollectorHand(Xform body, Vec3f at, bool right, bool close)
        {
            var hand = new StagePose.HandView { at = at, shape = close ? HandShape.Grip : HandShape.Rest };
            Vec3f shoulder = StagePose.Shoulder(body, right ? 1 : -1);
            hand.hand = StagePose.Hand(at, shoulder);
            hand.arm = StagePose.Arm(hand.hand, shoulder);
            PoseHand(right ? handR : handL, right ? armR : armL, hand, right);
        }

        void FrameFall(Vector3 at, Vector3 target, float roll, float fov)
        {
            cam.transform.SetPositionAndRotation(root.TransformPoint(at),
                Quaternion.LookRotation(root.TransformDirection(target - at), Vector3.up) * Quaternion.Euler(0, 0, roll));
            cam.fieldOfView = fov + Mathf.Max(0f, HudLayout.FovDeg(Screen.width, Screen.height) - 40f) * .52f;
        }

        void SyncFall()
        {
            if (!rc.InFall)
            {
                if (shot == Fall.None) return;
                if (pit != null) pit.gameObject.SetActive(false);
                if (pistol != null) pistol.gameObject.SetActive(false);
                shot = Fall.None;
                return;
            }
            float t = rc.StateTime;
            bool abyss = rc.LossKind == Fall.Abyss;
            if (shot != rc.LossKind || t < shotTime)
            {
                shot = rc.LossKind;
                OpenShot(abyss);
            }
            if (abyss) DragUnder(t);
            else LastDraw(t);
            shotTime = t;
        }

        void LastDraw(float t)
        {
            const float fire = 1.33f;
            float aim = view.reduceMotion ? 1f : V3.Step(.06f, .79f, t);
            float recoil = view.reduceMotion ? 0f : V3.Step(fire + .04f, fire + .12f, t) *
                Mathf.Exp(-7f * Mathf.Max(0f, t - fire - .12f));
            float drop = view.reduceMotion ? 0f : V3.Step(1.39f, 2.28f, t);
            var body = StagePose.Boss(.27f * aim, 0);
            Pose(bossBody.transform, body);
            // The change in reach and elevation is real, so a foreshortened
            // barrel gradually obscures the irises on both aspect ratios.
            var palm = new Vector3(-.561f + .159f * aim, -.341f + .225f * aim + .077f * recoil,
                .612f - .116f * aim + .046f * recoil);
            CollectorHand(body, V3.Of(palm.x, palm.y, palm.z), false, true);
            pistol.localPosition = palm + new Vector3(.008f, .009f, -.022f);
            pistol.localRotation = Quaternion.Euler(-45f * (1f - aim) + 24f * recoil - 1.5f,
                -41f * (1f - aim) + 4f, -12f * (1f - aim) - 4f * recoil);
            var at = new Vector3(-.398f - .082f * drop, -.023f - .317f * drop, .058f + .026f * aim);
            FrameFall(at, new Vector3(-.358f, .003f - .115f * drop, .744f), -51f * drop, 41f - 7f * aim);
            bool flash = t >= fire && t < fire + .095f && !view.reduceMotion;
            muzzle.gameObject.SetActive(flash);
            if (shotTime < .61f && t >= .61f) PlayFx(FxSound.Snap);
            if (shotTime < fire && t >= fire)
            {
                CollectSound(gunSound);
                if (!view.reduceMotion)
                {
                    puffs.Play(PuffKind.Sparks, muzzle.position, Vector3.one * .115f, 0f, .9f);
                    puffs.Play(PuffKind.Smoke, muzzle.position, Vector3.one * .126f, .035f, .94f);
                }
            }
            if (!look.Supported) return;
            NoirRig rig = look.rig;
            rig.Beam.x *= .31f;
            rig.Lens = new Vec4f(.84f - .49f * aim, .25f, .010f, .018f);
            rig.Point(0, V3.Of(-.237f, .086f, .22f), flash ? V3.Of(6.2f, 3.4f, .55f) : V3.Of(.58f, .37f, .18f), .678f);
            rig.Point(1, V3.Of(-.568f, .091f, .435f), V3.Of(.38f, .60f, .97f), .56f);
            BossModels.Light(rig, rc.boss.id, .65f);
        }

        void DragUnder(float t)
        {
            const float yank = 1.48f;
            bool still = view.reduceMotion;
            if (shotTime < .36f && t >= .36f) PlayFx(FxSound.CounterSeal);
            if (shotTime < 1.06f && t >= 1.06f) CollectSound(chainSound);
            NoirRig rig = look.Supported ? look.rig : null;
            if (t < yank)
            {
                DressBoss(Stage2Content.DevilId);
                float reach = still ? .74f : V3.Step(.29f, 1.33f, t);
                float close = still ? .5f : V3.Step(.59f, yank, t);
                var body = StagePose.Boss(.52f * reach, 0);
                Pose(bossBody.transform, body);
                for (int s = -1; s <= 1; s += 2)
                    CollectorHand(body, V3.Of(-.355f + s * (.245f - .149f * close), -.210f + .164f * reach,
                        .52f - .213f * reach), s > 0, close > .71f);
                FrameFall(new Vector3(-.355f, -.065f, .034f + .05f * close),
                    new Vector3(-.355f, -.003f, .807f), 0, 44f + 7f * close);
                if (rig == null) return;
                rig.Set(LightPlan.Mood(Stage2Content.DevilId), stageClock);
                BossModels.Light(rig, Stage2Content.DevilId);
                rig.Lens = new Vec4f(.66f - .25f * reach, .252f, .006f, .010f);
                rig.Point(0, V3.Of(-.36f, -.24f, .377f), V3.Of(1.8f, .17f, .034f), .82f);
                rig.Point(1, V3.Of(-.31f, .22f, .22f), V3.Of(.40f, .16f, .13f), .75f);
                return;
            }
            float dt = t - yank;
            float f = still ? .68f : Mathf.Clamp01(dt / 1.47f);
            float y = 4.23f - 3.68f * f * f;
            float turn = still ? 0f : 18f * dt;
            Vector3 eye = pit.localPosition + new Vector3(.02f, y, .05f);
            // Cut on the grasp, then accelerate past fixed basalt pillars.
            FrameFall(eye, pit.localPosition + new Vector3(0, 0, .09f), turn, 67f);
            lava.localRotation = Quaternion.Euler(0, -turn * .45f, 0);
            lava.localPosition = Vector3.up * (.017f * Mathf.Sin(5f * dt));
            cinders.localPosition = Vector3.up * (still ? 0f : dt * .63f - .4f);
            cinders.localRotation = Quaternion.Euler(0, turn, 0);
            for (int i = 0; i < 2; i++)
            {
                Transform chain = i == 0 ? chainL : chainR;
                float s = i == 0 ? -1 : 1;
                chain.localPosition = new Vector3(s * .26f, y - .18f, -.058f * s);
                chain.localRotation = Quaternion.Euler(0, 0, s * 14f) * Quaternion.Euler(0, s * turn * 3f, 0);
            }
            if (rig == null) return;
            rig.Set(LightPlan.Mood(Stage2Content.DevilId), stageClock);
            rig.Beam.x = 0f;
            // Keep the iron links and the breaking crust in the same focal plane.
            rig.Lens = new Vec4f(y * .53f, y * .45f, .0032f, .0065f);
            rig.Point(0, V3.Of(.16f, eye.y - .41f, .14f), V3.Of(3.3f, .53f, .11f), 1.97f);
            rig.Point(1, V3.Of(-.3f, -5.95f, .31f), V3.Of(6.9f, 1.15f, .27f), 2.9f);
            rig.Point(2, V3.Of(-.48f, eye.y - .42f, .39f), V3.Of(.59f, .42f, .31f), 1.03f);
        }
    }
}
