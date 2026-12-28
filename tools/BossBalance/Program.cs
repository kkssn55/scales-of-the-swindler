using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using RiggedScale.Balance;
using RiggedScale.Core;

namespace RiggedScale.BossBalance
{
    // Private lab harness. Only the fixed-size boss observation goes to the local Worker.
    // Commands and per-run statistics stay on the pipe to compare.mjs.
    static class Program
    {
        static void Main()
        {
            Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
            string command;
            while ((command = Console.ReadLine()) != null)
            {
                var a = command.Split(' ');
                if (a.Length != 3 || !(a[0] == "off" || a[0] == "on") ||
                    !(a[1] == "ordinary" || a[1] == "careful" || a[1] == "pocket") || !int.TryParse(a[2], out int index) ||
                    index < 0 || index > 10000000) throw new InvalidDataException("Invalid simulation request");
                var style = a[1] == "ordinary" ? PlayerStyle.Ordinary() : PlayerStyle.Careful();
                Run(style, Survey.Seed(index), a[0] == "on", a[1] == "pocket");
            }
        }

        static void Run(PlayerStyle style, uint seed, bool enabled, bool pocket)
        {
            var bot = new Player(style, seed);
            var rc = bot.Controller;
            var exchange = new BossExchange();
            var deals = new List<object>();
            var books = new List<object>();
            var timer = Stopwatch.StartNew();
            int initial = -1;
            // Use the normal Unity campaign setting. Ordinary and careful players defend
            // early. The bonus-seeking profile is an upper bound on button timing skill.
            rc.DuelsEnabled = true;
            bot.CountdownInput += game =>
            {
                if (pocket && game.InGold) game.TrySleight();
                else if (pocket ? game.CounterNow : game.CanDistract) game.TryDistract();
            };
            rc.StateChanged += phase =>
            {
                if (phase == DealState.DealIntro) initial = rc.Suspicion;
                if (phase != DealState.ActSettlement) return;
                var b = rc.Settlement;
                books.Add(new {
                    act = b.actNumber, before = b.debtBeforeG, due = b.mandatoryG, paid = b.paid,
                    debt = b.remainingDebtG, fromStash = b.fromStashG, suspicion = b.suspicionBefore
                });
            };
            bot.Committed += game =>
            {
                if (!game.TryGetBossState(out var s) || s.DealIndex != deals.Count + 1 || initial < 0)
                    throw new InvalidDataException("Incomplete or repeated verdict");
                var result = game.Result;
                var terms = game.Terms;
                bool request = exchange.TryOpen(game, enabled, timer.Elapsed.TotalSeconds, out var snapshot);
                BossTerms next = default;
                if (request)
                {
                    Console.WriteLine("STATE " + snapshot.ToJson());
                    string line = Console.ReadLine() ?? throw new EndOfStreamException();
                    if (line.Length < 2 || line[0] != 'F' && line[0] != 'T' ||
                        !exchange.TryAccept(game, timer.Elapsed.TotalSeconds, line.Substring(1), line[0] == 'F', out next, out _))
                        throw new InvalidDataException("The client rejected or timed out on the local reply at deal " + s.DealIndex);
                }
                deals.Add(new {
                    n = s.DealIndex, start = initial, suspicion = s.Suspicion, debt = s.DebtG,
                    outcome = result.outcome.ToString(), caught = result.busted,
                    type = terms.Action.Type, amount = terms.Action.Magnitude,
                    watch = BossVocabulary.Tag(terms.WatchedTag), reused = (result.tags & terms.WatchedTag) != 0,
                    steps = game.CountdownSteps, ran = result.stepsRun,
                    basic = game.Round.requiredBars * game.Round.payoutPerBarG,
                    promised = game.PromisedGold, payout = result.payoutG, bonus = result.sleightG,
                    guard = game.Guard.ToString(), added = result.suspicionAdded,
                    rate = terms.SuspicionPercent(game.boss.suspicionMulPercent), request,
                    accepted = next.Action.Type, magnitude = next.Action.Magnitude
                });
            };
            RunLog run = bot.Play();
            if (deals.Count != run.lastDeal || deals.Count > 20)
                throw new InvalidDataException("Incomplete run at " + run.lastDeal);
            Console.WriteLine("RESULT " + JsonSerializer.Serialize(new {
                seed, won = run.cleared, cause = run.end, wins = run.wins, unplaced = run.unplaced, books, deals
            }));
        }
    }
}
