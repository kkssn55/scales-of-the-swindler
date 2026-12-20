using System;
using System.Collections;
using System.IO;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 스크린샷 모드. 빌드한 플레이어를 `-rs-capture 폴더`로 실행하면 첫 거래를 정해진 순서로 진행하면서
    /// 화면을 PNG로 저장하고 끝낸다. 사람 손 없이 지금 화면이 어떻게 보이는지 남기려고 쓴다.
    /// 인자가 없으면 아무 일도 하지 않는다. 판정과 규칙은 건드리지 않고, 공개된 조작만 부른다.
    /// </summary>
    public sealed class CaptureDirector : MonoBehaviour
    {
        const string Arg = "-rs-capture";
        const float TimeoutSec = 150f;

        string dir;
        int shots;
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

            PrototypeGame game = null;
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

            // 3. 실패와 붕괴 연출: 납 없이 금괴만 올리고 종을 친다
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State == DealState.CollapseJudge && rc.StateTime >= 0.3f);
            yield return Shot("03-collapse-fail");
            rc.RequestRewind();
            yield return Until(() => rc.State == DealState.Placement);

            // 4. 기준 해 배치와 프리뷰
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            yield return null;
            yield return null;
            yield return Shot("04-placement-preview");

            // 5. 보스 검사, 도장, 성사
            if (!rc.RingBell(out why)) Fail("종을 치지 못했다: " + why);
            yield return Until(() => rc.State != DealState.Countdown || rc.Phase != CountdownPhase.Inspection || rc.StateTime >= 0.45f);
            yield return Shot("05-inspection");
            yield return Until(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 265));
            yield return Shot("06-stamp");
            yield return Until(() => rc.State == DealState.CollapseJudge && rc.StateTime >= 0.75f);
            yield return Shot("07-success-take");
            yield return Until(() => rc.Result != null && rc.Result.committed);
            rc.ConfirmResult();
            yield return Until(() => rc.State == DealState.Maintenance);
            yield return null;
            yield return null;
            yield return Shot("08-maintenance");

            // 6. 일시정지 메뉴
            game.Pause.SetUser(true);
            yield return null;
            yield return null;
            yield return Shot("09-pause-menu");
            game.Pause.SetUser(false);

            if (!introShot)
            {
                // 첫 프레임이 길어 거래 소개를 놓쳤으면 둘째 거래의 소개를 찍는다
                rc.NextDeal();
                yield return Until(() => rc.State != DealState.DealIntro || BossChoreography.WeightProgress(rc, 0) >= 0.5f);
                yield return Shot("01-intro-boss-hand");
            }

            Debug.Log("[캡처] 끝. " + shots + "장을 " + dir + "에 저장했다");
            Application.Quit(0);
        }

        static IEnumerator Until(Func<bool> done)
        {
            while (!done()) yield return null;
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(dir, "jpg", name + ".jpg"), tex.EncodeToJPG(85));     // 로그로 옮길 때 쓰는 작은 판
            Destroy(tex);
            shots++;
            Debug.Log("[캡처] " + name + " (" + Screen.width + "x" + Screen.height + ")");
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
