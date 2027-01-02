using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // Keep the cover clock stopped until the sleeve leaves the shot. These
        // five meshes never enter the player's bag, layout, solver or replay.
        const float CaughtAt = .75f, SpoolAt = 1.75f, CutToDeal = 2.92f;
        bool exposeNext, exposing, skipExpose;
        internal bool InExpose => exposing;
        float exposeTime;
        Transform evidence, drape;
        Vector3 grip, hem;

        void EnterDeal()
        {
            if (!view.atDoor || exposing) return;
            if (!exposeNext) { EnterCounter(); return; }
            exposeNext = false;
            exposing = true;
            exposeTime = -1f;
            view.mouseDown = volumeHeld = false;
            hud.CancelConfirmations();
            if (keeper != null) keeper.enabled = false; // Its book floats at the edge of this macro shot.
            evidence = new GameObject("Exhibit").transform;
            evidence.SetParent(panR, false);
            foreach (ItemDef def in PrototypeContent.Items())
            {
                if (def.id == PrototypeContent.FakeGold)
                {
                    Exhibit(def, 2, 0);
                    Exhibit(def, 1, 2, true);
                }
                else if (def.id == PrototypeContent.Lead)
                {
                    Exhibit(def, 0, 0);
                    Exhibit(def, 1, 0);
                }
                else if (def.id == PrototypeContent.Cloth)
                {
                    drape = Exhibit(def, 0, 0);
                    grip = drape.localPosition;
                    hem = drape.localScale;
                }
            }
            PlayFx(FxSound.Bell);
        }

        Transform Exhibit(ItemDef def, int col, int row, bool turn = false)
        {
            GameObject prop = look.Make("Exhibit " + def.id, evidence, MeshBank.Item(def), Skin.Painted);
            StagePose.Item(def, new Cell3(col, row, 0), turn, out var pos, out var size, out float yaw);
            prop.transform.localPosition = V(pos);
            prop.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            prop.transform.localScale = V(size);
            ItemMood mood = ItemMood.Of(rc, 0, def, 1f, false, 0f);
            BoxTint.Set(prop.GetComponent<Renderer>(), mood, new Color(mood.color.x, mood.color.y, mood.color.z));
            return prop.transform;
        }

        void ClearExpose()
        {
            exposeNext = exposing = skipExpose = false;
            if (evidence == null) return;
            if (keeper != null) keeper.enabled = true;
            evidence.gameObject.SetActive(false);
            Destroy(evidence.gameObject);
            evidence = drape = null;
            camPlaced = false;
        }

        bool TickExpose()
        {
            float was = exposeTime;
            float delta = CaptureDirector.Film ? CaptureDirector.FilmStep : Mathf.Min(PlayerTime.Current.Delta, GameplayClock.LongestStep);
            exposeTime = was < 0f ? 0f : was + (HoldTime || pause.IsPaused ? 0f : delta);
            if (skipExpose || exposeTime >= CutToDeal)
            {
                ClearExpose();
                EnterCounter();
                return false;
            }
            if (was < .30f && exposeTime >= .30f) PlayFx(FxSound.ClothSwish);
            if (was < CaughtAt && exposeTime >= CaughtAt) PlayFx(FxSound.StampImpact);
            if (was < SpoolAt && exposeTime >= SpoolAt) PlayFx(FxSound.TapeScrub, true);
            look.Still = 0;
            look.PortraitStill = false;
            PoseExhibit();
            return true;
        }

        void PoseExhibit()
        {
            // One trajectory sampled in both directions. Stop on the tell
            // before pulling the weights, hand and clock back together.
            float t = exposeTime;
            float back = V3.Step(SpoolAt, 2.60f, t);
            float at = Mathf.Min(t, 1.26f) * (1f - back);
            if (view.reduceMotion) at = t >= CaughtAt && t < SpoolAt ? 1.2f : 0f;
            float lift = V3.Step(.32f, CaughtAt, at);
            float down = V3.Step(CaughtAt, .95f, at);
            float theta = 2.4f * Mathf.Sin(at * 15f) * (1f - lift) + 8f * down - 2f * V3.Step(.95f, 1.24f, at);
            PoseScale(theta, 0f);
            // Enter between the rear and near chains. Keep the same open
            // fingers against the cloth as it clears the lead, then gather
            // the hem. Both transforms are evaluated in the moving pan.
            float reach = 1f - V3.Step(0f, .30f, at);
            float clear = V3.Step(.30f, .481f, at);
            float pull = V3.Step(.45f, .812f, at);
            float fold = V3.Step(.452f, .548f, at);
            float away = V3.Step(.56f, .79f, at);
            Vec3f sweep = V3.Of(-.144f * pull, .039f * clear + .045f * pull + .110f * away, .210f * pull + .055f * away);
            drape.localPosition = grip + V(sweep);
            drape.localScale = Vector3.Scale(hem, new Vector3(1f - .60f * fold, 1f + .34f * pull, 1f - .68f * fold));
            var body = StagePose.Boss(.58f, 0f);
            Pose(bossBody.transform, body);
            Vec3f palm = V3.Mad(V3.Add(V3.Of(.22f, -.04f, .075f), sweep), V3.Of(-.161f, .091f, .191f), reach);
            Xform press = StagePose.Pan(1, theta) * Xform.Move(palm) * Xform.RotY(-39f) * Xform.RotX(-4f);
            var hand = new StagePose.HandView { hand = press, shape = HandShape.Rest,
                arm = StagePose.Arm(press, StagePose.Shoulder(body, 1)) };
            PoseHand(handR, armR, hand, true);
            CollectorHand(body, V3.Of(-.39f, StageGeometry.TableY, .29f), false, false);
            ShowProp(stamp, PropModels.Stamp, false);
            for (int i = 0; i < bossViews.Count; i++)
            {
                Vec3f w = BossChoreography.WeightCell(rc.Round.weights[i]);
                bossViews[i].transform.localPosition = new Vector3(w.x, StagePose.PanLocalY(w.y), w.z);
            }

            // Leave the left side of the table in shadow for the type.
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float push = view.reduceMotion ? 0f : V3.Step(0f, .94f, at);
            var pose = new CameraPose(V3.Of(.252f, .051f, -.429f), V3.Of(.212f, -.22f, 0f));
            AimCamera(pose, Vector3.zero, 0f);
            cam.fieldOfView = Mathf.Clamp(1.50f / aspect, 1f, 2f) * (40f - 3f * push);
            float hit = t - CaughtAt;
            KickLens(hit, .22f);
            if (look.Supported)
            {
                var rig = look.rig;
                rig.Set(LightPlan.Mood(rc.boss.id), at);
                rig.Lens = new Vec4f(.54f, .108f, .011f, .054f);
                rig.Beam.x *= .32f;
                rig.Point(0, V3.Of(.395f, -.105f, -.181f), V3.Of(.16f, .105f, .052f), .45f);
                rig.Fx.y = 1f - .68f * V3.Step(SpoolAt, SpoolAt + .12f, t);
            }
            RedKey(hit);
        }

        void ExposeGui(Event e)
        {
            if (e.type == EventType.Repaint) { DrawExhibit(); return; }
            if (e.type == EventType.KeyUp) keysDown.Remove(e.keyCode);
            if (e.type == EventType.KeyDown && keysDown.Add(e.keyCode))
            {
                if (e.keyCode == KeyCode.M) SetSound(SoundVolume, !SoundMuted);
                if (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Space || e.keyCode == KeyCode.Return ||
                    e.keyCode == KeyCode.KeypadEnter) skipExpose = true;
            }
            if (e.type == EventType.MouseDown && e.button == 0) skipExpose = true;
            if (e.isKey || e.isMouse) e.Use();
        }

        void DrawExhibit()
        {
            var g = hud.g;
            g.Clear();
            float scale = Mathf.Min(Screen.width / 1440f, Screen.height / 900f);
            float w = Screen.width / scale, h = Screen.height / scale;
            float x = w * .224f, y = h * .5f;
            float t = exposeTime;
            bool spool = t >= SpoolAt, hit = t >= CaughtAt && !spool;
            var ivory = Ink.Hex(0xffe8bf);
            var amber = Ink.Hex(0xe8ae52);
            var red = Ink.Hex(0xff5746);
            var black = Ink.Hex(0x10090c);
            g.Box(0f, 0f, w, h * .055f, black);
            g.Box(0f, h * .945f, w, h * .055f, black);
            // Rotate a single vertical gradient across the counter.
            g.Bend(1f, -90f, 0f, 0f);
            g.Box(-h, 0f, h, w * .56f, black.Fade(.94f), black.Fade(0f), 0f, 0f, default);
            g.Straight();
            if (hit)
            {
                float slam = view.reduceMotion ? 1f : 1f + .12f * (1f - V3.Step(CaughtAt, CaughtAt + .12f, t));
                g.Bend(slam, -6f, x, y);
                g.Box(x - 246f, y - 92f, 492f, 156f, Ink.Hex(0x310a0a, .96f), Ink.Hex(0x1a090b, .97f), 6f, 6f, red);
                g.Box(x - 234f, y - 80f, 468f, 132f, default, default, 2f, 1.5f, red);
                g.Text("EXPOSE", x, y - 14f, 96f, red, HudAlign.Center, HudFont.Black);
                g.Straight();
                g.Text("납을 들켰다.", x, y + 151f, 50f, ivory, HudAlign.Center, HudFont.Serif, 1.5f);
            }
            else
            {
                float k = spool ? V3.Step(SpoolAt, 2.60f, t) : 1f - t / CaughtAt;
                float seconds = (spool ? 3f : CaughtAt) * k;
                g.Text(spool ? "3초 전" : "도장까지", x, y - 119f, 52f, ivory, HudAlign.Center, HudFont.Serif, 2f);
                g.Text(seconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), x, y,
                    144f, spool ? ivory : amber, HudAlign.Center, HudFont.Black, 2f);
                g.Box(x - 184f, y + 110f, 368f, 6f, ivory.Fade(.24f));
                g.Box(x - 184f, y + 110f, 368f * k, 6f, amber);
            }
            painter.Draw(g, scale, Screen.width, Screen.height);
        }
    }
}
