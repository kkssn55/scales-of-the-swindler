using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// Strict decoder for the Worker's closed JSON output. Unity's JsonUtility silently ignores
    /// unknown properties and missing integers, so never use it as the validator at this boundary.
    /// A generated line can be discarded independently only with X-RS-Fallback: file.
    /// </summary>
    public readonly struct BossDecision
    {
        public readonly string Caption;
        public readonly string Spoken;
        public readonly string Mood;
        public readonly BossAction Proposal;
        public readonly bool UseFile;
        public const int MaxBytes = 2048;

        BossDecision(string caption, string mood, BossAction proposal, bool file, string spoken)
        {
            Caption = caption;
            Spoken = spoken;
            Mood = mood;
            Proposal = proposal;
            UseFile = file;
        }

        static bool Sentence(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 60 || s[0] == ' ' || s[s.Length - 1] == ' ') return false;
            bool korean = false, begin = true;
            int sentences = 0;
            foreach (char c in s)
            {
                if (c == ' ') continue;
                if (c == '.' || c == '!' || c == '?' || c == '…') { begin = true; continue; }
                if (c >= '가' && c <= '힣') korean = true;
                else if (!((c >= '0' && c <= '9') || c == 'G' || c == '%' || c == ',')) return false;
                if (begin && ++sentences > 2) return false;
                begin = false;
            }
            return korean;
        }

        static bool Emotion(string v) => v == "calm" || v == "mocking" || v == "threatening" ||
            v == "furious" || v == "pleased" || v == "suspicious";

        // Debug classifications are checked and then dropped. They never reach the HUD.
        static bool Reason(string v) => v == "tag_repeat" || v == "debt" || v == "suspicion" ||
            v == "success_streak" || v == "collapse_streak" || v == "rewind" || v == "counter" ||
            v == "greed" || v == "caution" || v == "variety" || v == "outcome" || v == "none";

        public static bool TryRead(string json, bool file, out BossDecision decision)
        {
            decision = default;
            if (string.IsNullOrEmpty(json) || json.Length > MaxBytes) return false;
            var reader = new Reader(json);
            if (!reader.Take('{')) return false;
            string line = null, mood = null, spoken = null;
            BossAction proposal = default;
            int fields = 0, count = 0;
            do
            {
                count++;
                string key = reader.Word();
                if (!reader.Take(':')) return false;
                switch (key)
                {
#if RIGGEDSCALE_COMON
                    case "line_en":
                        fields |= 16;
                        if (file || (spoken = reader.Word()) == null) return false;
                        break;
#endif
                    case "line_ko":
                        fields |= 1;
                        line = reader.Word();
                        if (file ? line != "" : !Sentence(line)) return false;
                        break;
                    case "emotion":
                        fields |= 2;
                        mood = reader.Word();
                        if (!Emotion(mood)) return false;
                        break;
                    case "reason_tag":
                        fields |= 4;
                        if (!Reason(reader.Word())) return false;
                        break;
                    case "action":
                        fields |= 8;
                        if (!reader.Action(out proposal)) return false;
                        break;
                    default: return false;
                }
            } while (count < 5 && reader.Take(','));
            // Require every mandatory field exactly once, plus at most one spoken line.
            if (!(count == 4 && fields == 15 || count == 5 && fields == 31) ||
                !reader.Take('}') || !reader.AtEnd()) return false;
            decision = new BossDecision(file ? null : line, mood, proposal, file, spoken);
            return true;
        }

        // The Worker reserializes its filtered, plain-text Korean values with JSON.stringify.
        // No allowed value requires a quote, backslash, surrogate or control character.
        struct Reader
        {
            readonly string s;
            int pos;
            internal Reader(string text) { s = text; pos = 0; }

            internal bool AtEnd()
            {
                while (pos < s.Length && (s[pos] == ' ' || s[pos] == '\r' || s[pos] == '\n' || s[pos] == '\t')) pos++;
                return pos == s.Length;
            }

            internal bool Take(char c)
            {
                if (AtEnd() || s[pos] != c) return false;
                pos++;
                return true;
            }

            internal string Word()
            {
                if (!Take('"')) return null;
                int start = pos;
                while (pos < s.Length)
                {
                    char c = s[pos++];
                    if (c == '"') return s.Substring(start, pos - start - 1);
                    if (c < ' ' || c == '\\' || pos - start > 60) break;
                }
                return null;
            }

            internal bool Action(out BossAction action)
            {
                action = default;
                if (!Take('{')) return false;
                string type = null;
                int n = -1;
                for (int k = 0; k < 2; ++k)
                {
                    if (k > 0 && !Take(',')) return false;
                    string field = Word();
                    if (!Take(':')) return false;
                    if (field == "type" && type == null)
                    {
                        type = Word();
                        if (type == null) return false;
                    }
                    else if (field == "magnitude" && n == -1)
                    {
                        if (AtEnd() || s[pos] < '0' || s[pos] > '9') return false;
                        n = s[pos++] - '0';
                        if (n == 0) continue;
                        while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9')
                        {
                            int d = s[pos++] - '0';
                            if (n > (int.MaxValue - d) / 10) return false;
                            n = n * 10 + d;
                        }
                    }
                    else return false;
                }
                return Take('}') && BossAction.TryParse(type, n, out action);
            }
        }
    }

    /// <summary>One observation per committed campaign verdict, including when opted out.
    /// A response is tied to one controller and one deal. No state or retry timer in the solver.</summary>
    public sealed class BossExchange
    {
        RunController owner;
        int deal;
        bool open;
        double start;

        public void Cancel() { open = false; }

        static bool Between(RunController rc) => rc != null && !rc.InFall &&
            (rc.State == DealState.CollapseJudge || rc.State == DealState.Maintenance ||
             rc.State == DealState.ActSettlement);

        public bool TryOpen(RunController rc, bool online, double now, out BossState state)
        {
            state = default;
            if (rc == null || (owner == rc && rc.DealNumber <= deal) || !rc.TryGetBossState(out var snapshot))
                return false;
            owner = rc;
            deal = rc.DealNumber;
            start = now;
            open = online && Between(rc) && !rc.Result.busted && rc.FinalFate == Fate.None &&
                now >= 0 && !double.IsInfinity(now);
            if (open) state = snapshot;
            return open;
        }

        public bool Current(RunController rc, double now) => open && ReferenceEquals(rc, owner) &&
            Between(rc) && rc.DealNumber == deal && rc.Result != null && rc.Result.committed &&
            rc.FinalFate == Fate.None && Reaction.OnTime(now - start);

        // A legal proposal can still be cut down by a previous cap, an incompatible job or the
        // tutorial. Never display or synthesize a promise the local game will not honor.
        public bool TryAccept(RunController rc, double now, string raw, bool file,
            out BossTerms terms, out string caption)
        {
            terms = default;
            caption = null;
            bool valid = Current(rc, now);
            Cancel();
            if (!valid || !BossDecision.TryRead(raw, file, out var answer)) return false;
            if (rc.HasNextDeal && !rc.TryOfferBossAction(deal, answer.Proposal, out terms)) return false;
            if (terms.Action.Kind == answer.Proposal.Kind && terms.Action.Magnitude == answer.Proposal.Magnitude)
                caption = answer.Caption;
            return true;
        }
    }
}
