using System;
using System.Globalization;
using System.Text;

namespace RiggedScale.Core
{
    /// <summary>Locally captioned numeric reaction. The body is constructed only from generated names and bounded integers.</summary>
    public sealed partial class Reaction
    {
        public const double Deadline = 2.5;
        public const int SampleRate = 24000, MaxBytes = SampleRate * 2 * 10;
        public readonly string Id, Speaker, Caption, Body;

        internal sealed class Rule
        {
            public readonly string Id, Actor, Event, Text;
            public readonly string[] Keys;
            public Rule(string id, string actor, string kind, string text, params string[] keys)
            {
                Id = id;
                Actor = actor;
                Event = kind;
                Text = text;
                Keys = keys;
            }
        }

        Reaction(Rule rule, string caption, string body)
        {
            Id = rule.Id;
            Speaker = rule.Actor;
            Caption = caption;
            Body = body;
        }

        public static bool Eligible(RunController rc, VoiceLine line)
        {
            if (rc == null || line == null || rc.Rush != null || rc.InFall || rc.DealNumber < 1 || rc.DealNumber > 20)
                return false;
            if (rc.State == DealState.ActSettlement)
            {
                var s = rc.Settlement;
                return s != null && s.paid && !s.runOver && !s.final && !s.demoEnd && line.Speaker == "narrator" &&
                       line.Id == "narrator_ending_act" + s.actNumber;
            }
            // The last deal of each act is reserved for its ledger. Leave failures, counters and endings intact.
            return rc.State == DealState.CollapseJudge && !rc.IsLastRoundOfAct &&
                rc.Result != null && rc.Result.outcome == DealOutcome.Success && !rc.Result.busted &&
                rc.Guard != Parry.Counter && line.Category == "judge" && line.Speaker == Dialogue.Rival(rc);
        }

        public static Reaction Confirmed(RunController rc, VoiceLine line)
        {
            if (!Eligible(rc, line)) return null;
            if (rc.State == DealState.ActSettlement)
                return Create("narrator", "settled", 0, rc.Settlement.remainingDebtG, rc.DealNumber, 0, 0, 0, 0);
            var r = rc.Result;
            if (!r.committed) return null;
            int rewinds = rc.RewindsThisDeal - rc.RewindLeft;
            int tricks = 0;
            for (uint bits = (uint)r.tags; bits != 0; bits &= bits - 1) tricks++;
            string kind = r.suspicionAfter >= 60 ? "watch" : rewinds > 0 ? "rewound" :
                line.Speaker == "devil" && tricks > 1 ? "tricks" : "success";
            return Create(line.Speaker, kind, r.payoutG, rc.DebtG, rc.DealNumber, r.barsTaken,
                          r.suspicionAfter, rewinds, tricks);
        }

        internal static Reaction Create(string speaker, string kind, int amount, int debt, int deal, int bars,
                                        int suspicion, int rewinds, int tricks)
        {
            foreach (var rule in Rules)
            {
                if (rule.Actor != speaker || rule.Event != kind) continue;
                string text = rule.Text;
                var body = new StringBuilder(110).Append("{\"template_id\":\"").Append(rule.Id).Append("\",\"params\":{");
                for (int i = 0; i < rule.Keys.Length; i++)
                {
                    string key = rule.Keys[i];
                    int value;
                    switch (key)
                    {
                        case "amount": value = amount; break;
                        case "debt": value = debt; break;
                        case "deal": value = deal; break;
                        case "bars": value = bars; break;
                        case "suspicion": value = suspicion; break;
                        case "rewinds": value = rewinds; break;
                        case "tricks": value = tricks; break;
                        default: return null;
                    }
                    if (!InRange(key, value)) return null;
                    string digits = value.ToString(CultureInfo.InvariantCulture);
                    text = text.Replace("{" + key + "}", digits);
                    if (i > 0) body.Append(',');
                    body.Append('"').Append(key).Append("\":").Append(digits);
                }
                return new Reaction(rule, text, body.Append("}}").ToString());
            }
            return null;
        }

        public static bool OnTime(double seconds) => seconds >= 0 && seconds <= Deadline;

        public static bool ValidPcm(byte[] pcm)
        {
            if (pcm == null || pcm.Length < 3360 || pcm.Length > MaxBytes || (pcm.Length & 1) != 0) return false;
            int header = pcm[0] << 24 | pcm[1] << 16 | pcm[2] << 8 | pcm[3];
            if (header == 0x52494646 || header == 0x4f676753 || header == 0x664c6143) return false;
            int above = 0;
            for (int i = 0; i < pcm.Length; i += 2)
                if (Math.Abs((int)unchecked((short)(pcm[i] | pcm[i + 1] << 8))) >= 80 && ++above >= 120) return true;
            return false;
        }

        public static float[] Decode(byte[] pcm)
        {
            if (!ValidPcm(pcm)) return null;
            var samples = new float[pcm.Length / 2];
            for (int i = 0; i < pcm.Length; i += 2)
                samples[i / 2] = unchecked((short)(pcm[i] | pcm[i + 1] << 8)) / 32768f;
            return samples;
        }
    }

    /// <summary>One opportunity per deal, even when an HTTP failure occurs or a menu is reopened.</summary>
    public sealed class ReactionGate
    {
        RunController owner;
        int usedDeal;
        public bool TryClaim(RunController rc, VoiceLine line, out Reaction reaction)
        {
            reaction = null;
            if (rc == null || (rc == owner && usedDeal == rc.DealNumber)) return false;
            reaction = Reaction.Confirmed(rc, line);
            if (reaction == null) return false;
            owner = rc;
            usedDeal = rc.DealNumber;
            return true;
        }
    }
}
