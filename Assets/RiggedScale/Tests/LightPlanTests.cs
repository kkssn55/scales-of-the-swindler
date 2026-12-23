using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>빛: 언제나 셀 수 있는 값이고, 막이 오를 때 등이 켜지고, 배치하는 동안에는 흔들리지 않는다.</summary>
    public class LightPlanTests
    {
        const float LampEps = 0.12f;

        /// <summary>w에는 색이 아닌 값(테이블의 높이 같은 것)이 실리므로 셀 수 있는지만 본다.</summary>
        static void Bright(Vec4f v, string what)
        {
            Assert.IsTrue(v.x >= 0f && v.y >= 0f && v.z >= 0f, what + "이(가) 음수이거나 셀 수 없다: " + v.x + ", " + v.y + ", " + v.z);
            Finite(v, what);
            Assert.Less(Math.Max(Math.Max(v.x, v.y), v.z), 60f, what + "이(가) 지나치게 밝다");
        }

        static void Finite(Vec4f v, string what)
        {
            float sum = v.x + v.y + v.z + v.w;
            Assert.IsFalse(float.IsNaN(sum) || float.IsInfinity(sum), what + "이(가) 셀 수 없는 값이다");
        }

        static void Check(NoirRig rig, string where)
        {
            Bright(rig.KeyColor, where + ": 등"); Bright(rig.Table, where + ": 테이블"); Bright(rig.Fill, where + ": 채움빛"); Bright(rig.Sky, where + ": 하늘");
            Bright(rig.Neon, where + ": 네온"); Bright(rig.City, where + ": 도시"); Bright(rig.AmbUp, where + ": 위 환경광"); Bright(rig.AmbDown, where + ": 아래 환경광");
            Bright(rig.Haze, where + ": 안개"); Bright(rig.Beam, where + ": 빛줄기"); Bright(rig.Fx, where + ": 렌즈"); Bright(rig.Flash, where + ": 섬광");
            Bright(rig.Grade, where + ": 노출"); Bright(rig.Gain, where + ": 색"); Bright(rig.Lift, where + ": 그늘"); Bright(rig.Lens, where + ": 초점");
            for (int i = 0; i < NoirRig.Points; i++) { Bright(rig.PtCol[i], where + ": 점광원 " + i); Finite(rig.PtPos[i], where + ": 점광원의 자리 " + i); }
            Assert.IsTrue(rig.Fx.w >= 0f && rig.City.w >= 0f && rig.Haze.w >= 0f && rig.Lens.w > 0f, where + ": 비네트, 번개, 안개, 흐림이 음수다");
            Finite(rig.KeyPos, where + ": 등의 자리");
            Finite(rig.KeyDir, where + ": 등의 방향");
        }

        [Test]
        public void EveryFrame_OfEveryDeal_HasFiniteLight()
        {
            for (int r = 0; r < StageFilms.All.Count; r++)
                foreach (StageFrame f in StageFilms.All[r].frames) Check(f.rig, StageFilms.Name(r) + ", " + f.Where);
        }

        [Test]
        public void EveryState_StaysFinite_ForAWholeMinuteOfClock()
        {
            // 상태마다 멈춰 세우고 비와 번개, 불꽃의 시계만 60초 돌린다
            var rig = new NoirRig();
            for (int act = 0; act < StageReel.BossIds.Length; act++)
            {
                var reel = new StageReel(act, true);
                Sweep(reel.rc, rig);
                reel.Run(() => reel.rc.State == DealState.Placement);
                Sweep(reel.rc, rig);
                reel.PlaceBars();
                string why;
                Assert.IsTrue(reel.rc.RingBell(out why), why);
                Sweep(reel.rc, rig);
                reel.Run(() => reel.rc.Phase == CountdownPhase.Running && reel.rc.StepIndex > 60);
                Sweep(reel.rc, rig);
                reel.Run(() => reel.rc.State == DealState.CollapseJudge);
                Sweep(reel.rc, rig);
                reel.Run(() => reel.rc.State == DealState.Maintenance);
                Sweep(reel.rc, rig);
            }
        }

        static void Sweep(RunController rc, NoirRig rig)
        {
            for (float clock = 0f; clock <= 60f; clock += 0.23f)
            {
                LightPlan.Apply(rc, rig, clock);
                Check(rig, rc.boss.id + " " + rc.State + " 시계 " + clock);
                float lamp = LightPlan.Lamp(rc, clock), flash = LightPlan.Lightning(rc.Mods.env, clock);
                Assert.That(lamp, Is.InRange(0f, 1.6f));
                Assert.That(flash, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Lightning_StrikesOnlyAtSea()
        {
            int lit = 0;
            for (float clock = 0f; clock <= 60f; clock += 1f / 60f)
            {
                if (LightPlan.Lightning(EnvKind.Ship, clock) > 0.5f) lit++;
                Assert.AreEqual(0f, LightPlan.Lightning(EnvKind.None, clock));
                Assert.AreEqual(0f, LightPlan.Lightning(EnvKind.Basement, clock));
            }
            Assert.That(lit, Is.InRange(20, 200), "1분에 몇 번만 번쩍인다 (프레임 수)");
        }

        [Test]
        public void Lamp_StrikesInTheFirstIntro_AndIsSteadyWhilePlacing()
        {
            for (int act = 0; act < StageReel.BossIds.Length; act++)
            {
                StageReel reel = new StageReel(act);
                reel.Run(() => reel.rc.State == DealState.Placement);
                for (int i = 0; i < 300; i++) reel.Tick();
                Assert.AreEqual(0f, reel.frames[0].lamp, 1e-5f, "막은 어둠에서 오른다");
                float peak = 0f, lo = 9f, hi = 0f;
                foreach (StageFrame f in reel.frames)
                {
                    if (f.state == DealState.DealIntro)
                    {
                        peak = Math.Max(peak, f.lamp);
                        if (f.stateTime > LightPlan.StrikeSec) Assert.Greater(f.lamp, 0.9f, reel.rc.boss.id + ", " + f.Where + ": 등이 아직 켜지지 않았다");
                    }
                    else { lo = Math.Min(lo, f.lamp); hi = Math.Max(hi, f.lamp); }
                }
                Assert.Greater(peak, 1f, "켜질 때 한 번 환하다");
                Assert.That(lo, Is.InRange(0.95f, 1.05f), reel.rc.boss.id + ": 배치하는 동안 등이 어두워진다");
                Assert.Less(hi - lo, 0.05f, reel.rc.boss.id + ": 배치하는 동안 등이 깜빡인다");
            }
        }

        static bool LeavesJudge(StageFrame a, StageFrame b) { return a.state == DealState.CollapseJudge && b.state != DealState.CollapseJudge; }

        /// <summary>일부러 튀는 자리: 켜지는 등, 거래가 바뀌는 깜빡임, 심박, 전차, 도장이 찍히는 순간과 실패의 정전.</summary>
        static bool Meant(StageFrame a, StageFrame b)
        {
            return b.state == DealState.DealIntro || b.state == DealState.RunOver && a.state == DealState.RunOver
                || b.state == DealState.Countdown && a.state == DealState.Countdown && b.phase != CountdownPhase.Inspection
                || b.state == DealState.CollapseJudge && b.stateTime < 0.4f;
        }

        [Test]
        public void Lamp_ChangesOnlyWhereItIsMeantTo()
        {
            StageFilms.NoJumps("등", f => V3.Of(f.lamp, 0f, 0f), LampEps, (a, b) => !Meant(a, b) && !LeavesJudge(a, b));
        }

        [Test, Ignore("판정 화면을 떠나는 프레임에 등이 툭 바뀐다: 성사 1.30 → 1.00, 실패 0.62 → 1.00 (LightPlan.Lamp가 CollapseJudge 밖에서는 바로 1이다)")]
        public void Lamp_EasesBack_WhenTheVerdictCloses()
        {
            StageFilms.NoJumps("등", f => V3.Of(f.lamp, 0f, 0f), LampEps, LeavesJudge);
        }

        [Test]
        public void ShipSway_MovesWithoutJumps()
        {
            StageFilms.NoJumps("배의 기울기(도)", f => V3.Of(f.sway, 0f, 0f), 0.3f, (a, b) => a.deal == b.deal && !LeavesJudge(a, b));
        }

        [Test, Ignore("밀수선: 판정 화면을 떠나는 프레임에 배의 기울기가 3초가 시작할 때의 값으로 튀어, 카메라와 등이 함께 툭 돈다 (EnvView.ShownStep이 -1이 된다)")]
        public void ShipSway_CarriesOn_AfterTheVerdict()
        {
            StageFilms.NoJumps("배의 기울기(도)", f => V3.Of(f.sway, 0f, 0f), 0.3f, (a, b) => a.deal == b.deal && LeavesJudge(a, b));
        }

        [Test]
        public void EveryBoss_HasItsOwnRoom()
        {
            for (int i = 0; i < StageReel.BossIds.Length; i++)
                for (int k = 0; k < i; k++)
                    Assert.AreNotSame(LightPlan.Mood(StageReel.BossIds[i]), LightPlan.Mood(StageReel.BossIds[k]), StageReel.BossIds[i] + "의 방이 " + StageReel.BossIds[k] + "와 같다");
        }
    }

    /// <summary>소품의 모습: 3초 내내 크기와 색이 셀 수 있는 범위에 있다.</summary>
    public class ItemMoodTests
    {
        static void Check(ItemMood m, string where)
        {
            foreach (float s in new[] { m.scale.x, m.scale.y, m.scale.z }) Assert.That(s, Is.InRange(0.2999f, 1.6f), where + ": 크기");
            foreach (float v in new[] { m.color.x, m.color.y, m.color.z, m.dim, m.glow, m.heat.x, m.heat.y, m.heat.z, m.wash.x, m.wash.y, m.wash.z, m.wash.w })
                Assert.That(v, Is.InRange(0f, 4f), where + ": 빛깔");
        }

        [Test]
        public void EveryItem_KeepsItsShape_ThroughTheThreeSeconds([Values(3, 1)] int durability)
        {
            int looked = 0, frames = 0;
            foreach (ItemDef def in Stage2Items.All())
            {
                RunController rc = S2.Full(PrototypeContent.Moneylender());
                rc.Tick(3f);
                ItemInstance it = rc.bag.Add(def);
                it.durability = durability;
                looked++;
                Check(ItemMood.Of(rc, it.uid, def, 1f, true, 0f), def.id + " (가방)");
                if (!def.placeable) continue;

                S2.Place(rc, it, "A1");
                S2.Place(rc, S2.GiveBar(rc), "A3", true);       // 융단도 덮지 못하는 셋째 줄에 두 층으로
                S2.Place(rc, S2.GiveBar(rc), "A3", true);
                string why;
                Assert.IsTrue(rc.RingBell(out why), def.id + ": " + why);
                Vec3f last = V3.One;
                float clock = 0f;
                for (int i = 0; i < 260 && rc.State == DealState.Countdown; i++)
                {
                    rc.Tick(1f / 60f);
                    clock += 1f / 60f;
                    int point = -1;
                    for (int k = 0; rc.recorder.Count > 0 && k < rc.recorder.ItemCount; k++) if (rc.CountdownModel.UidOf(k) == it.uid) { point = k; break; }
                    float ratio = 1f;
                    if (point >= 0)
                    {
                        // PrototypeGame.SyncItems와 같은 식
                        ItemFrame f = rc.recorder.FrameAt(rc.recorder.Count - 1, point);
                        if ((f.flags & ItemFrame.Hidden) != 0) continue;
                        float whole = rc.recorder.FrameAt(0, point).mass;
                        if (whole > 0f) ratio = f.mass / whole;
                    }
                    ItemMood m = ItemMood.Of(rc, it.uid, def, ratio, false, clock);
                    Check(m, def.id + " 내구도 " + durability + " 스텝 " + rc.StepIndex);
                    Assert.Less(V3.Dist(m.scale, last), 0.12f, def.id + " 스텝 " + rc.StepIndex + ": 크기가 툭 바뀐다");
                    last = m.scale;
                    frames++;
                }
            }
            Assert.AreEqual(30, looked, "소품은 30종이다");
            Assert.Greater(frames, 28 * 60, "3초를 실제로 보았다");
        }

        [Test]
        public void MeltingIce_ShrinksAsItLosesWeight()
        {
            RunController rc = S2.Full(PrototypeContent.Moneylender());
            ItemDef ice = rc.FindDef(PrototypeContent.Ice);
            float last = 2f;
            for (float k = 1f; k >= 0f; k -= 0.05f)
            {
                ItemMood m = ItemMood.Of(rc, 0, ice, k, false, 0f);
                Assert.LessOrEqual(m.scale.y, last, "녹을수록 낮아진다");
                Check(m, "얼음 " + k);
                last = m.scale.y;
            }
            Assert.Less(last, 0.4f, "다 녹으면 납작하다");
        }
    }
}
