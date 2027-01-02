using System;

namespace RiggedScale.Core
{
    // Both local English takes and spoken contest replies use this cast.
    public static class BossVoiceCast
    {
        public const string EnglishRevision = "c4239eb2502dc1a1b622782d8ca1fc7a53cdf5878701e351ac4b7313251609fc";
    }

#if RIGGEDSCALE_COMON || UNITY_EDITOR
    // Only a public deployment URL, build identifier and SHA-256 voice profile revision.
    // Missing config always means no network. Legacy AI or numeric opt-ins never enable this.
    [Serializable]
    public sealed class BossTalkConfig
    {
        public string endpoint = "", build = "", revision = "";

        // Pinned to the Worker's public English profile, never to a provider credential.
        public const string EnglishRevision = BossVoiceCast.EnglishRevision;
        public bool English => revision == EnglishRevision;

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

        // Development copies deliberately use .invalid. A jury build must
        // point at a deployment, even on a machine without working DNS.
        // This is a syntax gate, not evidence of a successful provider call.
        public bool HasDeploymentAddress()
        {
            if (!ReactionConfig.ValidEndpoint(endpoint,build,"/v1/boss")) return false;
            string host = new Uri(endpoint).Host;
            if (host.Length > 253) return false;
            foreach (var domain in new[] { "invalid", "example", "test", "local", "localhost", "internal",
                "home.arpa", "example.com", "example.org", "example.net" })
                if (host == domain || host.EndsWith("." + domain,StringComparison.Ordinal)) return false;
            return true;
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

    public readonly struct TalkOutlook
    {
        public readonly int Raises, ExtraGold;
        public readonly bool Extend, Shorten, Watch, Mercy;

        internal TalkOutlook(RunController rc, BossState state, PledgeProof prior)
        {
            var offer = rc.Forecast(state,BossActionKind.RaiseStake);
            bool trusted = prior != PledgeProof.Broken;
            Raises = trusted ? offer.Action.Magnitude : 0;
            var r = rc.NextRound;
            ExtraGold = Raises == 0 ? 0 : offer.Reward(r) - r.requiredBars * r.payoutPerBarG;
            Extend = trusted && rc.Forecast(state,BossActionKind.ExtendCountdown).Action.Kind == BossActionKind.ExtendCountdown;
            Shorten = rc.Forecast(state,BossActionKind.ShortenCountdown).Action.Kind == BossActionKind.ShortenCountdown;
            Watch = rc.Forecast(state,BossActionKind.WatchTag).Action.Kind == BossActionKind.WatchTag;
            Mercy = trusted && rc.Forecast(state,BossActionKind.Mercy).Action.Kind == BossActionKind.Mercy;
        }
    }

    // One fixed header and two independently measured lines, even when a
    // previous watch, a new offer and a new promise are all active together.
    // The broker's numbers come from the judge, never from generated prose.
    public readonly struct TalkReceipt
    {
        public readonly string Stamp, Main, Detail;
        public readonly int Difference;
        public readonly bool Warning;
        static string Gold(int amount) => amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "G";
        static string Family(ItemTag tag)
        {
            if (tag == ItemTag.Conceal) return "은폐";
            var name = BossPledge.Name(tag);
            var item = ItemText.TagName(tag);
            return name == item ? name : name + " (" + item + ")";
        }

        public TalkReceipt(RunController rc, BossTalk turn)
        {
            var terms = rc.NextTerms;
            var round = rc.NextRound;
            var raw = round.requiredBars * round.payoutPerBarG;
            int reward = terms.Reward(round);
            Difference = reward - raw;
            var promise = turn.Promised;
            bool watch = terms.WatchedTag != ItemTag.None;
            Warning = watch;
            Stamp = promise != ItemTag.None ? "서약  ·  " + BossPledge.Name(promise) + " 금지" :
                Difference != 0 ? "기본 보상  " + (Difference > 0 ? "+" : "") + Gold(Difference) :
                "기본 보상  " + Gold(reward);
            Detail = watch ? Family(terms.WatchedTag) + " 사용 시 의심 +" + BossTerms.WatchCost + "%p" :
                promise != ItemTag.None ? "다음 판정 때 확인" : "";
            switch (terms.Action.Kind)
            {
                case BossActionKind.LowerStake:
                case BossActionKind.RaiseStake:
                    Main = "판돈 " + (Difference > 0 ? "+" : "") + (terms.StakePercent - 100) +
                        "%    " + Gold(raw) + "  →  " + Gold(reward); break;
                case BossActionKind.ShortenCountdown: Main = "저울 버티기    3.0초  →  2.7초"; break;
                case BossActionKind.ExtendCountdown: Main = "저울 버티기    3.0초  →  3.3초    ·    보상 -5%"; break;
                case BossActionKind.SuspicionPressure:
                    int initial = rc.NextBoss.suspicionMulPercent;
                    Main = "의심 배율    " + initial + "%  →  " + terms.SuspicionPercent(initial) + "%"; break;
                case BossActionKind.Mercy: Main = "한 번의 자비    ·    의심 최대 10 감소"; break;
                default:
                    Main = watch ? (terms.Action.Kind == BossActionKind.WatchTag ? "이번 막이 끝날 때까지 감시" : "기존 감시 유지") :
                        promise != ItemTag.None ? Family(promise) + " 없이 거래" :
                        turn.Phase == TalkPhase.Answered && turn.Snapshot.DealIndex <= 2 ?
                            "세 번째 판정 뒤에 판돈 협상" : "기존 계약 유지";
                    break;
            }
        }
    }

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
        // A failed conversation can be put on hold without revoking consent
        // or making the next manual conversation ineligible. Never persist it.
        public bool ManualOnly { get; private set; }
        public bool CanPauseInvites => Phase == TalkPhase.Unavailable && Snapshot.DealIndex < 19;

        public bool ToggleInvites()
        {
            if (!CanPauseInvites) return false;
            ManualOnly = !ManualOnly;
            return true;
        }
        public BossState Snapshot { get; private set; }
        public string Caption { get; private set; }
        public string Mood { get; private set; }
        public bool Capped { get; private set; }
        public string Spoken { get; private set; }
        public ItemTag DeniedTag { get; private set; }
        public BossTerms Granted { get; private set; }
        public TalkOutlook Outlook { get; private set; }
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

        public bool Invite(RunController rc) => Eligible(rc) && (!ManualOnly || !ReferenceEquals(rc,owner)) &&
            (rc.DealNumber == 1 || rc.DealNumber % 4 == 3 ||
                (rc.TryGetBossState(out var state) && Verify(rc,state) != PledgeProof.None)) &&
            (rc.SinceVerdict >= ReadVerdictSec || rc.State != DealState.CollapseJudge);

        public bool Begin(RunController rc)
        {
            if (!Eligible(rc) || !rc.TryGetBossState(out var state)) return false;
            if (!ReferenceEquals(rc,owner)) ManualOnly = false;
            Proof = Verify(rc,state);
            Outlook = new TalkOutlook(rc,state,Proof);
            PriorTag = Proof == PledgeProof.None ? ItemTag.None : rc.Pledge.Tag;
            proposed = rc.Pledge = default;
            owner = rc;
            opened = state.DealIndex;
            Snapshot = state;
            LocalChoice = -1;
            Phase = TalkPhase.Writing;
            return true;
        }

        // Only the rules know the size of a possible gain. Don't promise
        // the boss will accept a bluff or reveal what the model will choose.
        public string Coaching(string draft, out bool warning)
        {
            warning = false;
            if (Phase != TalkPhase.Writing) return null;
            var s = Snapshot;
            bool early = s.DealIndex <= 2;
            if (!string.IsNullOrEmpty(draft))
            {
                var denied = BossPledge.DeniedTag(s,draft);
                if (denied != ItemTag.None)
                {
                    warning = true;
                    string record = BossPledge.Name(denied) + " " + s.Uses(denied) + "회 기록";
                    return record + (Outlook.Raises > 0 ? "   ·   전부 부인하면 판돈 인상 불가" :
                        "   ·   어디에 썼는지는 안 적혔다.");
                }
                if (BossPledge.From(s,draft).Tag != ItemTag.None)
                    return "서약   ·   다음 판정 때 검사. 어기면 판돈 인상 불가";
            }
            if (Proof == PledgeProof.Broken)
            {
                warning = true;
                return "약속을 어겼다. 이번엔 판돈을 더 못 건다.";
            }
            if (early && Proof == PledgeProof.Kept) return "약속을 지켰다. 판돈 협상은 세 번째 거래가 끝난 뒤.";
            if (early && BossPledge.Offerable(s))
                return "쓴 이유를 대거나 약속을 건다.  “" + BossPledge.Example(s) + "”";
            if (early) return "세 번째 판정까지는 정가다. 뭘 팔아 갚을까?";
            if (Outlook.Mercy) return "연속 붕괴   ·   한 번만 눈감아 달라고 해 볼까?";
            if (Outlook.Raises == 0)
                return Outlook.Extend ? "판돈은 한도까지 찼다. 시간을 더 달라면?" :
                    "판돈은 한도까지 찼다. 뭐라고 둘러댈까?";
            string stake = "판돈 최대 +" + Outlook.ExtraGold + "G";
            if (Proof == PledgeProof.Kept) return stake + "   ·   약속은 지켰다. 판돈을 올릴까?";
            if (s.DominantTag != ItemTag.None) return stake + "   ·   어디에 썼다고 해야 더 걸까?";
            return stake + (Outlook.Extend ? "   ·   판돈을 올릴까, 시간을 더 달라고 할까?" :
                "   ·   뭘 걸면 판돈을 올려 줄까?");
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
            Spoken = Capped ? null : reply.Spoken;
            // A valid manual answer restores normal invitations, including
            // the follow-up on a promise made in this conversation.
            ManualOnly = false;
            Phase = TalkPhase.Answered;
            return true;
        }

        // An optional request after settlement can also fail. The completed
        // receipt is immutable. Only a deliberate new choice can buy extra time
        // on the NEXT deal, and only under the existing client-side cap.
        public int LocalChoice { get; private set; } = -1;
        public int LocalCount(RunController rc)
        {
            if (rc?.Table == null || Phase != TalkPhase.Unavailable || !BelongsTo(rc) || LocalChoice >= 0) return 0;
            return Outlook.Extend && FitsLedger(BossActionKind.ExtendCountdown) ? 3 : 2;
        }

        public bool ChooseLocal(RunController rc, int choice)
        {
            if (choice < 0 || choice >= LocalCount(rc)) return false;
            if (choice == 2)
            {
                var ask = new BossAction(BossActionKind.ExtendCountdown);
                if (!rc.TryOfferBossAction(opened, ask, out var terms) ||
                    terms.Action.Kind != BossActionKind.ExtendCountdown) return false;
                Granted = terms;
            }
            LocalChoice = choice;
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
            Caption = Mood = Spoken = null;
            Snapshot = default;
            Granted = default;
            Outlook = default;
            proposed = default;
            DeniedTag = ItemTag.None;
            Proof = PledgeProof.None;
            PriorTag = ItemTag.None;
            Capped = false;
            // Retain the consumed deal across panel closes and focus changes.
        }
    }
#endif
#endif
}
