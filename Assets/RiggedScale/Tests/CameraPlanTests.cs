using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>카메라의 길: 테이블을 뚫지 않고, 저울을 화면 안에 담는다.</summary>
    public class CameraPlanTests
    {
        const float ScreenW = 1920f, ScreenH = 1080f;

        /// <summary>점이 화면의 어디에 오는가 (가운데 0, 가장자리 ±1). 카메라 뒤의 점이면 z가 음수다.</summary>
        static Vec3f Project(CameraPose pose, float fovDeg, Vec3f p)
        {
            Vec3f fwd = V3.Norm(V3.Sub(pose.target, pose.pos)), right = V3.Norm(V3.Cross(V3.Up, fwd)), up = V3.Cross(fwd, right), d = V3.Sub(p, pose.pos);
            float depth = V3.Dot(d, fwd), tan = (float)Math.Tan(fovDeg * 0.5f * V3.Deg);
            return V3.Of(V3.Dot(d, right) / (depth * tan * ScreenW / ScreenH), V3.Dot(d, up) / (depth * tan), depth);
        }

        static void InFrame(CameraPose pose, float fovDeg, Vec3f p, string what)
        {
            Vec3f at = Project(pose, fovDeg, p);
            Assert.Greater(at.z, 0.1f, what + ": 카메라 뒤에 있다");
            Assert.Less(Math.Abs(at.x), 1f, what + ": 화면 옆으로 나갔다");
            Assert.Less(Math.Abs(at.y), 1f, what + ": 화면 위아래로 나갔다");
        }

        static float Fov(float level) { return CountdownFx.FovDeg(HudLayout.FovDeg(ScreenW, ScreenH), level); }

        /// <summary>빔이 deg만큼 기울었을 때 두 접시의 테가 모두 화면 안에 있다.</summary>
        static void PansInFrame(CameraPose pose, float level, float deg, string what)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 24; i++)
                {
                    float a = i / 24f * V3.Tau;
                    Vec3f rim = StagePose.Pan(side, deg).Point(V3.Of(side * ScaleGeometry.PanCenterX + V3.Cos(a) * StageGeometry.PanRimR,
                        -ScaleGeometry.PanDrop + StageGeometry.PanRimH, V3.Sin(a) * StageGeometry.PanRimR));
                    InFrame(pose, Fov(level), rim, what + " " + deg + "° 접시 " + side);
                }
        }

        [Test]
        public void Projection_AgreesWithTheHudLayout()
        {
            // 화면 계산의 기준점: 배치 화면의 가장 바깥 점 (HudLayout.StageRatio)
            var edge = V3.Of(ScaleGeometry.PanCenterX + StageGeometry.PanRimR, -ScaleGeometry.PanDrop - StageGeometry.PanSink, -0.06f);
            float px = Project(CameraPlan.Place, 40f, edge).x * ScreenW * 0.5f;
            Assert.AreEqual(HudLayout.StageEdgePx(ScreenH, 40f), px, 0.5f);
        }

        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        [TestCase(844, 390)]
        [TestCase(667, 375)]
        [TestCase(800, 450)]
        [TestCase(900, 900)]
        public void EditingKeepsEachRowClearOfTheGridShelfAndTopButtons(float w, float h)
        {
            CameraPose edit = CameraPlan.EditPan(w, h);
            float fov = CameraPlan.EditFov(w, h), scale = HudLayout.Scale(w, h);
            Vec3f center = StagePlan.PanFloor(1, 0f);
            float c = ScaleGeometry.CellSize;
            Vec3f front = center, back = center;
            front.z -= c;
            back.z += c;
            float wide = HudLayout.FovDeg(w, h);
            float oldDepth = CameraPlan.Place.Screen(front, wide, w, h).y - CameraPlan.Place.Screen(back, wide, w, h).y;
            float depth = edit.Screen(front, fov, w, h).y - edit.Screen(back, fov, w, h).y;
            Assert.Greater(depth, oldDepth * 2f);
            Assert.Greater(depth / scale, 180f);
            for (int layer = 0; layer <= 2; layer++)
            for (int col = -1; col <= 1; col++)
            for (int row = -1; row <= 1; row++)
            {
                var p = V3.Add(center, V3.Of(col * c, layer * ScaleGeometry.LayerHeight, row * c));
                Vec2f point = edit.Screen(p, fov, w, h);
                Assert.That(point.x / scale, Is.InRange(404f + 45f, w / scale - 45f));
                Assert.That(point.y / scale, Is.InRange(108f + 36f, h / scale - 235f));
            }
        }

        [Test]
        public void EditingCanSeeTheRearCellOverTheHighestFoldOfTheCloth()
        {
            var edit = CameraPlan.EditPan(1024, 768);
            Vec3f floor = StagePlan.PanFloor(1, 0f);
            float c = ScaleGeometry.CellSize;
            // Press the visible face of the gold, not the hidden floor beneath it.
            float top = ItemModels.ItemHeight;
            float edgeHeight = top + (edit.pos.y - floor.y - top) * (c * .5f) / (c - edit.pos.z);
            float peak = 0f;
            foreach (Vec3f p in ItemModels.Build(PrototypeContent.Cloth).pos)
                peak = Math.Max(peak, StagePose.CoverRest + p.y);
            Assert.Greater(edgeHeight, peak + .002f, "앞쪽 천이 뒷줄을 가로챘다");
        }

        [TestCase(1024, 768)]
        [TestCase(1280, 720)]
        [TestCase(844, 390)]
        public void ChainLinksLeaveTheCenterOfEachRearBarOpen(float w, float h)
        {
            var edit = CameraPlan.EditPan(w, h);
            var chain = BalanceParts.Chains();
            float fov = CameraPlan.EditFov(w, h);
            Vec3f floor = StagePlan.PanFloor(1, 0f);
            for (int col = -1; col <= 1; col++)
            {
                Vec2f center = edit.Screen(V3.Add(floor, V3.Of(col * ScaleGeometry.CellSize, ItemModels.ItemHeight, ScaleGeometry.CellSize)), fov, w, h);
                float nearest = float.MaxValue;
                foreach (Vec3f vertex in chain.pos)
                {
                    Vec2f p = edit.Screen(V3.Add(floor, vertex), fov, w, h);
                    float dx = p.x - center.x, dy = p.y - center.y;
                    nearest = Math.Min(nearest, dx * dx + dy * dy);
                }
                Assert.Greater(Math.Sqrt(nearest) / HudLayout.Scale(w, h), 16.0, "가려진 뒷줄 열 " + col);
            }
        }

        [Test]
        public void Place_ShowsBothPansAndTheDial()
        {
            for (float deg = -15f; deg <= 15f; deg += 5f) PansInFrame(CameraPlan.Place, 0f, deg, "배치");
            InFrame(CameraPlan.Place, Fov(0f), ScaleDial.Point(0f, ScaleDial.OuterRadius), "배치의 눈금판");
        }

        [Test]
        public void Tense_KeepsThePansAndTheDialInFrame_ThroughTheNarrowing()
        {
            // 3초 동안 다가서면서 시야각이 4° 좁아진다. 가는 길에서도 잘리면 안 된다
            for (float level = 0f; level <= 1.001f; level += 0.1f)
            {
                CameraPose pose = CameraPose.Mix(CameraPlan.Place, CameraPlan.Tense, level);
                for (float deg = -10f; deg <= 10f; deg += 5f) PansInFrame(pose, level, deg, "긴장 " + level.ToString("0.0"));
                InFrame(pose, Fov(level), ScaleDial.Point(0f, ScaleDial.OuterRadius), "긴장 " + level.ToString("0.0") + "의 눈금판");
            }
        }

        [Test]
        public void Tense_KeepsTheStampSpotInFrame()
        {
            for (float level = 0f; level <= 1.001f; level += 0.1f)
                InFrame(CameraPose.Mix(CameraPlan.Place, CameraPlan.Tense, level), Fov(level),
                    V3.Of(BossChoreography.StampSpot.x, StageGeometry.TableY, BossChoreography.StampSpot.z), "긴장 " + level.ToString("0.0") + "의 도장 자리");
        }

        [Test]
        public void Shop_KeepsTheWholeScale_AndMovesItAside()
        {
            PansInFrame(CameraPlan.Shop, 0f, 0f, "정비");
            PansInFrame(CameraPlan.Shop, 0f, Cascade.HeavyDeg, "금화가 쌓인 정비");
            Assert.Less(Project(CameraPlan.Shop, Fov(0f), V3.Zero).x, -0.2f, "저울은 화면 왼쪽으로 비켜 있다");
        }

        [Test]
        public void Gold_LooksIntoThePlayersPan_RightOfTheResultText()
        {
            Vec3f pan = StagePlan.PanFloor(1, Cascade.HeavyDeg);
            InFrame(CameraPlan.Gold, Fov(0f), pan, "금화");
            Assert.Greater(Project(CameraPlan.Gold, Fov(0f), pan).x, 0f, "화면 왼쪽은 결과 글씨의 자리다");
            Assert.Less(V3.Dist(CameraPlan.Gold.pos, pan), V3.Dist(CameraPlan.Place.pos, pan) * 0.75f, "접시로 다가간다");
        }

        [Test]
        public void Camera_StaysAboveTheTable_AndInFrontOfTheBoss()
        {
            for (int r = 0; r < StageFilms.All.Count; r++)
                foreach (StageFrame f in StageFilms.All[r].frames)
                {
                    string where = StageFilms.Name(r) + ", " + f.Where;
                    foreach (CameraPose pose in new[] { f.want, f.camera })
                    {
                        Assert.Greater(pose.pos.y, StageGeometry.TableY + 0.10f, where + ": 테이블 아래로 내려간다");
                        Assert.Less(pose.pos.z, -0.45f, where + ": 저울이나 보스 쪽으로 넘어간다");
                        Assert.Greater(V3.Norm(V3.Sub(pose.target, pose.pos)).z, 0.7f, where + ": 보스 쪽을 본다");
                    }
                }
        }

        [Test]
        public void Camera_Arrives_BeforeThePlayerNeedsIt()
        {
            for (int r = 0; r < StageFilms.All.Count; r++)
                foreach (StageFrame f in StageFilms.All[r].frames)
                {
                    float off = V3.Dist(f.camera.pos, f.want.pos);
                    if (f.state == DealState.Placement && f.stateTime > 0.6f) Assert.Less(off, 0.02f, StageFilms.Name(r) + ", " + f.Where + ": 배치인데 아직 움직인다");
                    if (f.Is(DealState.Countdown, CountdownPhase.Running) && f.stepsLeft < 20) Assert.Less(off, 0.03f, StageFilms.Name(r) + ", " + f.Where + ": 도장을 찍는데 뒤처져 있다");
                }
        }

        [Test]
        public void Follow_GivesTheSamePath_AtAnyFrameRate()
        {
            foreach (DealState state in Enum.GetValues(typeof(DealState)))
            {
                float slow = 1f - CameraPlan.Follow(state, 1f / 30f), fast = 1f - CameraPlan.Follow(state, 1f / 60f);
                Assert.AreEqual(slow, fast * fast, 1e-5f, state + ": 30 fps와 60 fps의 길이 다르다");
                Assert.AreEqual(0f, CameraPlan.Follow(state, 0f), 1e-6f);
                Assert.LessOrEqual(CameraPlan.Follow(state, 5f), 1f);
            }
        }

        [Test]
        public void Focus_StaysOnTheScale_AndMovesToTheGold()
        {
            foreach (CameraPose pose in new[] { CameraPlan.Place, CameraPlan.Tense, CameraPlan.Shop, CameraPlan.Wide })
                Assert.AreEqual(V3.Dist(pose.pos, V3.Of(0f, -0.08f, 0f)), CameraPlan.LensAt(pose, 0f).x, 1e-4f);
            Assert.AreEqual(V3.Dist(CameraPlan.Gold.pos, StagePlan.PanFloor(1, 0f)), CameraPlan.LensAt(CameraPlan.Gold, 1f).x, 1e-4f);
            StageFilms.NoJumps("초점", f => V3.Of(f.rig.Lens.x, 0f, 0f), 0.03f, (a, b) => true);
        }
    }
}
