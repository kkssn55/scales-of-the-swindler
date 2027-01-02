using System.Collections;
using NUnit.Framework;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiggedScale.Tests
{
    /// <summary>
    /// Play 모드에서 PrototypeGame이 장면을 만들고 R1 기준 해 한 거래를 끝까지 돌리는지 본다.
    /// 드래그, 보스 손, 붕괴 연출, 일시정지가 장면에서 도는지도 본다 (마우스와 IMGUI 화면은 빼고).
    /// 로그에 오류나 예외가 찍히면 테스트가 실패한다.
    /// </summary>
    public class PrototypeGameSmokeTests
    {
        static Color Tint(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            Assert.IsTrue(block.HasColor("_Color"));
            return block.GetColor("_Color");
        }

        string soundPrefsBefore;
        bool soundPrefsHad;
        float listenerBefore;
        const string MetaKey = "rigged-scale.meta";     // 회차와 수법 장부. 테스트의 판도 새 수법을 적으므로 되돌린다
        string metaBefore;

        /// <summary>테스트가 소리 설정을 바꿔도 다음 테스트와 이 컴퓨터의 저장값에 남지 않게, 시작할 때의 값을 들어 둔다.</summary>
        [SetUp]
        public void RememberSoundSettings()
        {
            soundPrefsHad = PlayerPrefs.HasKey(PrototypeGame.SoundKey);
            soundPrefsBefore = PlayerPrefs.GetString(PrototypeGame.SoundKey, "");
            listenerBefore = AudioListener.volume;
            metaBefore = PlayerPrefs.GetString(MetaKey, "");
            PlayerPrefs.DeleteKey(MetaKey);             // 이 컴퓨터에서 하던 기록과 상관없이 늘 같은 자리에서 시작한다
        }

        /// <summary>
        /// 테스트가 중간에 실패해도 그 게임이 다음 테스트로 넘어가지 않게 치운다 (남아 있으면 FindOrCreate가 끝난 거래의 게임을 다시 쓴다).
        /// 소리 설정도 시작할 때의 값으로 돌린다.
        /// </summary>
        [UnityTearDown]
        public IEnumerator DestroyLeftoverGame_AndRestoreSoundSettings()
        {
            PrototypeGame left = Object.FindFirstObjectByType<PrototypeGame>();
            if (left != null) Object.Destroy(left.gameObject);
            yield return null;
            if (soundPrefsHad) PlayerPrefs.SetString(PrototypeGame.SoundKey, soundPrefsBefore);
            else PlayerPrefs.DeleteKey(PrototypeGame.SoundKey);
            if (metaBefore.Length > 0) PlayerPrefs.SetString(MetaKey, metaBefore);
            else PlayerPrefs.DeleteKey(MetaKey);
            PlayerPrefs.Save();
            AudioListener.volume = listenerBefore;
        }

        static PrototypeGame FindOrCreate()
        {
            PrototypeGame game = Object.FindFirstObjectByType<PrototypeGame>();
            if (game == null) game = new GameObject("RiggedScale Prototype (test)").AddComponent<PrototypeGame>();
            return game;
        }

        static ItemInstance First(RunController rc, string id)
        {
            foreach (ItemInstance it in rc.bag.items)
                if (it.data.id == id && !rc.layout.IsPlaced(it.uid)) return it;
            Assert.Fail("가방에 없다: " + id);
            return null;
        }

        static void Place(RunController rc, string id, int col, int row, bool rotated)
        {
            string reason;
            Assert.IsTrue(rc.TryPlace(First(rc, id).uid, col, row, rotated, 1, out reason), reason);
        }

        static IEnumerator WaitFor(System.Func<bool> done, float timeoutSec, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!done())
            {
                if (Time.realtimeSinceStartup - start > timeoutSec) Assert.Fail("시간 초과: " + what);
                yield return null;
            }
        }

        [UnityTest] public IEnumerator CounterFallbackAndManualStop() => PlayerDeal(false);
        [UnityTest] public IEnumerator CounterFallbackAndManualStopPhysX() => PlayerDeal(true);

        // Exercise the full campaign in addition to the legacy fixtures below.
        // Only the transport clock is simulated. Both solvers run the real deal.
        IEnumerator PlayerDeal(bool physx)
        {
            var game = FindOrCreate();
            game.IgnoreFocus = true;
            game.HoldTime = true;
            yield return null;
            yield return null;
            game.PlayerTable = true;
            game.UsePhysX = physx;
            game.NewRun();
            var r = game.Run;
            var t = r.Table;
            Assert.NotNull(t);
            t.EnableTyping(true);
            r.Tick(2.1f);
            int ticket = t.Send(12), gold = t.Value;
            Assert.Greater(ticket,0);
            r.Tick(4);
            Assert.True(t.TimedOut(14.5));
            Assert.False(t.Answer(ticket,new ClaimFacts(true,Provenance.Inherited,2),14.6));
            Assert.AreEqual(3,t.OptionCount);
            Assert.AreEqual(30,t.Now);
            Assert.AreEqual(gold,t.Value);
            Assert.True(t.Say(0));
            Assert.AreEqual(5,t.Now);
            Assert.True(t.Play(TrickKind.Gem));
            yield return null;
            yield return null;
            Assert.IsTrue(Child(game,"trick Gem").gameObject.activeInHierarchy);
            Assert.True(r.RingBell(out var reason),reason);
            r.Tick(1.1f);
            for (int i=0;i<117;i++) r.Tick(.01f);
            Assert.True(t.Checkup.Warning);
            Assert.Zero(t.Checkup.Added);
            Assert.True(r.TryDistract());
            Assert.True(t.Protect());
            for (int i=0;i<51;i++) r.Tick(.01f);
            for (int i=0;i<26;i++) r.Tick(.01f);
            yield return null;
            Assert.True(t.Checkup.Protected);
            Assert.Zero(t.Checkup.Strikes);
            Assert.True(t.CanStop);
            int value=t.Value;
            Assert.Greater(value,t.Goal);
            Assert.True(t.Stop());
            yield return null;
            Assert.AreEqual(DealOutcome.Success,r.Result.outcome);
            Assert.AreEqual(value,r.Result.payoutG);
            Assert.AreEqual(970,r.DebtG);
            Assert.AreEqual(1,t.Left);
            Assert.False(r.Result.busted);
            Assert.True(r.ConfirmResult());
            Assert.AreEqual(DealState.Maintenance,r.State);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SixObjectsUseTheLivePanAndOnlyTheActiveSafeguard()
        {
            var game=FindOrCreate();
            game.IgnoreFocus=true;
            game.HoldTime=true;
            yield return null;
            yield return null;
            game.PlayerTable=true;
            game.UsePhysX=true;
            Transform previous=null, oldCover=null;
            for (int i=1;i<=Trick.Count;i++)
            {
                var kind=(TrickKind)i;
                game.NewRun();
                var r=game.Run;
                var t=r.Table;
                t.EnableTyping(false);
                r.Tick(2.1f);
                Assert.True(t.Say(0));
                Assert.True(t.Play(kind));
                yield return null;
                yield return null;
                if (previous) Assert.False(previous.gameObject.activeInHierarchy);
                if (oldCover) Assert.False(oldCover.gameObject.activeInHierarchy);
                previous=Child(game,"trick "+kind);
                Assert.True(previous.gameObject.activeInHierarchy,kind.ToString());
                Assert.True(r.RingBell(out var reason),reason);
                r.Tick(1.1f);
                Assert.True(r.TryDistract());
                for (int j=0;j<90;j++) r.Tick(.01f);
                yield return null;
                Assert.True(t.Checkup.Warning,kind.ToString());
                Assert.True(t.Protect());
                for (int j=0;j<35;j++) r.Tick(.01f);
                yield return null;
                oldCover=Child(game,"stop "+kind);
                Assert.True(oldCover.gameObject.activeInHierarchy,kind.ToString());
                if (kind==TrickKind.Hollow)
                    Assert.Greater(InSlide(oldCover,ItemModels.Safeguard(kind)).min.x,-.072f,"쐐기가 받침 밖으로 나갔습니다.");
                for (int j=0;j<80;j++) r.Tick(.01f);
                Assert.Zero(t.Checkup.Strikes,kind.ToString());
                int value=t.Value, risk=t.Now;
                Assert.Greater(value,t.Goal,kind.ToString());
                Assert.True(t.Stop());
                yield return null;
                Assert.AreEqual(DealOutcome.Success,r.Result.outcome);
                Assert.AreEqual(value,r.Result.payoutG);
                Assert.AreEqual(risk,r.Result.suspicionAfter);
                Debug.Log("[Object QA] "+kind+" "+value+"G "+risk+"/"+t.Line);
                Assert.True(r.ConfirmResult());
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AnUnprotectedTrickChargesTheDisplayedAmountAfterPersuasionHitsZero()
        {
            var game=FindOrCreate();
            game.IgnoreFocus=true;
            game.HoldTime=true;
            yield return null;
            yield return null;
            game.PlayerTable=true;
            game.UsePhysX=true;
            for (int i=1;i<=Trick.Count;i++)
            {
                var kind=(TrickKind)i;
                game.NewRun();
                var r=game.Run;
                r.DebugSetSuspicion(10);
                r.DebugJumpToAct(0);
                var t=r.Table;
                t.EnableTyping(false);
                r.Tick(2.1f);
                Assert.True(t.Say(0));
                Assert.Zero(t.Now);
                int cost=t.Price(kind);
                Assert.True(t.Play(kind));
                Assert.AreEqual(cost,t.Now,kind.ToString());
                Assert.True(r.RingBell(out var reason),reason);
                r.Tick(1.1f);
                Assert.True(r.TryDistract());
                for (int j=0;j<90;j++) r.Tick(.01f);
                yield return null;
                Assert.True(t.Checkup.Warning,kind.ToString());
                Assert.Zero(t.Checkup.Strikes);
                int grams=t.WeightG;
                for (int j=0;j<120 && !t.Held && t.Checkup.Strikes==0;j++) r.Tick(.01f);
                yield return null;
                Assert.False(Child(game,"stop "+kind).gameObject.activeInHierarchy);
                if (kind==TrickKind.Ice)
                {
                    Assert.Less(t.WeightG,grams);
                    Assert.Zero(t.Checkup.Strikes);
                }
                else
                {
                    Assert.AreEqual(1,t.Checkup.Strikes,kind.ToString());
                    if (kind==TrickKind.Cloth) Assert.AreEqual(grams-40,t.WeightG);
                    else Assert.True(Child(game,"test "+kind).gameObject.activeInHierarchy,kind.ToString());
                    if (kind==TrickKind.Magnet)
                    {
                        Assert.AreEqual(560,t.PullG);
                        var magnet=InSlide(Child(game,"trick "+kind),ItemModels.Swap(kind));
                        var pin=InSlide(Child(game,"test "+kind),ItemModels.Probe(kind));
                        Assert.That(pin.min.x,Is.InRange(magnet.max.x-.002f,magnet.max.x),
                            "당김이 커질 때 쇠핀 끝이 자석의 볼록한 면에 닿아야 합니다.");
                    }
                }
                if (kind==TrickKind.Gem || kind==TrickKind.Hollow)
                {
                    var body=InSlide(Child(game,"trick "+kind),ItemModels.Swap(kind));
                    if (kind==TrickKind.Gem)
                    {
                        var lens=InSlide(Child(game,"test "+kind),ItemModels.Probe(kind));
                        Assert.Less(lens.max.z,body.min.z,"돋보기 테가 보석을 뚫습니다.");
                    }
                    else
                    {
                        Assert.Greater(body.min.x,-.072f,"금괴가 왼쪽 테두리를 넘었습니다.");
                        Assert.Less(body.max.x,.072f,"금괴가 오른쪽 테두리를 넘었습니다.");
                        Assert.That(body.min.y,Is.InRange(-.0015f,.0015f),"기울어진 금괴가 받침에서 떨어졌습니다.");
                    }
                }
                Assert.AreEqual(kind==TrickKind.Gem ? 90 : cost+t.Card.Penalty,t.Now,kind.ToString());
                Assert.AreEqual(kind==TrickKind.Gem,t.Asking);
                Debug.Log("[Inspection QA] "+kind+" step="+r.StepIndex+" cost="+cost+
                    " hit="+t.Checkup.Added+" risk="+t.Now+" mass="+t.WeightG+" pull="+t.PullG);
            }
        }

        // The renderer releases its CPU copy after upload. Use the original
        // vertices with the live pose, in the slide's own coordinate system.
        static Bounds InSlide(Transform part,MeshData mesh)
        {
            var pose=Matrix4x4.TRS(part.localPosition,part.localRotation,part.localScale);
            Bounds bounds=default;
            for (int i=0;i<mesh.VertexCount;i++)
            {
                var p=mesh.pos[i];
                var point=pose.MultiplyPoint3x4(new Vector3(p.x,p.y,p.z));
                if (i==0) bounds=new Bounds(point,Vector3.zero);
                else bounds.Encapsulate(point);
            }
            return bounds;
        }

        [UnityTest] public IEnumerator LastWordTimeoutAndNextOffer() => LastWord(true);
        [UnityTest] public IEnumerator LastWordDisconnectAndNextOffer() => LastWord(false);

        IEnumerator LastWord(bool physx)
        {
            var game = FindOrCreate();
            game.IgnoreFocus = true;
            game.HoldTime = true;
            yield return null;
            game.PlayerTable = true;
            game.UsePhysX = physx;
            game.NewRun();
            var r = game.Run;
            var t = r.Table;
            var inherited = new ClaimFacts(true,Provenance.Inherited,2);
            t.EnableTyping(true);
            r.Tick(2.1f);
            Assert.True(t.Answer(t.Send(1),inherited,1.2));
            Assert.True(t.Play(TrickKind.Gem));
            Assert.True(r.RingBell(out _));
            r.Tick(1.1f);
            Assert.True(r.TryDistract());
            for (int i=0;i<250 && !t.Held;i++) r.Tick(.01f);
            Assert.True(t.Asking && t.Checkup.Strikes==1);
            Assert.AreEqual(141,r.StepIndex);
            int gold = t.Value, request = t.Send(2);
            float angle = r.CurrentThetaDeg;
            Assert.Greater(request,0);
            r.Tick(5);
            Assert.True(physx ? t.TimedOut(4.5) : t.Abandon(request));
            yield return null;
            Assert.False(t.Answer(request,inherited,4.6));
            Assert.AreEqual(2,t.OptionCount);
            Assert.AreEqual(1,t.Left);
            Assert.AreEqual(90,t.Now);
            Assert.AreEqual(600,t.WeightG);
            Assert.AreEqual(gold,t.Value);
            Assert.AreEqual(angle,r.CurrentThetaDeg);
            Assert.AreEqual(141,r.StepIndex);
            Assert.True(t.Say(t.Check(0).LastChance ? 0 : 1));
            r.Tick(1.4f);
            yield return null;
            Assert.True(t.Resuming);
            Assert.AreEqual(141,r.StepIndex);
            Assert.AreEqual(gold,t.Value);
            Assert.AreEqual(600,t.WeightG,"The inspected gem stays on the hook.");
            Assert.AreEqual(50,t.Now);
            Assert.Zero(t.Left);
            Assert.True(t.ContinueDeal());
            for (int i=0;i<70;i++) r.Tick(.01f);
            Assert.AreEqual(211,r.StepIndex);
            Assert.True(t.Stop());
            Assert.AreEqual(DealOutcome.Success,r.Result.outcome);
            Assert.True(r.ConfirmResult());
            Assert.True(r.TryPickLoot(0,out _));
            for (int i=0;i<3;i++) Assert.True(r.TryBuy(PrototypeContent.FakeGold,out _));
            Assert.True(r.NextDeal());
            t.EnableTyping(true);
            r.Tick(2.1f);
            int next = t.Send(9);
            Assert.Greater(next,request);
            Assert.False(t.Answer(request,inherited,9.1));
            Assert.True(t.Answer(next,new ClaimFacts(true,Provenance.Inherited,-1),9.2));
            Assert.AreEqual(25,t.Now);
            Assert.Zero(t.Left);
            yield return null;
        }

        IEnumerator PlayR1(bool physx)
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            Assert.IsNotNull(rc, "Start에서 런이 시작돼야 한다");
            Assert.IsNotNull(game.Simulator);
            game.UsePhysX = physx;

            // No recordings or sound device are required on CI. Never put voice on the
            // 1 kHz low-pass bus, and keep a real line available for a subtitle-only player.
            var dialogue = Child(game, "Boss dialogue").GetComponent<AudioSource>();
            Assert.IsNotNull(dialogue);
            Assert.IsFalse(dialogue.playOnAwake);
            Assert.AreEqual(0f, dialogue.spatialBlend);
            Assert.IsNull(dialogue.GetComponent<AudioLowPassFilter>());
            Assert.AreNotSame(dialogue, Child(game, "Fx Heartbeat").GetComponent<AudioSource>());
            Assert.AreNotSame(dialogue, Child(game, "Fx Sounds").GetComponent<AudioSource>());

            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            // 명세 1.6의 R1 기준 해
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            yield return null;

            string reason;
            int recycledBefore = game.Debris.RecycledCount;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.State == DealState.CollapseJudge, 30f, "판정");
            yield return null;
            // 붕괴 연출: 천과 납 두 개가 파편으로 떨어지고, 보스가 가져갈 금괴 두 개는 남는다
            Assert.AreEqual(3, game.Debris.ActiveCount + game.Debris.RecycledCount - recycledBefore, "성사 때 떨어지는 파편 수");
            yield return WaitFor(() => rc.Result != null && rc.Result.committed, 30f, "커밋");
            // A reversible ruling can still be withdrawn. The judge speaks only on commit.
            Assert.IsNotNull(game.CurrentLine, "판정 자막 누락");
            Assert.AreEqual("judge", game.CurrentLine.Category);
            Assert.AreEqual("lender", game.CurrentLine.Speaker);
            Assert.That(game.VoiceMix, Is.InRange(0f, 1f));

            DealResult r = rc.Result;
            Debug.Log("[PlayMode] R1 " + (physx ? "PhysX" : "해석 적분기") + ": " + r.outcome + ", 도장 구간 "
                + r.windowMinDeg.ToString("+0.000;-0.000") + "° ~ " + r.windowMaxDeg.ToString("+0.000;-0.000") + "°"
                + (physx ? ", 해석 적분기와 최대 차이 " + game.Simulator.MaxDiffDeg.ToString("0.0000") + "°" : ""));
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(300, r.stepsRun);
            Assert.IsFalse(r.usedFallbackSolver);
            Assert.AreEqual(520, rc.bag.cashG);

            Assert.IsTrue(rc.ConfirmResult());
            yield return null;
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.That(game.Simulator.ThetaDeg, Is.EqualTo(0f).Within(1e-3f), "정비에서는 빔이 0°로 돌아와 있다");
            Assert.AreEqual(0, game.Debris.ActiveCount, "판정 화면을 떠나면 파편을 치운다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        static void PlaceR1(RunController rc)
        {
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
        }

        [UnityTest]
        public IEnumerator FiveRivalsAndTwoFallsRunOnPhysX()
        {
            var game = FindOrCreate();
            yield return null;
            yield return null;
            game.UsePhysX = true;
            var table = new RushRun();
            var rc = game.Run;
            foreach (bool miss in new[] { true, false, false, false, false, true, false })
            {
                game.NewRun();
                rc = game.Run;
                rc.StartRush(table);
                yield return WaitFor(() => rc.State == DealState.Placement, 14f, "한탕 승부 배치");
                Assert.AreEqual(.05f, Camera.main.nearClipPlane, .0001f, "The portrait lens must release the scale.");
                var face = Child(game, "Dealer Head");
                var coat = face.parent;
                Assert.AreEqual("Boss Silhouette", coat.name);
                StringAssert.EndsWith(BossModels.Name(rc.boss.id) + "_head", face.GetComponent<MeshFilter>().sharedMesh.name);
                StringAssert.EndsWith(BossModels.Name(rc.boss.id) + "_coat", coat.GetComponent<MeshFilter>().sharedMesh.name);
                Assert.True(face.gameObject.activeInHierarchy);
                Assert.False(rc.CanRingBell(out _));
                for (int i = 0; i < 6 && !rc.CanRingBell(out _); i++) Assert.True(rc.AssistRush());
                Assert.True(rc.RingBell(out _));
                if (miss)
                {
                    yield return WaitFor(() => rc.Guard == Parry.Beaten, 18f, "검사");
                    if (table.Stage == 0) Assert.True(rc.ClothStripped);
                }
                else
                {
                    yield return WaitFor(() => rc.CounterNow, 18f, "역공");
                    Quaternion before = face.localRotation;
                    Assert.True(rc.TryDistract());
                    Assert.AreEqual(Parry.Counter, rc.Guard);
                    yield return WaitFor(() => rc.StepIndex >= rc.GuardStep + 25, 9f, "손님이 시선을 돌릴 때");
                    Assert.Greater(Quaternion.Angle(before, face.localRotation), 4f, "저울에서 시선을 떼야 한다");
                }
                yield return WaitFor(() => rc.State == DealState.CollapseJudge, 22f, "판정");
                Assert.AreEqual(miss, table.Lost, "stage " + table.Stage + " " + rc.Result.outcome);
                Assert.Greater(rc.Result.maxAbsDeg, .24f);
                Assert.AreEqual(Fate.None, rc.FinalFate);
                if (miss)
                {
                    Assert.True(rc.InFall);
                    Assert.AreEqual(table.Stage == 0 ? Fall.Muzzle : Fall.Abyss, rc.LossKind);
                    if (table.Stage == 0) Assert.AreEqual(2, rc.Result.exposedCount);
                    yield return WaitFor(() => !rc.InFall, 18f, "패배 연출");
                    Assert.IsNull(GameObject.Find("Debt collector"));
                    Assert.IsNull(GameObject.Find("Shaft"));
                }
                else
                {
                    Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
                    Assert.AreEqual(0, rc.Result.exposedCount);
                }
                Debug.Log("[PlayMode] 한탕 승부 " + table.Stage + " " + rc.Guard + " " + rc.Result.maxAbsDeg + "°");
                table = table.Next(true);
            }
            Assert.True(rc.Rush.Cleared);
            Assert.IsNull(table);
        }

        [UnityTest]
        public IEnumerator SleightPaysOnceOnARealPhysicsTrade()
        {
            var game = FindOrCreate();
            yield return null;
            yield return null;
            var rc = game.Run;
            game.UsePhysX = true;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치");
            PlaceR1(rc);
            string why;
            Assert.IsTrue(rc.RingBell(out why), why);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.InGold, 20f, "첫 번째 금빛 칸");
            int coins = game.FxPlayed(FxSound.Coin), gems = game.FxPlayed(FxSound.Gem);
            Assert.IsTrue(rc.TrySleight());
            Assert.IsFalse(rc.TrySleight(), "첫 터치와 같은 프레임");
            yield return WaitFor(() => rc.InGold, 20f, "두 번째 금빛 칸");
            Assert.AreEqual(coins + 1, game.FxPlayed(FxSound.Coin));
            Assert.IsTrue(rc.TrySleight());
            yield return null;
            Assert.AreEqual(gems + 1, game.FxPlayed(FxSound.Gem));
            Assert.AreEqual(300, rc.bag.cashG);
            yield return WaitFor(() => rc.State == DealState.CollapseJudge && rc.Result.committed, 30f, "확정");
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(30, rc.Result.sleightG);
            Assert.AreEqual(550, rc.bag.cashG);
            Assert.IsTrue(rc.ConfirmResult());
            Assert.AreEqual(3, rc.MissingNextBars);
            Assert.IsFalse(rc.NextDeal());
            Assert.AreEqual(550, rc.bag.cashG);
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds) yield return null;
        }

        static Transform Child(PrototypeGame game, string name, int skip = 0)
        {
            foreach (Transform t in game.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != name) continue;
                if (skip-- == 0) return t;
            }
            Assert.Fail("장면에 없다: " + name);
            return null;
        }

        /// <summary>검은 바탕에 글과 단추만 그린 그림에서 칠해진 픽셀의 비율.</summary>
        static float Painted(PrototypeGame game)
        {
            Color32[] pixels = game.HudPicture();
            int lit = 0;
            for (int i = 0; i < pixels.Length; i++) if (pixels[i].r + pixels[i].g + pixels[i].b > 24) lit++;
            return lit / (float)pixels.Length;
        }

        /// <summary>
        /// 화면이 없는 실행에서는 장면을 그리지 않는다. 카메라가 그림에 그리면 화면이 없어도 유니티가 프레임마다 돌리므로,
        /// 그래픽 카드가 없는 CI에서 한 장에 0.5초씩 걸려 3초 장면이 있는 테스트가 전부 시간을 넘긴 적이 있다.
        /// </summary>
        [UnityTest]
        public IEnumerator Frames_AreQuickWithoutAScreen()
        {
            if (!Application.isBatchMode) Assert.Ignore("화면이 있는 실행이다");
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return WaitFor(() => game.Run.State == DealState.Placement, 10f, "배치 단계");
            const int frames = 40;
            float from = Time.realtimeSinceStartup;
            for (int i = 0; i < frames; i++) yield return null;
            float each = (Time.realtimeSinceStartup - from) / frames;
            Debug.Log("[PlayMode] 화면 없는 프레임: " + (each * 1000f).ToString("0.0") + "ms");
            Assert.Less(each, 0.15f, "한 프레임이 이만큼 걸리면 무언가를 그리고 있는 것이다");
            Object.Destroy(game.gameObject);
            yield return null;
        }

        /// <summary>글과 단추가 정말 칠해지는가. 화면 없이 도는 테스트에서는 OnGUI가 불리지 않으므로 그림에 따로 그려서 잰다.</summary>
        [UnityTest, Timeout(600000)]        // CI의 에디터는 그래픽 카드가 없어 이 화면 한 장을 칠하는 데 1분 30초가 넘게 걸린다 (빌드한 게임은 그렇지 않다)
        public IEnumerator Hud_IsReallyPainted()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("그래픽 장치가 없다");
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            Assert.IsTrue(game.HudSupported, "셰이더와 글꼴을 읽었다");
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            yield return WaitFor(() => rc.StateTime > 0.5f, 10f, "판이 다 들어온 때");
            float from = Time.realtimeSinceStartup;
            float placement = Painted(game);
            float took = Time.realtimeSinceStartup - from;
            int quads = game.HudQuads;
            Assert.AreEqual(0, game.HudMissingGlyphs, "글꼴에서 가져오지 못한 글자가 없다");

            PlaceR1(rc);
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.State == DealState.CollapseJudge && rc.Result.committed, 30f, "판정");
            yield return null;
            float verdict = Painted(game);
            Debug.Log("[PlayMode] 화면: 배치 " + (placement * 100f).ToString("0.0") + "% (조각 " + quads + "개, " + took.ToString("0.0") + "초), 판정 " + (verdict * 100f).ToString("0.0") + "%, "
                + Screen.width + "x" + Screen.height + ", " + SystemInfo.graphicsDeviceType);
            Assert.Greater(placement, 0.15f, "배치 화면의 글과 단추가 제자리에 그려진다 (판과 가방이 화면의 1/5쯤이다)");
            Assert.Greater(verdict, 0.01f, "판정 화면의 글이 그려진다");
            Assert.AreEqual(0, game.HudMissingGlyphs);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Intro_BossHandPutsWeightsOnThePan()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            yield return null;

            BossWeight[] weights = rc.Round.weights;
            for (int i = 0; i < weights.Length; i++)
            {
                Vec3f cell = BossChoreography.WeightCell(weights[i]);
                Vector3 pos = Child(game, "Boss Weight", i).localPosition;
                Assert.That(pos.x, Is.EqualTo(cell.x).Within(1e-4f), "추 " + i + "의 x");
                Assert.That(pos.y, Is.EqualTo(cell.y).Within(1e-4f), "추 " + i + "의 y");
                Assert.That(pos.z, Is.EqualTo(cell.z).Within(1e-4f), "추 " + i + "의 z");
            }
            Vector3 hand = Child(game, "Boss Hand R").localPosition;
            Assert.That(hand.x, Is.EqualTo(BossChoreography.RightRest.x).Within(1e-4f), "추를 다 놓으면 오른손은 제자리");
            Assert.IsFalse(Child(game, "Stamp").gameObject.activeSelf, "배치 단계에는 도장을 들고 있지 않다");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.IsTrue(game.HudSupported, "글과 단추를 그리는 셰이더와 글꼴을 읽었다");
            Assert.AreEqual(0, game.HudMissingGlyphs, "글꼴에서 가져오지 못한 글자가 없다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Drag_PlacesItem_AndIsCancelledWhenPlacementEnds()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");

            ItemInstance bar = First(rc, PrototypeContent.FakeGold);
            string reason;
            Assert.IsTrue(game.Drag.Begin(bar.uid));
            Assert.IsTrue(game.Drag.DropAt(2, 0, out reason), reason);
            yield return null;
            Assert.IsNotNull(GameObject.Find(PrototypeContent.FakeGold + " " + bar.uid), "놓은 금괴가 접시에 보인다");

            // 접시 위 금괴를 다시 집은 채로 거래가 끝난다: 드래그는 취소되고 금괴는 그 자리에 있다
            Assert.IsTrue(game.Drag.Begin(bar.uid));
            Assert.IsTrue(game.Drag.FromPan);
            game.Drag.Carry();
            Assert.IsTrue(rc.Forfeit());
            yield return null;
            Assert.IsFalse(game.Drag.Active);
            Assert.IsFalse(game.Drag.Carried, "눌러서 들고 있던 것도 풀린다");
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.AreEqual(0, game.Debris.ActiveCount, "3초가 진행되지 않은 거래는 붕괴하지 않는다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EditingTheRearRowEnlargesThePanThenReturnsForInspection()
        {
            var game = FindOrCreate();
            game.IgnoreFocus = true;
            yield return null;
            yield return WaitFor(() => game.Run.State == DealState.Placement, 10f, "배치");
            var rc = game.Run;
            float wide = Vector3.Distance(game.PanScreenPoint(1, 0), game.PanScreenPoint(1, 2));
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            int uid = First(rc, PrototypeContent.FakeGold).uid;
            game.BeginDrag(uid);
            Assert.IsTrue(game.PanZoomed);
            game.Drag.Rotate();
            Assert.IsTrue(game.Drag.DropAt(1, 2, out _));
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            yield return WaitSeconds(.6f); // 놓은 소품이 접시에 내려앉고 확대가 끝난 뒤 누른다.
            Assert.Greater(Vector3.Distance(game.PanScreenPoint(1, 0), game.PanScreenPoint(1, 2)), 2f * wide);
            Assert.AreEqual(uid, game.PickAtScreenPoint(game.PanScreenPoint(1.5f, 2, ItemModels.ItemHeight)));
            game.BeginDrag(uid);
            Assert.IsTrue(game.Drag.FromPan);
            Assert.IsTrue(game.Drag.DropAt(0, 2, out _));
            yield return WaitSeconds(.4f);
            Assert.AreEqual(uid, game.PickAtScreenPoint(game.PanScreenPoint(.5f, 2, ItemModels.ItemHeight)));
            game.BeginDrag(uid);
            Assert.IsTrue(game.Drag.DropAt(1, 2, out _));
            Assert.IsTrue(rc.RingBell(out _));
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            Assert.IsFalse(game.PanZoomed);
            yield return WaitSeconds(.35f);
            Assert.Less(Vector3.Distance(game.PanScreenPoint(1, 0), game.PanScreenPoint(1, 2)), 1.5f * wide);
        }

        [UnityTest]
        public IEnumerator PreviewBeam_ShowsTheThreeSecondAngle_WhilePlacing()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            if (rc.State == DealState.DealIntro) Assert.IsFalse(game.PreviewBeamVisible, "거래 소개 중에는 예측 빔이 없다");
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            yield return null;
            yield return null;
            Assert.IsTrue(game.PreviewBeamVisible);
            GameObject beam = GameObject.Find("PreviewBeam");
            Assert.IsNotNull(beam);

            // 금괴 둘만 올리면 3초 뒤 자세로 기운다: 실제 빔은 0°에 그대로다
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            yield return null;
            float drawn = Mathf.DeltaAngle(0f, beam.transform.localEulerAngles.z);
            Debug.Log("[프리뷰] 예측 빔: θ*(3.0) " + rc.PreviewNow.theta30.ToString("0.00") + "°, 그린 각도 " + drawn.ToString("0.00") + "°, 반투명 " + game.PreviewBeamTranslucent);
            Assert.AreEqual(PreviewBeam.AngleDeg(rc.PreviewNow), drawn, 0.01f);
            Assert.AreEqual(game.PreviewBeamDeg, drawn, 0.01f);
            Assert.Greater(Mathf.Abs(drawn), rc.ToleranceDeg);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, GameObject.Find("BeamView").transform.localEulerAngles.z), 0.01f);
            Color red = beam.GetComponentInChildren<Renderer>().sharedMaterial.color;
            Assert.Greater(red.r, red.g, "허용 띠 밖이면 붉은빛");

            // 기준 해를 마저 놓으면 띠 안으로 들어와 초록빛이 된다
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            yield return null;
            Assert.LessOrEqual(Mathf.Abs(game.PreviewBeamDeg), rc.ToleranceDeg);
            Color green = beam.GetComponentInChildren<Renderer>().sharedMaterial.color;
            Assert.Greater(green.g, green.r, "허용 띠 안이면 초록빛");
            Assert.AreEqual(PreviewBeam.Alpha, green.a, 0.001f);

            // 종을 치면 사라진다
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return null;
            Assert.IsFalse(game.PreviewBeamVisible);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ScaleDial_NeedleSwingMarksAndComDot_FollowTheGame()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            yield return null;
            yield return null;

            // 바늘은 빔에 붙어 있고, 눈금판과 자는 저울 밑동에 고정돼 있다
            Transform beam = GameObject.Find("BeamView").transform;
            GameObject needle = GameObject.Find("Needle");
            Assert.IsNotNull(needle);
            Assert.AreSame(beam, needle.transform.parent);
            Assert.IsNotNull(GameObject.Find("ScaleDial"));
            Assert.IsNotNull(GameObject.Find("Com Ruler"));
            GameObject band = GameObject.Find("Dial Band");
            Assert.IsNotNull(band);
            // 허용 띠 조각의 길이는 ±3°의 현이다
            Assert.AreEqual(ScaleDial.SegmentLength(-rc.ToleranceDeg, rc.ToleranceDeg), band.transform.localScale.x, 1e-4f);
            Assert.IsNotNull(GameObject.Find("Preview Needle"), "예측 빔에도 바늘이 있다");
            Assert.AreEqual(0f, game.NeedleDeg, 0.01f);
            Assert.IsFalse(game.SwingMarksVisible, "배치 중에는 흔들림 표시가 없다");
            Assert.IsFalse(game.DialVerdictVisible, "배치 중에는 판정 표시가 없다");
            Assert.IsFalse(game.DialZonesDimmed);
            Assert.IsTrue(game.ComDotVisible);

            // 금괴 둘만: 무게중심 점이 보스 쪽(왼쪽)으로 간다. 예측 빔의 바늘은 15°를 가리킨다
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            yield return null;
            Assert.AreEqual(ComRuler.DotX(rc.PreviewNow), game.ComDotX, 1e-4f);
            Assert.Less(game.ComDotX, 0f);
            Assert.AreEqual(ScaleGeometry.HingeLimitDeg, game.PreviewBeamDeg, 0.01f);

            // 종을 친다: 3초 도중 바늘이 빔과 같이 돌고, 흔들림 표시가 나타난다.
            // 금괴만 올린 3초는 24스텝(0.24초) 만에 10°를 넘어 무너지므로, 게임 시간을 멈추고 스텝 16(약 5°)까지 직접 넘긴다
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            game.HoldTime = true;
            for (int i = 0; i < 2000 && rc.State == DealState.Countdown && !(rc.Phase == CountdownPhase.Running && rc.StepIndex >= 16); i++)
                rc.Tick(ScaleGeometry.Dt);
            Assert.AreEqual(DealState.Countdown, rc.State);
            Assert.AreEqual(16, rc.StepIndex);
            yield return null;
            yield return null;
            float drawn = Mathf.DeltaAngle(0f, beam.localEulerAngles.z);
            Debug.Log("[눈금판] 스텝 " + rc.StepIndex + ": 바늘 " + game.NeedleDeg.ToString("0.00") + "°, 흔들림 " + game.Swing.minDeg.ToString("0.00") + "° ~ "
                + game.Swing.maxDeg.ToString("0.00") + "°, " + GaugeText.Readout(game.NeedleDeg));
            Assert.AreEqual(rc.CurrentThetaDeg, game.NeedleDeg, 0.01f);
            Assert.AreEqual(game.NeedleDeg, drawn, 0.01f);
            Assert.Greater(game.NeedleDeg, 3f, "보스 쪽이 무겁다: 양수이고 허용 띠를 벗어났다");
            Assert.Less(game.NeedleDeg, 10f);
            Assert.AreEqual(game.NeedleDeg, game.GaugeDeg, 1e-4f, "3초 도중에는 아래 게이지도 바늘과 같은 각도다");
            // 바늘 끝은 왼쪽(−x)으로 갔다
            Vector3 tip = beam.TransformPoint(new Vector3(0f, ScaleDial.NeedleLength, 0f)) - beam.position;
            Assert.Less(tip.x, 0f);
            Assert.AreEqual(ScaleDial.NeedleTip(game.NeedleDeg).x, tip.x, 1e-3f);
            Assert.IsTrue(game.SwingMarksVisible);
            Assert.AreEqual(game.NeedleDeg, game.Swing.maxDeg, 0.01f, "한쪽으로만 기울었으니 지금 각도가 가장 먼 각도다");
            Assert.IsFalse(game.ComDotVisible, "프리뷰가 없는 동안에는 무게중심 점도 없다");
            game.HoldTime = false;

            // 판정 화면: 3초 동안 가장 멀리 간 각도가 판정이 본 값과 같다
            yield return WaitFor(() => rc.State == DealState.CollapseJudge, 10f, "판정");
            yield return null;
            Assert.IsTrue(game.SwingMarksVisible);
            Assert.AreEqual(rc.Result.maxAbsDeg, game.Swing.MaxAbs, 1e-3f);
            // 붕괴 연출로 빔과 바늘은 경첩 끝(15°)까지 넘어가지만, 아래 게이지는 판정이 본 마지막 각도에 머문다.
            // 눈금판은 구역 색이 흐려지고, 판정이 본 각도에 흰 표시가 선다
            yield return WaitFor(() => game.NeedleDeg > ScaleGeometry.HingeLimitDeg - 0.1f, 10f, "붕괴 연출의 끝");
            Assert.AreEqual(rc.Result.finalDeg, game.GaugeDeg, 0.01f);
            Assert.Less(game.GaugeDeg, game.NeedleDeg - 1f);
            Assert.IsTrue(game.DialVerdictVisible);
            Assert.IsTrue(game.DialZonesDimmed);
            Transform verdictMark = GameObject.Find("Dial Verdict").transform;
            Vec3f expect = ScaleDial.Point(ScaleDial.Clamp(rc.Result.finalDeg), ScaleDial.DialRadius + ScaleDial.BandThickness * 0.5f);
            Assert.AreEqual(expect.x, verdictMark.localPosition.x, 1e-4f, "판정 표시는 판정이 본 각도 자리");
            Color bandColor = Tint(GameObject.Find("Dial Band").GetComponent<Renderer>());
            Assert.Less(bandColor.g, 0.5f, "초록 띠가 흐려졌다");
            Debug.Log("[눈금판] 판정 화면: 바늘 " + game.NeedleDeg.ToString("0.00") + "°, 게이지 " + game.GaugeDeg.ToString("0.00") + "° (판정이 본 마지막 각도 "
                + rc.Result.finalDeg.ToString("0.00") + "°)");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Sounds_FollowPlacingRemovingTiltPayoutAndForfeit()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            float volumeBefore = game.SoundVolume;
            bool mutedBefore = game.SoundMuted;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            yield return null;
            yield return null;
            int place = game.FxPlayed(FxSound.Place), remove = game.FxPlayed(FxSound.Remove);

            // 한 프레임에 소품 둘을 놓아도 올리는 소리는 한 번
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            yield return null;
            yield return null;
            Assert.AreEqual(place + 1, game.FxPlayed(FxSound.Place));
            Assert.AreEqual(remove, game.FxPlayed(FxSound.Remove));

            // 조금 뒤에 하나를 내리면 내리는 소리, 다시 올리면 올리는 소리
            float t0 = Time.unscaledTime;
            yield return WaitFor(() => Time.unscaledTime - t0 > 0.15f, 5f, "0.15초");
            ItemInstance bar = null;
            foreach (ItemInstance it in rc.bag.items)
                if (it.data.id == PrototypeContent.FakeGold && rc.layout.IsPlaced(it.uid)) { bar = it; break; }
            Assert.IsNotNull(bar);
            PlacedItem was = default(PlacedItem);
            foreach (PlacedItem p in rc.layout.placed) if (p.uid == bar.uid) was = p;
            Assert.IsTrue(rc.RemoveFromPan(bar.uid));
            yield return null;
            yield return null;
            Assert.AreEqual(remove + 1, game.FxPlayed(FxSound.Remove));
            Assert.AreEqual(place + 1, game.FxPlayed(FxSound.Place));
            t0 = Time.unscaledTime;
            yield return WaitFor(() => Time.unscaledTime - t0 > 0.15f, 5f, "0.15초");
            string reason;
            Assert.IsTrue(rc.TryPlace(bar.uid, was.cell.x, was.cell.y, was.rotated, 1, out reason), reason);
            yield return null;
            yield return null;
            Assert.AreEqual(place + 2, game.FxPlayed(FxSound.Place));

            // 납 없이 종을 친다: 빔이 허용 띠를 넘는 순간 삐걱 소리가 한 번 넘게 난다. 종을 친 프레임에 올리는 소리가 더 나지 않는다
            int creak = game.FxPlayed(FxSound.BeamCreak);
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.State == DealState.CollapseJudge, 10f, "판정");
            yield return null;
            Assert.GreaterOrEqual(game.FxPlayed(FxSound.BeamCreak), creak + 1);
            Assert.AreEqual(place + 2, game.FxPlayed(FxSound.Place));
            Debug.Log("[소리] 납 없는 3초: 삐걱 " + (game.FxPlayed(FxSound.BeamCreak) - creak) + "번, 흔들림 최대 " + rc.Result.maxAbsDeg.ToString("0.00") + "°");

            // 되감아 돌아온 배치는 소리 없이 기억만 한다. 기준 해를 마저 놓고 성사시키면 돈 소리가 열여섯 번 난다
            rc.RequestRewind();
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "되감기");
            yield return null;
            yield return null;
            Assert.AreEqual(place + 2, game.FxPlayed(FxSound.Place), "되감아 돌아온 소품에는 올리는 소리가 없다");
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            yield return null;
            int creakBeforeGood = game.FxPlayed(FxSound.BeamCreak);
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.State == DealState.CollapseJudge, 15f, "판정");
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(creakBeforeGood, game.FxPlayed(FxSound.BeamCreak), "띠 안에 머문 3초에는 삐걱 소리가 없다");
            // 성사의 소리는 판정이 난 순간부터 이어지고, 결과를 바로 넘겨도 정비까지 따라온다
            Assert.IsTrue(rc.ConfirmResult());
            yield return WaitFor(() => game.FxPlayed(FxSound.Coin) >= SoundMix.CoinCount, 6f, "금화 소리 열여섯 번");
            t0 = Time.unscaledTime;
            yield return WaitFor(() => Time.unscaledTime - t0 > 0.4f, 5f, "0.4초");
            Assert.AreEqual(SoundMix.CoinCount, game.FxPlayed(FxSound.Coin), "열여섯 번에서 멎는다");
            Assert.AreEqual(1, game.FxPlayed(FxSound.Win), "성사의 화음은 한 번");
            Assert.AreEqual(1, game.FxPlayed(FxSound.Pour), "금화는 한 번 쏟아진다");
            Assert.AreEqual(2, game.FxPlayed(FxSound.Bell), "종을 친 만큼");

            // 소리 크기와 음소거: 바로 적용된다
            game.SetSound(0.4f, false);
            Assert.AreEqual(0.4f, AudioListener.volume, 1e-4f);
            game.SetSound(0.4f, true);
            Assert.AreEqual(0f, AudioListener.volume, 1e-6f);
            Assert.IsTrue(game.SoundMuted);
            game.SetSound(volumeBefore, mutedBefore);
            Assert.AreEqual(mutedBefore ? 0f : volumeBefore, AudioListener.volume, 1e-4f);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Sounds_ForfeitGetsOneLowWarning()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            yield return null;
            int warning = game.FxPlayed(FxSound.Warning), collapse = game.FxPlayed(FxSound.MetalCollapse);
            Assert.IsTrue(rc.Forfeit());
            yield return null;
            yield return null;
            yield return null;
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.AreEqual(warning + 1, game.FxPlayed(FxSound.Warning), "3초 없이 끝난 거래는 낮은 경고음 한 번");
            Assert.AreEqual(collapse, game.FxPlayed(FxSound.MetalCollapse), "무너질 것이 없으니 붕괴음은 없다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Collapse_DebrisFalls_AndRewindPutsPropsBack()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");

            // 납 없이 금괴만 올린다: 보스 쪽이 무거워 실패한다
            ItemInstance a = First(rc, PrototypeContent.FakeGold);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            ItemInstance b = First(rc, PrototypeContent.FakeGold);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            int cashBefore = rc.bag.cashG;
            int recycledBefore = game.Debris.RecycledCount;
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.State == DealState.CollapseJudge, 30f, "판정");
            yield return null;

            DealResult r = rc.Result;
            Assert.AreNotEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(2, game.Debris.ActiveCount + game.Debris.RecycledCount - recycledBefore, "실패하면 올린 것이 전부 떨어진다");
            Assert.IsNull(GameObject.Find(PrototypeContent.FakeGold + " " + a.uid), "파편으로 바뀐 소품은 숨긴다");
            Debug.Log("[PlayMode] 붕괴 연출: " + r.outcome + ", 파편 " + game.Debris.ActiveCount + "개");

            // 되감기: 파편을 치우고 소품이 접시로 돌아온다. 결과는 확정되지 않았다.
            Assert.IsTrue(rc.CanRewind);
            rc.RequestRewind();
            yield return WaitFor(() => rc.State == DealState.Placement, 30f, "되감기 뒤 배치 단계");
            yield return null;
            Assert.AreEqual(0, game.Debris.ActiveCount);
            Assert.AreEqual(2, rc.layout.placed.Count);
            Assert.IsNotNull(GameObject.Find(PrototypeContent.FakeGold + " " + a.uid));
            Assert.IsNotNull(GameObject.Find(PrototypeContent.FakeGold + " " + b.uid));
            Assert.AreEqual(cashBefore, rc.bag.cashG);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Pause_StopsCountdown_AndResumesToSameResult()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            game.IgnoreFocus = true;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            PlaceR1(rc);
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.Phase == CountdownPhase.Running && rc.StepIndex >= 60, 30f, "3초 진행");

            // 메뉴로 멈춤
            game.Pause.SetUser(true);
            int step = rc.StepIndex;
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(step, rc.StepIndex, "멈춘 동안에는 스텝이 진행되지 않는다");
            Assert.AreEqual(DealState.Countdown, rc.State);
            game.Pause.SetUser(false);

            // 3초 도중 포커스 상실: 멈췄다가 돌아오면 이어서 진행한다
            yield return null;
            game.Pause.OnFocusChanged(false, rc.State);
            Assert.IsTrue(game.Pause.IsPaused);
            step = rc.StepIndex;
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(step, rc.StepIndex);
            game.Pause.OnFocusChanged(true, rc.State);
            Assert.IsFalse(game.Pause.IsPaused);

            yield return WaitFor(() => rc.Result != null && rc.Result.committed, 30f, "판정과 커밋");
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(300, rc.Result.stepsRun);
            Assert.AreEqual(520, rc.bag.cashG);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        // ───────────── 2단계 ─────────────

        static ItemInstance GiveLeadBar(RunController rc)
        {
            ItemInstance bar = rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
            ItemInstance core = rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            Assert.IsTrue(bar.TryInsertCore(core));
            rc.bag.Remove(core.uid);
            return bar;
        }

        [UnityTest]
        public IEnumerator Stage2_BossesEnvironmentAndCounters_ShowInTheScene()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            game.IgnoreFocus = true;
            Assert.AreEqual(5, rc.acts.Length, "기본 런은 보스 5명이다");
            Assert.AreEqual(20, rc.TotalDeals);
            Camera cam = Camera.main;
            Assert.IsNotNull(cam);
            Assert.That(cam.fieldOfView, Is.EqualTo(HudLayout.FovDeg(Screen.width, Screen.height)).Within(0.01f), "창 크기에 맞춘 시야각");
            Assert.IsFalse(Child(game, "Cabin Lamp").gameObject.activeSelf);
            Assert.IsFalse(Child(game, "Basement Bulb").gameObject.activeSelf);

            // 액트 3 밀수선: 등불이 보이고 카메라가 바닥 기울기만큼 돈다
            rc.DebugJumpToAct(2);
            yield return null;
            yield return null;
            Assert.AreEqual("밀수선장", rc.boss.displayName);
            Assert.IsTrue(Child(game, "Cabin Lamp").gameObject.activeSelf);
            float tilt = EnvView.FloorTiltDeg(rc);
            Assert.That(Mathf.DeltaAngle(0f, cam.transform.eulerAngles.z), Is.EqualTo(-tilt).Within(0.02f), "카메라 롤");
            rc.DebugForceCounter();
            yield return null;
            yield return null;
            Assert.IsTrue(Child(game, "Wood Board L").gameObject.activeSelf, "나무판");
            Assert.IsTrue(Child(game, "Wood Board R").gameObject.activeSelf);

            // 액트 4 광신도: 성화
            rc.DebugJumpToAct(3);
            rc.DebugForceCounter();
            yield return null;
            yield return null;
            Assert.IsFalse(Child(game, "Wood Board L").gameObject.activeSelf);
            Assert.IsFalse(Child(game, "Cabin Lamp").gameObject.activeSelf);
            Assert.IsTrue(Child(game, "Holy Fire").GetComponent<Light>().enabled, "성화");
            Assert.That(Mathf.DeltaAngle(0f, cam.transform.eulerAngles.z), Is.EqualTo(0f).Within(0.02f), "배가 아니면 카메라는 돌지 않는다");

            // 액트 2 지하실: 전차와 청진기 아래에서 PhysX로 3초를 돌린다
            rc.DebugJumpToAct(1);
            rc.DebugForceCounter();
            game.UsePhysX = true;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            Assert.AreEqual("맹인 감정사", rc.boss.displayName);
            Assert.IsTrue(Child(game, "Basement Bulb").gameObject.activeSelf);
            Assert.IsTrue(Child(game, "Stethoscope").gameObject.activeSelf, "청진기");
            Assert.IsFalse(Child(game, "Holy Fire").GetComponent<Light>().enabled);
            string reason;
            Assert.IsTrue(rc.TryPlace(GiveLeadBar(rc).uid, 2, 0, false, 1, out reason), reason);
            Assert.IsTrue(rc.TryPlace(GiveLeadBar(rc).uid, 1, 0, false, 1, out reason), reason);
            Assert.IsTrue(rc.TryPlace(GiveLeadBar(rc).uid, 0, 0, false, 1, out reason), reason);
            rc.bag.cashG = 100;                                  // A열의 현금 100G(0.2 kg)로 0.948 대 0.951을 맞춘다
            Assert.IsTrue(rc.TryPlace(Bag.CashUid(0), 0, 2, false, 1, out reason), reason);
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.Result != null && rc.Result.committed, 30f, "판정과 커밋");
            DealResult r = rc.Result;
            Debug.Log("[PlayMode] 2단계 R5 PhysX: " + r.outcome + ", 전차 " + rc.Mods.envT0 + "초, 도장 구간 "
                + r.windowMinDeg.ToString("+0.000;-0.000") + "° ~ " + r.windowMaxDeg.ToString("+0.000;-0.000")
                + "°, 최대 " + r.maxAbsDeg.ToString("0.00") + "°, 해석 적분기와 최대 차이 " + game.Simulator.MaxDiffDeg.ToString("0.0000") + "°");
            Assert.AreEqual(300, r.stepsRun, "균형 배치는 전차와 청진기 아래에서도 붕괴하지 않는다");
            Assert.IsFalse(r.usedFallbackSolver);
            Assert.LessOrEqual(game.Simulator.MaxDiffDeg, 0.1f, "전차와 청진기가 PhysX 쪽에도 같은 토크로 들어간다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Stage2_Search_ScreensDrawWithoutErrors()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            game.IgnoreFocus = true;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            Assert.IsTrue(rc.Forfeit());
            Assert.IsTrue(rc.ConfirmResult());
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase, "첫 정비에는 수색이 없다");

            // 수색 예고를 받은 정비 화면: 가방 자리를 바꿀 수 있다
            rc.DebugNoticeSearch(3, true);
            ItemInstance first = rc.bag.items[0];
            yield return null;
            yield return null;
            Assert.IsTrue(rc.TryMoveInBag(first.uid, 1));
            Assert.AreEqual(1, rc.bag.items.IndexOf(first));

            // 다음 정비가 시작되면 정리 단계, 확인하면 결과, 다시 확인하면 정비
            Assert.IsFalse(rc.NextDeal());
            Assert.IsTrue(rc.TryBuy(PrototypeContent.FakeGold, out _));
            Assert.IsTrue(rc.NextDeal());
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "다음 거래의 배치 단계");
            Assert.IsTrue(rc.Forfeit());
            Assert.IsTrue(rc.ConfirmResult());
            Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
            Assert.AreEqual(3, rc.TidyLine);
            yield return null;
            yield return null;
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.AreEqual(MaintenancePhase.SearchResult, rc.MaintPhase);
            Assert.IsNotNull(rc.LastSearch);
            Debug.Log("[PlayMode] 수색: 줄 " + rc.LastSearch.line + ", " + rc.LastSearch.score + "점, 의심 " + rc.LastSearch.suspicionAfter + "%");
            yield return null;
            yield return null;
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase);
            Assert.IsTrue(rc.fenceSlots.Count == 6, "두 번째 정비는 장물아비: 진열 6칸");
            yield return null;
            yield return null;

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Stage2_Inspector_And_TrueEnding_Play()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            game.IgnoreFocus = true;
            game.unlockAllCycles = true;

            // 2회차: 액트 2 정산 뒤에 감찰관의 정리 화면이 뜬다
            game.cycle = 2;
            game.NewRun();
            RunController rc = game.Run;
            Assert.AreEqual(2, rc.Cycle);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(1);
            for (int deal = 0; deal < 4; deal++)
            {
                yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
                Assert.IsTrue(rc.Forfeit());
                rc.bag.cashG = 900;
                Assert.IsTrue(rc.ConfirmResult());
                if (rc.State == DealState.Maintenance)
                {
                    if (rc.MaintPhase != MaintenancePhase.Open) { rc.ConfirmSearch(); rc.ConfirmSearch(); }
                    while (rc.MissingNextBars > 0) Assert.IsTrue(rc.TryBuy(PrototypeContent.FakeGold, out _));
                    Assert.IsTrue(rc.NextDeal());
                }
            }
            Assert.AreEqual(DealState.ActSettlement, rc.State);
            rc.DebugSetSuspicion(30);
            yield return null;
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.IsTrue(rc.InspectorSearch, "감찰관의 정리 15초");
            yield return null;
            yield return null;
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.IsTrue(rc.LastSearch.inspector);
            Debug.Log("[PlayMode] 감찰관: " + rc.LastSearch.score + "점, 통과 " + rc.LastSearch.passed + ", 의심 " + rc.LastSearch.suspicionAfter + "%");
            yield return null;
            yield return null;

            // 3회차: 마지막 거래에서 기폭하면 진엔딩 시퀀스가 엔딩 카드까지 간다
            game.cycle = 3;
            game.NewRun();
            rc = game.Run;
            Assert.AreEqual(3, rc.Cycle);
            rc.bag.items.Clear();
            // 기본 시드의 R19 수색은 오른쪽 열을 연다. 금괴와 장물 1320G 외에 첩보 300G를 낸다.
            rc.bag.cashG = 1320 + 300;
            int[] endingBars = new int[3];
            rc.DebugJumpToAct(4);
            for (int deal = 0; deal < 3; deal++)
            {
                yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
                Assert.IsTrue(rc.Forfeit());
                Assert.IsTrue(rc.ConfirmResult());
                if (deal == 2)
                {
                    Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
                    Assert.AreEqual(5, rc.TidyLine);
                    Assert.AreEqual(2, rc.SearchScoreOfLine(rc.TidyLine));
                    // 네 번째 칸의 빈 틀을 세 번째 칸에 끼워 넣어 납탄을 수색 줄에서 뺀다.
                    Assert.IsTrue(rc.TryMoveInBag(rc.bag.items[3].uid, 2));
                    Assert.AreEqual(0, rc.SearchScoreOfLine(rc.TidyLine));
                    Assert.IsTrue(rc.ConfirmSearch());
                    Assert.IsTrue(rc.LastSearch.passed);
                    Assert.IsTrue(rc.ConfirmSearch());
                }
                // R18 장물상에서 실제로 사서 금괴에 심는다. R20에서 여덟 칸을 모두 쓴다.
                if (deal == 1)
                {
                    Assert.IsTrue(rc.SearchNoticed);
                    Assert.IsTrue(rc.TryBuyIntel(out string intelWhy), intelWhy);
                    Assert.AreEqual(5, rc.SearchNoticeLine);
                    int parts = 0;
                    for (int i = 0; i < rc.fenceSlots.Count; i++)
                    {
                        var slot = rc.fenceSlots[i];
                        if (slot.def.id != Stage2Items.C4 && slot.def.id != Stage2Items.LeadShot) continue;
                        Assert.IsTrue(rc.TryBuyFence(i, out string why), why);
                        int shell = rc.bag.items[parts].uid;
                        endingBars[parts++] = shell;
                        Assert.IsTrue(rc.TryCombine(shell, rc.bag.items[6].uid, out why), why);
                    }
                    Assert.AreEqual(3, parts);
                }
                Assert.IsFalse(rc.NextDeal(), "금괴가 부족한 정비에서 출발했다");
                while (rc.MissingNextBars > 0) Assert.IsTrue(rc.TryBuy(PrototypeContent.FakeGold, out _));
                Assert.IsTrue(rc.NextDeal());
            }
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "R20의 배치 단계");
            rc.DebugSetSuspicion(40);
            string reason;
            Assert.AreEqual(8, rc.bag.items.Count);
            Assert.AreEqual(0, rc.bag.cashG);
            Assert.AreEqual(0, rc.TabG);
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(rc.TryPlace(endingBars[i], i, 0, false, 1, out reason), reason);
            yield return null;
            yield return null;
            Assert.IsTrue(rc.Detonate(out reason), reason);
            yield return WaitFor(() => rc.Ending >= EndingPhase.Blast, 5f, "기폭");
            yield return null;
            yield return null;
            Assert.IsTrue(game.EndingBlastDone, "빔 조각과 소품이 파편으로 날아갔다");
            Assert.GreaterOrEqual(game.Debris.ActiveCount, EndingPlan.BeamPieces);
            yield return WaitFor(() => rc.EndingReached, 8f, "엔딩 카드");
            yield return null;
            Debug.Log("[PlayMode] 진엔딩: 최종 점수 " + rc.EndingScoreG + "G, 파편 " + game.Debris.ActiveCount + "개");

            // 새 판을 시작하면 저울이 다시 보인다
            game.cycle = 1;
            game.NewRun();
            yield return null;
            yield return null;
            Assert.IsFalse(game.EndingBlastDone);
            Assert.AreEqual(DealState.DealIntro, game.Run.State);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Stage2_Jobs_PlayInTheScene()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            game.IgnoreFocus = true;
            game.unlockAllCycles = true;
            game.cycle = 1;
            string reason;

            foreach (JobKind job in new[] { JobKind.Watchmaker, JobKind.GraveRobber, JobKind.Arsonist })
            {
                game.job = job;
                game.NewRun();
                RunController rc = game.Run;
                Assert.AreEqual(job, rc.Job);
                rc.bag.items.Clear();
                ItemInstance b1 = rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold)), b2 = rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
                foreach (ItemInstance bar in new[] { b1, b2 })
                {
                    ItemInstance core = rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
                    Assert.IsTrue(bar.TryInsertCore(core));
                    rc.bag.Remove(core.uid);
                }
                rc.DebugJumpToAct(0);
                yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
                Assert.IsTrue(rc.TryPlace(b1.uid, 1, 0, false, 1, out reason), reason);
                Assert.IsTrue(rc.TryPlace(b2.uid, 1, 0, false, 1, out reason), reason);

                if (job == JobKind.GraveRobber)
                {
                    ItemInstance stone = rc.bag.Add(rc.FindDef(Stage2Items.HollowWeight));
                    int col = -1, row = -1;
                    for (int i = 0; i < 9 && col < 0; i++)
                        if (!rc.BossCellTaken(i / 3, i % 3)) { col = i / 3; row = i % 3; }
                    Assert.IsTrue(rc.TryPlanThrow(stone.uid, col, row, 0.5f, out reason), reason);
                }
                else if (job == JobKind.Arsonist)
                {
                    ItemInstance fuel = rc.bag.Add(rc.FindDef(Stage2Items.Coolant));
                    Assert.IsTrue(rc.TryPlace(fuel.uid, 1, 2, false, 1, out reason), reason);
                    Assert.IsTrue(rc.TryPlanBurn(fuel.uid, out reason), reason);
                }
                yield return null;
                yield return null;                       // 직군 패널을 한 번 그린다

                Assert.IsTrue(rc.RingBell(out reason), reason);
                if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
                if (job == JobKind.GraveRobber)
                {
                    yield return WaitFor(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 80), 20f, "착지 뒤");
                    if (rc.State == DealState.Countdown)
                    {
                        yield return null;
                        Transform thrown = Child(game, "Thrown Item");
                        Assert.IsTrue(thrown.gameObject.activeSelf, "던진 소품이 보인다");
                        Assert.Less(thrown.localPosition.x, 0f, "보스 접시 쪽에 있다");
                    }
                }
                yield return WaitFor(() => rc.Result != null && rc.Result.committed, 30f, "판정과 커밋");
                DealResult r = rc.Result;
                Debug.Log("[PlayMode] " + job + ": " + r.outcome + ", " + r.stepsRun + "스텝, 구간 " + r.windowMinDeg.ToString("F2") + "~" + r.windowMaxDeg.ToString("F2")
                    + ", 의심 +" + r.suspicionAdded + " → " + r.suspicionAfter + "%");
                Assert.IsFalse(r.usedFallbackSolver);
                if (job == JobKind.Watchmaker) Assert.AreEqual(150, r.stepsRun);
                if (job == JobKind.GraveRobber)
                {
                    Assert.IsTrue(r.thrown);
                    // 다시 보기: 던진 소품이 날아가는 동안에도, 떨어진 뒤에도 보인다 (0.5초에 던졌다)
                    game.HoldTime = true;
                    Assert.IsTrue(game.SeekReplay(ReplayCut.PlacementEnd + 0.3f), "리플레이를 연다");
                    yield return null;
                    Renderer flying = game.ReplayThrown;
                    Assert.IsNotNull(flying);
                    Assert.IsTrue(flying.enabled && flying.gameObject.activeInHierarchy, "날아가는 동안 보인다");
                    float air = flying.transform.position.y;
                    float half = flying.transform.localPosition.x;
                    Assert.IsTrue(game.SeekReplay(ReplayCut.PlacementEnd + Mathf.Min(0.55f, (r.stepsRun - 1) * 3f / 300f)));
                    yield return null;
                    Assert.IsTrue(flying.gameObject.activeInHierarchy, "떨어진 뒤에도 보인다");
                    Assert.Less(flying.transform.localPosition.x, half - 0.02f, "보스 접시 쪽으로 갔다");
                    Assert.Less(flying.transform.position.y, air - 0.02f, "내려앉았다");
                    game.StopReplay();
                    game.HoldTime = false;
                    yield return null;
                }
                if (job == JobKind.Arsonist) Assert.IsTrue(r.burned);
            }

            game.job = JobKind.None;
            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Demo_RunsActOne_WithTwelveItems()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            game.IgnoreFocus = true;
            game.demo = true;
            game.NewRun();
            RunController rc = game.Run;
            Assert.AreEqual(12, rc.catalog.Length);
            Assert.AreEqual(1, rc.acts.Length);
            Assert.IsTrue(rc.rules.demo);
            yield return null;
            yield return null;
            game.demo = false;
            Object.Destroy(game.gameObject);
            yield return null;
        }

        /// <summary>
        /// 2단계 명세 4.1의 연출 5가지가 장면에서 도는지 본다: 내구도 1 경고와 손가락 튕김, 카운터를 꺼내는 손,
        /// 3초의 비네트·시야각·심박, 되감기 화면 효과, 도장의 히트스톱·셰이크·슬로모. 소리는 낸 횟수만 센다 (들어 볼 수는 없다).
        /// </summary>
        [UnityTest]
        public IEnumerator Stage2_Fx_PlayInTheScene()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            string reason;

            // 3. 내구도 1 경고: 얼음에 붉은 외곽선이 뛰고, 저울에 올리면 종에 점이 하나 붙는다. 5. 의심 80%: 손가락을 튕긴다
            ItemInstance ice = First(rc, PrototypeContent.Ice);
            ice.durability = 1;
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            Assert.IsTrue(rc.TryPlace(ice.uid, 0, 2, false, 1, out reason), reason);
            rc.DebugSetSuspicion(80);
            Assert.AreEqual(1, WearFx.RampageOnPan(rc));
            yield return WaitFor(() => game.FxWearPulse > 0.85f, 3f, "붉은 맥동");
            GameObject iceView = GameObject.Find(PrototypeContent.Ice + " " + ice.uid);
            Assert.IsNotNull(iceView);
            Color body = Tint(iceView.GetComponent<Renderer>());
            Debug.Log("[연출] 외곽선 셰이더 " + (game.WearOutlineSupported ? "사용" : "못 씀") + ", 켜진 외곽선 " + game.WearOutlinesShown + "개");
            if (game.WearOutlineSupported)
            {
                // 명세대로 외곽선이 뛴다: 얼음 상자에 붉은 띠가 둘리고, 얼음 자체의 색은 그대로 파랗다
                Transform outline = iceView.transform.Find("Wear Outline");
                Assert.IsNotNull(outline, "얼음에 외곽선이 붙는다");
                Assert.IsTrue(outline.gameObject.activeInHierarchy);
                Assert.AreEqual(1, game.WearOutlinesShown, "내구도 1인 것은 얼음 하나뿐");
                Assert.Greater(outline.localScale.x, 1f);
                Assert.Greater(outline.localScale.z, 1f);
                Color line = outline.GetComponent<Renderer>().sharedMaterial.color;
                Assert.Greater(line.r, 0.5f, "맥동이 높은 순간이라 밝은 붉은색");
                Assert.Greater(line.r, line.b * 3f);
                Assert.Greater(body.b, body.r, "얼음 자체는 파란색 그대로다");
            }
            else
            {
                Assert.Greater(body.r, body.b, "외곽선 셰이더를 못 쓰면 파란 얼음이 붉게 물든다");
            }
            yield return WaitFor(() => game.FxPlayed(FxSound.Snap) >= 2, 5f, "손가락 튕김 두 번");
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(right.snapping);

            // 종을 누르면 폭주 소품이 있으니 낮은 경고음이 한 번 난다. 검사 중에 되감아 배치로 돌아온다
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return null;
            yield return null;
            Assert.AreEqual(1, game.FxPlayed(FxSound.Warning));
            rc.RequestRewind();
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "검사 중 되감기");
            int scrubs = game.FxPlayed(FxSound.TapeScrub);

            // 5. 카운터를 켜고 거래를 소개부터 다시: 왼손이 백열등을 꺼내고 효과음이 난다
            rc.DebugSetSuspicion(0);
            ice.durability = ice.data.maxDurability;
            yield return null;
            Assert.AreEqual(0, game.WearOutlinesShown, "내구도가 돌아오면 외곽선이 꺼진다");
            rc.DebugForceCounter();
            yield return WaitFor(() => rc.State != DealState.DealIntro || rc.StateTime >= 0.4f, 10f, "거래 소개 0.4초");
            Assert.AreEqual(DealState.DealIntro, rc.State);
            yield return null;
            Assert.AreEqual(1, game.FxPlayed(FxSound.CounterHeatLamp));
            BossChoreography.Hands(rc, out left, out right);
            Assert.AreEqual(CounterKind.HeatLamp, left.presenting);
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            Assert.AreEqual(0f, game.FxVignette);
            float baseFov = game.FxFovDeg;

            // 1. 3초 카운트다운: 비네트가 조여 오고 시야각이 좁아지고 심장이 뛴다
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            int beatsBefore = game.FxPlayed(FxSound.Heartbeat);
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.State != DealState.Countdown || (rc.Phase == CountdownPhase.Running && rc.StepIndex >= 200), 30f, "스텝 200");
            Assert.AreEqual(DealState.Countdown, rc.State);
            game.HoldTime = true;
            yield return null;
            float level = rc.StepIndex / 300f;
            Assert.AreEqual(0.35f * level, game.FxVignette, 1e-4f);
            Assert.AreEqual(baseFov - 4f * level, game.FxFovDeg, 0.01f);
            Assert.AreEqual(4, game.FxPlayed(FxSound.Heartbeat) - beatsBefore, "스텝 0, 81, 141, 191에서 뛴다");
            Assert.AreEqual(0, game.FxPlayed(FxSound.Warning) - 1, "폭주 소품이 없으면 경고음이 없다");
            Debug.Log("[PlayMode] 연출 1: 스텝 " + rc.StepIndex + ", 비네트 " + game.FxVignette.ToString("0.000") + ", 시야각 " + baseFov.ToString("0.00")
                + "° → " + game.FxFovDeg.ToString("0.00") + "°");

            // 4. 되감기: 재생하는 동안만 화면 효과를 켜고 테이프 소리를 한 번 낸다
            game.HoldTime = false;
            Assert.IsFalse(game.FxPostOn);
            rc.RequestRewind();
            yield return WaitFor(() => RewindFx.Active(rc) || rc.State == DealState.Placement, 10f, "되감기 재생");
            Assert.IsTrue(RewindFx.Active(rc), "되감기 재생을 한 프레임도 보지 못했다");
            Assert.IsTrue(game.FxPostOn);
            Assert.AreEqual(scrubs + 1, game.FxPlayed(FxSound.TapeScrub));
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "되감기 뒤 배치 단계");
            yield return null;
            Assert.IsFalse(game.FxPostOn, "되감기가 끝나면 화면 효과를 끈다");
            Assert.AreEqual(0f, game.FxVignette);
            Assert.AreEqual(baseFov, game.FxFovDeg, 0.01f);
            Debug.Log("[PlayMode] 연출 4: 화면 셰이더 사용 가능 " + game.FxPostSupported + ", 효과를 건 프레임 " + game.FxPostFrames);

            // 2. 도장 쾅: 0.08초 멈추고, 카메라가 흔들리고, 0.3배속으로 무너진다
            beatsBefore = game.FxPlayed(FxSound.Heartbeat);
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.State == DealState.CollapseJudge, 30f, "판정");
            game.HoldTime = true;
            yield return null;
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(6, game.FxPlayed(FxSound.Heartbeat) - beatsBefore, "3초 동안 여섯 번 뛴다");
            Assert.AreEqual(1, game.FxPlayed(FxSound.StampImpact));
            Assert.Less(rc.StateTime, ImpactFx.HitStopSec, "판정 화면의 첫 프레임을 붙잡았다");
            Assert.AreEqual(0f, game.FxTimeScale, "히트스톱");
            Assert.Greater(game.FxShakeM, 0.005f, "카메라가 흔들린다");
            Assert.AreEqual(0, game.FxPlayed(FxSound.MetalCollapse), "붕괴음은 히트스톱이 끝난 뒤다");
            float shake = game.FxShakeM;
            game.HoldTime = false;
            yield return WaitFor(() => rc.StateTime >= 0.2f, 10f, "슬로모");
            if (rc.StateTime < ImpactFx.HitStopSec + ImpactFx.SlowSec) Assert.AreEqual(0.3f, game.FxTimeScale, 1e-5f, "0.3배속");
            Assert.AreEqual(1, game.FxPlayed(FxSound.MetalCollapse));
            yield return WaitFor(() => rc.StateTime >= 0.7f, 10f, "슬로모 끝");
            yield return null;
            Assert.AreEqual(1f, game.FxTimeScale);
            Assert.AreEqual(0f, game.FxShakeM, "0.3초 뒤에는 흔들리지 않는다");
            Debug.Log("[PlayMode] 연출 2: 첫 프레임 셰이크 " + shake.ToString("0.0000") + " m, 도장 소리 " + game.FxPlayed(FxSound.StampImpact)
                + "번, 붕괴음 " + game.FxPlayed(FxSound.MetalCollapse) + "번");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        /// <summary>
        /// 리플레이 (2단계 명세 4.1): R1을 성사시킨 뒤 15초 컷의 여러 시각으로 옮겨 장면이 그 구간대로 그려지는지 보고,
        /// 소리 파일을 쓴다. 프레임 그림을 찍는 내보내기는 화면이 있는 실행에서만 돌린다 (CI의 스크린샷 모드가 450장을 내보낸다).
        /// </summary>
        [UnityTest]
        public IEnumerator Stage2_Replay_PlaysTheCut_AndWritesTheSound()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");
            Assert.IsFalse(game.CanReplay, "아직 3초가 진행된 거래가 없다");
            float baseFov = game.FxFovDeg;

            // 천을 먼저 놓고 0.6초 뒤에 나머지를 놓는다
            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            float placedCloth = rc.StateTime;
            yield return WaitFor(() => rc.StateTime >= placedCloth + 0.6f, 5f, "0.6초");
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.Result != null && rc.Result.committed, 30f, "커밋");
            yield return null;
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.IsTrue(game.CanReplay);
            ReplayClip clip = rc.LastReplay;
            float stateTime = rc.StateTime;

            // 0.05초 (배치 4배속): 천만 놓여 있다
            game.HoldTime = true;
            Assert.IsTrue(game.SeekReplay(0.05f));
            yield return null;
            Assert.IsTrue(game.ReplayActive);
            Assert.AreEqual(1, game.ReplayVisibleItems, "천을 놓은 직후");
            Assert.IsFalse(game.CanReplay, "재생 중에는 또 열 수 없다");
            Assert.IsTrue(game.DialShown, "배치 구간에는 눈금판이 보인다");
            Assert.IsFalse(game.DialVerdictVisible);

            // 4.5초 (3초 구간의 가운데): 다섯 개가 다 있고, 빔은 기록의 스텝 150, 시야각은 2° 좁다
            Assert.IsTrue(game.SeekReplay(4.5f));
            yield return null;
            Assert.AreEqual(5, game.ReplayVisibleItems);
            Transform beam = GameObject.Find("BeamView").transform;
            int upright = 0, turned = 0;
            foreach (Transform part in GameObject.Find("PanView R").transform)      // 소품은 사슬에 매달린 접시에 딸려 있다
            {
                if (part.name != "Replay " + PrototypeContent.FakeGold || !part.gameObject.activeSelf) continue;
                Assert.AreEqual(0.052f, part.localScale.x, 1e-5f);
                Assert.AreEqual(0.112f, part.localScale.z, 1e-5f);
                if (Quaternion.Angle(part.localRotation, Quaternion.identity) < 0.1f) upright++;
                if (Quaternion.Angle(part.localRotation, Quaternion.Euler(0f, 90f, 0f)) < 0.1f) turned++;
            }
            Assert.AreEqual(1, upright);
            Assert.AreEqual(1, turned);
            Assert.AreEqual(clip.ThetaAt(150), Mathf.DeltaAngle(0f, beam.localEulerAngles.z), 0.01f);
            Assert.AreEqual(baseFov - 2f, game.FxFovDeg, 0.01f);
            Assert.AreEqual(0.175f, game.FxVignette, 1e-4f);

            // 8.99초 (붕괴 구간의 끝): 천과 납 둘은 테이블에 떨어져 누웠고, 접시에는 금괴 둘이 남았다
            Assert.IsTrue(game.SeekReplay(8.99f));
            yield return null;
            Assert.AreEqual(5, game.ReplayVisibleItems);
            int fallen = 0;
            foreach (Transform part in GameObject.Find("PanView R").transform)
                if (part.name.StartsWith("Replay ") && part.position.y < StageGeometry.TableY + 0.05f) fallen++;
            Assert.AreEqual(3, fallen, "천과 납 둘은 테이블 위에 있다");
            Assert.AreEqual(baseFov, game.FxFovDeg, 0.01f);
            Assert.IsTrue(game.DialShown, "붕괴 구간에는 눈금판이 보인다");
            Assert.IsTrue(game.DialVerdictVisible, "붕괴 구간에는 판정 표시가 선다");
            Assert.IsTrue(game.DialZonesDimmed);
            Assert.IsTrue(GameObject.Find("Needle") != null, "바늘도 보인다");

            // 돈 구간(10초)과 로고 구간(13.5초): 눈금판과 바늘을 숨겨, 흐린 구역과 판정 표시가 남지 않는다
            Assert.IsTrue(game.SeekReplay(10f));
            yield return null;
            Assert.AreEqual(3, game.ReplayVisibleItems, "금괴는 보스가 가져갔다");
            Assert.IsFalse(game.DialShown, "돈 구간에는 눈금판이 없다");
            Assert.IsFalse(game.DialVerdictVisible);
            Assert.IsFalse(game.DialZonesDimmed);
            Assert.IsNull(GameObject.Find("Needle"), "바늘도 숨는다");
            Assert.IsTrue(game.SeekReplay(13.5f));
            yield return null;
            Assert.IsFalse(game.DialShown, "로고 구간에도 눈금판이 없다");
            // 붕괴 구간으로 되돌아가면 다시 보인다
            Assert.IsTrue(game.SeekReplay(8.99f));
            yield return null;
            Assert.IsTrue(game.DialShown);
            Assert.IsTrue(game.DialVerdictVisible);
            Assert.IsNotNull(GameObject.Find("Needle"), "되돌아가면 바늘도 다시 보인다");
            Assert.AreEqual(stateTime, rc.StateTime, "리플레이 동안 게임의 시간은 흐르지 않는다");

            // 시간을 풀면 컷이 흐르고, 닫으면 실제 장면으로 돌아온다
            game.HoldTime = false;
            yield return null;
            yield return null;
            Assert.Greater(game.ReplayTime, 8.99f);
            game.StopReplay();
            yield return null;
            yield return null;
            Assert.IsFalse(game.ReplayActive);
            Assert.IsNull(GameObject.Find("Replay " + PrototypeContent.FakeGold), "리플레이용 소품은 치운다");
            Assert.IsTrue(game.DialShown, "리플레이를 닫으면 눈금판과 바늘이 돌아온다");
            Assert.IsNotNull(GameObject.Find("Needle"));
            Assert.Greater(rc.StateTime, stateTime, "게임의 시간이 다시 흐른다");
            Debug.Log("[PlayMode] 리플레이: 거래 " + clip.dealNumber + ", " + clip.outcome + ", 소품 " + clip.items.Count + "개, 현금 " + clip.cashBeforeG + " → " + clip.cashAfterG + "G");

            // 화면으로 보는 리플레이: 소리를 섞느라 멈칫한 시간만큼 그림이 앞서 나가지 않는다
            Assert.IsTrue(game.StartReplay());
            yield return null;
            yield return null;
            Assert.LessOrEqual(game.ReplayTime, 0.05f, "그림과 소리가 같이 시작한다");
            game.StopReplay();
            yield return null;

            // 폴더를 만들 수 없는 곳으로 내보내면 그만두고 게임으로 돌아온다 (리플레이에 갇히지 않는다)
            string blocker = System.IO.Path.Combine(Application.temporaryCachePath, "rs-replay-blocker");
            System.IO.File.WriteAllText(blocker, "x");
            yield return game.ExportReplay(System.IO.Path.Combine(blocker, "replay"), 90);
            System.IO.File.Delete(blocker);
            Assert.IsFalse(game.ReplayActive);
            Assert.IsFalse(game.ReplayExporting);
            Assert.IsTrue(game.CanReplay);

            // 소리 한 줄: 15초, 16비트 모노 WAV
            string dir = System.IO.Path.Combine(Application.temporaryCachePath, "rs-replay-test");
            PrototypeGame.WriteReplaySound(clip, dir);
            string wav = System.IO.Path.Combine(dir, "audio.wav");
            Assert.IsTrue(System.IO.File.Exists(wav));
            Assert.AreEqual(44 + 15 * FxSynth.SampleRate * 2, new System.IO.FileInfo(wav).Length);
            System.IO.File.Delete(wav);

            // 프레임 그림 내보내기: 화면이 있는 실행에서만 (프레임 끝을 기다려 화면을 읽는다). 90장마다 한 장, 다섯 장
            if (!Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                yield return game.ExportReplay(dir, 90);
                Assert.AreEqual(5, game.LastReplayFrames);
                Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(dir, "frame_0005.jpg")));
                Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(dir, "README.txt")));
                Assert.IsFalse(game.ReplayActive);
                foreach (string f in System.IO.Directory.GetFiles(dir)) System.IO.File.Delete(f);
            }
            else
            {
                Debug.Log("[PlayMode] 화면이 없는 실행이라 프레임 그림 내보내기는 건너뛴다");
            }
            if (System.IO.Directory.Exists(dir) && System.IO.Directory.GetFiles(dir).Length == 0) System.IO.Directory.Delete(dir);

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Stage2_NewItems_ShowInTheScene()
        {
            PrototypeGame game = FindOrCreate();
            yield return null;
            yield return null;
            RunController rc = game.Run;
            game.IgnoreFocus = true;
            Assert.AreEqual(30, rc.catalog.Length, "기본 소품은 30종이다");
            yield return WaitFor(() => rc.State == DealState.Placement, 10f, "배치 단계");

            ItemInstance smoke = rc.bag.Add(rc.FindDef(Stage2Items.Smoke));
            ItemInstance under = rc.bag.Add(rc.FindDef(Stage2Items.UnderWeight));
            ItemInstance big = rc.bag.Add(rc.FindDef(Stage2Items.BigGold));
            ItemInstance basePlate = rc.bag.Add(rc.FindDef(Stage2Items.FalseBase));
            ItemInstance powder = rc.bag.Add(rc.FindDef(Stage2Items.Gunpowder));
            string reason;
            Assert.IsTrue(rc.TryPlace(smoke.uid, 0, 0, false, 1, out reason), reason);
            Assert.IsTrue(rc.TryPlace(under.uid, 1, 0, false, 1, out reason), reason);
            Assert.IsTrue(rc.TryPlace(big.uid, 2, 0, false, 1, out reason), reason);
            Assert.IsTrue(rc.TryPlace(basePlate.uid, 0, 2, true, 1, out reason), reason);
            Assert.IsTrue(rc.TryPlace(powder.uid, 2, 2, false, 1, out reason), reason);
            Assert.IsTrue(rc.TrySetTimer(powder.uid, 0, 1.0f, 0f, out reason), reason);
            yield return null;
            yield return null;

            Assert.IsTrue(Child(game, "Smoke " + smoke.uid).gameObject.activeSelf, "연기가 보인다");
            Transform hung = Child(game, Stage2Items.UnderWeight + " " + under.uid);
            Assert.Less(hung.localPosition.y, -ScaleGeometry.PanDrop, "밑걸이 추는 접시 밑에 있다");
            for (int col = 0; col < 3; col++)
            {
                Transform link = Child(game, "Hanger " + col);
                Assert.AreSame(hung.parent, link.parent);
                Assert.AreEqual(0.24f + col * 0.06f, link.localPosition.x, 1e-6f);
                Assert.AreEqual(hung.localPosition.z, link.localPosition.z, 1e-6f);
                Assert.AreEqual(-0.108f, link.localPosition.y + link.localScale.y / 2, 1e-6f);
                Assert.AreEqual(hung.localPosition.y + hung.localScale.y / 2,
                    link.localPosition.y - link.localScale.y / 2, 1e-6f);
                Assert.IsNull(link.GetComponent<Collider>());
            }
            Transform tall = Child(game, Stage2Items.BigGold + " " + big.uid);
            Assert.Greater(tall.localScale.y, 0.07f, "대형 틀은 두 층 높이다");
            Transform baseModel = Child(game, Stage2Items.FalseBase + " " + basePlate.uid);
            Assert.AreEqual(0.052f, baseModel.localScale.x, 1e-5f);
            Assert.AreEqual(0.112f, baseModel.localScale.z, 1e-5f);
            Assert.AreEqual(0.27f, baseModel.localPosition.x, 1e-5f);
            Assert.AreEqual(0.06f, baseModel.localPosition.z, 1e-5f);
            Assert.Less(Quaternion.Angle(baseModel.localRotation, Quaternion.Euler(0f, 90f, 0f)), 0.1f);
            Renderer plateRenderer = baseModel.GetComponent<Renderer>();
            Renderer goldRenderer = tall.GetComponent<Renderer>();
            Assert.AreSame(goldRenderer.sharedMaterial, plateRenderer.sharedMaterial);
            Assert.AreNotEqual(Tint(goldRenderer), Tint(plateRenderer));
            Assert.AreEqual(2, rc.VisibleBars, "대형 틀은 금괴 2개");

            // 3초를 돌린다: 화약이 1.0초에 터지고 오류 없이 판정까지 간다
            Assert.IsTrue(rc.RingBell(out reason), reason);
            if (rc.HasRaid) Assert.IsTrue(rc.TryDistract());
            yield return WaitFor(() => rc.Result != null && rc.Result.committed, 30f, "판정과 커밋");
            DealResult r = rc.Result;
            Debug.Log("[PlayMode] 2단계 소품 장면: " + r.outcome + ", " + r.stepsRun + "스텝, 노출 " + r.exposedCount + "개 (밀수품 " + r.exposedContraband + "개)");
            Assert.IsFalse(r.usedFallbackSolver);
            Assert.GreaterOrEqual(r.exposedContraband, 1, "화약은 천 밖에 있었다");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator R1_WithAnalyticSolver_Succeeds() { yield return PlayR1(false); }

        [UnityTest]
        public IEnumerator R1_WithPhysX_Succeeds() { yield return PlayR1(true); }
    }
}
