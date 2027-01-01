using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Tests
{
    // Replay the browser plans against the actual HUD. A legal controller
    // operation can still be impossible for the player if a button is hidden.
    // The WebGL job separately exercises input, rendering, storage and audio.
    public class WebPlayerPlanTests
    {
        [TestCase("caught", 1, Fate.Caught, 2)]
        [TestCase("default", 1, Fate.Defaulted, 12)]
        [TestCase("path1", 1, Fate.Paid, 20)]
        [TestCase("voice-sweep", 1, Fate.Paid, 20)]
        [TestCase("collector", 1, Fate.Paid, 20)]
        [TestCase("path2", 2, Fate.Paid, 20)]
        [TestCase("path3", 3, Fate.Free, 20)]
        public void VisibleButtonsReachTheEnding(string plan, int cycle, Fate expected, int deals)
        {
            foreach (int width in plan == "voice-sweep" ? new[] { 1600, 1948, 1200 } : new[] { 1600, 1948 })
                Follow(plan, width, cycle, expected, deals);
        }

        [TestCase(1600)]
        [TestCase(1200)]
        public void EarlyConfirmOnlyCarriesACommittedVerdictIntoItsOwnReward(int width)
        {
            Follow("voice-sweep", width, 1, Fate.Paid, 20, true);
        }

        static void Follow(string plan, int width, int cycle, Fate expected, int deals, bool fastSweep = false)
        {
            uint seed = 20261220u;
            for (int i = 1; i < cycle; ++i) seed = unchecked(seed * 1664525u + 1013904223u);
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), seed, null);
            rc.DuelsEnabled = true;
            rc.SetCycle(cycle);
            rc.StartRun();
            var v = new HudView { rc = rc, meta = new MetaProgress(), drag = new DragSession(rc),
                canReplay = true, landed = 1f, w = width, h = 900f };
            var hud = new Hud();
            string action = plan;
            var voices = new VoiceDirector();
            var reactions = new ReactionGate();
            var calls = new System.Collections.Generic.HashSet<int>();
            var openings = new System.Collections.Generic.HashSet<int>();
            int serial = -1;
            var verdicts = new System.Collections.Generic.HashSet<int>();
            int quickConfirm = 0;
            string lastEnding = null;

            void Frame(float dt = .04f)
            {
                v.clock += dt;
                rc.Tick(dt);
                voices.Tick(v, dt);
                if (voices.Serial != serial)
                {
                    serial = voices.Serial;
                    v.spoken = voices.Current;
                    v.spokenText = null;
                    if (v.spoken?.Category == "intro") openings.Add(rc.DealNumber);
                    if (v.spoken?.Category == "ending") lastEnding = v.spoken.Id;
                    if (plan == "voice-sweep" && v.spoken?.Category == "judge")
                    {
                        Assert.True(rc.Result.committed && !rc.Result.busted, action);
                        if (fastSweep)
                        {
                            Assert.AreEqual(quickConfirm, rc.DealNumber, action);
                            Assert.True(rc.ShopOpen && rc.LootOpen, action);
                        }
                        else Assert.AreEqual(DealState.CollapseJudge, rc.State, action);
                        Assert.AreEqual(DealOutcome.Success, rc.Result.outcome, action);
                        Assert.AreEqual(Dialogue.Rival(rc), v.spoken.Speaker, action);
                        Assert.True(verdicts.Add(rc.DealNumber), action);
                    }
                }
                if (v.spoken != null)
                {
                    if (!v.spoken.Allowed(rc.State, rc.Phase))
                        Assert.Fail(action + " leaked " + v.spoken.Id + " into " + rc.State + "/" + rc.Phase);
                    if (width == 1948 && reactions.TryClaim(rc, v.spoken, out var reaction))
                    {
                        Assert.True(calls.Add(rc.DealNumber), action);
                        Assert.True(rc.State == DealState.ActSettlement ||
                            rc.State == DealState.CollapseJudge && rc.Result.committed);
                        Assert.AreEqual(v.spoken.Speaker, reaction.Speaker);
                        v.spokenText = reaction.Caption;
                    }
                }
                hud.Build(v, dt);
                if (v.spoken != null && !v.route && !v.coinBook)
                {
                    int name = hud.g.draws.FindLastIndex(x => x.kind == HudKind.Text && x.text == v.spoken.Name);
                    if (name < 1) Assert.Fail(action + " missing caption " + v.spoken.Id);
                    var band = hud.g.draws[name - 1];
                    foreach (var hit in hud.g.hits)
                    {
                        if (!hit.on || hit.act == HudAct.Block || hit.act == HudAct.None) continue;
                        float x = hit.x + .5f * hit.w, y = hit.y + .5f * hit.h;
                        if (x > band.x && x < band.x + band.w && y > band.y && y < band.y + band.h)
                            Assert.Fail(action + " caption " + v.spoken.Id + " covered " + hit.act + " in " + rc.State);
                    }
                }
            }

            void Until(Func<bool> ready)
            {
                for (int i = 0; !ready() && i < 400; ++i) Frame();
                Assert.IsTrue(ready(), action + " stalled in " + rc.State);
            }

            HudHit Find(HudAct act, int? a = null, int? b = null, string id = null)
            {
                return hud.g.hits.FirstOrDefault(h => h.on && h.act == act && (a == null || a == h.a)
                    && (b == null || b == h.b) && (id == null || h.id == id));
            }

            void Click(HudAct act, int? a = null, int? b = null, string id = null)
            {
                for (int i = 0; i < 65 && !Find(act, a, b, id).on; ++i) Frame();
                var hit = Find(act, a, b, id);
                if (!hit.on)
                {
                    string why = hud.g.hits.FirstOrDefault(h => h.act == act && (id == null || h.id == id)).why;
                    string bag = string.Join(", ", rc.bag.items.Select(it => it.uid + " " + it.data.id));
                    Assert.Fail($"{plan} {width} {action} missing {act} in {rc.State}/{rc.MaintPhase} {v.note} {why} " +
                        $"{rc.bag.cashG}G, {rc.TabG}G on tab, needs {rc.MissingNextBars}, {bag}");
                }
                float x = hit.x + hit.w * .5f, y = hit.y + hit.h * .5f;
                Assert.IsTrue(x >= 0 && y >= 0 && x < v.w && y < v.h, action);
                var press = hud.Press(x, y);
                var release = hud.Release(x, y);
                Assert.IsTrue(press.Same(hit), action);
                if (act == HudAct.Grab)
                {
                    Assert.IsTrue(v.drag.Begin(hit.a), action);
                    v.drag.Carry();
                }
                else if (act != HudAct.Block)
                {
                    Assert.IsTrue(hit.press || release.Same(hit), action);
                    Assert.IsTrue(HudCommands.Run(v, hit), action);
                    voices.Action(act);
                }
                Frame(.08f);
            }

            void Settle()
            {
                if (rc.State == DealState.DealIntro) Until(() => rc.State != DealState.DealIntro);
                if (rc.State == DealState.Placement) Until(() => rc.StateTime >= .35f);
                if (rc.State == DealState.Countdown) Until(() => rc.State != DealState.Countdown);
                if (rc.State == DealState.CollapseJudge)
                {
                    // Exercise both a quick confirm (no request out of scene) and a natural
                    // commit (numeric reactions allowed after the rewind window closes).
                    if (width == 1948 || (plan == "voice-sweep" && !fastSweep))
                        Until(() => rc.State != DealState.CollapseJudge || rc.Result.committed);
                    Until(() => rc.State != DealState.CollapseJudge || Find(HudAct.Confirm).on);
                    if (rc.State == DealState.CollapseJudge)
                    {
                        if (fastSweep)
                        {
                            Assert.False(rc.Result.committed, action);
                            quickConfirm = rc.DealNumber;
                        }
                        Click(HudAct.Confirm);
                        if (fastSweep)
                        {
                            Assert.AreEqual(quickConfirm, rc.DealNumber, action);
                            if (rc.State == DealState.ActSettlement)
                                Assert.AreEqual("ending", v.spoken?.Category, action);
                            else if (rc.MaintPhase == MaintenancePhase.Tidy)
                                Assert.AreEqual("inspector", v.spoken?.Speaker, action);
                            else Assert.AreEqual("judge", v.spoken?.Category, action);
                        }
                        quickConfirm = 0;
                    }
                }
                if (rc.State == DealState.ActSettlement) Until(() => rc.StateTime > 1.35f);
            }

            string folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "plans");
            // The normal paid path concedes deal 20. Exercise the devil's successful final
            // verdict too, without granting inventory, changing the seed or forcing a result.
            var commands = plan == "voice-sweep"
                ? File.ReadLines(Path.Combine(folder, "path1.txt")).TakeWhile(s => !s.StartsWith("18 Loot ", StringComparison.Ordinal))
                    .Concat(File.ReadLines(Path.Combine(folder, "voice-finish.txt")))
                : File.ReadLines(Path.Combine(folder, plan + ".txt"));
            foreach (var line in commands)
            {
                action = line;
                string[] fields = line.Split(' ');
                int Arg(int i) => int.Parse(fields[i + 1]);
                if (fields[1] == "Sleight")
                {
                    Assert.AreEqual(int.Parse(fields[0]), rc.DealNumber, action);
                    Until(() => rc.State != DealState.Countdown || rc.InGold);
                    Assert.IsTrue(rc.InGold, action);
                    Click(HudAct.Sleight);
                    Assert.IsTrue(rc.Hand == Sleight.One || rc.Hand == Sleight.Double, action);
                    continue;
                }
                Settle();
                Assert.AreEqual(int.Parse(fields[0]), rc.DealNumber, action);
                // A fast placement can change the cash loot tier. Exercise
                // both sides of the 20 s cutoff with the same input script.
                if (plan == "collector" && width == 1948 && fields[1] == "Bell")
                    Frame(Rewards.SwiftSec + 1f);
                switch (fields[1])
                {
                    case "Bell":
                        var warning = rc.RiskAtBell.Inspection;
                        Click(HudAct.Bell);
                        Assert.AreEqual(warning.Trace, rc.TraceSumAtBell, action);
                        Assert.AreEqual(warning.Threat, rc.Threat, action);
                        Assert.AreEqual(warning.ReadTrick, rc.ReadTrick, action);
                        Click(HudAct.Distract);
                        Assert.AreEqual(Parry.Safe, rc.Guard);
                        break;
                    case "Drop":
                        Click(HudAct.Grab, Arg(1));
                        if (v.drag.Rotated != (Arg(4) == 1)) Click(HudAct.TurnItem);
                        Click(HudAct.PlaceCell, Arg(2), Arg(3));
                        Assert.IsTrue(!v.drag.Active && rc.layout.IsPlaced(Arg(1)), action);
                        break;
                    case "Forfeit":
                        Click(HudAct.Block, 7302, id: "forfeit");
                        Click(HudAct.Forfeit);
                        break;
                    case "Buy":
                        Click(HudAct.Buy, id: fields[2]);
                        break;
                    case "Search":
                        if (rc.MaintPhase == MaintenancePhase.Tidy) Click(HudAct.Search);
                        if (rc.MaintPhase == MaintenancePhase.SearchResult) Click(HudAct.Search);
                        break;
                    case "Stash":
                        if (fields.Length > 2 && rc.bag.cashG <= Arg(1)) break;
                        if (Find(HudAct.Block, 7302, 0, "unstow").on)
                            Click(HudAct.Block, 7302, 0, "unstow");
                        Click(HudAct.Stash);
                        break;
                    case "Combine":
                    case "Repair":
                    case "Discard":
                        if (v.selected != Arg(1))
                        {
                            if (v.selected != 0) Click(HudAct.Select, v.selected);
                            Click(HudAct.Select, Arg(1));
                        }
                        if (fields[1] == "Discard" && !Find(HudAct.Discard, Arg(1)).on)
                            Click(HudAct.Block, 7302, Arg(1), "toss");
                        Click(Enum.Parse<HudAct>(fields[1]), Arg(1), fields.Length > 3 ? Arg(2) : null);
                        break;
                    default:
                        Click(Enum.Parse<HudAct>(fields[1]), fields.Length > 2 ? Arg(1) : null);
                        break;
                }
            }
            Settle();
            if (rc.State == DealState.TrueEnding) Until(() => rc.EndingReached);
            Assert.AreEqual(expected, rc.FinalFate);
            Assert.AreEqual(deals, rc.DealNumber);
            v.meta.Note(rc);
            Assert.AreEqual(plan == "collector" ? BossCoin.FullMask : 0, v.meta.bossCoins);
            Until(() => !rc.InFall);
            Assert.AreEqual(deals, openings.Count, plan + " missing deal introduction");
            Assert.NotNull(lastEnding, plan + " ending");
            if (plan == "voice-sweep")
            {
                // Early confirmation can lead straight to the inspector or
                // the settlement narrator. Those scenes own the next line.
                if (fastSweep)
                {
                    var searches = commands.Where(s => s.EndsWith(" Search", StringComparison.Ordinal))
                        .Select(s => int.Parse(s.Split(' ')[0]));
                    CollectionAssert.AreEquivalent(Enumerable.Range(1, 20).Where(d => d % 4 != 0).Except(searches), verdicts);
                }
                else Assert.AreEqual(20, verdicts.Count, "Require a successful voice cue at every judgment");
                Assert.AreEqual("narrator_ending_paid", lastEnding);
            }
            if (width == 1948 && deals == 20)
                Assert.Greater(calls.Count, 4, plan + " should speak verdicts as well as settlements");
            if (expected == Fate.Free) Assert.AreEqual("narrator_ending_free", lastEnding);
            TestContext.Out.WriteLine($"{plan} width={width} openings={openings.Count} live={calls.Count} end={lastEnding}");
            Click(HudAct.Route);
            Assert.Null(voices.Current, "ledger must silence speech");
            if (plan == "collector")
            {
                Click(HudAct.CoinBook);
                Assert.IsTrue(v.coinBook);
                for (int i = 0; i < BossCoin.Count; i++)
                {
                    Click(HudAct.PickCoin, i);
                    Assert.AreEqual(i, v.coinFocus);
                    Assert.IsTrue(hud.g.draws.Any(d => d.text == BossCoin.At(i).name));
                }
                Click(HudAct.CloseCoins);
                Assert.IsFalse(v.coinBook);
                Assert.IsTrue(v.route);
                Assert.AreEqual(BossCoin.FullMask, MetaProgress.FromText(v.meta.ToText()).bossCoins);
            }
            for (int i = 1; i <= 4; ++i)
            {
                Click(HudAct.InspectFate, i);
                Assert.AreEqual((Fate)i, v.focusFate);
            }
            Click(HudAct.CloseRoute);
            Assert.IsFalse(v.route);
        }
    }
}
