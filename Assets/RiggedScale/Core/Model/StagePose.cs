using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 계산의 자리를 화면의 자리로 옮긴다. 계산에 쓰는 저울은 접시가 피벗 0.10 m 아래에 빔과 한 몸으로 붙어 있고(접시 좌표),
    /// 화면의 저울은 접시가 사슬에 매달려 더 낮은 테이블 위에 떠 있다(무대 좌표). 판정에는 영향이 없다.
    /// 유니티와 미리보기(tools/NoirPreview)가 이 식을 같이 쓴다.
    /// </summary>
    public static class StagePose
    {
        /// <summary>계산 좌표의 높이를 무대의 높이로. 테이블은 테이블에, 접시 높이부터 위는 접시가 내려간 만큼 내린다.</summary>
        public static float StageY(float y)
        {
            float k = V3.Clamp01((y - BossChoreography.TableTopY) / (-ScaleGeometry.PanDrop - BossChoreography.TableTopY));
            return y + V3.Mix(StageGeometry.TableY - BossChoreography.TableTopY, -StageGeometry.PanSink, k);
        }

        /// <summary>접시에 딸린 것의 높이: 접시 좌표로 적으면 무대에서 StageY(y)에 온다 (빔이 수평일 때).</summary>
        public static float PanLocalY(float y) { return StageY(y) + StageGeometry.PanSink; }

        /// <summary>
        /// 접시 좌표 → 무대. 접시 바닥의 가운데(±0.30, −0.10, 0)가 사슬에 매달린 접시의 바닥으로 간다.
        /// swingDeg는 고리를 축으로 더 흔들린 각도 (소품을 놓을 때의 출렁임).
        /// </summary>
        public static Xform Pan(int side, float thetaDeg, float swingDeg = 0f)
        {
            float tilt = StageGeometry.PanTiltDeg(thetaDeg) + swingDeg;
            return Xform.Move(StageGeometry.PanFloor(side, thetaDeg, tilt)) * Xform.RotZ(tilt)
                * Xform.Move(-side * ScaleGeometry.PanCenterX, ScaleGeometry.PanDrop, 0f);
        }

        /// <summary>예측 빔의 접시: 가만히 매달린 자세라 기울지 않는다 (평형을 보여 주는 것이라 휘둘리지 않는다).</summary>
        public static Xform PreviewPan(int side, float thetaDeg) { return Xform.Move(StageGeometry.PanFloor(side, thetaDeg, 0f)); }

        // ───── 소품 ─────

        public const float CoverRest = 0.047f;          // 한 층짜리 소품을 덮은 천의 높이 (접시 바닥에서)

        /// <summary>접시 좌표에서 소품의 가운데 자리와 크기, 도는 각도 (명세 3.4).</summary>
        public static void Item(ItemDef def, Cell3 cell, bool rotated, out Vec3f pos, out Vec3f size, out float yawDeg)
        {
            const float c = ScaleGeometry.CellSize;
            yawDeg = 0f;
            size = ItemModels.BoxOf(def);
            if (def.IsCover)
            {
                pos = V3.Of(ScaleGeometry.PanCenterX + (cell.x - 1 + (def.coverSize.x - 1) * 0.5f) * c,
                    -ScaleGeometry.PanDrop + CoverRest, (cell.y - 1 + (def.coverSize.y - 1) * 0.5f) * c);
                return;
            }
            if (cell.z == PlacedItem.HangLayer)
            {
                // 밑걸이 추: 접시 밑 고리에 매달려 있다. 고른 열의 가운데
                pos = V3.Of(ScaleGeometry.PanCenterX + (cell.x - 1) * c, -ScaleGeometry.PanDrop - 0.045f, 0f);
                return;
            }
            int cols, rows;
            PanLayout.Footprint(def, rotated, out cols, out rows);
            Vec3f center = ScaleGeometry.PanLocalCenter(cell, cols, rows);
            // 점유 칸은 배치 중심만 정한다. 메시의 크기는 회전 전 치수로 유지한다. 대형 틀은 두 층 높이다
            pos = V3.Of(ScaleGeometry.PanCenterX + center.x, -ScaleGeometry.PanDrop + center.y + (def.tall ? ScaleGeometry.LayerHeight * 0.5f : 0f), center.z);
            if (rotated) yawDeg = 90f;
        }

        /// <summary>
        /// 덮개가 떠 있는 높이 (접시 바닥에서): 밑에 있는 가장 높은 것 위에 얹힌다. 밑이 비었으면 한 층 높이 그대로다.
        /// 천의 모델은 이 높이에 맞춰 아래로 늘어나므로 자락이 접시에 닿는다.
        /// </summary>
        public static float CoverHeight(PanLayout layout, PlacedItem cover)
        {
            ItemDef def = layout.DefOf(cover.uid);
            float top = CoverRest;
            if (def == null) return top;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                ItemDef d = layout.DefOf(p.uid);
                if (d == null || d.IsCover || p.cell.z < 0 || p.onBossPan != cover.onBossPan) continue;
                int cols, rows;
                PanLayout.Footprint(d, p.rotated, out cols, out rows);
                if (p.cell.x + cols <= cover.cell.x || p.cell.x >= cover.cell.x + def.coverSize.x) continue;
                if (p.cell.y + rows <= cover.cell.y || p.cell.y >= cover.cell.y + def.coverSize.y) continue;
                top = Math.Max(top, (p.cell.z + (d.tall ? 2 : 1)) * ScaleGeometry.LayerHeight + 0.007f);
            }
            return top;
        }

        /// <summary>살아 있는 것이 바라보는 쪽 (도). 걸어갈 방향으로 비스듬히 서서 얼굴은 플레이어에게 보인다. 게는 옆으로 걸으니 앞을 본다.</summary>
        public static float FacingDeg(ItemDef def, int walkDir)
        {
            bool walks = def.walkIntervalSec > 0f || def.kind == ItemKind.Toad || def.kind == ItemKind.Snail;
            if (!walks || def.kind == ItemKind.Crab) return 0f;
            return walkDir < 0 ? 58f : -58f;
        }

        // ───── 보스 ─────

        const float PutAwaySec = 2.05f;         // 되감을 수 있는 2초가 지나면 보스가 몸을 세우고 계약서를 거둔다

        /// <summary>보스의 몸이 앞으로 숙인 정도 (0~1): 살피고, 찍고, 가져갈 때 불빛 쪽으로 다가온다. 구간이 바뀌어도 있던 자세에서 이어진다.</summary>
        public static float Lean(RunController rc)
        {
            float t = rc.StateTime, verdict = DealClock.Verdict(rc);
            if (verdict >= 0f) return VerdictLean(rc, verdict, rc.Result.outcome, rc.Result.countdownRan ? rc.Result.stepsRun : 0);
            switch (rc.State)
            {
                case DealState.DealIntro: return 0.55f * V3.Step(0f, 0.35f, t) * (1f - V3.Step(rc.DealIntroSec * 0.8f, rc.DealIntroSec, t));
                case DealState.Countdown:
                    if (rc.Phase == CountdownPhase.Inspection) return InspectLean * V3.Step(0f, 0.3f, t);
                    if (rc.Phase == CountdownPhase.Running) return RunLean(rc, rc.StepIndex);
                    int steps = rc.recorder.Count;
                    if (steps == 0) return 0f;
                    float from = DealClock.RewindsVerdict(rc) ? VerdictLean(rc, rc.SinceVerdict, DealOutcome.Unlevel, steps) : RunLean(rc, steps);
                    return from * (1f - V3.Step(0f, DealClock.RewindReturnSec(rc), t));
                default: return 0f;
            }
        }

        const float InspectLean = 0.8f;

        /// <summary>3초의 몸: 살피던 자세를 조금 풀었다가, 도장 구간이 다가오면 바짝 숙인다.</summary>
        static float RunLean(RunController rc, int step)
        {
            float easy = V3.Mix(InspectLean, 0.45f, V3.Step(0f, 45f, step));
            return V3.Mix(easy, 1f, V3.Step(rc.StampStartStep - 90, rc.StampStartStep - 10, step));
        }

        static float VerdictLean(RunController rc, float t, DealOutcome outcome, int steps)
        {
            float from = steps > 0 ? RunLean(rc, steps) : outcome == DealOutcome.Voided ? InspectLean : 0f;
            if (outcome == DealOutcome.Success) return from * (1f - V3.Step(0.9f, 1.4f, t));
            float grim = steps > 0 || outcome == DealOutcome.Voided ? V3.Mix(from, 0.6f, V3.Step(0.3f, 0.9f, t)) : 0.3f * V3.Step(0f, 0.4f, t);
            return grim * (1f - V3.Step(PutAwaySec, PutAwaySec + 0.6f, t));
        }

        public static readonly Vec3f LeanBy = new Vec3f(0.03f, -0.035f, -0.24f);
        public const float LeanDeg = 9f;

        /// <summary>보스의 몸. breath는 숨 (−1~1).</summary>
        public static Xform Boss(float lean, float breath)
        {
            Vec3f at = V3.Mad(BossModels.At, LeanBy, lean);
            at.y += 0.0025f * breath;
            return Xform.Move(at) * Xform.RotX(-LeanDeg * lean);
        }

        /// <summary>어깨의 자리. side −1이 화면 왼쪽(보스의 오른팔).</summary>
        public static Vec3f Shoulder(Xform boss, int side) { return boss.Point(V3.Of(side * 0.17f, 0.25f, -0.06f)); }

        public const float WristBack = 0.20f, WristUp = 0.045f;     // 손의 모델에서 소매가 끝나는 자리 (HandModels)

        /// <summary>손: 원점이 손바닥 밑이고 손끝이 −z다. 소매가 어깨를 향하게 돌린다.</summary>
        public static Xform Hand(Vec3f at, Vec3f shoulder)
        {
            float yaw = (float)Math.Atan2(shoulder.x - at.x, Math.Max(0.05f, shoulder.z - at.z)) / V3.Deg;
            return Xform.Move(at) * Xform.RotY(V3.Clamp(yaw * 0.85f, -50f, 50f));
        }

        /// <summary>손목에서 어깨까지 잇는 팔. z = 0이 손목, z = 1이 어깨다.</summary>
        public static Xform Arm(Xform hand, Vec3f shoulder)
        {
            Vec3f wrist = hand.Point(V3.Of(0f, WristUp, WristBack)), to = V3.Sub(shoulder, wrist);
            float length = Math.Max(0.05f, V3.Len(to));
            float yaw = (float)Math.Atan2(to.x, to.z) / V3.Deg, pitch = -(float)Math.Asin(V3.Clamp(to.y / length, -1f, 1f)) / V3.Deg;
            return Xform.Move(wrist) * Xform.RotY(yaw) * Xform.RotX(pitch) * Xform.Scale(1f, 1f, length);
        }

        /// <summary>안무의 손 자리(HandPose.pos)를 무대의 손 자리로. 쉬는 손의 바닥이 테이블에 닿는다.</summary>
        public static Vec3f HandAt(Vec3f pos) { return V3.Of(pos.x, StageY(pos.y - 0.015f), pos.z); }

        /// <summary>도장의 찍는 면 (안무에서는 손 아래 18 mm). 쥔 손의 원점도 같은 자리다: 손잡이가 주먹을 지난다.</summary>
        public static Vec3f StampAt(Vec3f pos) { return V3.Of(pos.x, StageY(pos.y - 0.018f) + PaperThick, pos.z); }

        public const float PaperThick = 0.002f;
        /// <summary>펼쳐 둔 계약서. 도장 자리가 아래쪽 귀퉁이에 온다.</summary>
        public static readonly Vec3f ContractAt = new Vec3f(BossChoreography.StampSpot.x - 0.035f, StageGeometry.TableY, BossChoreography.StampSpot.z + 0.028f);
        public const float ContractYawDeg = 82f;
        /// <summary>종을 울리기 전에 계약서가 있는 자리: 보스의 접시 바깥쪽.</summary>
        static readonly Vec3f ContractWait = new Vec3f(-0.60f, StageGeometry.TableY, -0.06f);
        const float ContractWaitYawDeg = 28f, ContractSlideSec = 0.42f;

        /// <summary>
        /// 계약서가 도장 자리로 나온 정도 (0~1). 종이 울리면 미끄러져 나오고, 되감으면 물러난다.
        /// 성사한 계약서는 다음 거래까지 놓여 있고, 틀어진 것은 되감을 수 있는 동안이 지나면 보스가 거둔다.
        /// </summary>
        public static float ContractOut(RunController rc)
        {
            float verdict = DealClock.Verdict(rc);
            if (verdict >= 0f)
            {
                DealResult r = rc.Result;
                if (r.outcome == DealOutcome.Success) return 1f;
                if (r.countdownRan) return 1f - V3.Step(PutAwaySec, PutAwaySec + ContractSlideSec, verdict);
                return r.outcome == DealOutcome.Voided ? 1f - V3.Step(0.05f, 0.05f + ContractSlideSec, verdict) : 0f;
            }
            if (rc.State != DealState.Countdown) return 0f;
            if (rc.Phase == CountdownPhase.Inspection) return V3.Step(0.10f, 0.10f + ContractSlideSec, rc.StateTime);
            if (rc.Phase == CountdownPhase.Running) return 1f;
            return rc.recorder.Count == 0 ? 0f : 1f - V3.Step(0f, DealClock.RewindReturnSec(rc), rc.StateTime);
        }

        public static Xform Contract(float k)
        {
            return Xform.Move(V3.Lerp(ContractWait, ContractAt, k)) * Xform.RotY(V3.Mix(ContractWaitYawDeg, ContractYawDeg, k));
        }

        /// <summary>무게중심 자는 배치할 때만 나와 있다. 종이 울리면 계약서가 그 자리에 온다.</summary>
        public static bool RulerShown(RunController rc) { return rc.State == DealState.Placement || rc.State == DealState.DealIntro; }

        /// <summary>정품 추를 쥔 손: 추의 꼭지가 주먹 속에 온다. weight는 접시 좌표에서 추의 가운데, size는 한 변.</summary>
        public static Vec3f HandOnWeight(Vec3f weight, float size)
        {
            return V3.Of(weight.x, StageY(weight.y) + size * 0.5f - 0.030f, weight.z);
        }

        /// <summary>보스의 손 하나를 무대에 세운 것: 손과 팔의 자세, 손 모양, 도장을 쥐었는가와 그 자리.</summary>
        public struct HandView
        {
            public Xform hand, arm;
            public HandShape shape;
            public bool stamp, snatching;       // 도장을 쥐었다 / 천을 잡아채 가져간다
            public Vec3f at;
        }

        /// <summary>안무(BossChoreography)의 양손을 무대에 세운다. body는 지금 보스의 몸, back은 테이블 밖으로 물러난 거리 (진엔딩).</summary>
        public static void Hands(RunController rc, Xform body, float back, out HandView left, out HandView right)
        {
            HandPose l, r;
            BossChoreography.Hands(rc, out l, out r);
            left = View(rc, l, -1, body, back);
            right = View(rc, r, 1, body, back);
        }

        // ───── 청진기 (맹인 감정사) ─────

        static readonly Vec3f ProbeRest = new Vec3f(-0.255f, StageGeometry.TableY + 0.004f, 0.235f);
        /// <summary>쥔 손에서 본 청진판: 주먹이 관을 잡고 청진판은 그 아래에 있다.</summary>
        static readonly Vec3f ProbeGrip = new Vec3f(0f, -0.012f, 0.012f);

        /// <summary>청진기를 다루는 손. reach는 왼손이 쉬는 자리에서 청진기까지 간 정도, held는 청진기가 접시 위로 들려 온 정도, press는 누르는 정도 (모두 0~1).</summary>
        struct ProbeHand { public float reach, held, press; }

        /// <summary>검사: 손이 청진기를 집어(0.12초) 접시 위로 가져온다. 두드릴 때는 그 청진기로 두드리고, 천을 잡으러 가는 검사에서는 집지 않는다.</summary>
        static ProbeHand InspectProbe(RunController rc, float t)
        {
            return BossChoreography.Uncovers(rc) ? default(ProbeHand) : new ProbeHand { reach = V3.Step(0f, 0.12f, t), held = V3.Step(0.12f, 0.42f, t) };
        }

        /// <summary>3초: 들고 있다가 1.0~2.0초에 누른다. 천을 잡아챈 손은 돌아와서 집는다. 누르기 0.1초 전부터 내려오고 0.1초에 걸쳐 뗀다.</summary>
        static ProbeHand RunProbe(RunController rc, float run, int step)
        {
            var p = new ProbeHand { reach = 1f, held = 1f };
            if (rc.ClothStripped)
            {
                p.reach = V3.Step(BossFx.SnatchSec, BossFx.SnatchSec + 0.14f, run);
                p.held = V3.Step(BossFx.SnatchSec + 0.14f, BossFx.SnatchSec + 0.48f, run);
            }
            if (rc.Mods.ProbeActive(step)) p.press = 1f;
            for (int d = 1; d <= 10 && p.press == 0f; d++)
                if (rc.Mods.ProbeActive(step + d) || rc.Mods.ProbeActive(step - d)) p.press = 1f - V3.Step(0f, 11f, d);
            return p;
        }

        /// <summary>성사하지 못한 판정: 청진기를 도로 내려놓고 손을 거둔다.</summary>
        static ProbeHand VerdictProbe(RunController rc, float t, int steps)
        {
            if (steps == 0) return default(ProbeHand);
            ProbeHand p = RunProbe(rc, steps * ScaleGeometry.Dt, steps);
            p.held *= 1f - V3.Step(0.05f, 0.38f, t);
            p.reach *= 1f - V3.Step(0.38f, 0.52f, t);
            p.press *= 1f - V3.Step(0f, 0.12f, t);
            return p;
        }

        static ProbeHand ProbeNow(RunController rc)
        {
            float verdict = DealClock.Verdict(rc);
            if (verdict >= 0f) return VerdictProbe(rc, verdict, rc.Result.countdownRan ? rc.Result.stepsRun : 0);
            if (rc.State != DealState.Countdown) return default(ProbeHand);
            if (rc.Phase == CountdownPhase.Inspection) return InspectProbe(rc, rc.StateTime);
            if (rc.Phase == CountdownPhase.Running) return RunProbe(rc, rc.StateTime - rc.rules.inspectionSec, rc.StepIndex);
            int steps = rc.recorder.Count;
            if (steps == 0) return default(ProbeHand);
            ProbeHand p = DealClock.RewindsVerdict(rc) ? VerdictProbe(rc, rc.SinceVerdict, steps) : RunProbe(rc, steps * ScaleGeometry.Dt, steps);
            float t = rc.StateTime, back = DealClock.RewindReturnSec(rc);
            p.held *= 1f - V3.Step(0f, 0.72f * back, t);
            p.reach *= 1f - V3.Step(0.72f * back, back, t);
            p.press *= 1f - V3.Step(0f, 0.1f, t);
            return p;
        }

        static bool Won(RunController rc) { return DealClock.Verdict(rc) >= 0f && rc.Result.outcome == DealOutcome.Success; }
        const float ProbeDownSec = 0.28f;       // 성사: 금괴를 놓고 청진기를 내려놓는 시간

        /// <summary>
        /// 청진판의 자리 (무대 좌표). 배치할 때는 보스의 왼손 옆 테이블에 놓여 있고, 종이 울리면 보스가 집어 접시에 댄다.
        /// 판정이 누르는 1.0~2.0초(RoundMods.ProbeActive)에는 접시까지 내려와 있다. 성사하면 쥔 채로 금괴를 끌어오고 나서 내려놓는다. held는 손에 들린 정도.
        /// </summary>
        public static Vec3f Probe(RunController rc, float thetaDeg, out float held)
        {
            ProbeHand p = ProbeNow(rc);
            float t = DealClock.Verdict(rc);
            // 판정 뒤에는 넘어가는 접시를 따라가지 않는다: 손에 들려 있다
            Vec3f over = Pan(1, t >= 0f ? rc.Result.finalDeg : thetaDeg).Point(V3.Lerp(PropPose.Probe(false), PropPose.Probe(true), p.press));
            if (Won(rc))
            {
                HandPose l, r;
                BossChoreography.Hands(rc, out l, out r);
                Vec3f grab = V3.Sub(HandAt(BossChoreography.PlayerPanGrab), ProbeGrip), end = V3.Sub(HandAt(BossChoreography.TakeTarget), ProbeGrip);
                held = 1f - V3.Step(BossChoreography.TakeEndSec, BossChoreography.TakeEndSec + ProbeDownSec, t);
                if (t < BossChoreography.TakeStartSec) return V3.Lerp(over, grab, V3.Step(0.08f, BossChoreography.TakeStartSec, t));
                return t < BossChoreography.TakeEndSec ? V3.Sub(HandAt(l.pos), ProbeGrip) : V3.Lerp(ProbeRest, end, held);
            }
            held = p.held;
            Vec3f at = V3.Lerp(ProbeRest, over, held);
            at.y += 0.12f * 4f * held * (1f - held);
            if (rc.State == DealState.Countdown && rc.Phase == CountdownPhase.Inspection) at.y -= BossChoreography.KnockDrop(rc) * held;
            return at;
        }

        /// <summary>청진기를 쥐러 가거나 쥔 왼손의 자리.</summary>
        static void HoldProbe(RunController rc, ref HandView v)
        {
            float held, reach;
            if (Won(rc))
            {
                float t = DealClock.Verdict(rc), down = BossChoreography.TakeEndSec + ProbeDownSec;
                reach = 1f - V3.Step(down, down + 0.16f, t);
            }
            else reach = ProbeNow(rc).reach;
            if (reach <= 0f) return;
            // 검사에서는 접시로 곧장 가지 않고 청진기부터 집는다
            Vec3f from = DealClock.Verdict(rc) >= 0f ? v.at : HandAt(BossChoreography.LeftRest);
            v.at = V3.Lerp(from, V3.Add(Probe(rc, rc.CurrentThetaDeg, out held), ProbeGrip), reach);
            v.at.y = Math.Max(v.at.y, StageGeometry.TableY);
            if (reach > 0.8f) v.shape = HandShape.Grip;
        }

        static HandView View(RunController rc, HandPose p, int side, Xform body, float back)
        {
            var v = new HandView { stamp = p.holdingStamp, snatching = p.snatching, at = p.holdingStamp ? StampAt(p.pos) : HandAt(p.pos) };
            v.shape = p.snapping ? HandShape.Snap : p.holdingStamp || p.snatching || p.taking ? HandShape.Grip : HandShape.Rest;
            if (side < 0 && rc.Mods.probeMassKg > 0f && !p.snatching) HoldProbe(rc, ref v);
            if (side > 0 && rc.State == DealState.DealIntro) CarryWeights(rc, ref v);
            v.at.z += back;
            Reach(ref v, side, body);
            return v;
        }

        /// <summary>거래 소개: 오른손이 추의 꼭지를 쥐고 옮기고, 빈손으로 다음 추의 꼭지를 잡으러 온다.</summary>
        static void CarryWeights(RunController rc, ref HandView v)
        {
            int from, to;
            float k;
            if (!BossChoreography.IntroReach(rc, out from, out to, out k))
            {
                v.at = OnWeight(rc, to, BossChoreography.WeightPosition(rc, to));
                v.shape = HandShape.Grip;
                return;
            }
            Vec3f rest = HandAt(BossChoreography.RightRest);
            Vec3f a = from < 0 ? rest : OnWeight(rc, from, BossChoreography.WeightCell(rc.Round.weights[from]));
            Vec3f b = to < 0 ? rest : OnWeight(rc, to, BossChoreography.WeightTray);
            v.at = V3.Lerp(a, b, k);
            v.at.y += 0.12f * V3.Dist(a, b) * 4f * k * (1f - k);
        }

        static Vec3f OnWeight(RunController rc, int index, Vec3f at) { return HandOnWeight(at, BossChoreography.WeightSize(rc.Round.weights[index].massKg)); }

        internal static void Reach(ref HandView v, int side, Xform body)
        {
            Vec3f shoulder = Shoulder(body, side);
            v.hand = Hand(v.at, shoulder);
            v.arm = Arm(v.hand, shoulder);
        }

        // ───── 리플레이 ─────

        /// <summary>리플레이의 보스: 3초가 조여 올수록 몸을 숙이고, 오른손이 도장을 들고 와서 내려찍는다. 돈 구간에는 손을 거둔다.</summary>
        public static Xform ReplayBoss(ReplayClip c, float t, out HandView left, out HandView right)
        {
            Xform body = Boss(V3.Mix(0.15f, 0.9f, ReplayCut.Tension(c, t)), V3.Sin(t * 1.3f));
            left = new HandView { at = HandAt(BossChoreography.LeftRest) };
            right = new HandView { at = HandAt(BossChoreography.RightRest) };
            if (t >= ReplayCut.PlacementEnd && t < ReplayCut.CollapseEnd)
            {
                float fetch = V3.Step(0f, BossChoreography.StampFetchSec, t - ReplayCut.PlacementEnd);
                // 찍은 뒤에는 떼어서 돌아가고, 찍기 전에 무너진 거래에서는 그대로 거둔다
                float away = V3.Step(c.stamped ? ReplayCut.StampEnd + 0.3f : ReplayCut.CountdownEnd, ReplayCut.StampEnd + 0.9f, t);
                float y = c.stamped || t < ReplayCut.CountdownEnd ? ReplayCut.StampY(c, t) : BossChoreography.StampUpY;
                Vec3f at = StampAt(V3.Of(BossChoreography.StampSpot.x, y, BossChoreography.StampSpot.z));
                right.at = V3.Lerp(right.at, at, fetch * (1f - away));
                right.stamp = away < 1f;
                right.shape = right.stamp ? HandShape.Grip : HandShape.Rest;
            }
            Reach(ref left, -1, body);
            Reach(ref right, 1, body);
            return body;
        }

        /// <summary>리플레이에서 계약서가 도장 자리로 나온 정도.</summary>
        public static float ReplayContract(float t) { return V3.Step(ReplayCut.PlacementEnd - ContractSlideSec, ReplayCut.PlacementEnd, t); }

        /// <summary>가져간 금괴가 놓이는 자리 (보스 앞의 테이블). index번째는 옆으로 쌓는다.</summary>
        public static Vec3f TakenBar(int index)
        {
            return V3.Of(BossChoreography.TakeTarget.x + (index % 3 - 1) * 0.062f, StageGeometry.TableY + 0.019f + index / 3 * 0.038f, BossChoreography.TakeTarget.z);
        }

        // ───── 등 ─────

        public static readonly Vec3f LampPivot = new Vec3f(StagePlan.LampAt.x, StagePlan.LampAt.y + 0.90f, StagePlan.LampAt.z);

        /// <summary>천장에 매달린 등이 deg만큼 기운 자세 (밀수선). 등에 딸린 것은 이 자세를 따라 옮긴다.</summary>
        public static Xform LampSway(float deg) { return Xform.Move(LampPivot) * Xform.RotZ(deg) * Xform.Move(V3.Mul(LampPivot, -1f)); }
    }

    /// <summary>
    /// 플레이어가 끊은 순간의 이음매. 소개를 건너뛰거나 검사 도중에 되감으면 보스가 하던 일이 무엇이었는지 다음 상태가 모른다.
    /// 그때만 보이던 자리에서 0.22초에 걸쳐 새 자리로 옮긴다. 이어지는 장면에서는 아무 일도 하지 않으므로 자리는 여전히 StagePose가 정한다.
    /// 등이 꺼진 틈(소개의 첫 순간)에는 붙이지 않는다.
    /// </summary>
    public sealed class StageGlue
    {
        public const float Sec = 0.22f;
        const float HandLeast = 0.04f, LeanLeast = 0.08f, SlideLeast = 0.08f;

        Vec3f left, right, probe, leftOff, rightOff, probeOff;
        float lean, contract, leanOff, contractOff, age, seenAt;
        DealState state;
        CountdownPhase phase;
        bool seen, cut;

        public void Reset() { seen = false; }

        /// <summary>한 프레임의 시작. 이 뒤에 Lean, Hands, Contract, Probe를 한 번씩 부른다.</summary>
        public void Begin(RunController rc, float dt)
        {
            cut = seen && (rc.State != state || rc.Phase != phase || rc.StateTime < seenAt);
            if (!seen || rc.State == DealState.DealIntro && cut)
            {
                cut = false;
                age = Sec;
            }
            else age += dt;
            if (cut) age = 0f;
            seen = true;
            state = rc.State;
            phase = rc.Phase;
            seenAt = rc.StateTime;
        }

        float Left { get { return 1f - V3.Step(0f, Sec, age); } }

        float Join(float now, ref float shown, ref float off, float least)
        {
            if (cut) off = Math.Abs(shown - now) > least ? shown - now : 0f;
            return shown = age >= Sec ? now : now + off * Left;
        }

        Vec3f Join(Vec3f now, ref Vec3f shown, ref Vec3f off)
        {
            if (cut) off = V3.Dist(shown, now) > HandLeast ? V3.Sub(shown, now) : V3.Zero;
            return shown = age >= Sec ? now : V3.Mad(now, off, Left);
        }

        public float Lean(float now) { return Join(now, ref lean, ref leanOff, LeanLeast); }
        public float Contract(float now) { return Join(now, ref contract, ref contractOff, SlideLeast); }
        public Vec3f Probe(Vec3f now) { return Join(now, ref probe, ref probeOff); }

        public void Hands(Xform body, ref StagePose.HandView l, ref StagePose.HandView r)
        {
            l.at = Join(l.at, ref left, ref leftOff);
            r.at = Join(r.at, ref right, ref rightOff);
            StagePose.Reach(ref l, -1, body);
            StagePose.Reach(ref r, 1, body);
        }
    }

    public struct CameraPose
    {
        public Vec3f pos, target;
        public CameraPose(Vec3f pos, Vec3f target) { this.pos = pos; this.target = target; }
        public static CameraPose Mix(CameraPose a, CameraPose b, float k) { return new CameraPose(V3.Lerp(a.pos, b.pos, k), V3.Lerp(a.target, b.target, k)); }

        /// <summary>저울 좌표의 점이 w×h 화면의 어디에 보이는가 (왼쪽 위가 0,0). fovDeg는 세로 시야각.</summary>
        public Vec2f Screen(Vec3f p, float fovDeg, float w, float h)
        {
            Vec3f f = V3.Norm(V3.Sub(target, pos)), r = V3.Norm(V3.Cross(V3.Up, f)), u = V3.Cross(f, r), d = V3.Sub(p, pos);
            float k = h * 0.5f / ((float)Math.Tan(fovDeg * 0.5f * V3.Deg) * Math.Max(1e-4f, V3.Dot(d, f)));
            return new Vec2f(w * 0.5f + V3.Dot(d, r) * k, h * 0.5f - V3.Dot(d, u) * k);
        }
    }

    /// <summary>
    /// 카메라의 길. 시야각은 HudLayout과 CountdownFx가 정하고, 여기는 어디서 어디를 보는지만 정한다.
    /// 런 상태와 시각만 보는 순수 함수라서 되감기나 일시정지에서도 어긋나지 않는다.
    /// </summary>
    public static class CameraPlan
    {
        public static readonly CameraPose Place = new CameraPose(HudLayout.CameraPos, HudLayout.CameraTarget);

        // 오른쪽 접시를 높은 각도에서 본다. 사슬 사이로 세 줄과 2층 윗면까지 보이게 하고,
        // 좁은 화면에서는 왼쪽 3×3 단추판의 폭을 남긴다. 접시 자체의 자세는 바꾸지 않는다.
        public static CameraPose EditPan(float width, float height)
        {
            float designWidth = width / HudLayout.Scale(width, height);
            float inset = V3.Mix(0.026f, 0.051f, V3.Clamp01((1520f - designWidth) / 340f));
            float x = ScaleGeometry.PanCenterX - inset;
            return new CameraPose(new Vec3f(x, 0.210f, -0.311f),
                new Vec3f(x, -ScaleGeometry.PanDrop - StageGeometry.PanSink, -0.028f));
        }

        public static float EditFov(float width, float height)
        {
            float fit = height / (HudLayout.DesignHeight * HudLayout.Scale(width, height));
            return 2f * (float)Math.Atan(Math.Tan(HudLayout.BaseFovDeg * V3.Deg * 0.5f) * Math.Max(1f, fit)) / V3.Deg;
        }
        /// <summary>창과 네온까지 보이는 넓은 시선 (거래 소개의 첫 순간, 막의 끝).</summary>
        public static readonly CameraPose Wide = new CameraPose(new Vec3f(0f, 0.17f, -1.52f), new Vec3f(0f, 0.01f, 0f));
        /// <summary>쏟아지는 금화: 플레이어의 접시 가까이. 화면 왼쪽은 결과 글씨의 자리다.</summary>
        public static readonly CameraPose Gold = new CameraPose(new Vec3f(0.17f, 0.03f, -0.70f), new Vec3f(0.215f, -0.235f, 0f));
        /// <summary>3초가 끝나갈 때: 조금 낮게 다가선다. 좁아진 시야각에서도 위로는 눈금판의 장식이, 아래로는 도장이 찍히는 자리가 화면 안에 든다.</summary>
        public static readonly CameraPose Tense = new CameraPose(new Vec3f(0f, 0.35f, -1.32f), new Vec3f(0f, -0.105f, 0f));
        /// <summary>정비: 저울이 화면 왼쪽으로 비켜 상점 자리를 낸다.</summary>
        public static readonly CameraPose Shop = new CameraPose(new Vec3f(0.44f, 0.30f, -1.30f), new Vec3f(0.36f, -0.12f, 0f));

        public const float GoldFromSec = 0.32f, GoldToSec = 0.95f;

        public static CameraPose At(RunController rc)
        {
            float t = rc.StateTime;
            switch (rc.State)
            {
                case DealState.DealIntro:
                    return CameraPose.Mix(Wide, Place, V3.Step(0.10f, 1f, t / Math.Max(0.1f, rc.DealIntroSec)));
                case DealState.CollapseJudge:
                    DealResult r = rc.Result;
                    CameraPose from = CameraPose.Mix(Place, Tense, CountdownFx.Level(rc));
                    if (r != null && r.outcome == DealOutcome.Success) return CameraPose.Mix(from, Gold, V3.Step(GoldFromSec, GoldToSec, t));
                    return from;
                case DealState.Countdown: return CameraPose.Mix(Place, Tense, CountdownFx.Level(rc));
                case DealState.Maintenance: return Shop;
                case DealState.ActSettlement:
                case DealState.RunOver: return CameraPose.Mix(Place, Wide, V3.Step(0f, 1.6f, t));
                case DealState.TrueEnding: return CameraPose.Mix(Place, Wide, V3.Step(0.2f, 3f, rc.EndingTime));
                default: return Place;
            }
        }

        /// <summary>손에 든 카메라처럼 아주 조금 떠다니는 정도 (m). 3초와 판정에서는 멎는다.</summary>
        public static Vec3f Drift(float clock, float amount)
        {
            return V3.Mul(V3.Of(V3.Sin(clock * 0.41f) + 0.5f * V3.Sin(clock * 0.97f + 1f), V3.Sin(clock * 0.53f + 2f), 0f), 0.0032f * amount);
        }

        /// <summary>목표를 따라가는 빠르기: 이 시간 동안 남은 거리의 이만큼을 간다.</summary>
        public static float Follow(DealState state, float dt)
        {
            float rate = state == DealState.CollapseJudge ? 16f : (state == DealState.DealIntro ? 14f : 6.5f);
            return 1f - (float)Math.Exp(-rate * Math.Max(0f, dt));
        }

        /// <summary>초점까지의 거리와 폭 (m): 저울에 맞추고, 금화를 볼 때는 접시에 맞춰 뒤를 더 흐린다.</summary>
        public static Vec4f Lens(RunController rc, CameraPose pose)
        {
            bool won = rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.outcome == DealOutcome.Success;
            return LensAt(pose, won ? V3.Step(GoldFromSec, GoldToSec, rc.StateTime) : 0f);
        }

        /// <summary>close는 금화 쪽으로 다가간 정도 (0~1).</summary>
        public static Vec4f LensAt(CameraPose pose, float close)
        {
            float scale = V3.Dist(pose.pos, V3.Of(0f, -0.08f, 0f)), pan = V3.Dist(pose.pos, StagePlan.PanFloor(1, 0f));
            return new Vec4f(V3.Mix(scale, pan, close), 0.16f, 0.018f, V3.Mix(0.050f, 0.060f, close));
        }
    }
}
