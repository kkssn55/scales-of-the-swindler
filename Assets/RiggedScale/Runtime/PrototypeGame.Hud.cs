using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>임시 화면 (IMGUI). 2D 가방, 프리뷰, 상점·수리·합성, 결과와 정산을 글자와 버튼으로 보여 준다.</summary>
    public sealed partial class PrototypeGame
    {
        bool hasSelection;
        int selectedUid;
        bool rotated;
        int walkDir = 1;
        string message = "";
        Vector2 bagScroll;
        System.Action pending;      // 버튼과 클릭은 GUI 패스 도중에 상태를 바꾸지 않고 다음 Update에서 실행한다
        readonly GridSnapper snapper = new GridSnapper();

        void ClearSelection()
        {
            hasSelection = false;
            rotated = false;
            walkDir = 1;
            snapper.Reset();
            if (ghost != null) ghost.SetActive(false);
        }

        void Select(int uid)
        {
            if (hasSelection && selectedUid == uid) { ClearSelection(); return; }
            ClearSelection();
            hasSelection = true;
            selectedUid = uid;
        }

        void Defer(System.Action action) { pending = action; }

        void RunPending()
        {
            if (pending == null) return;
            System.Action action = pending;
            pending = null;
            action();
        }

        void OnGUI()
        {
            if (rc == null) return;
            float scale = Mathf.Max(1f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            var left = new Rect(10f, 10f, 310f, h - 20f);
            var right = new Rect(w - 330f, 10f, 320f, h - 20f);

            GUILayout.BeginArea(left, GUI.skin.box);
            DrawStatus();
            DrawBag();
            GUILayout.EndArea();

            GUILayout.BeginArea(right, GUI.skin.box);
            DrawStatePanel();
            GUILayout.FlexibleSpace();
            DrawDebug();
            GUILayout.EndArea();

            DrawGauge(new Rect(w * 0.5f - 200f, h - 70f, 400f, 50f));

            Event e = Event.current;
            bool overPanel = left.Contains(e.mousePosition) || right.Contains(e.mousePosition);
            if (e.type == EventType.KeyDown) HandleKey(e);
            if (rc.State == DealState.Placement && !overPanel)
            {
                if (e.type == EventType.Repaint) UpdateGhost(e.mousePosition, scale);
                else if (e.type == EventType.MouseDown && e.button == 0)
                {
                    Vector2 mouse = e.mousePosition;
                    Defer(() => ClickPan(mouse, scale));
                    e.Use();
                }
                else if (e.type == EventType.MouseDown && e.button == 1) { Defer(ClearSelection); e.Use(); }
            }
            else if (ghost.activeSelf && e.type == EventType.Repaint)
            {
                ghost.SetActive(false);
            }
        }

        void HandleKey(Event e)
        {
            switch (e.keyCode)
            {
                case KeyCode.R: rotated = !rotated; snapper.Reset(); e.Use(); break;
                case KeyCode.F: walkDir = -walkDir; e.Use(); break;
                case KeyCode.Escape: Defer(ClearSelection); e.Use(); break;
                case KeyCode.P: paused = !paused; e.Use(); break;
                case KeyCode.Backspace: rc.RequestRewind(); e.Use(); break;
                case KeyCode.Space: Defer(PrimaryAction); e.Use(); break;
            }
        }

        /// <summary>Space: 소개 건너뛰기, 거래 종, 결과 확인.</summary>
        void PrimaryAction()
        {
            string reason;
            if (rc.State == DealState.DealIntro) rc.SkipIntro();
            else if (rc.State == DealState.Placement) { if (!rc.RingBell(out reason)) message = reason; }
            else if (rc.State == DealState.CollapseJudge) rc.ConfirmResult();
        }

        // ───────────── 왼쪽: 상태와 가방 ─────────────

        void DrawStatus()
        {
            RoundDef round = rc.Round;
            GUILayout.Label("사기꾼의 저울 · 1단계 프로토타입" + (paused ? "  [일시정지]" : ""));
            GUILayout.Label(rc.boss.displayName + "  거래 " + (rc.RoundIndex + 1) + "/" + rc.boss.rounds.Length + "  상태 " + StateName());
            GUILayout.Label("요구 금괴 " + round.requiredBars + "개 · 지급 " + round.requiredBars * round.payoutPerBarG + "G"
                + (rc.HeatLampOn ? " · 백열등 켜짐" : ""));
            GUILayout.Label("의심 " + rc.Suspicion + "% · 빚 " + rc.DebtG + "G · 되감기 " + rc.RewindLeft + "회");
            GUILayout.Label("현금 " + rc.bag.cashG + "G · 가방 " + rc.bag.SlotsUsed(rc.rules) + "/" + rc.rules.bagSlots + "칸 · "
                + rc.bag.WeightKg(rc.rules).ToString("0.00") + "/" + rc.rules.bagMaxKg.ToString("0") + " kg");
            if (rc.BarShortageWarning && (rc.State == DealState.DealIntro || rc.State == DealState.Placement))
                GUILayout.Label("! 가방의 금괴가 요구 수량보다 적다. 거래 포기만 가능하다.");
            if (!string.IsNullOrEmpty(message)) GUILayout.Label("→ " + message);
        }

        string StateName()
        {
            switch (rc.State)
            {
                case DealState.DealIntro: return "거래 소개";
                case DealState.Placement: return "배치";
                case DealState.Countdown:
                    if (rc.Phase == CountdownPhase.Inspection) return "보스 검사";
                    if (rc.Phase == CountdownPhase.RewindPlayback) return "되감는 중";
                    return "3초 (" + (rc.StepIndex * ScaleGeometry.Dt).ToString("0.00") + ")";
                case DealState.CollapseJudge: return "판정";
                case DealState.Maintenance: return "정비 " + rc.MaintenanceTimeLeft.ToString("0") + "초";
                case DealState.ActSettlement: return "액트 정산";
                default: return "런 종료";
            }
        }

        void DrawBag()
        {
            GUILayout.Space(6f);
            GUILayout.Label("가방 (눌러서 집기 · R 금괴 회전 · F 쥐 방향 · 우클릭 놓기)");
            bagScroll = GUILayout.BeginScrollView(bagScroll);
            bool placing = rc.State == DealState.Placement;
            bool maintenance = rc.State == DealState.Maintenance;
            string reason;

            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                bool onPan = rc.layout.IsPlaced(it.uid);
                GUILayout.BeginHorizontal();
                string label = (hasSelection && selectedUid == it.uid ? "▶ " : "") + ItemLabel(it) + (onPan ? "  [저울]" : "");
                GUI.enabled = placing || maintenance;
                int itemUid = it.uid;
                if (GUILayout.Button(label, GUILayout.Height(24f)))
                {
                    if (placing && onPan) Defer(() => rc.RemoveFromPan(itemUid));
                    else Defer(() => Select(itemUid));
                }
                if (maintenance)
                {
                    GUI.enabled = rc.CanRepair(it.uid, out reason);
                    if (GUILayout.Button("수리 " + it.RepairCostG + "G", GUILayout.Width(82f), GUILayout.Height(24f)))
                        Defer(() => { string why; if (!rc.TryRepair(itemUid, out why)) message = why; });
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            int sacks = Bag.CashSlots(rc.bag.cashG, rc.rules);
            for (int s = 0; s < sacks; s++)
            {
                int uid = Bag.CashUid(s);
                bool onPan = rc.layout.IsPlaced(uid);
                GUI.enabled = placing;
                string label = (hasSelection && selectedUid == uid ? "▶ " : "") + "현금 자루 " + rc.bag.CashSackG(s, rc.rules) + "G ("
                    + rc.bag.CashSackKg(s, rc.rules).ToString("0.00") + " kg)" + (onPan ? "  [저울]" : "");
                if (GUILayout.Button(label, GUILayout.Height(24f)))
                {
                    if (onPan) Defer(() => rc.RemoveFromPan(uid));
                    else Defer(() => Select(uid));
                }
                GUI.enabled = true;
            }
            GUILayout.EndScrollView();

            if (hasSelection && placing)
            {
                ItemDef def = rc.layout.DefOf(selectedUid);
                if (def != null)
                    GUILayout.Label("집은 소품: " + def.displayName + (def.countsAsBar ? (rotated ? " (가로)" : " (세로)") : "")
                        + (def.curve == PhysicsCurve.GridWalk ? (walkDir > 0 ? " (바깥으로)" : " (안쪽으로)") : ""));
            }
        }

        static string ItemLabel(ItemInstance it)
        {
            string s = it.DisplayName + "  내구 " + it.Durability + "/" + it.data.maxDurability;
            if (it.TraceTotal > 0) s += " · 흔적 " + it.TraceTotal;
            if (it.IsRampage) s += " · 폭주!";
            return s;
        }

        // ───────────── 오른쪽: 상태별 패널 ─────────────

        void DrawStatePanel()
        {
            string reason;
            switch (rc.State)
            {
                case DealState.DealIntro:
                    GUILayout.Label("보스가 정품 추를 올린다.");
                    DrawWeights(rc.Round);
                    if (GUILayout.Button("건너뛰기 (Space)")) Defer(PrimaryAction);
                    break;

                case DealState.Placement:
                    DrawWeights(rc.Round);
                    DrawPreview();
                    float limit = rc.PlacementLimitSec;
                    if (limit > 0f) GUILayout.Label("남은 시간 " + Mathf.Max(0f, limit - rc.StateTime).ToString("0.0") + "초");
                    bool canRing = rc.CanRingBell(out reason);
                    if (!canRing) GUILayout.Label(reason);
                    GUI.enabled = canRing;
                    if (GUILayout.Button("거래 종 (Space)", GUILayout.Height(34f))) Defer(PrimaryAction);
                    GUI.enabled = true;
                    if (GUILayout.Button("거래 포기 (의심 +" + rc.boss.forfeitAdd + ")")) Defer(() => rc.Forfeit());
                    break;

                case DealState.Countdown:
                    GUILayout.Label(rc.Phase == CountdownPhase.Inspection ? "보스가 저울을 살핀다…" : "각도 " + rc.CurrentThetaDeg.ToString("+0.00;-0.00") + "°");
                    if (rc.Knocked) GUILayout.Label("보스가 소품을 두드린다 (의심 +" + rc.boss.traceKnockAdd + ")");
                    if (rc.ClothStripped) GUILayout.Label("보스가 천을 벗겼다");
                    GUI.enabled = rc.CanRewind;
                    if (GUILayout.Button("되감기 (Backspace)", GUILayout.Height(30f))) rc.RequestRewind();
                    GUI.enabled = true;
                    break;

                case DealState.CollapseJudge:
                    DrawResult();
                    break;

                case DealState.Maintenance:
                    DrawMaintenance();
                    break;

                case DealState.ActSettlement:
                    SettlementResult s = rc.Settlement;
                    GUILayout.Label("액트 정산");
                    GUILayout.Label("빚 " + s.debtBeforeG + "G × 1.35 = " + s.debtWithInterestG + "G");
                    GUILayout.Label("의무 상환 " + s.mandatoryG + "G: " + (s.paid ? "냈다" : "못 냈다"));
                    GUILayout.Label("잔여 빚 " + s.remainingDebtG + "G · 남은 현금 " + s.cashAfterG + "G");
                    GUILayout.Label(s.paid ? "프로토타입 클리어" : "연체 1회: " + s.curse + " 저주");
                    if (GUILayout.Button("새 판")) Defer(StartRun);
                    break;

                case DealState.RunOver:
                    GUILayout.Label(rc.RunOverReason);
                    if (GUILayout.Button("새 판")) Defer(StartRun);
                    break;
            }
        }

        void DrawWeights(RoundDef round)
        {
            string s = "보스 추:";
            for (int i = 0; i < round.weights.Length; i++)
                s += " " + round.weights[i].massKg.ToString("0.#") + "kg@" + ScaleGeometry.CellName(round.weights[i].cell.x, round.weights[i].cell.y);
            GUILayout.Label(s);
        }

        void DrawPreview()
        {
            PreviewResult p = rc.PreviewNow;
            GUILayout.Label("프리뷰 (정적 평형각)");
            GUILayout.Label("0초 " + p.theta0.ToString("+0.0;-0.0") + "° · 1.5초 " + p.theta15.ToString("+0.0;-0.0")
                + "° · 3초 " + p.theta30.ToString("+0.0;-0.0") + "°" + (p.magnetUncertain ? " ?" : ""));
            GUILayout.Label("토크 보스 " + p.bossTorque.ToString("0.000") + " · 나 " + p.playerTorque0.ToString("0.000")
                + " → " + p.playerTorque30.ToString("0.000") + " kg·m");
            GUILayout.Label("무게중심 x " + (p.xCom * 100f).ToString("+0.0;-0.0") + " cm · 허용 ±" + (p.toleranceSx / 0.30f * 1000f).ToString("0") + " g (B열 기준)");
            if (p.unstable) GUILayout.Label("! 자석 때문에 불안정하다");
            if (p.magnetUncertain) GUILayout.Label("? 폭주 자석: 정상 극성으로 계산했다");
            GUILayout.Label("보이는 금괴 " + rc.VisibleBars + "/" + rc.Round.requiredBars + " · 흔적 합 " + rc.layout.TraceSum());
        }

        void DrawResult()
        {
            DealResult r = rc.Result;
            if (r == null) return;
            GUILayout.Label("판정: " + OutcomeName(r.outcome));
            if (r.stepsRun > 0)
                GUILayout.Label("도장 구간 " + r.windowMinDeg.ToString("+0.00;-0.00") + "° ~ " + r.windowMaxDeg.ToString("+0.00;-0.00")
                    + "° (" + r.stepsRun + "스텝" + (r.usedFallbackSolver ? ", 해석 적분기로 재계산" : "") + ")");
            if (r.committed)
            {
                GUILayout.Label("지급 " + r.payoutG + "G · 가져간 금괴 " + r.barsTaken + "개");
                GUILayout.Label("의심 +" + r.suspicionAdded + " → " + r.suspicionAfter + "%");
                if (r.brokenCount > 0) GUILayout.Label("파손: " + string.Join(", ", r.brokenNames.ToArray()));
                if (r.exposedCount > 0) GUILayout.Label("노출 " + r.exposedCount + "개");
                if (r.knocked) GUILayout.Label("두드림");
                if (r.lv1) GUILayout.Label("같은 태그 2거래 연속 (Lv.1)");
                if (r.counterNewlyActive) GUILayout.Label("보스가 대응을 준비한다: 다음 거래부터 백열등");
            }
            else
            {
                GUILayout.Label("아직 확정 전이다.");
            }
            GUI.enabled = rc.CanRewind;
            if (GUILayout.Button("되감기 (Backspace)", GUILayout.Height(30f))) rc.RequestRewind();
            GUI.enabled = true;
            if (GUILayout.Button("확인 (Space)", GUILayout.Height(30f))) Defer(PrimaryAction);
        }

        static string OutcomeName(DealOutcome outcome)
        {
            switch (outcome)
            {
                case DealOutcome.Success: return "성사";
                case DealOutcome.Unlevel: return "수평 실패";
                case DealOutcome.Collapse: return "붕괴";
                case DealOutcome.BarShortage: return "금괴 수량 미달";
                case DealOutcome.Voided: return "즉시 파기";
                case DealOutcome.Forfeit: return "거래 포기";
                default: return "";
            }
        }

        void DrawMaintenance()
        {
            string reason;
            switch (rc.CurrentEvent)
            {
                case MaintenanceEvent.FenceHalfPrice: GUILayout.Label("장물아비: 상점 50% 할인"); break;
                case MaintenanceEvent.Intel: GUILayout.Label("첩보"); break;
                default: GUILayout.Label("기본 상점"); break;
            }
            if (rc.Intel != null)
            {
                DrawWeights(rc.Intel.nextRound);
                GUILayout.Label("다음 거래 요구 금괴 " + rc.Intel.nextRound.requiredBars + "개 · 백열등 " + (rc.Intel.heatLamp ? "켜짐" : "꺼짐"));
            }

            GUILayout.Label("상점");
            for (int i = 0; i < rc.catalog.Length; i++)
            {
                ItemDef def = rc.catalog[i];
                bool can = rc.CanBuy(def.id, out reason);
                GUI.enabled = can;
                string itemId = def.id;
                if (GUILayout.Button(def.displayName + "  " + rc.PriceOf(def) + "G" + (can ? "" : "  (" + reason + ")")))
                    Defer(() => { string why; if (!rc.TryBuy(itemId, out why)) message = why; });
                GUI.enabled = true;
            }

            GUILayout.Label("합성: 가방에서 빈 금괴 틀을 고른 뒤 속을 누른다");
            ItemInstance shell = hasSelection ? rc.bag.Find(selectedUid) : null;
            if (shell != null && shell.data.isShell && !shell.IsFilled)
            {
                for (int i = 0; i < rc.bag.items.Count; i++)
                {
                    ItemInstance core = rc.bag.items[i];
                    if (!core.data.canBeCore || core.IsFilled) continue;
                    int shellUid = shell.uid, coreUid = core.uid;
                    if (GUILayout.Button("속 채우기: " + ItemLabel(core)))
                    {
                        Defer(() =>
                        {
                            string why;
                            if (rc.TryCombine(shellUid, coreUid, out why)) ClearSelection();
                            else message = why;
                        });
                    }
                }
            }
            if (rc.bag.Overflowing(rc.rules)) GUILayout.Label("! 가방이 넘쳤다. 정리하지 못하면 넘친 만큼 현금을 버린다.");
            if (GUILayout.Button("다음 거래", GUILayout.Height(34f))) Defer(() => rc.NextDeal());
        }

        void DrawDebug()
        {
            GUILayout.Label("디버그");
            bool physx = GUILayout.Toggle(usePhysX, " PhysX로 계산 (끄면 해석 적분기)");
            if (physx != usePhysX)
            {
                usePhysX = physx;
                Defer(() => rc.SetSolver(usePhysX ? sim : null));
            }
            if (usePhysX)
            {
                sim.manualDamping = GUILayout.Toggle(sim.manualDamping, " 감쇠 토크 직접 넣기 (명세 3.7)");
                GUILayout.Label("PhysX와 해석 적분기의 최대 차이 " + sim.MaxDiffDeg.ToString("0.000") + "°");
            }
            rc.debugRustyAxis = GUILayout.Toggle(rc.debugRustyAxis, " [녹슨 축] 관성 1.5배");
            rc.debugShakyHand = GUILayout.Toggle(rc.debugShakyHand, " [떨리는 손] 배치 5초");
            if (GUILayout.Button(paused ? "계속 (P)" : "일시정지 (P)")) paused = !paused;
        }

        // ───────────── 각도 게이지 ─────────────

        void DrawGauge(Rect r)
        {
            const float range = 12f;
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            float tol = rc.boss.toleranceDeg;
            GUI.color = new Color(0.2f, 0.6f, 0.25f, 0.6f);        // ±3° 띠
            GUI.DrawTexture(new Rect(r.center.x - tol / range * r.width * 0.5f, r.y, tol / range * r.width, r.height), Texture2D.whiteTexture);
            if (rc.State == DealState.Placement)
            {
                Tick(r, rc.PreviewNow.theta0, range, new Color(1f, 1f, 1f, 0.35f));
                Tick(r, rc.PreviewNow.theta15, range, new Color(1f, 1f, 1f, 0.6f));
                Tick(r, rc.PreviewNow.theta30, range, Color.white);
            }
            else
            {
                Tick(r, rc.CurrentThetaDeg, range, Color.yellow);
            }
            GUI.color = old;
            GUI.Label(new Rect(r.x, r.y - 20f, r.width, 20f), "−" + range + "°        0° (초록 띠 ±" + tol + "°)        +" + range + "°");
        }

        static void Tick(Rect r, float deg, float range, Color color)
        {
            float x = r.center.x + Mathf.Clamp(deg / range, -1f, 1f) * r.width * 0.5f;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x - 1.5f, r.y, 3f, r.height), Texture2D.whiteTexture);
        }

        // ───────────── 접시 위 마우스 ─────────────

        bool TryGetPanCell(Vector2 guiMouse, float scale, int cols, int rows, out int col, out int row)
        {
            col = row = 0;
            var screen = new Vector3(guiMouse.x * scale, Screen.height - guiMouse.y * scale, 0f);
            Ray ray = cam.ScreenPointToRay(screen);
            // Placement에서는 빔이 0°라 접시 면이 수평이다
            var plane = new Plane(Vector3.up, root.TransformPoint(new Vector3(0f, -ScaleGeometry.PanDrop, 0f)));
            float enter;
            if (!plane.Raycast(ray, out enter)) return false;
            Vector3 hit = root.InverseTransformPoint(ray.GetPoint(enter));
            float lx = hit.x - ScaleGeometry.PanCenterX, lz = hit.z;
            if (Mathf.Abs(lx) > 0.1f || Mathf.Abs(lz) > 0.1f) return false;
            snapper.Snap(lx, lz, cols, rows, out col, out row);
            return true;
        }

        void SelectionFootprint(out ItemDef def, out int cols, out int rows)
        {
            def = hasSelection ? rc.layout.DefOf(selectedUid) : null;
            cols = rows = 1;
            if (def == null) return;
            if (def.IsCover) { cols = def.coverSize.x; rows = def.coverSize.y; }
            else PanLayout.Footprint(def, rotated && def.countsAsBar, out cols, out rows);
        }

        void UpdateGhost(Vector2 guiMouse, float scale)
        {
            ItemDef def;
            int cols, rows, col, row;
            SelectionFootprint(out def, out cols, out rows);
            if (def == null || rc.layout.IsPlaced(selectedUid) || !TryGetPanCell(guiMouse, scale, cols, rows, out col, out row))
            {
                ghost.SetActive(false);
                return;
            }
            Cell3 cell;
            string reason;
            bool ok = rc.layout.CanPlace(selectedUid, col, row, rotated && def.countsAsBar, out cell, out reason);
            Vector3 pos, size;
            PoseOf(def, cell, rotated && def.countsAsBar, out pos, out size);
            ghost.transform.localPosition = pos + Vector3.up * 0.002f;
            ghost.transform.localScale = size * 1.03f;
            ghost.GetComponent<Renderer>().material.color = ok ? new Color(0.2f, 0.9f, 0.3f) : new Color(0.9f, 0.15f, 0.15f);
            ghost.SetActive(true);
        }

        void ClickPan(Vector2 guiMouse, float scale)
        {
            ItemDef def;
            int cols, rows, col, row;
            SelectionFootprint(out def, out cols, out rows);
            if (!TryGetPanCell(guiMouse, scale, cols, rows, out col, out row)) return;
            string reason;
            if (def != null && !rc.layout.IsPlaced(selectedUid))
            {
                if (rc.TryPlace(selectedUid, col, row, rotated && def.countsAsBar, walkDir, out reason))
                {
                    message = "";
                    ClearSelection();
                }
                else
                {
                    message = reason;       // 놓을 수 없는 위치: 소품은 손에 그대로 남는다
                }
                return;
            }
            // 빈손으로 접시를 누르면 그 칸의 소품을 가방으로 돌린다 (2층부터)
            for (int layer = 1; layer >= 0; layer--)
            {
                int index = rc.layout.OccupantAt(col, row, layer);
                if (index < 0) continue;
                rc.RemoveFromPan(rc.layout.placed[index].uid);
                return;
            }
        }
    }
}
