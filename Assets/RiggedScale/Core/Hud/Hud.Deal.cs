using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>거래 화면: 소개, 배치, 3초. 가운데 위는 눈금판의 자리라 비워 둔다.</summary>
    public sealed partial class Hud
    {
        const float Edge = 16f, ShelfH = 134f;
        float ShelfY { get { return h - ShelfH - 12f; } }

        readonly List<string> notes = new List<string>();

        void Deal()
        {
            bool intro = rc.State == DealState.DealIntro, placing = rc.State == DealState.Placement;
            // 막의 첫 소개에서는 제목이 먼저고, 이름표와 돈은 추가 놓이는 동안 내려온다
            float come = intro ? V3.Step(rc.RoundIndex == 0 ? 0.9f : 0.1f, rc.RoundIndex == 0 ? 1.3f : 0.4f, rc.StateTime) : 1f;
            // 보스가 살피는 동안 물러난다: 3초에는 저울만 남는다
            float leave = rc.State != DealState.Countdown ? 0f : rc.Phase == CountdownPhase.Inspection ? V3.Step(0.3f, 0.75f, rc.StateTime) : 1f;
            float was = g.Alpha(come * (1f - leave));
            if (rc.Rush != null) RushHeader(Edge - 110f * (1f - come));
            else
            {
                BossPlate(Edge, Edge - 110f * (1f - come));
                MoneyPlate(w - Edge, Edge - 110f * (1f - come), rc.bag.cashG);
            }
            g.Alpha(was);
            WeightTags();
            if (intro) Intro();
            else if (placing) Placement();
            else Countdown();
        }

        // ───── 위쪽: 보스와 돈 ─────

        const float PlateW = 372f, CashPlateW = 330f, PlateH = 92f;
        const float PlateGapLeft = Edge + PlateW + 12f;
        float PlateGapRight => w - Edge - CashPlateW - 12f;

        /// <summary>왼쪽 위: 보스의 이름, 몇 번째 거래인가, 의심.</summary>
        void BossPlate(float x, float y)
        {
            Panel(x, y, PlateW, PlateH);
            GoldText(rc.boss.displayName, x + 18f, y + 30f, 31f, HudAlign.Left, HudFont.Serif, 0f);
            string act = rc.acts.Length > 1 ? "막 " + (rc.ActIndex + 1) + " / " + rc.acts.Length : "거래";
            g.Text(act, x + PlateW - 16f, y + 22f, 14f, Muted, HudAlign.Right);
            // 이 막의 거래: 끝난 것은 채워지고, 지금 것은 빛난다
            int deals = rc.boss.rounds.Length;
            for (int i = 0; i < deals; i++)
            {
                float cx = x + PlateW - 22f - (deals - 1 - i) * 18f, cy = y + 42f;
                bool now = i == rc.RoundIndex;
                g.Ring(cx, cy, 6f, 1.6f, now ? Gold : BrassDim);
                if (i < rc.RoundIndex) g.Ring(cx, cy, 6f, 6f, Brass);
                else if (now) { g.Ring(cx, cy, 3.4f, 3.4f, Gold); g.Glow(cx, cy, 15f, 15f, Gold.Fade(0.45f)); }
            }

            // 의심: 75%부터 손가락을 튕긴다. 100%면 끝이다
            var risk = rc.RiskAtBell;
            int projected = risk.IfWeighed;
            bool projectRisk = !rc.BurnPlanned && projected > rc.Suspicion;
            float s = Slide(KeySuspicion, rc.Suspicion, 7f), by = y + 66f, bw = projectRisk ? 156f : 240f;
            bool hotSeat = rc.Suspicion >= BossFx.SnapSuspicion;
            float beat = hotSeat ? 0.5f + 0.5f * V3.Sin(v.clock * 9f) : 0f;
            g.Text("의심", x + 18f, by + 1f, 15f, hotSeat ? Ink.Mix(Red, Ivory, beat) : Muted);
            Bar(x + 60f, by - 7f, bw, 14f, s / 100f, Ink.Mix(Gold, Red, V3.Clamp01(s / 70f)), Ink.Mix(Ink.Hex(0xB5651D), RedDeep, V3.Clamp01(s / 70f)));
            if (projectRisk)
            {
                float start = Math.Max(s, rc.Suspicion) * .01f;
                float extra = (projected * .01f - start) * (bw - 3f);
                if (extra > 1f) g.Box(x + 61.5f + start * (bw - 3f), by - 4.5f, extra, 9f, Warn.Fade(.6f), 3f);
            }
            g.Box(x + 60f + bw * BossFx.SnapSuspicion / 100f, by - 9f, 2f, 18f, Red.Fade(0.8f));
            if (hotSeat) g.Glow(x + 60f + bw * 0.5f, by, bw * 0.6f, 20f, Red.Fade(0.25f + 0.25f * beat));
            // Keep the moving gauge, but the number must agree with the committed receipt.
            int percent = rc.State == DealState.CollapseJudge && rc.Result.committed
                ? rc.Result.suspicionAfter : (int)Math.Round(s);
            string status = projectRisk ? rc.Suspicion + "% → " + (projected < 100 ? "최소 " : "") + projected + "%" : percent + "%";
            g.Text(status, x + PlateW - 16f, by + 1f, projectRisk ? Fit(status, 133f, 18f) : 19f,
                projectRisk ? Warn : hotSeat ? Red : Ivory, HudAlign.Right);
        }

        /// <summary>오른쪽 위: 가진 돈, 막이 끝날 때 낼 돈, 남은 되감기, 기세. right는 오른쪽 끝.</summary>
        void MoneyPlate(float right, float y, int cash)
        {
            const float pw = CashPlateW;
            float x = right - pw;
            Panel(x, y, pw, PlateH);
            float shown = Slide(KeyCash, cash, 9f);
            bool rising = shown < cash - 0.5f;
            // 상점에서는 살 수 있는 금액과 가방의 잔액이 결제 첫 프레임부터 일치해야 한다.
            // Verdict already interpolates the balance from coins that landed, net of tab repayment.
            // A second Slide would let the receipt disappear before the wallet caught up.
            if (rc.State == DealState.CollapseJudge || (rc.ShopOpen && !rc.LootOpen))
                shown = eased[KeyCash] = cash;
            Coin(x + 34f, y + 33f, 17f);
            g.Text(Money((int)Math.Round(shown)), x + pw - 18f, y + 33f, 38f, GoldTop, GoldBottom, HudAlign.Right, HudFont.Black, 0f, Black, 2f);
            if (rising) g.Glow(x + pw - 90f, y + 33f, 110f, 34f, Gold.Fade(0.28f));

            // 막이 끝날 때 낼 돈까지 얼마나 모았는가
            int due = rc.DueG;
            bool enough = rc.FundsG + rc.StashG >= due;          // 정산은 압축 금괴와 빼돌린 돈에서도 메운다
            g.Box(x + 16f, y + 60f, pw - 32f, 5f, Black.Fade(0.6f), 2.5f);
            float ratio = V3.Clamp01((shown + rc.bag.CompressedValueG + rc.StashG) / Math.Max(1, due));
            if (ratio > 0.01f) g.Box(x + 16f, y + 60f, (pw - 32f) * ratio, 5f, enough ? Green : Gold, enough ? Green.Light(0.7f) : GoldBottom, 2.5f, 0f, default(Ink));
            int left = rc.DealsLeftInAct;
            g.Text(rc.DueIsAll ? "빚 전부 갚기" : "이번 막에 낼 돈", x + 18f, y + 77f, 14f, Muted);
            g.Text(Money(due) + (enough ? " 준비됨" : (left > 0 ? " · 거래 " + left + "번 남음" : " · 곧 정산")), x + pw - 18f, y + 77f, 14f, enough ? Green : Ivory, HudAlign.Right);

            // 판 아래: 되감기와 기세
            float cx = right, cy = y + PlateH + 24f;
            if (rc.Streak >= 2) cx -= Chip("기세 ×" + rc.Streak, cx, cy, 17f, Ink.Hex(0xFF9A4A), 0.30f, HudAlign.Right) + 8f;
            cx -= Chip("되감기 " + rc.RewindLeft, cx, cy, 17f, rc.RewindLeft > 0 ? Ice : Faint, 0.14f, HudAlign.Right) + 8f;
            if (rc.TabG > 0) cx -= Chip("외상 " + Money(rc.TabG), cx, cy, 17f, Warn, 0.20f, HudAlign.Right) + 8f;
            if (rc.Contempt > 0) Chip("얕보임 " + rc.Contempt, cx, cy, 17f, Muted.Light(1.25f), 0.14f, HudAlign.Right);
        }

        /// <summary>금화 하나.</summary>
        void Coin(float cx, float cy, float r)
        {
            g.Ring(cx, cy, r, r, Ink.Hex(0xE5A02E));
            g.Ring(cx, cy, r, 2.5f, Ink.Hex(0xFFE08A));
            g.Text("G", cx, cy, r * 1.15f, Ink.Hex(0x7A4608), HudAlign.Center, HudFont.Black);
        }

        // ───── 장면에 붙는 글 ─────

        /// <summary>추가 내려앉는 순간 그 무게가 접시 위로 튀어나온다. 두 접시의 무게는 평형계의 양 끝에 적는다.</summary>
        void WeightTags()
        {
            if (rc.State == DealState.Countdown) return;
            BossWeight[] weights = rc.Round.weights;
            float sum = 0f, last = -1f;
            int landed = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                float t = rc.State == DealState.DealIntro ? rc.StateTime - BossChoreography.WeightLandSec(rc, i) : 10f;
                if (t <= 0f) break;
                sum += weights[i].massKg;
                last = t;
                landed++;
            }
            bossKg = sum;
            bossAge = last;
            if (landed > 0 && last < .8f && v.project != null)
                WeightImpact(weights[landed - 1].massKg, sum, last);
            if (rc.State != DealState.DealIntro)
            {
                float mine = 0f;
                for (int i = 0; i < rc.layout.placed.Count; i++) mine += PanMass(rc.layout.placed[i].uid);
                if (Math.Abs(mine - mineKg) > 0.001f) { mineKg = mine; mineAge = 0f; }
                mineAge += dt;
            }
        }

        // 20번째 거래에서는 116ms마다 추가 닿는다. 앞 추는 합계로 옮기고 마지막 증가량만 튀어 오른다.
        void WeightImpact(float added, float sum, float age)
        {
            var pan = StagePose.Pan(-1, rc.CurrentThetaDeg);
            var p = v.project(pan.Point(new Vec3f(-ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop + .09f, 0f)));
            const float half = 176f;
            float cx = V3.Clamp(p.x, Edge + half, w * .5f - half);
            float cy = V3.Clamp(p.y, 196f, h * .64f);
            float was = g.Alpha(g.AlphaNow * (1f - V3.Step(.55f, .8f, age)));
            g.Box(cx - half, cy - 28f, 2f * half, 56f, Ink.Hex(0x170E0B, .91f), Ink.Hex(0x0B0708, .94f), 12f, 2f, BrassDim);
            g.Text("총 " + Kg(sum), cx - 77f, cy, 32f, Ivory, HudAlign.Center, HudFont.Black);
            g.Box(cx + 24f, cy - 14f, 2f, 28f, BrassDim);
            float x = cx + 100f;
            if (!v.reduceMotion) g.Bend(1f + .26f * (RewardShow.Pop(age) - 1f), 0f, x, cy);
            g.Text("+" + Kg(added), x, cy, 26f, Gold, HudAlign.Center, HudFont.Black);
            g.Straight();
            g.Alpha(was);
        }

        float bossKg, bossAge, mineKg = -1f, mineAge;

        float PanMass(int uid)
        {
            if (Bag.IsCashUid(uid)) return rc.bag.CashSackKg(Bag.CashSackIndex(uid), rc.rules);
            ItemInstance it = rc.bag.Find(uid);
            return it != null ? it.MassAt(0f, 1f) : 0f;
        }

        static string Kg(float kg) { return kg.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) + "kg"; }

        // ───── 소개 ─────

        void Intro()
        {
            float t = rc.StateTime, end = rc.DealIntroSec;
            RoundDef round = rc.Round;
            BossOffer();
            string ask = "금괴 *" + round.requiredBars + "개*, 받을 돈 *" + Money(rc.PromisedGold) + "*";
            if (rc.Rush != null) ask = "판돈 *×" + rc.Rush.Multiplier + "*   ·   " + RushThreat();
            float outA = 1f - V3.Step(end - 0.22f, end, t);
            if (rc.RoundIndex == 0)
            {
                // 막이 오른다: 보스의 이름, 그리고 요구
                float was = g.Alpha(V3.Step(0.25f, 0.55f, t) * outA);
                g.Box(0, h * .61f, w, h * .39f, Black.Fade(0f), Black.Fade(.78f), 0, 0, Black);
                float y = h * 0.80f, drift = 10f * (1f - V3.Step(0.25f, 1.1f, t));
                g.Text(rc.Rush != null ? "한탕 승부   " + (rc.ActIndex + 1) + " / 5" : (rc.acts.Length > 1 ? "제 " + (rc.ActIndex + 1) + " 막" : "거래"), w * 0.5f, y - 74f + drift, 22f, Muted, Muted, HudAlign.Center, HudFont.Sans, 2.5f, Black.Fade(0.9f), 2f);
                GoldText(rc.boss.displayName, w * 0.5f, y - 18f + drift, 84f, HudAlign.Center, HudFont.Serif, 5f);
                g.Alpha(V3.Step(0.75f, 1f, t) * outA);
                Caption(ask, w * 0.5f, y + 54f, 30f);
                if (h >= 820f) Caption(rc.Rush != null ? "종을 친 뒤 *시선 돌리기*로 검사를 막아라" : BossLine(), w * 0.5f, y + 105f, 24f);
                g.Alpha(was);
            }
            else
            {
                float was = g.Alpha(outA);
                g.Bend(RewardShow.Pop(t - 0.06f), 0f, w * 0.5f, h * 0.76f);
                g.Text(rc.DealNumber + "번째 거래", w * 0.5f, h * 0.76f - 40f, 22f, Muted, Muted, HudAlign.Center, HudFont.Sans, 2.5f, Black.Fade(0.9f), 2f);
                Caption(ask, w * 0.5f, h * 0.76f, 40f);
                g.Straight();
                g.Alpha(was);
            }
            if (t > rc.rules.dealIntroSkipAfterSec)
            {
                // A tap on the last intro frame can arrive after the offer opens.
                // Leave this spot clear of the answer row and the placement controls.
                float skipY = rc.Table != null ? 210f : h - 54f;
                Button(w - Edge - 150f, skipY, 150f, 38f, "건너뛰기", Look.Quiet, HudAct.Skip, key: "Space", size: 16f);
            }
        }

        // ───── 배치 ─────

        // 일반 시점의 눈금판은 화면 가운데에서 좌우 약 100 단위를 차지한다.
        // 가로 폭이 부족하면 확대 단추만 반대쪽에 둔다. 확대 중에도 같은 자리를 유지한다.
        const float DialMargin = 112f;
        float PlacementMenuX { get { return w - Edge - CashPlateW - 128f; } }
        bool SplitControls { get { return PlacementMenuX - 192f < w * .5f + DialMargin; } }

        void Placement()
        {
            float t = rc.StateTime, come = V3.Step(0f, 0.28f, t), y = ShelfY + 170f * (1f - come);
            bool grid = v.drag != null && v.drag.Carried;
            BellRisk risk = rc.RiskAtBell;
            FirstTip(risk);
            float notesEnd = grid || rc.Rush != null ? Edge + PlateH : Notes(Edge, Edge + PlateH + 14f, t, risk);
            // 좁은 창에서 첫 안내와 추천 버튼이 손님의 눈과 시가를 가리지 않게 한다.
            float belowFace = w < 1440f ? 278f : 0f;
            if (!grid && rc.Rush != null) RushHelp(Math.Max(notesEnd + 14f, belowFace));
            else if (!grid) DeskTip(Math.Max(notesEnd + 6f, belowFace));
            float menuX = PlacementMenuX;
            Button(menuX, Edge, 116f, 66f, "메뉴", Look.Plain, HudAct.Pause, size: 24f);
            float zoomX = SplitControls ? Edge + PlateW + 12f : menuX - 192f;
            float zoomW = SplitControls ? Math.Min(180f, Math.Max(78f, w * .5f - DialMargin - zoomX)) : 180f;
            string zoom = zoomW < 148f ? (v.panZoom ? "전체" : "확대") : (v.panZoom ? "전체 보기" : "접시 확대");
            Button(zoomX, Edge, zoomW, 66f, zoom, Look.Plain, HudAct.PanView, key: "Z", size: 23f);
            float left = Edge, right = w - Edge;
            const float askW = 176f, bellW = 224f;
            Ask(left, y, askW);
            BellBlock(right - bellW, y, bellW, risk);
            float room = right - bellW - 12f - (left + askW + 12f);
            int slots = ShelfSlots;
            const float gap = 7f, pad = 12f;
            float size = Math.Min(106f, (room - pad * 2f - gap * (slots - 1)) / slots);
            float total = size * slots + gap * (slots - 1) + pad * 2f, sx = V3.Clamp(w * 0.5f - total * 0.5f, left + askW + 12f, right - bellW - 12f - total);
            BalanceMeter(sx + total * 0.5f, y - 20f, Math.Min(330f, total * 0.5f - 130f), come, risk);
            Panel(sx, y, total, ShelfH);
            shelfX = sx;
            shelfW = total;
            BagGrid(sx + pad, y + (ShelfH - size) * 0.5f, size, gap, slots, BagUse.Place);
            if (!grid && !(v.panZoom && v.drag != null && v.drag.Active))
            {
                // 좁은 창에서 직군 패널이 접시의 바깥 열에 걸리지 않게 쪽지 아래로 옮긴다.
                bool shift = v.panZoom && w < JobNarrowW;
                JobPanel(shift ? Edge + JobW : right, shift ? notesEnd + 6f : Edge + PlateH + 48f, notesEnd);
            }
            ArmTags();
            if (rc.PlacementLimitSec > 0f) LimitClock(rc.PlacementLimitSec - t, rc.PlacementLimitSec);
            if (grid) TapGrid();
            else if (v.drag != null && v.drag.Active) DragTag();
            else
            {
                // 접시 위의 소품도 마우스를 올리면 무엇인지 알려 준다
                if (tipUid == 0 && v.hoverUid != 0) { tipUid = v.hoverUid; tipX = v.mouseX; tipY = v.mouseY - 18f; }
                // 확대 중에는 앞줄을 가리켜도 설명이 뒷줄을 가리지 않게 한다.
                if (v.panZoom && tipUid != 0 && rc.layout.IsPlaced(tipUid))
                {
                    tipX = Edge + 200f;
                    tipY = ShelfY - 50f;
                }
                ItemTip();
            }
        }

        float shelfX, shelfW;

        /// <summary>그 자리가 배치 화면의 가방 위인가. 끌던 것을 여기 놓으면 가방으로 돌아간다. 위로 조금 벗어나도 받아 준다.</summary>
        public bool OverShelf(float x, float y) { return x >= shelfX && x < shelfX + shelfW && y >= ShelfY - 12f; }

        /// <summary>이 거래에 걸린 것들: 카운터, 환경, 봉인, 보스의 버릇. 하나씩 미끄러져 들어온다.</summary>
        float Notes(float x, float y, float t, BellRisk risk)
        {
            notes.Clear();
            string counter = ItemText.CounterNote(rc), env = ItemText.Env(rc);
            int special = 0;
            if (risk.BreakCost > 0)
            {
                string item = risk.FragileCount == 1 ? rc.bag.Find(risk.FragileUid).data.displayName
                    : "소품 " + risk.FragileCount + "개";
                notes.Add(item + " 파손   ·   의심 +" + risk.BreakCost);
                special++;
            }
            if (risk.RepeatCost > 0)
            {
                notes.Add(ItemText.Tags(risk.Repeated) + " 반복   ·   의심 +" + risk.RepeatCost);
                special++;
            }
            if (risk.WatchCost > 0)
            {
                notes.Add(ItemText.TagName(risk.Watched) + " 감시 발동   ·   의심 +" + risk.WatchCost);
                special++;
            }
            if (risk.RewindCost > 0)
            {
                notes.Add("되감기 사용   ·   의심 +" + risk.RewindCost);
                special++;
            }
            int charges = special;
#if RIGGEDSCALE_COMON
            if (v.promisedTag != ItemTag.None)
            {
                bool breaking = (rc.layout.TagsOnScale() & v.promisedTag) != 0;
                notes.Add(BossPledge.Name(v.promisedTag) + (breaking ? "   ·   지금 울리면 약속 위반" : " 없이 거래   ·   약속 중"));
                special++;
                if (breaking) charges++;
            }
#endif
            if (counter.Length > 0) { notes.Add(ItemText.Counter(rc.ActiveCounter) + "  " + counter); special++; }
            if (env.Length > 0) { notes.Add(env); special++; }
            if (rc.Terms.Changed)
            {
                string clause = BossClause();
                if (clause.Length > 0) { notes.Add("보스 조건   " + clause); special++; }
                if (rc.Terms.WatchedTag != ItemTag.None && risk.WatchCost == 0) { notes.Add(WatchClause()); special++; }
            }
            ItemText.BossNotes(rc, notes, pressureShown: rc.Terms.Action.Kind == BossActionKind.SuspicionPressure,
                repeatShown: risk.RepeatCost > 0, rewindShown: risk.RewindCost > 0);
            if (rc.CashDiscardedG > 0) { notes.Insert(special, "가방이 넘쳐 " + Money(rc.CashDiscardedG) + "를 버렸다"); special++; }
            for (int i = 0; i < notes.Count; i++)
            {
                float k = V3.Step(0.05f * i, 0.05f * i + 0.22f, t), was = g.Alpha(k);
                bool strong = i < special;
                float size = i < charges ? Fit(notes[i], PlateW - 24f, 20f) : 16f;
                float cw = HudFonts.Width(HudFont.Sans, notes[i], size) + 34f, cx = x - 30f * (1f - k), cy = y + i * 36f;
                g.Box(cx, cy, cw, 30f, Ink.Hex(0x150D0F, 0.80f), Ink.Hex(0x0C0709, 0.84f), 6f, 0f, default(Ink));
                g.Box(cx, cy, 4f, 30f, strong ? Ink.Hex(0xFF8A3C) : BrassDim, 2f);
                g.Text(notes[i], cx + 18f, cy + 15f, size, i < charges ? Warn : strong ? Ink.Hex(0xFFD9A8) : Muted);
                g.Alpha(was);
            }
            return y + notes.Count * 36f;
        }

        /// <summary>
        /// 평형계: 보스 쪽의 힘을 1로 보고 내 쪽의 힘이 얼마나 되는가. 3초 뒤의 기울기가 끝에 붙어 있을 때에도, 소품 하나마다 바늘이 움직인다.
        /// 가까워질 때마다 저울 앞에 말이 튀어나오고, 맞물리면 금빛이 된다.
        /// </summary>
        void BalanceMeter(float cx, float y, float half, float come, BellRisk risk)
        {
            PreviewResult p = rc.PreviewNow;
            const float bar = 14f;
            float fill = Slide(KeyFill, LockOn.Fill(p), 11f), x = cx + (fill - 1f) * half;
            int level = v.lockLevel;
            float since = v.clock - v.lockAt, flash = since >= 0f && since < 0.45f ? 1f - since / 0.45f : 0f;
            bool locked = level >= LockOn.Locked && !p.unstable;
            float was = g.Alpha(come);

            g.Shadow(cx - half - 6f, y - bar * 0.5f - 2f, half * 2f + 12f, bar + 6f, Black.Fade(0.65f), 12f, 12f);
            g.Box(cx - half, y - bar * 0.5f, half * 2f, bar, Ink.Hex(0x0E0809, 0.95f), Ink.Hex(0x241A1C, 0.95f), bar * 0.5f, 1.4f, locked ? Gold : BrassDim);
            // 맞는 자리: 허용 띠가 힘으로 얼마인가
            float band = p.bossTorque > 0f ? V3.Clamp(p.toleranceSx / p.bossTorque, 0.02f, 0.30f) * half : 8f;
            g.Box(cx - band, y - bar * 0.5f + 2f, band * 2f, bar - 4f, Green.Fade(locked ? 0.85f : 0.45f), Green.Light(0.6f).Fade(locked ? 0.85f : 0.45f), 4f, 0f, default(Ink));
            float from = cx - half + 3f;
            Ink warm = locked ? Gold : (level >= 2 ? Ink.Hex(0xFFB45A) : Ink.Hex(0xA9825A));
            if (x - from > 3f) g.Box(from, y - 2f, Math.Min(x, cx + half - 3f) - from, 4f, warm.Fade(0.75f), 2f);
            float nx = V3.Clamp(x, cx - half + 5f, cx + half - 5f);
            if (locked) g.Glow(cx, y, half * 0.6f, 34f, Gold.Fade(0.14f + 0.12f * V3.Sin(v.clock * 5f)));
            g.Glow(nx, y, 30f + 60f * flash, 26f + 40f * flash, warm.Fade(0.45f + 0.5f * flash));
            g.Box(nx - 3.5f, y - 13f, 7f, 26f, Ink.Mix(Ivory, Gold, locked ? 1f : 0.2f), warm, 3.5f, 1.2f, Black.Fade(0.7f));

            // 양 끝: 두 접시의 무게. 가운데 위: 3초 뒤
            g.Bend(bossAge < 1f ? RewardShow.Pop(bossAge + 0.02f) : 1f, 0f, cx - half - 60f, y);
            g.Text("보스 " + Kg(bossKg), cx - half - 14f, y, 19f, Ivory, Ivory, HudAlign.Right, HudFont.Sans, 3f, Black.Fade(0.9f), 1f);
            g.Bend(RewardShow.Pop(mineAge + 0.02f), 0f, cx + half + 60f, y);
            g.Text(Kg(Math.Max(0f, mineKg)) + " 나", cx + half + 14f, y, 19f, Ivory, Ivory, HudAlign.Left, HudFont.Sans, 3f, Black.Fade(0.9f), 1f);
            g.Straight();
            Ink told = p.unstable ? Red : locked ? Gold : Ivory;
            string then = p.unstable ? "자석 불안정   ·   붕괴 주의"
                : (rc.CountdownSteps != ScaleGeometry.Steps ? F1(rc.CountdownSteps * ScaleGeometry.Dt) : "3") +
                "초 뒤 예상   " + (p.LoadChanges ? Kg(p.finalKg) + "   ·   " : "") +
                GaugeText.Readout(p.theta30, rc.ToleranceDeg) + (p.magnetUncertain ? " ?" : "");
            bool hover = v.dropPreview.HasValue && v.drag != null && v.drag.Active && !v.drag.Carried;
            if (hover)
            {
                var move = v.dropPreview.Value;
                then = "여기에 놓으면   " + DropReading(move, out told) + "   ·   목표 " + F1(rc.ToleranceDeg) + "°";
            }
            else if (!p.unstable && Math.Abs(p.theta30) >= rc.boss.collapseDeg)
                then += "   ·   붕괴 주의";
            else if (swapIce == 0 && !locked && !p.unstable && !p.magnetUncertain && rc.Rush == null &&
                !PreviewBeam.InBand(p, rc.ToleranceDeg) && rc.CanRingBell(out _))
                then += p.theta30 > 0f ? "   ·   무게를 바깥쪽으로" : "   ·   무게를 안쪽으로";
            if (hover || rc.layout.placed.Count > 0)
                g.Text(then, cx, y - 25f, Fit(then, 2f * half + 110f, hover ? 22f : 18f), told, told, HudAlign.Center, HudFont.Sans, 3f, Black.Fade(0.9f), 1f);
            g.Alpha(was);
            if (level >= 2 && !p.unstable && risk.IfWeighed < 100 &&
                !risk.Inspection.Voids && !risk.Inspection.ForcedLift) LockWord(level, since);
        }

        /// <summary>한 단계 다가선 순간 저울 앞에 튀어나왔다 사라지는 말.</summary>
        void LockWord(int level, float t)
        {
            const float life = 1.05f;
            if (t < 0f || t > life) return;
            float cx = w * 0.5f, cy = h * 0.50f;
            bool locked = level >= LockOn.Locked;
            string word = level >= LockOn.DeadCenter ? "한가운데!" : locked ? "맞물렸다!" : level == 3 ? "거의 다 왔다" : "조금만 더";
            float was = g.Alpha(1f - V3.Step(life - 0.25f, life, t));
            if (v.panZoom)
            {
                if (v.drag == null || !v.drag.Active)
                    Chip(word, cx, ShelfY - 106f, locked ? 28f : 23f, locked ? Gold : Ivory, 0.10f, HudAlign.Center);
                g.Alpha(was);
                return;
            }
            if (locked)
            {
                float open = V3.Step(0f, 0.5f, t);
                g.Glow(cx, cy, 330f, 150f, Gold.Fade(0.55f * (1f - open)));
                g.Ring(cx, cy, 60f + 300f * open, 5f * (1f - open) + 0.5f, Gold.Fade(0.9f * (1f - open)));
            }
            g.Bend(RewardShow.Pop(t + 0.02f), 0f, cx, cy);
            if (locked) GoldText(word, cx, cy - 14f * V3.Step(0.3f, life, t), level >= LockOn.DeadCenter ? 78f : 68f, HudAlign.Center);
            else Caption(word, cx, cy - 14f * V3.Step(0.3f, life, t), level == 3 ? 42f : 34f, HudAlign.Center, level == 3 ? Ink.Hex(0xFFD9A0) : Ivory);
            g.Straight();
            g.Alpha(was);
        }

        /// <summary>요구한 금괴: 보이는 만큼 채워진다.</summary>
        void Ask(float x, float y, float aw)
        {
            int need = rc.Round.requiredBars, have = rc.VisibleBars;
            bool ok = have >= need;
            Panel(x, y, aw, ShelfH);
            g.Text("보여 줄 금괴", x + aw * 0.5f, y + 20f, 15f, Muted, HudAlign.Center);
            float t = Age(KeyReady, ok), pop = ok ? RewardShow.Pop(t + 0.02f) : 1f;
            g.Bend(pop, 0f, x + aw * 0.5f, y + 56f);
            string count = have + " / " + need;
            if (ok) GoldText(count, x + aw * 0.5f, y + 56f, 44f, HudAlign.Center);
            else g.Text(count, x + aw * 0.5f, y + 56f, 44f, Ivory, HudAlign.Center, HudFont.Black);
            g.Straight();
            // 금괴 칸: 여덟 개까지 두 줄
            int per = need > 4 ? (need + 1) / 2 : need;
            float bw = Math.Min(34f, (aw - 24f - (per - 1) * 5f) / per), bh = need > 4 ? 11f : 15f, x0 = x + aw * 0.5f - (per * bw + (per - 1) * 5f) * 0.5f, y0 = y + (need > 4 ? 84f : 89f);
            for (int i = 0; i < need; i++)
            {
                float bx = x0 + (i % per) * (bw + 5f), by = y0 + (i / per) * (bh + 4f);
                bool on = i < have;
                g.Box(bx, by, bw, bh, on ? Ink.Hex(0xFFDC7A) : Black.Fade(0.5f), on ? Ink.Hex(0xC98420) : Black.Fade(0.35f), 3f, 1.2f, on ? Ink.Hex(0xFFF0B0) : BrassDim);
            }
            g.Text(Money(rc.PromisedGold), x + aw * 0.5f, y + ShelfH - 14f, 15f, ok ? Gold : Muted, HudAlign.Center);
        }

        /// <summary>거래 종. 맞물리면 금빛으로 뛴다. 위에는 빠른 손의 남은 시간, 밑에는 포기.</summary>
        void BellBlock(float x, float y, float bw, BellRisk risk)
        {
            string why;
            bool can = rc.CanRingBell(out why), caught = can && risk.IfWeighed >= 100;
            var check = risk.Inspection;
            bool exposed = can && (check.Voids || check.ForcedLift);
            bool ready = can && !caught && !exposed && v.lockLevel >= LockOn.Locked;
            string caution = !can ? null : check.Voids ? "흔적 " + check.Trace + " · 즉시 파기"
                : risk.Minimum >= 100 ? "의심 100%  ·  적발"
                : caught ? "파손 시 적발"
                : risk.IfUnlevel >= 100 ? "기울기 실패 시 적발"
                : check.ForcedLift ? "흔적 " + check.Trace + " · 천 강제 공개"
                : risk.WatchCost + risk.RepeatCost + risk.RewindCost + risk.BreakCost > 0 ? "의심 최소 " + risk.IfWeighed + "%"
                : check.Threat == Raid.Lift ? (check.ReadTrick ? "천을 또 노린다!" : "천을 들춘다!") : null;
            float beat = ready ? 0.5f + 0.5f * V3.Sin(v.clock * 7f) : 0f;
            if (ready) g.Glow(x + bw * 0.5f, y + 46f, bw * 0.72f, 86f, Gold.Fade(0.22f + 0.30f * beat));
            if (ready) g.Bend(1f + 0.02f * beat, 0f, x + bw * 0.5f, y + 44f);
            Button(x, y, bw, 88f, "거래 종", caught || exposed ? Look.Red : ready ? Look.Gold : Look.Plain,
                HudAct.Bell, can, why ?? "", key: "Space", size: caution == null ? 32f : 28f,
                detail: caution, detailColor: ready ? Ink.Hex(0x411908) : caught || exposed ? Ivory : Warn);
            g.Straight();
            // 저울 위 폭주 소품의 수: 종에 붉은 불이 켜진다
            int rampage = WearFx.Dots(WearFx.RampageOnPan(rc));
            float pulse = 0.55f + 0.45f * WearFx.Pulse(v.clock);
            for (int i = 0; i < rampage; i++) g.Ring(x + 14f + i * 15f, y + 14f, 5f, 5f, Red.Fade(pulse));
            string reason;
            float fy = y + 96f, fw = bw;
            if (rc.Rush != null)
            {
                Button(x, fy, bw, 38f, "배치 초기화", Look.Quiet, HudAct.ResetRush, size: 18f);
                return;
            }
            int forfeit = ItemText.ForfeitCost(rc);
            if (rc.TrueEndingOn && rc.IsLastAct && rc.IsLastRoundOfAct)
            {
                fw = bw * 0.5f - 4f;
                Button(x, fy, fw, 38f, "기폭", Look.Red, HudAct.Detonate, rc.CanDetonate(out reason), reason ?? "", size: 18f);
                TwoStep(x + bw - fw, fy, fw, 38f, "포기 +" + forfeit, "정말?", HudAct.Forfeit, 0, "forfeit", 16f);
            }
            else TwoStep(x, fy, fw, 38f, "거래 포기  의심 +" + forfeit, "정말 포기  의심 +" + forfeit, HudAct.Forfeit, 0, "forfeit", 16f);
            float swift = rc.SwiftLeft;
            if (swift > 0f)
            {
                float sy = y - 24f;
                g.Text("빠른 손", x + bw - 40f, sy, 16f, Ink.Hex(0xFFD9A8), Ink.Hex(0xFFD9A8), HudAlign.Right, HudFont.Sans, 2.5f, Black.Fade(0.85f), 0f);
                g.Ring(x + bw - 20f, sy, 12f, 12f, Black.Fade(0.55f));
                g.Ring(x + bw - 20f, sy, 12f, 4f, Ink.Mix(Red, Gold, V3.Clamp01(swift * 2f)), 0f, 360f * swift);
            }
        }

        /// <summary>들고 있는 동안: 바깥 열일수록 무겁게 누른다.</summary>
        void ArmTags()
        {
            if (v.project == null || v.drag == null || !v.drag.Active) return;
            Xform pan = StagePose.Pan(1, 0f);
            for (int c = 0; c < ScaleGeometry.Columns; c++)
            {
                float arm = ScaleGeometry.ArmOfColumn(c);
                Vec2f p = v.project(pan.Point(new Vec3f(arm, StagePose.PanLocalY(-ScaleGeometry.PanDrop) + 0.004f, -0.135f)));
                g.Text("×" + F1(arm / ScaleGeometry.PanCenterX), p.x, p.y + 12f, 16f, Ivory, Ivory, HudAlign.Center, HudFont.Sans, 2.8f, Black.Fade(0.9f), 0f);
            }
        }

        /// <summary>끌고 가는 소품의 이름과, 놓을 수 없는 까닭.</summary>
        void DragTag()
        {
            ItemDef def = v.drag.Def;
            if (def == null) return;
            float x = v.mouseX + 22f, y = v.mouseY + 30f;
            bool bad = !string.IsNullOrEmpty(v.dragNote);
            string name = bad ? v.dragNote : def.displayName;
            float cw = HudFonts.Width(HudFont.Sans, name, 17f) + 24f;
            string turn = def.CanRotate ? "돌리기" : null;
            float extra = v.touch || turn == null || bad ? 0f : HudFonts.Width(HudFont.Sans, turn, 14f) + 42f;
            x = Math.Min(x, w - cw - extra - 12f);
            y = Math.Min(y, h - 30f);
            g.Box(x, y - 16f, cw + extra, 32f, Ink.Hex(bad ? 0x3A0F0E : 0x1B1213, 0.94f), Ink.Hex(bad ? 0x210808 : 0x0F090A, 0.96f), 8f, 1.3f, bad ? Red.Fade(0.8f) : Brass);
            g.Text(name, x + 12f, y, 17f, bad ? Ink.Hex(0xFFD9CF) : Ivory);
            if (extra > 0f)
            {
                KeyCap(def.CanRotate ? "R" : "F", x + cw - 4f, y - 11f, 24f, Gold);
                g.Text(turn, x + cw + 26f, y, 14f, Muted);
            }
        }

        /// <summary>손이 떨리는 저주: 배치할 시간이 얼마 남지 않았다.</summary>
        void LimitClock(float left, float total)
        {
            left = Math.Max(0f, left);
            float cx = v.panZoom && !SplitControls ? w - Edge - 714f : w * 0.5f;
            float cy = v.panZoom ? Edge + 42f : 206f, k = left / Math.Max(0.1f, total), beat = 1f - (left - (float)Math.Floor(left));
            Ink c = Ink.Mix(Red, Gold, k);
            g.Ring(cx, cy, 42f, 42f, Black.Fade(0.6f));
            g.Ring(cx, cy, 42f, 5f, c, 0f, 360f * k);
            g.Bend(1f + 0.18f * (1f - V3.Step(0f, 0.25f, beat)), 0f, cx, cy);
            g.Text(((int)Math.Ceiling(left)).ToString(), cx, cy, 46f, c, c, HudAlign.Center, HudFont.Black, 3f, Black, 0f);
            g.Straight();
        }

        // ───── 3초 ─────

        void Countdown()
        {
            if (rc.HasRaid && rc.Phase != CountdownPhase.RewindPlayback) GuardBar();
            if (rc.Phase == CountdownPhase.Inspection) { Inspection(); return; }
            float cx = w * 0.5f + 262f, cy = 118f;
            if (rc.Phase == CountdownPhase.RewindPlayback)
            {
                float k = 0.6f + 0.4f * V3.Sin(v.clock * 20f);
                cx = w * 0.5f;
                cy = h - 120f;
                g.Text("◀◀", cx, cy - 6f, 54f, Ice.Fade(k), Ice.Fade(k), HudAlign.Center, HudFont.Sans, 5f, Black.Fade(0.9f), 3f);
                Caption("되감는 중", cx, cy + 50f, 26f);
                return;
            }
            int steps = rc.CountdownSteps, step = rc.StepIndex, stamp = rc.StampStartStep;
            float dtStep = ScaleGeometry.Dt, left = Math.Max(0f, (steps - step) * dtStep), total = steps * dtStep;
            bool window = step >= stamp;
            float theta = Math.Abs(rc.CurrentThetaDeg), tol = rc.ToleranceDeg;
            var reading = rc.CurrentStamp;
            bool inside = !reading.Missed && !StampReading.Outside(theta, tol);

            // Sound captions follow the same cue gate as the audio sources.
            if ((v.captions || v.muted || v.volume == 0f) && v.clock - v.heardAt < 0.9f && v.heard.Length > 0)
            {
                const float size = 25f;
                float bw = HudFonts.Width(HudFont.Sans, v.heard, size) + 56f;
                g.Box(Edge, 44f, bw, 56f, Black.Fade(0.84f), 9f);
                g.Box(Edge + 14f, 56f, 4f, 32f, Ice, 2f);
                g.Text(v.heard, Edge + 29f, 72f, size, Ivory);
            }

            // 고리: 남은 시간. 마지막 토막이 도장 구간이다
            const float r = 78f;
            float done = step / (float)steps, from = 360f * stamp / steps;
            g.Ring(cx, cy, r + 5f, r + 5f, Black.Fade(0.62f));
            g.Ring(cx, cy, r, 9f, Ink.Hex(0x3B2A22, 0.9f));
            g.Ring(cx, cy, r, 9f, (window && !inside ? Red : Gold).Fade(window ? 0.55f : 0.35f), from, 360f - from);
            g.Ring(cx, cy, r, 9f, window ? (inside ? Gold : Red) : Ivory, 0f, 360f * done);

            float sec = left - (float)Math.Floor(left);
            if (!window)
            {
                // 3, 2, 1: 초가 바뀔 때마다 튀어나온다
                float t = 1f - sec;
                g.Bend(v.reduceMotion ? 1f : 1f + 0.35f * (1f - V3.Step(0f, 0.22f, t)), 0f, cx, cy);
                bool changedTime = steps == 270 || steps == 330;
                string time = changedTime ? F1((float)Math.Ceiling((steps - step) / 10.0) * .1f) : ((int)Math.Ceiling(left)).ToString();
                g.Text(time, cx, cy, changedTime ? 54f : 96f, Ivory, Ink.Hex(0xE8D3A8), HudAlign.Center, HudFont.Black, 6f, Black.Fade(0.92f), 4f);
                g.Straight();
            }
            else StampFace(cx, cy, steps, stamp, reading, inside);
            TiltHistory(cx, cy + r + 7f, reading, tol, inside);
            Events(Edge + 6f, h - (rc.HasRaid ? 174f : 74f));
            SleightBar(reading.Missed);
            RewindButton(w - Edge - 250f, h - 118f, 250f, !inside);
        }

        /// <summary>보스가 훑어본다: 걸리면 그 자리에서 말이 튀어나온다.</summary>
        void Inspection()
        {
            float t = rc.StateTime;
            // VoiceDirector owns the boss's one short line. The centre is for
            // the current action, not a competing quote or an early E prompt.
            var check = rc.InspectionAtBell;
            if (check.Voids)
                Caption("흔적 " + check.Trace + "  ·  *거래 파기*", w * .5f, h - 96f, 28f);
            else if (check.ForcedLift)
                Caption("흔적이 많아 *천이 벗겨진다*", w * .5f, h - 96f, 28f);
            else if (rc.CanDistract)
                Caption(v.touch ? "*시선 돌리기*  ·  금빛엔 *역공*" : "*F*로 방어  ·  금빛엔 *역공*", w * .5f, h - 96f, 28f);
            else if (!rc.HasRaid)
                Caption("보스가 *살핀다*", w * .5f, h - 96f, 34f);
            if (rc.Rush != null && !check.Voids) Caption("검사를 놓치면 *판돈을 잃는다*", w * 0.5f, h - 48f, 23f);
            else if (rc.Rush == null && rc.RoundIndex == 0 && !check.Voids && !check.ForcedLift && (!rc.HasRaid || rc.Defended))
                Caption("금빛 칸에서 " + (v.touch ? "*터치*" : "*E* 또는 *클릭*") + "  ·  성사하면 *+10G*", w * 0.5f, h - 48f, 23f);
            if (BossChoreography.Knocks(rc) && t > BossFx.KnockStartSec)
            {
                g.Bend(RewardShow.Pop(t - BossFx.KnockStartSec), 0f, w * 0.5f, h - 168f);
                g.Text("두드린다!  의심 +" + ItemText.Added(rc, rc.KnockAddNow), w * 0.5f, h - 168f, 40f, Ink.Hex(0xFFB0A0), Red, HudAlign.Center, HudFont.Black, 5f, Black.Fade(0.92f), 3f);
                g.Straight();
            }
            RewindButton(w - Edge - 250f, h - 118f, 250f, false);
        }

        /// <summary>3초 동안 일어나는 일.</summary>
        void Events(float x, float y)
        {
            float t = rc.StepIndex * ScaleGeometry.Dt;
            if (rc.CountdownModel.InTram(t)) { Caption("*전차*가 지나간다", x, y, 28f, HudAlign.Left); y -= 42f; }
            if (EnvView.ProbePressing(rc)) { Caption("청진기가 *누르고* 있다", x, y, 28f, HudAlign.Left); y -= 42f; }
            if (EnvView.CoverBurnedNow(rc)) { Caption("성화에 *천이 탔다*", x, y, 28f, HudAlign.Left); y -= 42f; }
            if (rc.ClothStripped) { Caption("보스가 *천을 벗겼다*", x, y, 28f, HudAlign.Left); }
        }

        /// <summary>되감기: 남아 있을 때만. 기울어 갈수록 다급하게 뛴다.</summary>
        void RewindButton(float x, float y, float bw, bool urgent)
        {
            if (!rc.CanRewind) return;
            float beat = urgent && !v.reduceMotion ? 0.5f + 0.5f * V3.Sin(v.clock * 22f) : 0f;
            if (urgent) { g.Glow(x + bw * 0.5f, y + 36f, bw * 0.75f, 80f, Ice.Fade(0.25f + 0.35f * beat)); g.Bend(1f + 0.035f * beat, 0f, x + bw * 0.5f, y + 36f); }
            Button(x, y, bw, 72f, "◀◀ 되감기", urgent ? Look.Red : Look.Plain, HudAct.Rewind, key: "R", size: 27f);
            g.Straight();
            int cost = ItemText.NextRewindCost(rc);
            string hint = cost > 0 ? "남은 " + rc.RewindLeft + "번  ·  의심 +" + cost : "남은 되감기 " + rc.RewindLeft + "번";
            Ink tint = cost > 0 ? Warn : Muted;
            g.Text(hint, x + bw * 0.5f, y + 90f, 15f, tint, tint, HudAlign.Center, HudFont.Sans, 2.5f, Black.Fade(0.85f), 0f);
        }
    }
}
