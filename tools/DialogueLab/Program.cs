using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using RiggedScale.Balance;
using RiggedScale.Core;

namespace RiggedScale.DialogueLab
{
    // The private pipe carries only scripted fixture input. No logs from Unity, audio
    // devices, user data, save files, network configuration or API keys are read.
    static class Program
    {
        static string Read() => Console.ReadLine() ?? throw new EndOfStreamException();
        static void Require(bool value, string why)
        {
            if (!value) throw new InvalidDataException(why);
        }

        static void Main()
        {
            Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
            string request;
            while ((request = Console.ReadLine()) != null)
            {
                var a=request.Split(' ');
                Require(a.Length==3 && (a[1]=="ordinary" || a[1]=="careful" || a[1]=="pocket")
                    && (a[0]=="silent" || a[0]=="decline" || a[0]=="oath" || a[0]=="bluff" || a[0]=="deny"),
                    "Unknown lab case");
                int index=int.Parse(a[2]);
                Require(index>=0 && index<10000,"Invalid seed index");
                Play(a[0],a[1],Survey.Seed(index));
            }
        }

        static void Play(string mode,string style,uint seed)
        {
            var bot=new Player(style=="ordinary" ? PlayerStyle.Ordinary() : PlayerStyle.Careful(), seed);
            var rc=bot.Controller;
            var watch=Stopwatch.StartNew();
            var talk=new BossTalk();
            var deals=new List<object>();
            var books=new List<object>();
            int initial=-1;
            bool due=false;
            rc.DuelsEnabled=true;
            rc.StateChanged+=phase=>{
                if (phase==DealState.DealIntro) initial=rc.Suspicion;
                if (phase==DealState.ActSettlement) books.Add(new {act=rc.Settlement.actNumber,paid=rc.Settlement.paid});
            };
            bot.CountdownInput+=game=>{
                Require(!talk.Visible && !talk.Eligible(game),"Dialogue entered the simulation");
                if (style=="pocket" && game.InGold) game.TrySleight();
                else if (style=="pocket" ? game.CounterNow : game.CanDistract) game.TryDistract();
            };
            bot.Committed+=game=>{
                Require(game.TryGetBossState(out var s) && s.DealIndex==deals.Count+1 && initial>=0,
                    "Incomplete or repeated verdict");
                int n=s.DealIndex;
                var result=game.Result;
                var terms=game.Terms;
                bool wanted=mode=="oath" ? n%4==1 || due : n==1 || n%4==3;
                bool request=mode!="silent" && wanted && talk.Eligible(game);
                string proof="None", pledge="none";
                BossTerms next=default;
                if (request)
                {
                    Require(talk.Begin(game),"Panel did not open");
                    proof=talk.Proof.ToString();
                    Require(due==(talk.Proof!=PledgeProof.None),"Wrong verification window");
                    due=false;
                    if (mode!="decline")
                    {
                        Console.WriteLine("STATE "+s.ToJson());
                        string claim=Read();
                        var start=watch.Elapsed.TotalSeconds;
                        Require(talk.Send(game,start,claim,out string body),"Claim rejected");
                        Console.WriteLine("TURN "+body);
                        Console.WriteLine("RECEIPT "+talk.PledgeReceipt);
                        Console.WriteLine("ASK "+BossQuestions.For(s,talk.Proof));
                        string answer=Read();
                        Require(talk.Receive(game,watch.Elapsed.TotalSeconds,answer) && !talk.Capped,
                            "Rejected/late reply, deal "+n);
                        next=talk.Granted;
                        pledge=BossVocabulary.Tag(talk.Promised);
                        due=talk.Promised!=ItemTag.None;
                    }
                    talk.Close();
                    Require(!talk.Eligible(game),"Reopened a consumed turn");
                }
                deals.Add(new {
                    n,start=initial,suspicion=s.Suspicion,debt=s.DebtG,outcome=result.outcome.ToString(),
                    caught=result.busted,type=terms.Action.Type,amount=terms.Action.Magnitude,
                    watch=BossVocabulary.Tag(terms.WatchedTag),reused=(result.tags & terms.WatchedTag)!=0,
                    steps=game.CountdownSteps,ran=result.stepsRun,basic=game.Round.requiredBars*game.Round.payoutPerBarG,
                    promised=game.PromisedGold,payout=result.payoutG,bonus=result.sleightG,
                    guard=game.Guard.ToString(),added=result.suspicionAdded,rate=terms.SuspicionPercent(game.boss.suspicionMulPercent),
                    request=request && mode!="decline",accepted=next.Action.Type,magnitude=next.Action.Magnitude,proof,pledge
                });
            };
            RunLog run=bot.Play();
            Require(deals.Count==run.lastDeal && deals.Count<=20,"Incomplete run");
            Console.WriteLine("RESULT "+JsonSerializer.Serialize(new{
                seed,won=run.cleared,cause=run.end,wins=run.wins,unplaced=run.unplaced,books,deals
            }));
        }
    }
}
