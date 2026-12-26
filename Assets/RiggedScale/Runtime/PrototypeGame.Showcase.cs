using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    // Counter dressing uses the existing lens, exposure, shared stage material
    // and lamp sway. Every piece sits outside both pans and has no collider.
    public sealed partial class PrototypeGame
    {
        static readonly CameraPose Doorway = new CameraPose(new Vec3f(0.10f, 0.12f, -1.98f), new Vec3f(-0.34f, 0.085f, 0f));
        Renderer pendant;
        readonly MaterialPropertyBlock propTint = new MaterialPropertyBlock();

        Renderer Dress(string name, Transform parent, Vector3 position, float height, float yaw = 0f)
        {
            Mesh mesh = Resources.Load<Mesh>("Showcase/" + name);
            Texture2D map = Resources.Load<Texture2D>("Showcase/" + name + "Map");
            if (mesh == null || map == null) return null;
            GameObject go = look.Make("Counter " + name, parent, mesh, Skin.Textured, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * height;
            Renderer surface = go.GetComponent<Renderer>();
            propTint.Clear();
            propTint.SetTexture("_MainTex", map);
            surface.SetPropertyBlock(propTint);
            return surface;
        }

        void DressCounter()
        {
            Dress("Walnut", root, new Vector3(-1.32f, -0.87f, 1.46f), 1.86f, -8f);
            Dress("Street", root, new Vector3(-0.68f, -0.46f, 1.565f), 1.10f, -25f);
            Dress("Shelf", root, new Vector3(1.21f, -0.75f, 1.22f), 1.44f, 20f);
            Dress("Keeper", root, new Vector3(0.73f, StageGeometry.TableY, 0.04f), 0.475f, 17f);
            // The hanging shop emblem replaces the old letter sign. Keep the
            // original sign and shade if an artist opens a stripped project.
            if (Dress("Ring", root, new Vector3(0.47f, 0.34f, 1.54f), 0.52f) != null)
                root.Find("Neon")?.gameObject.SetActive(false);
            pendant = Dress("Pendant", lampView, Vector3.zero, 0.333f);
            if (pendant != null) lampRenderer.enabled = false;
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
            rig.Point(4, new Vec3f(0.58f, 0.2f, -0.25f), new Vec3f(0.80f, 0.49f, 0.21f), 1.3f);
            rig.Point(5, new Vec3f(0.56f, 0.53f, 1.04f), new Vec3f(0.06f, 0.48f, 0.63f), 1.05f);
            rig.Lens = new Vec4f(2.04f, 0.66f, 0.012f, 0.02f);
            LampGlow(1.2f);
        }

        void EnterCounter()
        {
            if (!view.atDoor) return;
            view.atDoor = false;
            warmFrames = 2;
            fxSeen = false;
            Foley("paper_slide", 0.62f);
        }
    }
}
