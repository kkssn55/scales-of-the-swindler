#if RIGGEDSCALE_COMON || UNITY_EDITOR
using System;

namespace RiggedScale.Core
{
    // Only a public deployment URL, build identifier and SHA-256 voice profile revision.
    // Missing config always means no network. Legacy AI or numeric opt-ins never enable this.
    [Serializable]
    public sealed class BossTalkConfig
    {
        public string endpoint = "", build = "", revision = "";

        // Match the exact public digest produced by voice_reactions.py and the
        // Worker. This needs neither voice IDs nor an extra profile field.
        public bool MatchesCast(string cast)
        {
            if (!Dialogue.HasAssignedCast(cast) || !ReactionCache.Hex(revision, 64)) return false;
            using (var hash = System.Security.Cryptography.SHA256.Create())
            foreach (string model in Reaction.VoiceModels)
            {
                string record = "[\"" + model + "\",\"" + Reaction.VoiceApiVersion + "\",\"" + cast +
                    "\",\"" + Reaction.TemplateHash + "\",\"s16le-24000-ko-v1\"]";
                byte[] bytes = hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(record));
                if (BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant() == revision) return true;
            }
            return false;
        }

        public bool Matches(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 1024 ||
                !ReactionConfig.ValidEndpoint(endpoint, build, "/v1/boss") ||
                !ReactionCache.Hex(revision, 64)) return false;
            return json.TrimEnd('\r','\n') ==
                "{\"endpoint\":\"" + endpoint + "\",\"build\":\"" + build + "\",\"revision\":\"" + revision + "\"}";
        }
    }

#if RIGGEDSCALE_COMON
#if !RIGGEDSCALE_COMON_REHEARSAL
    // The 64 seed buckets cannot distinguish a new game on the same table from a
    // retry. Wrap only the contest profile's outer checkpoint, so the deterministic
    // RS1 data, the browser's single-write journal and the 17 game fields stay intact.
    public sealed class TalkCampaign
    {
        const string Prefix = "TC1.";
        const int Size = 32;
        public string Id { get; private set; }

        public void Start(bool retry, string restored)
        {
            if (retry && Id != null) return;
            Id = ReactionCache.Hex(restored, Size) ? restored : Guid.NewGuid().ToString("N");
        }

        public string Save(string deal) =>
            Id == null || string.IsNullOrEmpty(deal) ? deal : Prefix + Id + "." + deal;

        public static string Unpack(string record, out string restored)
        {
            restored = null;
            int end = Prefix.Length + Size;
            if (string.IsNullOrEmpty(record) || !record.StartsWith(Prefix, StringComparison.Ordinal) ||
                record.Length <= end || record[end] != '.') return record;
            string id = record.Substring(Prefix.Length, Size);
            // A damaged label does not destroy the independently checksummed deal.
            if (ReactionCache.Hex(id, Size)) restored = id;
            return record.Substring(end + 1);
        }
    }
#endif
    public enum TalkPhase : byte { Closed, Writing, Sent, Answered, Unavailable }
    public enum TalkInput : byte { Ready, Short, Long, Characters, Contact }

    /// <summary>One optional, explicit player turn per settled campaign deal. Never save a
    /// claim, append it to telemetry, or include it in the voice transport. The state machine
    /// holds a committed snapshot and the accepted response only.</summary>
    public sealed class BossTalk
    {
        public const int Limit = 64;
        public const float ReadVerdictSec = 1.55f;
        readonly BossExchange exchange = new BossExchange();
        RunController owner;
        int opened;
        public TalkPhase Phase { get; private set; }
        public bool Visible => Phase != TalkPhase.Closed;
        public BossState Snapshot { get; private set; }
        public string Caption { get; private set; }
        public string Mood { get; private set; }
        public bool Capped { get; private set; }
        public ItemTag DeniedTag { get; private set; }
        public BossTerms Granted { get; private set; }
        BossPledge proposed;
        public PledgeProof Proof { get; private set; }
        public ItemTag PriorTag { get; private set; }
        // Report only an oath Unity actually showed and carried into this deal.
        // A pending draft or a late reply never creates a receipt.
        public string PledgeReceipt => Proof == PledgeProof.None ? "none" :
            BossVocabulary.Tag(PriorTag) + (Proof == PledgeProof.Kept ? "-kept" : "-broken");
        public ItemTag Promised => Phase == TalkPhase.Answered && !Capped ? proposed.Tag : ItemTag.None;

        public ItemTag Reminder(RunController rc) =>
            rc == null ? ItemTag.None : rc.Pledge.Reminder(rc);

        static bool Latin(char c) => c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z';
        public static TalkInput Check(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 2) return TalkInput.Short;
            if (s.Length > Limit) return TalkInput.Long;
            if (s[0] == ' ' || s[s.Length-1] == ' ') return TalkInput.Characters;
            int digits = 0;
            bool word = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (Latin(c) || (c >= '가' && c <= '힣')) word = true;
                else if (c >= '0' && c <= '9') { if (++digits > 5) return TalkInput.Contact; }
                else if (" ,.!?…'%-".IndexOf(c) < 0) return TalkInput.Characters;
                if (c == '.' && i > 0 && Latin(s[i-1]))
                {
                    int j = i+1;
                    while (j < s.Length && s[j] == ' ') j++;
                    if (j < s.Length && Latin(s[j])) return TalkInput.Contact;
                }
            }
            return word ? TalkInput.Ready : TalkInput.Short;
        }

        static bool Settled(RunController rc) => rc != null && rc.Rush == null && !rc.InFall &&
            (rc.State == DealState.CollapseJudge || rc.State == DealState.Maintenance ||
             rc.State == DealState.ActSettlement) && rc.Result != null && rc.Result.committed &&
            !rc.Result.busted && rc.FinalFate == Fate.None && rc.HasNextDeal && rc.DealNumber < 20;

        public bool Eligible(RunController rc) => !Visible && Settled(rc) &&
            (!ReferenceEquals(rc, owner) || rc.DealNumber > opened) && rc.TryGetBossState(out _);

        public bool BelongsTo(RunController rc) => Visible && ReferenceEquals(rc, owner) &&
            Settled(rc) && opened == rc.DealNumber;

        // Show the first exchange as a safe tutorial and challenge the player before
        // each act's last deal. All other exchanges are player-initiated.
        static PledgeProof Verify(RunController rc, BossState state) => rc.Pledge.Check(state);

        public bool Invite(RunController rc) => Eligible(rc) &&
            (rc.DealNumber == 1 || rc.DealNumber % 4 == 3 ||
                (rc.TryGetBossState(out var state) && Verify(rc,state) != PledgeProof.None)) &&
            (rc.SinceVerdict >= ReadVerdictSec || rc.State != DealState.CollapseJudge);

        public bool Begin(RunController rc)
        {
            if (!Eligible(rc) || !rc.TryGetBossState(out var state)) return false;
            Proof = Verify(rc,state);
            PriorTag = Proof == PledgeProof.None ? ItemTag.None : rc.Pledge.Tag;
            proposed = rc.Pledge = default;
            owner = rc;
            opened = state.DealIndex;
            Snapshot = state;
            Phase = TalkPhase.Writing;
            return true;
        }

        public bool Send(RunController rc, double now, string claim, out string body)
        {
            body = null;
            if (Phase != TalkPhase.Writing || !BelongsTo(rc) || Check(claim) != TalkInput.Ready ||
                double.IsNaN(now) || double.IsInfinity(now) || now < 0 ||
                !exchange.TryOpen(rc, true, now, out var snapshot)) return false;
            // Restricted alphabet excludes quotes, controls and backslashes.
            body = "{\"state\":" + snapshot.ToJson() + ",\"claim\":\"" + claim + "\"}";
            proposed = BossPledge.From(snapshot, claim);
            DeniedTag = BossPledge.DeniedTag(snapshot,claim);
            Phase = TalkPhase.Sent;
            return true;
        }

        public bool Pending(RunController rc, double now) =>
            Phase == TalkPhase.Sent && BelongsTo(rc) && exchange.Current(rc, now);

        // Do not let a provider turn a provably false statement or broken promise
        // into a reward. This is in addition to the per-act controller caps.
        bool FitsLedger(BossActionKind kind) =>
            (DeniedTag == ItemTag.None && Proof != PledgeProof.Broken) || kind == BossActionKind.None ||
            kind == BossActionKind.WatchTag || kind == BossActionKind.SuspicionPressure ||
            kind == BossActionKind.ShortenCountdown || kind == BossActionKind.LowerStake;

        public bool Receive(RunController rc, double now, string body)
        {
            if (Phase != TalkPhase.Sent) return false;
            if (!Pending(rc, now) || !BossDecision.TryRead(body, false, out var reply) || !FitsLedger(reply.Proposal.Kind) ||
                !exchange.TryAccept(rc, now, body, false, out var terms, out var line))
            {
                Fail();
                return false;
            }
            // Only the controller can grant conditions. Show the actual contract even
            // when the proposal is capped. A mismatched promise must never be voiced.
            Granted = terms;
            Caption = line;
            Capped = line == null;
            if (!Capped) rc.Pledge = proposed;
            Mood = Capped ? null : reply.Mood;
            Phase = TalkPhase.Answered;
            return true;
        }

        public void Fail()
        {
            if (Phase != TalkPhase.Sent) return;
            exchange.Cancel();
            Phase = TalkPhase.Unavailable;
        }

        public void Close()
        {
            exchange.Cancel();
            Phase = TalkPhase.Closed;
            Caption = Mood = null;
            Snapshot = default;
            Granted = default;
            proposed = default;
            DeniedTag = ItemTag.None;
            Proof = PledgeProof.None;
            PriorTag = ItemTag.None;
            Capped = false;
            // Retain the consumed deal across panel closes and focus changes.
        }
    }
#endif
}
#endif
