using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 스크린샷 모드. 빌드한 플레이어를 `-rs-capture 폴더`로 실행하면 첫 거래를 정해진 순서로 진행하고,
    /// 이어서 2단계의 보스 네 명과 정산, 작은 창을 차례로 보여 주면서 화면을 PNG로 저장하고 끝낸다.
    /// 사람 손 없이 지금 화면이 어떻게 보이는지 남기려고 쓴다.
    /// 인자가 없으면 아무 일도 하지 않는다. 판정과 규칙은 건드리지 않고, 공개된 조작만 부른다.
    /// </summary>
    public sealed class CaptureDirector : MonoBehaviour
    {
        const string Arg = "-rs-capture";
        /// <summary>스크린샷 모드로 켰는가.</summary>
        public static bool Requested { get { return Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0; } }
        const float TimeoutSec = 1500f;
        const int DialShotStep = 16;        // 금괴만 올린 3초에서 약 5°인 순간 (24스텝에 10°를 넘어 무너진다)

        string dir;
        PrototypeGame game;
        int shots, missing, wordless, unseen;
        float started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != Arg) continue;
                // 가상 화면에는 창 포커스가 없다. 포커스가 없어도 게임 루프가 돌게 한다.
                Application.runInBackground = true;
                Debug.Log("[캡처] 스크린샷 모드 시작: " + args[i + 1]);
                var director = new GameObject("CaptureDirector").AddComponent<CaptureDirector>();
                director.dir = args[i + 1];
                return;
            }
        }

        void Update()
        {
            if (Time.realtimeSinceStartup - started < TimeoutSec) return;
            Debug.LogError("[캡처] 시간 초과. 찍은 장수 " + shots);
            Application.Quit(2);
        }

        IEnumerator Start()
        {
            started = Time.realtimeSinceStartup;
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(Path.Combine(dir, "jpg"));
            Screen.SetResolution(1280, 720, false);

            while (game == null || game.Run == null)
            {
                game = FindFirstObjectByType<PrototypeGame>();
                yield return null;
            }
            game.IgnoreFocus = true;        // 가상 화면에는 창 포커스가 없다
            RunController rc = game.Run;
            Debug.Log("[캡처] 게임을 찾았다. 상태 " + rc.State);
            string why;

            // 1. 거래 소개: 보스의 오른손이 첫 추를 접시로 옮기는 중
            yield return Until(() => rc.State != DealState.DealIntro || BossChoreography.WeightProgress(rc, 0) >= 0.5f);
            bool introShot = rc.State == DealState.DealIntro && BossChoreography.WeightProgress(rc, 0) < 1f;
            if (introShot) yield return Shot("01-intro-boss-hand");
            yield return Until(() => rc.State == DealState.Placement);

            // 2. 드래그: 금괴 하나를 놓고, 둘째 금괴를 가로로 돌려 접시 위로 끌고 있다 (초록 고스트)
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            ItemInstance bar = FirstInBag(rc, PrototypeContent.FakeGold);
            game.Drag.Begin(bar.uid);
            game.Drag.Rotate();
            game.PointerOverride = game.PanScreenPoint(1.5f, 2f);
            yield return null;
            yield return null;
            yield return Shot("02-drag-ghost");
            game.PointerOverride = null;
            if (!game.Drag.DropAt(1, 2, out why)) Fail("금괴를 놓지 못했다: " + why);

            // 50. 반투명 예측 빔: 납 없이 금괴만 올려 3초 뒤 자세가 허용 띠 밖(붉은빛)이다
            yield return null;
            yield return null;
            Debug.Log("[캡처] 예측 빔(금괴만): 보임 " + game.PreviewBeamVisible + ", θ*(3.0) " + rc.PreviewNow.theta30.ToString("0.00") + "°, 그린 각도 "
                + game.PreviewBeamDeg.ToString("0.00") + "°, 띠 안 " + PreviewBeam.InBand(rc.PreviewNow, rc.ToleranceDeg) + ", 반투명 " + game.PreviewBeamTranslucent);
            if (!game.PreviewBeamVisible) Fail("배치 중인데 예측 빔이 보이지 않는다");
            yield return Shot("50-preview-beam");

            // 3. 실패와 붕괴 연출: 납 없이 금괴만 올리고 종을 친다
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);

            // 51~52. 저울 시각: 3초 도중의 바늘과 눈금판, 흔들림 표시, 아래 게이지의 글. 같은 순간을 800×450 창에서도 찍는다
            // 금괴만 올리면 0.24초(24스텝) 만에 10°를 넘어 무너진다. 화면 시간에 맡기면 놓치므로 게임 시간을 멈추고 스텝을 직접 넘긴다
            game.HoldTime = true;
            for (int i = 0; i < 2000 && rc.State == DealState.Countdown && !(rc.Phase == CountdownPhase.Running && rc.StepIndex >= DialShotStep); i++)
                rc.Tick(ScaleGeometry.Dt);
            if (rc.State != DealState.Countdown) Fail("3초가 " + DialShotStep + "스텝 전에 끝났다");
            yield return null;
            yield return null;
            Debug.Log("[캡처] 눈금판: 스텝 " + rc.StepIndex + ", 바늘 " + game.NeedleDeg.ToString("0.00") + "° (" + GaugeText.Readout(game.NeedleDeg) + "), 흔들림 "
                + game.Swing.minDeg.ToString("0.00") + "° ~ " + game.Swing.maxDeg.ToString("0.00") + "°, 표시 보임 " + game.SwingMarksVisible
                + ", 구역 " + ScaleDial.ZoneOf(game.NeedleDeg, rc.ToleranceDeg, rc.boss.collapseDeg)
                + ", 바늘 끝 이동 " + ScaleDial.TipShiftPx(game.NeedleDeg, Screen.height, game.FxFovDeg).ToString("0.0") + "픽셀");
            yield return Shot("51-scale-dial-countdown");
            Screen.SetResolution(800, 450, false);
            for (int i = 0; i < 6; i++) yield return null;
            Debug.Log("[캡처] 눈금판(800×450): 바늘 끝 이동 " + ScaleDial.TipShiftPx(game.NeedleDeg, Screen.height, game.FxFovDeg).ToString("0.0") + "픽셀, 시야각 "
                + game.FxFovDeg.ToString("0.0") + "°");
            yield return Shot("52-scale-dial-800x450");
            Screen.SetResolution(1280, 720, false);
            for (int i = 0; i < 6; i++) yield return null;
            game.HoldTime = false;

            // 도장 직후 0.08초 멈추고 0.5초 동안 0.3배속이라, 파편이 떨어진 모습은 0.9초쯤에 보인다
            yield return Until(() => rc.State == DealState.CollapseJudge && rc.StateTime >= 0.9f);
            yield return Shot("03-collapse-fail");
            rc.RequestRewind();
            yield return Until(() => rc.State == DealState.Placement);

            // 4. 기준 해 배치와 프리뷰
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            yield return Settle();
            Debug.Log("[캡처] 예측 빔(기준 해): 보임 " + game.PreviewBeamVisible + ", θ*(3.0) " + rc.PreviewNow.theta30.ToString("0.00") + "°, 그린 각도 "
                + game.PreviewBeamDeg.ToString("0.00") + "°, 띠 안 " + PreviewBeam.InBand(rc.PreviewNow, rc.ToleranceDeg));
            yield return Shot("04-placement-preview");

            // 5. 보스 검사, 도장, 성사
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State != DealState.Countdown || rc.Phase != CountdownPhase.Inspection || rc.StateTime >= 0.45f);
            yield return Shot("05-inspection");
            yield return Until(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 265));
            yield return Shot("06-stamp");
            yield return Until(() => rc.State == DealState.CollapseJudge && rc.StateTime >= 0.75f);
            Debug.Log("[캡처] 판정 화면(성사): 바늘 " + game.NeedleDeg.ToString("0.00") + "°, 아래 게이지 " + game.GaugeDeg.ToString("0.00") + "° ("
                + GaugeText.Readout(game.GaugeDeg) + "), 판정이 본 마지막 각도 " + (rc.Result != null ? rc.Result.finalDeg.ToString("0.00") : "?") + "°, 판정 표시 "
                + game.DialVerdictVisible + ", 구역 흐림 " + game.DialZonesDimmed);
            yield return Shot("07-success-take");
            yield return Until(() => rc.Result != null && rc.Result.committed);
            yield return Settle(0.3f);
            yield return Shot("55-success-feats");
            rc.ConfirmResult();
            yield return Until(() => rc.State == DealState.Maintenance && rc.StateTime >= 1.2f);
            yield return Settle();
            yield return Shot("08-maintenance");
            // 54. 전리품을 고른 뒤의 상점
            if (!rc.LootOpen) Fail("성사했는데 전리품이 없다");
            else if (!rc.TryPickLoot(0, out why)) Fail("전리품을 고르지 못했다: " + why);
            yield return Settle();
            yield return Shot("54-shop");

            // 6. 일시정지 메뉴
            game.Pause.SetUser(true);
            yield return Settle();
            yield return Shot("09-pause-menu");
            // 53. 음소거를 켠 일시정지 메뉴를 작은 창(800×450)에서: 음소거 버튼이 글과 색으로 상태를 적는다. 설정은 찍은 뒤 되돌린다
            float volumeBefore = game.SoundVolume;
            bool mutedBefore = game.SoundMuted;
            game.SetSound(0.4f, true);
            Screen.SetResolution(800, 450, false);
            for (int i = 0; i < 6; i++) yield return null;
            Debug.Log("[캡처] 일시정지 메뉴(음소거): " + SoundSettings.VolumeText(game.SoundVolume, game.SoundMuted) + ", 버튼 " + SoundSettings.MuteButtonText(game.SoundMuted)
                + ", 글자색 대비(계산) " + SoundSettings.Contrast(SoundSettings.MutedTextRgb, SoundSettings.PausePanelRgb).ToString("0.00") + ":1");
            yield return Shot("53-pause-muted-800x450");
            Screen.SetResolution(1280, 720, false);
            for (int i = 0; i < 6; i++) yield return null;
            game.SetSound(volumeBefore, mutedBefore);
            game.Pause.SetUser(false);

            if (!introShot)
            {
                // 첫 프레임이 길어 거래 소개를 놓쳤으면 둘째 거래의 소개를 찍는다
                rc.NextDeal();
                yield return Until(() => rc.State != DealState.DealIntro || BossChoreography.WeightProgress(rc, 0) >= 0.5f);
                yield return Shot("01-intro-boss-hand");
            }

            yield return Stage2(game, rc);

            // 66~67. 악마의 정비에서 빈 틀을 고른 채 봉인을 하나 뜯는다. 납은 처음부터, 얼음은 뜯은 뒤에 심기 안내가 보인다.
            game.NewRun();
            rc = game.Run;
            rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.IceHeat)] = 3;
            rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.Magnetic)] = 2;
            rc.bag.Add(rc.FindDef(PrototypeContent.Magnet));
            rc.DebugJumpToAct(4);
            yield return Until(() => rc.State == DealState.Placement);
            if (!rc.Forfeit() || !rc.ConfirmResult()) Fail("악마의 정비에 들어가지 못했다");
            SkipSearch(rc);
            game.SelectInBag(FirstInBag(rc, PrototypeContent.FakeGold).uid);
            yield return Settle();
            yield return Shot("66-devil-sealed-pair");
            if (!rc.TryUnseal(out why)) Fail("봉인을 뜯지 못했다: " + why);
            if (rc.NextSealedTags != ItemTag.Magnetic) Fail("자성 봉인만 남아야 한다");
            float unsealedAt = rc.StateTime;
            yield return Until(() => rc.StateTime >= unsealedAt + 0.3f);
            yield return Shot("67-devil-unsealed-pair");

            yield return ActSweep();

            Debug.Log("[캡처] 화면: 셰이더 " + (game.HudSupported ? "사용" : "못 씀") + ", 마지막 장의 조각 " + game.HudQuads + "개, 글꼴에 없던 글자 " + missing + "개");
            if (!game.HudSupported) Fail("화면 셰이더를 쓰지 못한다");
            if (missing > 0) Fail("글꼴에 없는 글자가 있다");
            Debug.Log("[캡처] 글이 거의 없는 그림 " + wordless + "장, 글이 가려진 그림 " + unseen + "장");
            if (wordless > shots / 4) Fail("글과 단추가 그려지지 않는다");
            if (unseen > 0) Fail("그린 글이 찍은 그림에 보이지 않는다");
            Debug.Log("[캡처] 끝. " + shots + "장을 " + dir + "에 저장했다");
            Application.Quit(0);
        }

        /// <summary>2단계: 디버그 건너뛰기로 보스 네 명을 차례로 찍는다. 규칙은 공개된 조작만 부른다.</summary>
        IEnumerator Stage2(PrototypeGame game, RunController rc)
        {
            string why;

            // 10. 액트 2 맹인 감정사: 지하실에서 청진기가 접시를 누르는 순간
            rc.DebugJumpToAct(1);
            rc.DebugForceCounter();
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 2, 0, false);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 1, 0, false);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 0, 0, false);
            rc.bag.cashG = 100;
            if (!rc.TryPlace(Bag.CashUid(0), 0, 2, false, 1, out why)) Fail("현금 자루를 놓지 못했다: " + why);
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 150));
            yield return Shot("10-basement-stethoscope");
            yield return Until(() => rc.Result != null && rc.Result.committed);
            yield return null;
            yield return Shot("11-basement-result");

            // 12. 액트 3 밀수선장: 배치 화면. 선실 등불이 멈춘 위상을 보여 주고 방이 기울어 있다
            rc.bag.cashG = 600;
            rc.DebugJumpToAct(2);
            rc.DebugForceCounter();
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 2, 0, false);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 2, 0, false);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 1, 0, false);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 0, 0, false);
            Put(rc, rc.bag.Add(rc.FindDef(PrototypeContent.Magnet)), 0, 2, false);
            yield return Settle();
            yield return Shot("12-ship-placement-boards");
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 120));
            yield return Shot("13-ship-countdown");
            yield return Until(() => rc.Result != null && rc.Result.committed);

            // 14. 액트 4 광신도: 성화에 천이 타서 숨긴 납이 드러난 순간
            rc.DebugJumpToAct(3);
            rc.DebugForceCounter();
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, rc.bag.Add(rc.FindDef(PrototypeContent.Cloth)), 0, 0, false);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 2, 0, false);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 2, 0, false);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 0, 2, true);
            Put(rc, GiveBar(rc, PrototypeContent.Lead), 0, 2, true);
            Put(rc, rc.bag.Add(rc.FindDef(PrototypeContent.Lead)), 1, 0, false);
            yield return Settle();
            yield return Shot("14-zealot-placement-cloth");
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 175));
            yield return Shot("15-holy-fire-cloth-burned");
            yield return Until(() => rc.Result != null && rc.Result.committed);

            // 16. 액트 5 악마: 앞에서 많이 쓴 태그 두 가지가 봉인된 배치 화면
            rc.DebugJumpToAct(4);
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, GiveBar(rc, null), 2, 0, false);
            Put(rc, GiveBar(rc, null), 1, 0, false);
            yield return Settle();
            yield return Shot("16-devil-sealed-tags");

            // 17~18. 작은 창과 4:3 창: 패널이 접시를 가리지 않는지
            Screen.SetResolution(800, 450, false);
            for (int i = 0; i < 6; i++) yield return null;
            yield return Shot("17-window-800x450");
            Screen.SetResolution(1024, 768, false);
            for (int i = 0; i < 6; i++) yield return null;
            yield return Shot("18-window-1024x768");
            Screen.SetResolution(1280, 720, false);
            for (int i = 0; i < 6; i++) yield return null;

            // 19. 액트 정산: 새 판에서 네 거래를 포기하고 정산 화면까지 간다
            game.NewRun();
            rc = game.Run;
            for (int deal = 0; deal < 4; deal++)
            {
                yield return Until(() => rc.State == DealState.Placement);
                rc.Forfeit();
                yield return null;
                rc.bag.cashG = 900;
                rc.ConfirmResult();
                yield return null;
                if (rc.State == DealState.Maintenance) rc.NextDeal();
            }
            yield return Until(() => rc.State == DealState.ActSettlement || rc.State == DealState.RunOver);
            yield return Settle(5f);                                                // 장부가 한 줄씩 적히고 도장이 찍힌 뒤
            yield return Shot("19-act-settlement");

            // 20. 정산 뒤 장물아비: 소품 30종의 상점(밀수품 포함)과, 고른 납에 쓰는 드릴·광택제
            if (!rc.ContinueAfterSettlement()) Fail("정산 뒤로 넘어가지 못했다");
            yield return null;
            SkipSearch(rc);                                                         // 시드에 따라 수색이 먼저 올 수 있다
            rc.bag.Remove(FirstInBag(rc, PrototypeContent.Ice).uid);
            rc.bag.Remove(FirstInBag(rc, PrototypeContent.Cloth).uid);
            rc.bag.Add(rc.FindDef(Stage2Items.Drill));
            rc.bag.Add(rc.FindDef(Stage2Items.Polish));
            ItemInstance worn = FirstInBag(rc, PrototypeContent.Lead);
            worn.trace = 1;
            game.SelectInBag(worn.uid);
            yield return Settle();
            yield return Shot("20-fence-shop-tools");

            // 21~23. 액트 2 첫 거래: 2단계 소품을 올린 배치, 3초 중 연기가 걷힌 순간, 결과
            // 금괴는 거래가 시작되기 전에 가방에 넣는다 (요구 수량 경고가 거래 소개에서 정해진다)
            rc.bag.items.Clear();
            rc.bag.cashG = 300;
            ItemInstance big = rc.bag.Add(rc.FindDef(Stage2Items.BigGold));
            ItemInstance bigCore = rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            if (!big.TryInsertCore(bigCore)) Fail("대형 틀에 속을 채우지 못했다");
            rc.bag.Remove(bigCore.uid);
            ItemInstance flat = GiveBar(rc, null);
            if (!rc.NextDeal()) Fail("다음 거래로 넘어가지 못했다");
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, big, 2, 0, false);                                              // C1~C2, 금괴 2개분
            Put(rc, flat, 0, 0, true);                                              // A1~B1 가로
            ItemInstance smoke = rc.bag.Add(rc.FindDef(Stage2Items.Smoke));
            smoke.durability = 1;                                                   // 폭주: 1.5초에 연기가 걷힌다
            Put(rc, smoke, 0, 2, false);                                            // A3: A2~B3을 가린다
            ItemInstance powder = rc.bag.Add(rc.FindDef(Stage2Items.Gunpowder));
            Put(rc, powder, 0, 1, false);                                           // 연기 속 A2
            Put(rc, rc.bag.Add(rc.FindDef(Stage2Items.Crab)), 1, 2, false);         // 연기 속 B3에서 바깥으로
            Put(rc, rc.bag.Add(rc.FindDef(Stage2Items.UnderWeight)), 1, 0, false);  // 접시 밑 고리, B열
            if (!rc.TrySetTimer(powder.uid, 0, 2.0f, 0f, out why)) Fail("화약 시각을 정하지 못했다: " + why);
            yield return Settle();
            yield return Shot("21-stage2-items-placement");
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 165));
            yield return Shot("22-stage2-items-smoke-cleared");
            yield return Until(() => rc.Result != null && rc.Result.committed);
            yield return null;
            yield return Shot("23-stage2-items-result");

            // 24. 정비에서 수색 예고를 받은 화면: 줄을 알고, 가방 자리를 바꿀 수 있다
            rc.DebugSetSuspicion(30);
            rc.ConfirmResult();
            yield return Until(() => rc.State == DealState.Maintenance || rc.State == DealState.RunOver);
            if (rc.State != DealState.Maintenance) Fail("정비로 가지 못했다: " + rc.State);
            SkipSearch(rc);
            rc.DebugSetSuspicion(40);
            rc.bag.items.Clear();
            rc.bag.cashG = 700;
            GiveBar(rc, PrototypeContent.Lead);
            ItemInstance marked = GiveBar(rc, PrototypeContent.Lead);
            marked.trace = 2;                                                       // 흔적 2: 수색에서 2점
            rc.bag.Add(rc.FindDef(Stage2Items.Gunpowder));                          // 밀수품: 2점
            rc.bag.Add(rc.FindDef(PrototypeContent.Cloth));
            rc.bag.Add(rc.FindDef(Stage2Items.UnderWeight));
            rc.DebugNoticeSearch(0, true);                                          // 첫 가로줄(1~3칸)을 연다
            yield return Settle();
            yield return Shot("24-search-notice");

            // 25~26. 다음 정비가 시작되면 정리 15초, 그리고 수색 결과
            if (!rc.NextDeal()) Fail("다음 거래로 넘어가지 못했다");
            yield return Until(() => rc.State == DealState.Placement);
            rc.Forfeit();
            yield return null;
            rc.ConfirmResult();
            yield return Until(() => rc.State == DealState.Maintenance || rc.State == DealState.RunOver);
            if (rc.MaintPhase != MaintenancePhase.Tidy) Fail("수색 정리 단계가 아니다: " + rc.State + " " + rc.MaintPhase);
            yield return Settle();
            yield return Shot("25-search-tidy");
            rc.ConfirmSearch();
            yield return Settle(1.6f);
            if (rc.LastSearch == null) Fail("수색 결과가 없다");
            yield return Shot("26-search-result");

            // ───── 2단계 묶음 4: 감찰관, 직군, 진엔딩, 데모 ─────
            game.unlockAllCycles = true;

            // 27~28. 2회차: 액트 2 정산 뒤 감찰관의 정리 화면과 결과
            game.cycle = 2;
            game.job = JobKind.None;
            game.NewRun();
            rc = game.Run;
            rc.bag.items.Clear();
            rc.DebugJumpToAct(1);
            yield return ForfeitDeals(rc, 4);
            if (rc.State != DealState.ActSettlement) Fail("액트 2 정산으로 가지 못했다: " + rc.State);
            rc.DebugSetSuspicion(30);
            for (int i = 0; i < 4; i++) GiveBar(rc, PrototypeContent.Lead);
            rc.bag.Add(rc.FindDef(PrototypeContent.Cloth));
            rc.bag.Add(rc.FindDef(Stage2Items.UnderWeight)).trace = 1;                   // 흔적 1: 열리면 1점
            if (!rc.ContinueAfterSettlement()) Fail("정산 뒤로 넘어가지 못했다");
            if (!rc.InspectorSearch) Fail("감찰관이 오지 않았다");
            yield return Settle();
            yield return Shot("27-inspector-tidy");
            rc.ConfirmSearch();
            yield return Settle(1.6f);
            yield return Shot("28-inspector-result");

            // 29. 시계공: 1.5초 궤적 곡선
            game.cycle = 1;
            game.job = JobKind.Watchmaker;
            game.NewRun();
            rc = game.Run;
            rc.bag.items.Clear();
            ItemInstance w1 = GiveBar(rc, PrototypeContent.Lead), w2 = GiveBar(rc, PrototypeContent.Lead);
            rc.DebugJumpToAct(0);
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, w1, 1, 0, false);
            Put(rc, w2, 1, 0, false);                                                   // B1 2층
            Put(rc, rc.bag.Add(rc.FindDef(Stage2Items.Snail)), 0, 2, false);            // 조금 무겁게: 곡선이 내려간다
            yield return Settle();
            yield return Shot("29-watchmaker-trajectory");

            // 30~31. 도굴꾼: 던지기 예약, 그리고 착지한 뒤
            game.job = JobKind.GraveRobber;
            game.NewRun();
            rc = game.Run;
            rc.bag.items.Clear();
            ItemInstance g1 = GiveBar(rc, PrototypeContent.Lead), g2 = GiveBar(rc, PrototypeContent.Lead);
            rc.DebugJumpToAct(0);
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, g1, 1, 0, false);
            Put(rc, g2, 1, 0, false);
            ItemInstance stone = rc.bag.Add(rc.FindDef(Stage2Items.HollowWeight));
            int freeCol = -1, freeRow = -1;
            for (int i = 0; i < 9 && freeCol < 0; i++)
                if (!rc.BossCellTaken(i / 3, i % 3)) { freeCol = i / 3; freeRow = i % 3; }
            if (!rc.TryPlanThrow(stone.uid, freeCol, freeRow, 1.0f, out why)) Fail("던지기를 예약하지 못했다: " + why);
            yield return Settle();
            yield return Shot("30-graverobber-plan");
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 140));
            yield return Shot("31-graverobber-thrown");
            yield return Until(() => rc.Result != null && rc.Result.committed);

            // 32~33. 방화범: 태울 소품 지정, 그리고 결과
            game.job = JobKind.Arsonist;
            game.NewRun();
            rc = game.Run;
            rc.bag.items.Clear();
            ItemInstance a1 = GiveBar(rc, PrototypeContent.Lead), a2 = GiveBar(rc, PrototypeContent.Lead);
            rc.DebugJumpToAct(0);
            yield return Until(() => rc.State == DealState.Placement);
            rc.DebugSetSuspicion(60);
            Put(rc, a1, 1, 0, false);
            Put(rc, a2, 1, 0, false);
            ItemInstance fuel = rc.bag.Add(rc.FindDef(Stage2Items.Coolant));
            Put(rc, fuel, 1, 2, false);                                                 // B3의 냉각 스프레이(0.15 kg)를 태운다
            if (!rc.TryPlanBurn(fuel.uid, out why)) Fail("태울 소품을 지정하지 못했다: " + why);
            yield return Settle();
            yield return Shot("32-arsonist-plan");
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.Result != null && rc.Result.committed);
            yield return null;
            yield return Shot("33-arsonist-result");

            // 34~36. 3회차 진엔딩: [기폭] 버튼, 기폭 직후, 엔딩 카드
            game.cycle = 3;
            game.job = JobKind.None;
            game.NewRun();
            rc = game.Run;
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            yield return ForfeitDeals(rc, 3);
            yield return Until(() => rc.State == DealState.Placement);
            rc.DebugSetSuspicion(40);
            rc.bag.cashG = 900;
            Put(rc, rc.bag.Add(rc.FindDef(Stage2Items.C4)), 0, 2, false);
            Put(rc, rc.bag.Add(rc.FindDef(Stage2Items.LeadShot)), 1, 2, false);
            Put(rc, rc.bag.Add(rc.FindDef(Stage2Items.LeadShot)), 2, 2, false);
            yield return Settle();
            yield return Shot("34-detonate-button");
            if (!rc.Detonate(out why)) Fail("기폭하지 못했다: " + why);
            yield return Until(() => rc.EndingTime >= 1.45f);
            yield return Shot("35-ending-blast");
            yield return Until(() => rc.EndingReached && rc.EndingTime >= rc.rules.endingCardSec + 2.4f);
            yield return Settle();
            yield return Shot("36-ending-card");

            // 37. 데모의 끝: 액트 1 정산에서 풀버전을 안내한다
            game.cycle = 1;
            game.demo = true;
            game.NewRun();
            rc = game.Run;
            yield return ForfeitDeals(rc, 4);
            if (rc.State != DealState.ActSettlement) Fail("데모 정산으로 가지 못했다: " + rc.State);
            yield return Settle(5f);
            yield return Shot("37-demo-end");
            game.demo = false;

            // 56. 의심이 100%가 되어 들통난 끝: 점수와 기록
            game.NewRun();
            rc = game.Run;
            yield return Until(() => rc.State == DealState.Placement);
            rc.DebugSetSuspicion(95);
            rc.Forfeit();
            yield return null;
            rc.ConfirmResult();
            yield return Until(() => rc.State == DealState.RunOver && rc.StateTime >= 2.2f);
            yield return Settle();
            yield return Shot("56-busted");

            // ───── 2단계 묶음 5: 연출 5가지 (명세 4.1) ─────
            game.job = JobKind.None;
            game.NewRun();
            rc = game.Run;

            // 38. 보스 양손 리액션: 거래 소개에서 왼손이 백열등을 꺼낸다
            rc.DebugForceCounter();
            yield return Until(() => rc.State != DealState.DealIntro || rc.StateTime >= 0.5f);
            game.HoldTime = true;
            yield return null;
            yield return null;
            yield return Shot("38-boss-presents-counter");
            game.HoldTime = false;
            yield return Until(() => rc.State == DealState.Placement);

            // 39. 내구도 1 경고와 손가락 튕김: 얼음의 내구도를 1로, 의심을 80%로 둔다. 붉은 맥동이 가장 진할 때 찍는다
            rc.DebugSetSuspicion(80);
            ItemInstance cracked = FirstInBag(rc, PrototypeContent.Ice);
            cracked.durability = 1;
            // 이 거래가 뒤에서 리플레이로 나간다. 소품을 1.5초 간격으로 놓아 컷의 배치 구간에 하나씩 나타나게 한다
            var pause = new WaitForSeconds(1.5f);
            yield return pause;
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            yield return pause;
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            yield return pause;
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            yield return pause;
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            yield return pause;
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            yield return pause;
            if (!rc.TryPlace(cracked.uid, 0, 2, false, 1, out why)) Fail("얼음을 놓지 못했다: " + why);
            yield return Until(() => game.FxWearPulse >= 0.9f);
            yield return Shot("39-wear-warning-and-snap");
            Debug.Log("[캡처] 연출 3: 저울 위 폭주 소품 " + WearFx.RampageOnPan(rc) + "개, 손가락 튕김 " + BossFx.Snapping(rc) + ", 외곽선 셰이더 "
                + (game.WearOutlineSupported ? "사용" : "못 씀") + ", 켜진 외곽선 " + game.WearOutlinesShown + "개");
            rc.RemoveFromPan(cracked.uid);
            cracked.durability = cracked.data.maxDurability;

            // 40. 3초 카운트다운의 끝: 비네트가 조여 오고 시야각이 좁아졌다
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 285));
            game.HoldTime = true;
            yield return null;
            yield return null;
            yield return Shot("40-countdown-vignette");
            Debug.Log("[캡처] 연출 1: 스텝 " + rc.StepIndex + ", 비네트 " + game.FxVignette.ToString("0.000") + ", 시야각 " + game.FxFovDeg.ToString("0.00")
                + "°, 심박 " + game.FxPlayed(FxSound.Heartbeat) + "번");

            // 41. 되감기: 색수차, 스캔라인, 채도 −40%
            game.HoldTime = false;
            rc.RequestRewind();
            yield return Until(() => rc.State != DealState.Countdown || (RewindFx.Active(rc) && rc.StateTime >= 0.2f));
            game.HoldTime = true;
            yield return null;
            yield return null;
            yield return Shot("41-rewind-fx");
            Debug.Log("[캡처] 연출 4: 되감기 " + RewindFx.Active(rc) + ", 화면 셰이더 사용 가능 " + game.FxPostSupported + ", 효과를 건 프레임 " + game.FxPostFrames);
            game.HoldTime = false;
            yield return Until(() => rc.State == DealState.Placement);

            // 42. 도장 쾅: 히트스톱이 끝나고 0.3배속으로 무너지는 중, 카메라가 흔들린다
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State == DealState.CollapseJudge && rc.StateTime >= 0.12f);
            game.HoldTime = true;
            yield return null;
            yield return null;
            yield return Shot("42-stamp-impact-slowmo");
            Debug.Log("[캡처] 연출 2: 판정 " + rc.StateTime.ToString("0.000") + "초, 셰이크 " + game.FxShakeM.ToString("0.0000") + " m, 붕괴 속도 "
                + game.FxTimeScale.ToString("0.0") + "배, 도장 소리 " + game.FxPlayed(FxSound.StampImpact) + "번");
            game.HoldTime = false;

            // ───── 2단계 묶음 6: 리플레이 내보내기 (명세 4.1) ─────
            // 43. 방금 끝난 거래의 결과 패널: 리플레이 보기와 내보내기 버튼
            yield return Until(() => rc.Result != null && rc.Result.committed);
            yield return null;
            yield return null;
            if (!game.CanReplay) Fail("리플레이가 준비되지 않았다");
            yield return Shot("43-replay-buttons");

            // 15초 컷 전체를 파일로 내보낸다: 그림 450장과 audio.wav
            string replayDir = Path.Combine(dir, "replay");
            float exportStart = Time.realtimeSinceStartup;
            yield return game.ExportReplay(replayDir);
            int frames = Directory.Exists(replayDir) ? Directory.GetFiles(replayDir, "frame_*.jpg").Length : 0;
            long bytes = 0;
            if (Directory.Exists(replayDir))
                foreach (string f in Directory.GetFiles(replayDir)) bytes += new FileInfo(f).Length;
            string wav = Path.Combine(replayDir, "audio.wav");
            Debug.Log("[캡처] 리플레이 내보내기: 그림 " + frames + "장, audio.wav " + (File.Exists(wav) ? new FileInfo(wav).Length : 0) + "바이트, 폴더 "
                + (bytes / 1024 / 1024) + " MB, " + (Time.realtimeSinceStartup - exportStart).ToString("0.0") + "초 걸림");
            if (frames != ReplayCut.FrameCount || !File.Exists(wav) || game.ReplayActive) Fail("리플레이 내보내기가 끝나지 않았다: 그림 " + frames + "장");

            // 44~49. 컷의 여섯 구간을 한 장씩: 배치, 카운트다운, 도장, 붕괴, 돈, 로고
            string[] partNames = { "44-replay-placement", "45-replay-countdown", "46-replay-stamp", "47-replay-collapse", "48-replay-money", "49-replay-logo" };
            float[] partTimes = { 1.0f, 5.3f, 6.1f, 7.4f, 10.4f, 13.5f };
            game.HoldTime = true;
            for (int i = 0; i < partNames.Length; i++)
            {
                if (!game.SeekReplay(partTimes[i])) Fail("리플레이를 열지 못했다");
                yield return null;
                yield return null;
                Debug.Log("[캡처] 리플레이 " + partTimes[i].ToString("0.0") + "초: 눈금판 " + (game.DialShown ? "보임" : "숨김") + ", 판정 표시 " + game.DialVerdictVisible);
                yield return Shot(partNames[i]);
            }
            game.StopReplay();
            game.HoldTime = false;
            yield return null;

            // 57~61. 도굴꾼이 던진 소품의 다시 보기: 날아갈 때, 떨어진 뒤, 도장, 붕괴, 돈.
            // 자석을 1.0초에 던져 넣어 성사하는 거래라 다섯 구간이 다 있다
            game.job = JobKind.GraveRobber;
            game.NewRun();
            rc = game.Run;
            rc.bag.items.Clear();
            ItemInstance t1 = GiveBar(rc, PrototypeContent.Lead), t2 = GiveBar(rc, PrototypeContent.Lead);
            rc.DebugJumpToAct(0);
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, t1, 1, 0, false);
            Put(rc, t2, 1, 0, false);
            Put(rc, rc.bag.Add(rc.FindDef(PrototypeContent.Lead)), 0, 2, false);
            ItemInstance magnet = rc.bag.Add(rc.FindDef(PrototypeContent.Magnet));
            if (!rc.TryPlanThrow(magnet.uid, 0, 0, 1.0f, out why)) Fail("던지기를 예약하지 못했다: " + why);
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.Result != null && rc.Result.committed);
            if (rc.Result.outcome != DealOutcome.Success || !game.CanReplay) Fail("던져서 성사한 거래의 리플레이가 없다: " + rc.Result.outcome);
            string[] throwNames = { "57-replay-throw-flight", "58-replay-throw-landed", "59-replay-throw-stamp", "60-replay-throw-collapse", "61-replay-throw-money" };
            float[] throwTimes = { 3.80f, 4.6f, 6.2f, 7.4f, 10.4f };
            game.HoldTime = true;
            for (int i = 0; i < throwNames.Length; i++)
            {
                if (!game.SeekReplay(throwTimes[i])) Fail("리플레이를 열지 못했다");
                yield return null;
                yield return null;
                yield return Shot(throwNames[i]);
                yield return CountThrown(throwNames[i], i < 4);         // 돈의 구간에는 카메라가 내 접시로 내려가 보스 접시가 화면 밖이다
            }
            game.StopReplay();
            game.HoldTime = false;
            yield return null;

            // 62~65. 얕보임과 외상: 들킨 거래의 결과, 돈이 떨어진 가게, 얕보인 채 외상을 진 다음 거래, 외상이 얹힌 정산
            game.job = JobKind.None;
            game.NewRun();
            rc = game.Run;
            // 첫 거래는 세지 않고 한 번으로는 얕보지 않으니, 규칙대로 세 거래를 내리 들킨다
            for (int deal = 0; deal < 3; deal++)
            {
                yield return Until(() => rc.State == DealState.Placement);
                rc.DebugSetSuspicion(deal * 12);
                for (int i = 0; i < rc.Round.requiredBars; i++) Put(rc, AnyBar(rc), i < 3 ? 2 - i : 0, i < 3 ? 0 : 2, i == 3);
                if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
                yield return Until(() => rc.Result != null && rc.Result.committed);
                if (rc.Result.slipped != (deal == 2)) Fail("R" + (deal + 1) + "의 얕보임이 규칙과 다르다: " + rc.Result.outcome + ", 들킨 횟수 " + rc.Slips);
                if (deal == 2) break;
                rc.ConfirmResult();
                yield return Until(() => rc.State == DealState.Maintenance);
                SkipSearch(rc);
                rc.NextDeal();
            }
            yield return Settle(0.6f);
            yield return Shot("62-result-looked-down");
            rc.bag.cashG = 40;
            for (int i = rc.bag.items.Count - 1, bars = 0; i >= 0; i--)
                if (rc.bag.items[i].data.id == PrototypeContent.FakeGold && ++bars > 2) rc.bag.Remove(rc.bag.items[i].uid);      // 쥐여 준 금괴로 가방이 차면 살 수 없다
            rc.ConfirmResult();
            yield return Until(() => rc.State == DealState.Maintenance);
            SkipSearch(rc);
            if (!rc.TryBuy(PrototypeContent.Magnet, out why)) Fail("외상으로 사지 못했다: " + why);
            if (rc.TabG <= 0) Fail("외상이 달리지 않았다");
            yield return Settle();
            yield return Shot("63-shop-on-tab");
            rc.NextDeal();
            yield return Until(() => rc.State == DealState.Placement);
            Put(rc, AnyBar(rc), 2, 0, false);
            yield return Settle();
            Debug.Log("[캡처] 얕보임 " + rc.Contempt + ", 외상 " + rc.TabG + "G, 또 들키면 의심 +" + rc.FailAddNow(false));
            yield return Shot("64-deal-looked-down-tab");
            yield return ForfeitDeals(rc, 1);
            yield return Until(() => rc.State == DealState.ActSettlement || rc.State == DealState.RunOver);
            yield return Settle(5f);
            if (rc.Settlement == null || rc.Settlement.tabG <= 0) Fail("정산에 외상이 없다");
            yield return Shot("65-settlement-tab");

            // 소리 통합: 이 실행에서 사건마다 소리를 몇 번 냈는가 (가상 화면에는 소리 장치가 없어서 횟수만 남긴다)
            Debug.Log("[캡처] 소리를 낸 횟수: 올리기 " + game.FxPlayed(FxSound.Place) + ", 내리기 " + game.FxPlayed(FxSound.Remove) + ", 삐걱 " + game.FxPlayed(FxSound.BeamCreak)
                + ", 심박 " + game.FxPlayed(FxSound.Heartbeat) + ", 도장 " + game.FxPlayed(FxSound.StampImpact) + ", 붕괴음 " + game.FxPlayed(FxSound.MetalCollapse)
                + ", 되감기 " + game.FxPlayed(FxSound.TapeScrub) + ", 경고음 " + game.FxPlayed(FxSound.Warning) + ", 손가락 튕김 " + game.FxPlayed(FxSound.Snap)
                + ", 금화 " + game.FxPlayed(FxSound.Coin) + ", 종 " + game.FxPlayed(FxSound.Bell) + ", 성사의 화음 " + game.FxPlayed(FxSound.Win)
                + ". 소리 크기 " + game.SoundVolume.ToString("0.00") + (game.SoundMuted ? " (음소거)" : ""));
        }

        /// <summary>
        /// 68~91. 막마다 첫 거래의 배치, 판정 결과, 정비(소품 하나를 고른 채), 막의 끝을 한 장씩 찍는다.
        /// 다섯 보스의 글과 판이 겹치거나 잘리지 않는지 눈으로 보려는 것이다. 악마의 배치와 정비는 4:3 창과 작은 창에서도 찍는다.
        /// </summary>
        IEnumerator ActSweep()
        {
            string why;
            int number = 68;
            for (int act = 0; act < 5; act++)
            {
                string tag = "-act" + (act + 1);
                game.NewRun();
                RunController rc = game.Run;
                if (act == 4)
                {
                    // 악마는 앞선 막에서 가장 많이 쓴 두 수법을 봉인한다
                    rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.IceHeat)] = 3;
                    rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.Magnetic)] = 2;
                }
                rc.DebugJumpToAct(act);
                yield return Until(() => rc.State == DealState.Placement);

                // 그 막의 첫 거래를 성사시키는 기준 해를 놓는다. 가방의 나머지는 그대로 둔다: 봉인된 칸과 내구도가 함께 보인다
                DealSolution solution = SolutionSearch.FindBest(rc.catalog, rc.boss, act + 1, rc.RoundIndex, rc.rules, rc.Mods.sealedTags);
                if (solution == null) Fail((act + 1) + "막의 기준 해를 찾지 못했다");
                foreach (ItemInstance old in new List<ItemInstance>(rc.bag.items))
                    if (old.data.id == PrototypeContent.FakeGold || old.data.id == PrototypeContent.Lead) rc.bag.Remove(old.uid);
                foreach (SolutionPiece p in solution.pieces) Put(rc, GiveBar(rc, p), p.col, p.row, p.rotated);
                yield return Settle();
                yield return Shot(number++ + tag + "-deal");
                if (act == 4) yield return SmallWindows(88, tag + "-deal");

                if (!rc.RingBell(out why)) Fail((act + 1) + "막의 종을 치지 못했다: " + why);
                yield return Until(() => rc.Result != null && rc.Result.committed);
                if (rc.Result.outcome != DealOutcome.Success) Fail((act + 1) + "막의 기준 해가 성사되지 않았다: " + rc.Result.outcome);
                yield return Settle(2.5f);
                yield return Shot(number++ + tag + "-result");

                if (!rc.ConfirmResult()) Fail((act + 1) + "막의 결과를 넘기지 못했다");
                yield return Until(() => rc.State == DealState.Maintenance);
                SkipSearch(rc);
                // 성사한 금괴는 팔려 나갔다. 칸마다 다른 글이 보이도록 빈 틀, 납을 심은 틀, 납, 자석을 쥐여 준다
                GiveBar(rc, null);
                GiveBar(rc, PrototypeContent.Lead);
                rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
                rc.bag.Add(rc.FindDef(PrototypeContent.Magnet));
                ItemInstance pick = null;
                foreach (ItemInstance it in rc.bag.items)
                    if (pick == null || (rc.IsSealedNext(it) && !rc.IsSealedNext(pick))) pick = it;
                if (pick != null) game.SelectInBag(pick.uid);
                yield return Settle();
                yield return Shot(number++ + tag + "-shop");
                if (act == 4) yield return SmallWindows(90, tag + "-shop");
                game.SelectInBag(0);

                // 남은 세 거래를 포기하고 막의 끝으로 간다. 악마에게는 빚을 다 갚을 돈을 쥐여 준다
                if (!rc.NextDeal()) Fail((act + 1) + "막의 다음 거래로 넘어가지 못했다");
                for (int deal = 0; deal < 3; deal++)
                {
                    yield return Until(() => rc.State == DealState.Placement || rc.State == DealState.RunOver);
                    if (rc.State == DealState.RunOver) Fail("판이 끝났다: " + rc.RunOverReason);
                    rc.Forfeit();
                    yield return null;
                    rc.bag.cashG = act == 4 ? 6000 : 900;
                    rc.ConfirmResult();
                    yield return null;
                    if (rc.State != DealState.Maintenance) continue;
                    SkipSearch(rc);
                    rc.NextDeal();
                }
                yield return Until(() => rc.State == DealState.ActSettlement || rc.State == DealState.RunOver || rc.State == DealState.TrueEnding);
                yield return Settle(5f);
                Debug.Log("[캡처] " + (act + 1) + "막의 끝: " + rc.State + (rc.RunOverReason != null ? ", " + rc.RunOverReason : ""));
                yield return Shot(number++ + tag + "-settlement");
            }
        }

        /// <summary>같은 순간을 4:3 창과 작은 창에서 한 장씩 더 찍고 돌아온다.</summary>
        IEnumerator SmallWindows(int number, string tag)
        {
            Screen.SetResolution(1024, 768, false);
            for (int i = 0; i < 6; i++) yield return null;
            yield return Shot(number + tag + "-1024x768");
            Screen.SetResolution(800, 450, false);
            for (int i = 0; i < 6; i++) yield return null;
            yield return Shot((number + 1) + tag + "-800x450");
            Screen.SetResolution(1280, 720, false);
            for (int i = 0; i < 6; i++) yield return null;
        }

        static ItemInstance GiveBar(RunController rc, SolutionPiece p)
        {
            ItemInstance it = rc.bag.Add(rc.FindDef(p.itemId));
            if (p.coreId != null)
            {
                ItemInstance core = rc.bag.Add(rc.FindDef(p.coreId));
                if (!it.TryInsertCore(core)) Fail("속을 채우지 못했다: " + p.coreId);
                rc.bag.Remove(core.uid);
            }
            return it;
        }

        /// <summary>거래 n개를 포기하고 넘어간다. 마지막이 액트의 끝이면 정산 화면에서 멈춘다. 중간의 수색은 넘긴다.</summary>
        static IEnumerator ForfeitDeals(RunController rc, int n)
        {
            for (int deal = 0; deal < n; deal++)
            {
                yield return Until(() => rc.State == DealState.Placement || rc.State == DealState.RunOver);
                if (rc.State == DealState.RunOver) Fail("판이 끝났다: " + rc.RunOverReason);
                rc.Forfeit();
                yield return null;
                rc.bag.cashG = 900;
                rc.ConfirmResult();
                yield return null;
                if (rc.State != DealState.Maintenance) continue;
                SkipSearch(rc);
                rc.NextDeal();
            }
        }

        /// <summary>자연스럽게 걸린 수색이 있으면 넘긴다 (정리 → 결과 → 정비).</summary>
        static void SkipSearch(RunController rc)
        {
            for (int i = 0; i < 2 && rc.State == DealState.Maintenance && rc.MaintPhase != MaintenancePhase.Open; i++) rc.ConfirmSearch();
        }

        /// <summary>가방에 남은 성한 금괴 하나. 없으면 하나 쥐여 준다: 닳은 것은 저울이 무너질 때 깨져 의심이 치솟는다.</summary>
        static ItemInstance AnyBar(RunController rc)
        {
            foreach (ItemInstance it in rc.bag.items)
                if (it.data.id == PrototypeContent.FakeGold && it.Durability > 1 && !rc.layout.IsPlaced(it.uid)) return it;
            return GiveBar(rc, null);
        }

        static ItemInstance GiveBar(RunController rc, string coreId)
        {
            ItemInstance bar = rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
            if (coreId != null)
            {
                ItemInstance core = rc.bag.Add(rc.FindDef(coreId));
                if (!bar.TryInsertCore(core)) Fail("속을 채우지 못했다: " + coreId);
                rc.bag.Remove(core.uid);
            }
            return bar;
        }

        static void Put(RunController rc, ItemInstance it, int col, int row, bool rotated)
        {
            string why;
            if (!rc.TryPlace(it.uid, col, row, rotated, 1, out why)) Fail(it.DisplayName + "을 놓지 못했다: " + why);
        }

        static IEnumerator Until(Func<bool> done)
        {
            while (!done()) yield return null;
        }

        /// <summary>
        /// 판이 미끄러져 들어오고 글이 다 뜰 때까지 게임을 이 상태의 sec초까지 흘린 뒤, 소품 그림이 다 그려지기를 기다린다.
        /// 판의 움직임은 게임의 시계를 따르므로, 시간을 멈춰 둔 채 기다리면 가방 줄이 화면 밖에 있는 그림이 찍힌다.
        /// </summary>
        IEnumerator Settle(float sec = 0.9f)
        {
            RunController rc = game.Run;
            DealState state = rc.State;
            bool held = game.HoldTime;
            float start = Time.realtimeSinceStartup;
            // 시계가 서 있는 화면(판의 끝)은 스스로 시간을 재므로 실제 시간을 센다
            while (!held && rc.State == state && (rc.StateTime > 0f ? rc.StateTime : Time.realtimeSinceStartup - start) < sec && Time.realtimeSinceStartup - start < 15f) yield return null;
            game.HoldTime = true;
            start = Time.realtimeSinceStartup;
            int frames = 0;
            while (Time.realtimeSinceStartup - start < 20f && (game.HudIconsWaiting > 0 || frames < 6 || Time.realtimeSinceStartup - start < sec))
            {
                frames++;
                yield return null;
            }
            game.HoldTime = held;
        }

        /// <summary>
        /// 화면 한 장. 찍는 그림만 가장 좋은 화질로 그린다: 가상 화면은 그래픽 카드 없이 그려서 평소에는 가장 낮은 단계로 돈다.
        /// 그동안 게임의 시간을 붙잡아 두므로, 오래 걸려도 찍으려던 순간이 그대로 찍힌다.
        /// </summary>
        IEnumerator Shot(string name)
        {
            bool held = game.HoldTime;
            int step = game.LookStep;
            game.HoldTime = true;
            game.LookStep = 0;
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(dir, "jpg", name + ".jpg"), tex.EncodeToJPG(85));     // 로그로 옮길 때 쓰는 작은 판
            string words = Words(tex);
            Destroy(tex);
            shots++;
            if (game.HudMissingGlyphs > 0) Debug.LogError("[캡처] " + name + ": 글꼴에 없는 글자 " + game.HudMissingGlyphs + "개");
            missing += game.HudMissingGlyphs;
            Debug.Log("[캡처] " + name + " (" + Screen.width + "x" + Screen.height + ") " + words);
            game.LookStep = step;
            yield return null;
            yield return null;
            game.HoldTime = held;
        }

        /// <summary>
        /// 다시 보기에서 던진 소품이 정말 보이는가: 그 소품을 켠 그림과 끈 그림을 견줘 달라진 픽셀을 센다.
        /// 켜져 있다고 적힌 것과 그림에 나오는 것은 다르다 (가려지거나 화면 밖일 수 있다). must면 보이지 않을 때 실패로 끝낸다.
        /// </summary>
        IEnumerator CountThrown(string name, bool must)
        {
            Renderer thrown = game.ReplayThrown;
            if (thrown == null) { Fail(name + ": 던진 소품이 리플레이에 없다"); yield break; }
            bool on = thrown.gameObject.activeInHierarchy;
            Vector3 at = Camera.main != null ? Camera.main.WorldToScreenPoint(thrown.bounds.center) : Vector3.zero;
            int step = game.LookStep;
            game.LookStep = 0;
            var shot = new Color32[3][];
            for (int i = 0; i < 3; i++)         // 켠 것, 끈 것, 다시 켠 것. 두 번 켠 그림의 차이는 필름 알갱이다
            {
                thrown.enabled = i != 1;
                yield return null;
                yield return new WaitForEndOfFrame();
                Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                shot[i] = tex.GetPixels32();
                Destroy(tex);
            }
            game.LookStep = step;
            int changed = 0, lit = 0;        // lit: 소품이 있는 자리 가운데 어둠에 묻히지 않고 눈에 띄는 픽셀
            for (int i = 0; i < shot[0].Length; i++)
            {
                if (Differ(shot[0][i], shot[1][i]) <= 60 || Differ(shot[0][i], shot[2][i]) >= 30) continue;
                changed++;
                if (Mathf.Max(shot[0][i].r, Mathf.Max(shot[0][i].g, shot[0][i].b)) >= 110) lit++;
            }
            Debug.Log("[캡처] " + name + ": 던진 소품 " + (on ? "켜짐" : "꺼짐") + ", 화면의 (" + at.x.ToString("0") + ", " + at.y.ToString("0") + "), 달라진 픽셀 " + changed + "개, 그 가운데 밝은 것 " + lit + "개");
            if (must && lit < 200) Fail(name + ": 던진 소품이 그림에 보이지 않는다 (밝은 픽셀 " + lit + "개)");
        }

        static int Differ(Color32 a, Color32 b)
        {
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
        }

        /// <summary>찍은 그림에 글이 보이는가: 글과 단추만 따로 그려, 밝은 글자의 자리가 찍은 그림에서도 밝은지 센다.</summary>
        string Words(Texture2D shot)
        {
            Color32[] only = game.HudPicture(), all = shot.GetPixels32();
            if (only.Length != all.Length) return "크기가 달라 글을 세지 못했다";
            int bright = 0, seen = 0;
            for (int i = 0; i < only.Length; i++)
            {
                if (only[i].r + only[i].g + only[i].b < 480) continue;
                bright++;
                if (all[i].r + all[i].g + all[i].b > 330) seen++;
            }
            if (bright < 300) wordless++;
            else if (seen < bright * 0.4f) unseen++;
            return "글 " + bright + "픽셀 가운데 " + (bright == 0 ? 0 : seen * 100 / bright) + "%가 보인다";
        }

        static ItemInstance FirstInBag(RunController rc, string id)
        {
            foreach (ItemInstance it in rc.bag.items)
                if (it.data.id == id && !rc.layout.IsPlaced(it.uid)) return it;
            Fail("가방에 없다: " + id);
            return null;
        }

        static void Place(RunController rc, string id, int col, int row, bool rotated)
        {
            string why;
            ItemInstance it = FirstInBag(rc, id);
            if (it != null && !rc.TryPlace(it.uid, col, row, rotated, 1, out why)) Fail(id + "을 놓지 못했다: " + why);
        }

        static void Fail(string message)
        {
            Debug.LogError("[캡처] " + message);
            Application.Quit(3);
        }
    }
}
