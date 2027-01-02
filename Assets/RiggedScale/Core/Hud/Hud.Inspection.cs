using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        static readonly Ink LedgerNight = Ink.Hex(0x130d11, .965f);
        static readonly Ink WatchYellow = Ink.Hex(0xFFDE55);
        const float SlipWidth = 452f, MeterWidth = 407f;

        void SlipText(string text, float x, float y, float room, float size, Ink ink, HudAlign align = HudAlign.Left,
            HudFont font = HudFont.Sans)
        {
            g.Text(text, x, y, Fit(text, room, size, font), ink, align, font);
        }

        void Paper(float x, float y, float width, float height, Ink edge)
        {
            g.Shadow(x, y + 5f, width, height, Black.Fade(.42f), 10f, 9f);
            g.Box(x, y, width, height, Ink.Hex(0x281b19,.96f), LedgerNight, 9f, 1.5f, edge);
        }

        static Ink Signal(InspectionStamp s) => s == InspectionStamp.Pass ? Green :
            s == InspectionStamp.Watch ? WatchYellow : Red;

        public static string PausedClock(RunController run) =>
            "멈춤   "+F2((run.CountdownSteps-run.StepIndex)*ScaleGeometry.Dt)+"초 남음";

        // Keep the goal and the two unsmoothed prices in place, including
        // during the timer, the instant of release and the result.
        void OpenCounter(CounterTable t)
        {
            bool intro = rc.State == DealState.DealIntro;
            bool placing = rc.State == DealState.Placement;
            float x = Edge, y = Edge;
            int quote = t.Value;
            Paper(x,y,SlipWidth,112f,Brass);
            g.Text("목표", x+18f,y+24f,19f,Muted);
            g.Text("저울값", x+216f,y+24f,19f,Muted);
            g.Box(x+196f,y+16f,1.5f,55f,BrassDim);
            SlipText(Money(t.Goal),x+17f,y+57f,166f,40f,GoldTop,HudAlign.Left,HudFont.Black);
            SlipText(Money(quote),x+215f,y+57f,200f,40f,quote > t.Goal ? Green : Ivory,HudAlign.Left,HudFont.Black);
            float length = rc.CountdownSteps * ScaleGeometry.Dt;
            string sec = rc.CountdownSteps == ScaleGeometry.Steps ? "3" : F1(length);
            string rule = sec + "초 안에 목표 초과. 검사선에 닿으면 " + (t.Spent ? "적발!" : "최후의 변명!");
            SlipText(rule,x+17f,y+92f,SlipWidth-32f,19f,Ivory);
            x = w-Edge-MeterWidth;
            int risk = t.Now;
            Ink col = Signal(t.Stamp);
            Paper(x,y,MeterWidth,112f,col.Fade(.8f));
            g.Text("의심",x+18f,y+28f,22f,Ivory);
            g.Text(risk + " / " + t.Line,x+85f,y+28f,33f,col,HudAlign.Left,HudFont.Black);
            g.Text("검사선 " + t.Line,x+MeterWidth-16f,y+28f,20f,Red,HudAlign.Right);
            const float bar = MeterWidth-36f;
            Bar(x+18f,y+52f,bar,13f,risk/(float)t.Line,col,col.Light(.62f));
            g.Box(x+18f+bar*t.WarningAt/t.Line,y+49f,3f,19f,WatchYellow);
            g.Box(x+15f+bar,y+48f,4f,21f,Red);
            g.Text("경고 " + t.WarningAt,x+18f,y+88f,18f,WatchYellow);
            SlipText(t.Spent ? "변명 사용 · 0/1" : "최후의 변명 1/1",x+103f,y+88f,145f,19f,t.Spent ? Muted : Ice);
            g.Text("빚  " + Money(rc.DebtG),x+MeterWidth-17f,y+88f,21f,Ivory,HudAlign.Right);

            if (t.Asking || t.Resuming)
            {
                if (rc.State==DealState.Countdown)
                    Chip(PausedClock(rc),x,149f,22f,Ice);
                if (t.Resuming) Reprieve(t);
                else PickWords(t);
                return;
            }
            if (intro)
            {
                WeightTags();
                Intro();
            }
            else if (placing)
            {
                bool carrying = v.drag != null && v.drag.Active;
                bool edit = v.editOffer || v.panZoom || carrying;
                Button(x,140f,148f,49f,edit ? "거래대로" : "가방 · 배치",Look.Plain,HudAct.EditOffer,!carrying,size:19f);
                Button(x+156f,140f,120f,49f,v.panZoom ? "전체" : "확대",Look.Plain,HudAct.PanView,key:"Z",size:19f);
                Button(x+284f,140f,81f,49f,"메뉴",Look.Quiet,HudAct.Pause,size:18f);
                if (edit) EditOffer(t);
                else
                {
                    shelfW = 0f;
                    if (t.Choice < 0) PickWords(t);
                    else
                    {
                        AnswerSlip(t);
                        WeightCards(t, false);
                    }
                }
            }
            else if (rc.State == DealState.Countdown) LiveClock(t);
            else OpenReceipt(t);
        }

        void PickWords(CounterTable t)
        {
            float y=h-203f, usable=w-2*Edge, left=Edge+20f, right=w-left;
            bool plea=t.Asking;
            Paper(Edge,y,usable,187f,plea ? Red : BrassDim);
            float split=w*.51f;
            string subject=plea ? "최후의 변명" : rc.boss.displayName;
            SlipText(subject+"    “"+t.Question+"”",left,y+31f,split-56f,28f,plea ? Warn : GoldTop,HudAlign.Left,HudFont.Serif);
            SlipText("약점 단서   "+CounterClaim.Hint(rc.boss.id),right,y+32f,w-split-48f,23f,Ice,HudAlign.Right);
            string earlier="앞말  "+CounterClaim.Source(t.Before)+"    ·    보이는 금괴 "+t.Shown+"개";
            if (t.Switched) earlier="이번 거래는 선택지로   ·   "+earlier;
            SlipText(earlier,left,y+67f,split-54f,20f,t.Switched ? Ice : Ivory);
            string hints=plea ? "약점 적중 + 모순 없음 + 금괴 수 일치    90 → 50    실패 시 적발" :
                "약점 -20 / +20     앞말·금괴 일치 -5  불일치 +30     생략 0";
            SlipText(hints,right,y+67f,w-split-46f,20f,plea ? Warn : Muted,HudAlign.Right);
            if (t.Typed)
            {
                Button(left,y+90f,usable-40f,79f,plea ? "최후의 변명 쓰기" : "직접 둘러대기",Look.Gold,
                    HudAct.WriteStory,!t.Sending,key:"Enter",size:27f,detail:t.Sending ? "답을 기다리는 중" : "한글 또는 영어로 한 문장");
                return;
            }
            int count=t.OptionCount;
            if (count==0) return;
            float bw=(usable-40f-(count-1)*12f)/count;
            for (int i=0;i<count;i++)
            {
                var score=t.Check(i);
                string note=plea ? score.Evidence : "의심 "+ClaimAmount(t,score)+"    "+score.Breakdown;
                Button(left+i*(bw+12f),y+89f,bw,81f,t.Sentence(i),Look.Plain,HudAct.Testimony,
                    a:i,key:(i+1).ToString(),size:24f,detail:note,detailColor:score.Persuaded ? Green : Warn);
            }
        }

        void Reprieve(CounterTable t)
        {
            float y=h-203f, left=Edge+22f, right=w-Edge-295f;
            Paper(Edge,y,w-Edge*2f,187f,Green);
            SlipText("“이번 한 번만 믿지.”    의심 90 → 50",left,y+39f,right-left-12,32f,Green);
            SlipText(t.Plea.Evidence,left,y+86f,right-left-12,24f,Ivory);
            string info=t.Checkup.Active ? t.Card.Name+"  "+t.WeightG+"g   ·   멈춘 자리에서 계속한다." :
                "거래는 멈춘 자리에서 계속된다.";
            SlipText(info+"    최후의 변명 0/1",left,y+137f,right-left-12,21f,Ice);
            Button(right,y+37f,266,112,"계속하기",Look.Gold,HudAct.ResumeDeal,key:"Enter",size:29f);
        }

        static string ClaimAmount(CounterTable t,ClaimScore claim)
        {
            int change=t.ClaimChange(claim);
            if (change==claim.Delta) return ClaimScore.Signed(change);
            return change==0 ? "0 유지" : (-change)+"→0";
        }

        static string ClaimReply(CounterTable t) => t.Claim.Persuaded
            ? "설득 "+ClaimAmount(t,t.Claim) : t.Claim.Answer;

        void AnswerSlip(CounterTable t)
        {
            var c = t.Claim;
            float x = Edge, y = 140f, pw = 351f;
            Ink color = !c.Spoken ? Muted : c.Persuaded ? Green : Red;
            Paper(x,y,pw,108f,color.Fade(.78f));
            SlipText(ClaimReply(t),x+14f,y+23f,148f,24f,color);
            string key = !c.Spoken ? "" : c.Hit ? CounterClaim.Word(rc.boss.id) + " 적중" : "약점 빗나감";
            SlipText(key,x+pw-14f,y+23f,148f,19f,Ice,HudAlign.Right);
            SlipText(c.Breakdown,x+14f,y+55f,pw-28f,19f,Ivory);
            string reply = !c.Spoken ? "“입이 무겁군.”" : c.Persuaded ?
                (rc.ActIndex == 0 ? "“이자라면 얘기가 다르지.”" : "“좋아. 그 말, 믿어 두지.”") :
                c.Goods > 0 ? "“금괴 수도 못 세나?”" : c.Story > 0 ? "“아까는 다른 소릴 했잖아.”" : "“내가 그 말을 믿을까?”";
            SlipText(reply,x+14f,y+86f,pw-28f,21f,GoldTop,HudAlign.Left,HudFont.Serif);
        }

        static string TestHint(Trick card, float heat, int line)
        {
            string at = F2(card.TestAt*ScaleGeometry.Dt) + "초 ";
            switch (card.Kind)
            {
                case TrickKind.Ice: return "690g   ·   초당 -" + TrickPlan.MeltPerSecond(heat) + "g";
                case TrickKind.Gem: return at + "돋보기   ·   의심 " + line;
                case TrickKind.Lead: return at + "두드림   ·   의심 +" + card.Penalty;
                case TrickKind.Hollow: return at + "기울임   ·   의심 +" + card.Penalty;
                case TrickKind.Magnet: return at + "쇠핀   ·   의심 +" + card.Penalty;
                default: return "한 방울 -40g   ·   의심 +" + card.Penalty;
            }
        }

        string ProtectionText(CounterTable t)
        {
            switch (t.Card.Kind)
            {
                case TrickKind.Ice: return "1초간 녹지 않음";
                case TrickKind.Lead: return "충격 완화 · 의심 +0";
                case TrickKind.Cloth: return "다음 낙수 차단";
                default: return "상한 -" + t.Card.PreventionFee + "G";
            }
        }

        string EvidenceText(CounterTable t)
        {
            var c = t.Checkup;
            if (c.Strikes == 0) return "";
            return t.Card.Evidence + (c.Strikes > 1 ? " " + c.Strikes + "회" : "") + " +" + c.Added;
        }

        string SignalText(CounterTable t, bool live)
        {
            var c = t.Checkup;
            if (c.Kind == TrickKind.Ice)
            {
                if (!live) return TestHint(c.Card,rc.Mods.meltRateMul,t.Line) + "   ·   녹다가 균형이 맞는 순간 멈춰라";
                int cold=c.Plan.ColdLeft(c.Sample);
                return cold>0 ? "냉각 중   "+F2(cold*ScaleGeometry.Dt)+"초 남음" :
                    "녹는 중   초당 -" + TrickPlan.MeltPerSecond(rc.Mods.meltRateMul) + "g   ·   " + (690-t.WeightG) + "g 빠짐";
            }
            string hit = EvidenceText(t);
            if (c.Protected) return (hit.Length>0 ? hit + "   ·   " : "") + c.Card.Action + " 완료";
            if (c.Resolved) return c.Strikes>0 ? hit : "수평 유지   ·   이음새를 숨겼다";
            if (c.TestingTilt)
                return "1도 이상   " + F2(c.Tilted*ScaleGeometry.Dt) + " / 0.18초   ·   이음새가 벌어지면 +" + c.Card.Penalty;
            string when = F2(c.Until*ScaleGeometry.Dt) + "초 뒤 ";
            switch (c.Kind)
            {
                case TrickKind.Gem: return when + "돋보기에 기포가 보이면 의심 " + t.Line;
                case TrickKind.Lead: return when + "두드린다   ·   심이 울리면 +" + c.Card.Penalty;
                case TrickKind.Hollow: return when + "기울인다   ·   1도 이상 0.18초면 +" + c.Card.Penalty;
                case TrickKind.Magnet: return when + "쇠핀이 붙으면 당김 증가   ·   의심 +" + c.Card.Penalty;
                default: return (c.Strikes>0 ? hit + "   ·   " : "") + when + "한 방울 -40g   ·   의심 +" + c.Card.Penalty;
            }
        }

        void WeightCards(CounterTable t, bool live)
        {
            var c = t.Checkup;
            bool active = c.Active;
            float height = active ? 162f : 210f, y=h-height-16f, span=w-2f*Edge;
            bool danger = live && c.Warning;
            Paper(Edge,y,span,height,danger ? WatchYellow : BrassDim);
            float go = Math.Min(266f,w*.198f), left=Edge+14f, right=w-Edge-go-14f;
            float space=right-left-14f;
            if (!active)
            {
                string title = live ? "투입하는 순간부터 검사까지 센다" : "속임수 한 가지   ·   종을 친 뒤에도 투입 가능";
                if (t.OpeningSupport)
                    title=live ? "받침이 빠지기까지 "+F2((CounterTable.SupportSteps-rc.StepIndex)*ScaleGeometry.Dt)+"초   ·   지금 하나 걸어라" :
                        "한 가지 선택   ·   종을 쳐도 받침이 0.75초 버틴다";
                SlipText(title,
                    left+3f,y+24f,space-242f,22f,GoldTop);
                SlipText("금괴 " + rc.VisibleBars + " / " + rc.Round.requiredBars + "    배치 의심 +" + t.StockCost,
                    right-16f,y+24f,239f,19f,Muted,HudAlign.Right);
                float bw=(space-20f)/3;
                for (int i=0;i<Trick.Count;i++)
                {
                    var kind=(TrickKind)(i+1);
                    var spec=Trick.Of(kind);
                    bool sale=t.ForSale(kind);
                    string name=spec.Name+"  +"+spec.Gold+"G   의심 +"+t.Price(kind);
                    Button(left+(i%3)*(bw+10f),y+44f+(i/3)*80f,bw,72f,name,Look.Plain,HudAct.TrickCard,
                        sale && t.CanPlay,sale ? "투입 마감" : "봉인 중",i+1,key:(i+1).ToString(),size:22f,
                        detail:sale ? TestHint(spec,rc.Mods.meltRateMul,t.Line) : "봉인 중",
                        detailColor:!sale ? Muted : t.WithCard(kind)>=t.Line ? Red : Ice,press:live);
                }
            }
            else
            {
                float bw=Math.Min(266f,space*.29f), room=space-bw-22f;
                string weight=t.WeightG+"g"+(t.PullG>0 ? "   당김 +"+t.PullG+"g" : "");
                string top=c.Card.Name+"   "+weight+"    ·    최대 +"+(c.Card.Gold-c.Fee)+"G    의심 +"+t.CardCost;
                SlipText(top,left+6f,y+32f,room,24f,GoldTop);
                string signal=SignalText(t,live);
                Ink ink=c.Strikes>0 && !c.Protected ? Red : c.Protected ? Green : danger ? WatchYellow : Ivory;
                SlipText((danger ? "!   " : "")+signal,left+6f,y+79f,room,28f,ink);
                string hand=live ? "목표를 넘긴 순간 직접 멈추기   ·   시간 초과 0G" :
                    "검사 예고 때 방어   ·   남은 시간이 절반이면 멈추기";
                SlipText(hand,left+6f,y+126f,room,20f,Ice);
                string label=c.Protected ? "대응 완료" : c.Resolved ? "검사 종료" : c.Card.Action;
                string price=c.Protected ? c.Card.Action : c.Resolved ? "대응 마감" : ProtectionText(t);
                if (!live)
                {
                    float x=left+space-bw;
                    g.Box(x,y+24f,1f,height-48f,BrassDim);
                    SlipText(c.Card.Action,x+bw*.5f,y+59f,bw-10f,25f,Ice,HudAlign.Center);
                    SlipText(price,x+bw*.5f,y+104f,bw-10f,21f,Ivory,HudAlign.Center);
                }
                else Button(left+space-bw,y+15f,bw,height-30f,label,t.CanProtect ? Look.Gold : Look.Plain,
                    HudAct.Protect,t.CanProtect,"검사 예고 때 한 번",key:"C",size:26f,detail:price,press:true);
            }
            if (!live)
            {
                bool can = rc.CanRingBell(out var reason);
                string preview = t.Value > t.Goal ? "지금 " + Money(t.Value) + "   ·   의심 " + t.Now :
                    (t.OpeningSupport ? "0.75초 안에 투입" : !active ? "나중에 투입" : "저울값 확인");
                Button(right,y+15f,go,height-30f,"종 치기",Look.Gold,HudAct.Bell,can,reason,key:"Space",size:32f,
                    detail:can ? preview : "가방에서 금괴 추가");
            }
            else StopButton(t,right,y+15f,go,height-30f);
        }

        void EditOffer(CounterTable t)
        {
            bool grid = v.drag != null && v.drag.Carried;
            float left = Edge, y = ShelfY, right = w-Edge;
            const float ask = 150f, go = 190f;
            Ask(left,y,ask);
            Button(right-go,y,go,ShelfH,"배치 완료",Look.Gold,HudAct.EditOffer,
                v.drag == null || !v.drag.Active,key:"Space",size:24f,detail:"의심 +" + t.StockCost);
            float room = right-left-ask-go-24f;
            int slots = ShelfSlots;
            float size = Math.Min(106f,(room-24f-7f*(slots-1))/slots);
            shelfW = size*slots+7f*(slots-1)+24f;
            shelfX = left+ask+12f+(room-shelfW)*.5f;
            Panel(shelfX,y,shelfW,ShelfH);
            BagGrid(shelfX+12f,y+(ShelfH-size)*.5f,size,7f,slots,BagUse.Place);
            if (!grid && (v.drag == null || !v.drag.Active))
            {
                JobPanel(right,205f,195f);
                Button(Edge,141f,158f,48f,"거래 포기",Look.Quiet,HudAct.Forfeit,size:18f);
            }
            string load = "놓은 무게 " + Kg(rc.PreviewNow.startKg) + "    ·    " +
                GaugeText.Readout(rc.PreviewNow.theta30,rc.ToleranceDeg) + "    ·    흔적 " + rc.TraceSumNow;
            if (v.dropPreview.HasValue)
            {
                var move = v.dropPreview.Value;
                load = "놓으면 " + Kg(move.Preview.startKg) + "    ·    " + GaugeText.Readout(move.Preview.theta30,rc.ToleranceDeg);
            }
            Caption(load,w*.5f,y-28f,21f);
            if (grid) TapGrid();
            else if (v.drag != null && v.drag.Active) DragTag();
            else
            {
                if (tipUid == 0 && v.hoverUid != 0) { tipUid = v.hoverUid; tipX = v.mouseX; tipY = v.mouseY-18f; }
                ItemTip();
            }
        }

        void LiveClock(CounterTable t)
        {
            if (rc.Phase == CountdownPhase.RewindPlayback)
            {
                Caption("되감는 중",w*.5f,h-100f,32f);
                return;
            }
            int left = rc.CountdownSteps-rc.StepIndex;
            float x = w-Edge-MeterWidth;
            Paper(x,140f,MeterWidth,86f,BrassDim);
            SlipText(F2(left*ScaleGeometry.Dt)+"초",x+18f,181f,166f,40f,left<55 ? Red : Ivory,HudAlign.Left,HudFont.Black);
            string mark = !t.Running ? "검사 준비" : t.CanStop ? "멈추기 가능" : "바늘을 봐";
            SlipText(mark,x+MeterWidth-15f,181f,155f,22f,t.CanStop ? Green : Gold,HudAlign.Right);
            if (rc.CanRewind) Button(Edge,141f,171f,52f,"되감기 " + rc.RewindLeft,Look.Quiet,HudAct.Rewind,key:"R",size:20f);
            WeightCards(t,true);
            if (rc.HasRaid)
            {
                string reach = rc.Defended ? "시선을 돌렸다" : t.GuardCost > 0 ? "손을 놓침   ·   의심 +"+t.HandCost :
                    "손이 닿기까지 "+F2(Math.Max(0,rc.StrikeStep-rc.StepIndex)*ScaleGeometry.Dt)+"초   ·   놓치면 +"+t.HandCost;
                if (rc.CanDistract)
                    Button(Edge,206f,315f,78f,"시선 돌리기",rc.CounterNow ? Look.Gold : Look.Plain,HudAct.Distract,
                        key:"F",size:23f,detail:reach,press:true);
                else Chip(reach,Edge,239f,20f,rc.Defended ? Green : t.GuardCost>0 ? Red : Warn);
            }
        }

        void StopButton(CounterTable t, float x, float y, float width, float height)
        {
            bool open = t.CanStop;
            string label = open ? "멈추기" : t.Running ? F2(Math.Max(0,t.StopFrom-rc.StepIndex)*ScaleGeometry.Dt)+"초 뒤" : "준비";
            bool safe = t.Now<t.Line && t.Value>t.Goal;
            Button(x,y,width,height,label,safe ? Look.Gold : Look.Red,HudAct.StopScale,open,key:"Space",size:36f,
                detail:open ? Money(t.Value)+(safe ? "  지금!" : t.Now>=t.Line ? "  적발" : "  미달") : "직접 멈춰야 성사",press:true);
        }

        void OpenReceipt(CounterTable t)
        {
            var r = rc.Result;
            if (r == null) return;
            bool caught = t.Stamp == InspectionStamp.Expose, paid = r.outcome == DealOutcome.Success;
            bool watch = t.Stamp == InspectionStamp.Watch;
            Ink col = !paid && !caught ? Warn : Signal(t.Stamp);
            string stamp = caught ? "EXPOSE" : !paid ? "무산" : watch ? "의심" : "통과";
            float x = Edge+181f, y = h*.38f;
            float age = rc.SinceVerdict;
            float pop = v.reduceMotion ? 1f : 1f + .12f*(1f-V3.Step(0f,.16f,age));
            g.Bend(pop,-5f,x,y);
            g.Box(x-160f,y-56f,320f,112f,LedgerNight,LedgerNight,5f,5f,col);
            g.Box(x-152f,y-48f,304f,96f,default,default,3f,1.4f,col);
            g.Text(stamp,x,y,67f,col,HudAlign.Center,HudFont.Black);
            g.Straight();
            string fall = t.Rejected ? "변명이 들켰다" : t.Reason==StopReason.Found ? t.Card.Evidence :
                t.Reason==StopReason.Timeout ? "시간 초과 · 멈추지 않았다" :
                t.Reason==StopReason.Tilt ? "저울 붕괴" : t.Reason==StopReason.Pass ? "거래 포기" :
                caught ? "검사선 도달" : !paid ? "금액 미달" : watch ? "다음 검사를 강화한다" : "놈을 속였다";
            Chip(fall,x,y+97f,22f,caught || !paid ? Red : col,.16f,HudAlign.Center);
            y = h-228f;
            Paper(Edge,y,w-Edge*2f,212f,col);
            x = Edge+22f;
            float button = w-Edge-268f, wide = button-x-25f;
            string amount = t.Value>t.Goal ? " > " : t.Value==t.Goal ? " = " : " < ";
            string reason = (t.Reason==StopReason.Player ? "멈춤 " : "종료 ") + F2(t.Stopped*ScaleGeometry.Dt) +
                "초    ·    저울 " + Money(t.Value) + amount + "목표 " + Money(t.Goal) +
                "    ·    의심 " + t.Now + (caught ? (t.Now == t.Line ? " = " : " > ") : " < ") + "검사선 " + t.Line;
            SlipText(reason,x,y+32f,wide,29f,col);
            string sum = "시작 "+t.Opening;
            if (t.StockCost>0) sum+="   ·   배치 +"+t.StockCost;
            sum+="   ·   말 "+ClaimScore.Signed(t.ClaimChange(t.Claim));
            if (t.Card.Kind != TrickKind.None) sum+="   ·   "+t.Card.Name+" +"+t.CardCost;
            if (t.GuardCost>0) sum+="   ·   검사 +"+t.GuardCost;
            if (t.Checkup.Strikes>0) sum+="   ·   "+EvidenceText(t);
            if (t.Plea.LastChance) sum+="   ·   변명 90 → 50";
            SlipText(sum,x,y+74f,wide,22f,Ivory);
            string proof=t.AnsweredHere ? "최후의 변명    "+t.Plea.Evidence : ClaimReply(t)+"    "+t.Claim.Breakdown;
            if (!t.AnsweredHere && t.Card.Kind!=TrickKind.None)
                proof+="    ·    "+(t.CardStep<0 ? "종 치기 전 투입" : F2(t.CardStep*ScaleGeometry.Dt)+"초에 투입");
            if (t.Checkup.Protected) proof+="   ·   "+F2(t.Checkup.Plan.ProtectedAt*ScaleGeometry.Dt)+"초 "+t.Card.Action+
                (t.Checkup.Fee>0 ? "  상한 -"+t.Checkup.Fee+"G" : "");
            if (t.Checkup.Active) proof+="   ·   "+t.WeightG+"g"+(t.PullG>0 ? "  당김 +"+t.PullG+"g" : "");
            SlipText(proof,x,y+109f,wide,20f,Muted);
            g.Box(x,y+136f,wide,1f,BrassDim);
            string status = paid ? "받은 돈 "+Money(r.payoutG)+"    빚 "+Money(t.DebtBefore)+" → "+Money(rc.DebtG) : "받은 돈 0G";
            if (!caught && rc.HasNextDeal) status+="    다음 판돈 "+Money(t.Goal)+" → "+Money(rc.NextPromisedGold);
            if (watch) status+="    다음 손 놓치면 +20";
            SlipText(status,x,y+171f,wide,25f,GoldTop);
            bool can = rc.StateTime >= HudCommands.VerdictGuardSec;
            Button(button,y+112f,248f,81f,caught ? "결말 보기" : rc.IsLastRoundOfAct ? "정산하기" : "정비하기",
                caught ? Look.Red : Look.Gold,HudAct.Confirm,can,key:"Enter",size:26f);
            if (rc.CanRewind) Button(button,y+19f,248f,78f,"다시 맞추기",Look.Plain,HudAct.Rewind,key:"R",size:23f);
#if RIGGEDSCALE_COMON
            else if (v.canTalk) Button(button,y+19f,248f,78f,"담판하기",Look.Plain,HudAct.Parley,can,key:"T",size:23f);
#endif
        }
    }
}
