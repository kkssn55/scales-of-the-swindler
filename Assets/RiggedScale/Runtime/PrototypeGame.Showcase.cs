using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    // Counter dressing uses the existing lens, exposure, shared stage material
    // and lamp sway. Every piece sits outside both pans and has no collider.
    public sealed partial class PrototypeGame
    {
        static readonly CameraPose Doorway = new CameraPose(new Vec3f(0.10f, 0.12f, -1.98f), new Vec3f(-0.34f, 0.085f, 0f));
        Renderer pendant, keeper;
        float deskEntrance;
        readonly MeshFilter[] closeProps = new MeshFilter[3];
        readonly Mesh[] originals = new Mesh[3], distant = new Mesh[3];
        int detailedCount;
        bool compactProps;
        const string PictureKey = "RiggedScale.Picture";

        // 0 follows the frame budget. A deliberate choice of maximum
        // quality stays pinned even on a software-rendered video export.
        void SetPicture(int mode, bool remember)
        {
            view.picture = Mathf.Clamp(mode, 0, 2);
            look.AutoStep = view.picture == 0;
            int auto = NoirLook.SoftwareRenderer ? NoirLook.LowestStep : 0;
            if (view.picture == 0 && view.atDoor && NoirLook.SoftwareRenderer) auto = 2;
            look.SetStep(view.picture == 1 ? 0 : view.picture == 2 ? (NoirLook.SoftwareRenderer ? NoirLook.LowestStep : 3) : auto);
            SyncDetails();
            if (!remember) return;
            SaveChanges(() => PlayerPrefs.SetInt(PictureKey, view.picture));
        }

        void SyncDetails()
        {
            if (compactProps == (look.Step >= 2)) return;
            compactProps = look.Step >= 2;
            for (int i = 0; i < detailedCount; i++)
                closeProps[i].sharedMesh = compactProps ? distant[i] : originals[i];
        }
        MaterialPropertyBlock propTint;

        Renderer Dress(string name, Transform parent, Vector3 position, float height, float yaw = 0f)
        {
            Mesh mesh = Resources.Load<Mesh>("Showcase/" + name);
            Texture2D map = Resources.Load<Texture2D>("Showcase/" + name + "Map");
            if (mesh == null || map == null) return null;
            GameObject go = look.Make("Counter " + name, parent, mesh, Skin.Textured, false);
            if (name == "Shelf" || name == "Pendant" || name == "Ring")
            {
                Mesh far = Resources.Load<Mesh>("Showcase/" + name + "Far");
                if (far != null)
                {
                    closeProps[detailedCount] = go.GetComponent<MeshFilter>();
                    originals[detailedCount] = mesh;
                    distant[detailedCount++] = far;
                }
            }
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * height;
            Renderer surface = go.GetComponent<Renderer>();
            propTint.Clear();
            propTint.SetTexture("_MainTex", map);
            if (name != "Walnut" && look.Supported)
            {
                var relief = Resources.Load<Texture2D>("Showcase/" + name + "Relief");
                var finish = Resources.Load<Texture2D>("Showcase/" + name + "Finish");
                if (relief != null && finish != null)
                {
                    propTint.SetTexture("_Relief", relief);
                    propTint.SetTexture("_Finish", finish);
                    propTint.SetFloat("_Detail", 1f);
                }
            }
            surface.SetPropertyBlock(propTint);
            return surface;
        }

        void DressCounter()
        {
            // Native Unity objects must be constructed on the main thread after deserialization.
            propTint = new MaterialPropertyBlock();
            Dress("Walnut", root, new Vector3(-1.32f, -0.87f, 1.46f), 1.86f, -8f);
            // Keep the street lamp's bright crossbar off the hat brim
            // and the temple of the appraiser's glasses in the close shot.
            Dress("Street", root, new Vector3(-.838f, -.411f, 1.565f), 1.10f, -58f);
            Dress("Shelf", root, new Vector3(1.21f, -0.75f, 1.22f), 1.44f, 20f);
            keeper = Dress("Keeper", root, new Vector3(0.683f, StageGeometry.TableY, 0.145f), 0.412f, 36f);
            // The hanging shop emblem replaces the old letter sign. Keep the
            // original sign and shade if an artist opens a stripped project.
            if (Dress("Ring", root, new Vector3(0.47f, 0.34f, 1.54f), 0.52f) != null)
                root.Find("Neon")?.gameObject.SetActive(false);
            pendant = Dress("Pendant", lampView, Vector3.zero, 0.333f);
            if (pendant != null) lampRenderer.enabled = false;
            SetPicture(fresh ? PlayerPrefs.GetInt(PictureKey, 0) : 0, false);
        }

        void LampGlow(float glow)
        {
            if (pendant == null) { BoxTint.Glow(lampRenderer, glow); return; }
            pendant.GetPropertyBlock(propTint);
            propTint.SetFloat("_Glow", glow);
            pendant.SetPropertyBlock(propTint);
        }

        void DoorwayLighting()
        {
            // No ticking clock or spent inspector time while reading the cover.
            NoirRig rig = look.rig;
            rig.Set(LightPlan.Mood(rc.boss.id), view.clock);
            BossModels.Light(rig, rc.boss.id, 0.79f);
            // Keep the silhouette legible behind the rose-coloured window.
            rig.Beam.x *= 0.56f;
            rig.Point(0, new Vec3f(0.51f, 0.18f, -0.29f), new Vec3f(0.52f, 0.31f, 0.18f), 1.14f);
            rig.Point(5, new Vec3f(0.56f, 0.53f, 1.04f), new Vec3f(0.06f, 0.48f, 0.63f), 1.05f);
            rig.Lens = new Vec4f(2.10f, 0.76f, 0.009f, 0.014f);
            LampGlow(1.2f);
        }

        void EnterCounter()
        {
            if (!view.atDoor) return;
            view.atDoor = false;
            deskEntrance = .42f;
            if (look.AutoStep && NoirLook.SoftwareRenderer) look.SetStep(NoirLook.LowestStep);
            warmFrames = 2;
            fxSeen = false;
            if (doorSlide != null && doorSlide.loadState == AudioDataLoadState.Loaded)
                Foley("paper_slide", 0.62f);
            else PlayFx(FxSound.Tick);
#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
            if (logVoice) Debug.Log("VOICE|counter-click|" + Time.frameCount + "|" + rc.DealNumber);
            if (rc.State == DealState.DealIntro && rc.DealNumber == 1 && rc.Rush == null)
                SyncVoices(0f); // Same input frame as the gesture. VoiceDirector owns cancellation and mute.
#endif
        }
    }
}
