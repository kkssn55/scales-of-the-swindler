using System;

namespace RiggedScale.Core
{
    // The boss never grades the sentence. A receipt contains evidence codes,
    // not the player's words, and can be computed without a network or a clock.
    public enum Provenance : byte { Unknown, Inherited, Bought }
    // The same three observations drive authored choices and free-form answers.
    // No raw player text goes into a save, telemetry, or a rule.
    public readonly struct ClaimFacts
    {
        public readonly bool Hit, Conflict;
        public readonly Provenance Origin;
        public readonly int Count;
        public ClaimFacts(bool hit, Provenance source, int count, bool conflict=false)
        {
            Hit=hit; Origin=source; Count=count; Conflict=conflict;
        }
        public ClaimScore Compare(Provenance previous,int shown) =>
            new ClaimScore(Hit,previous,Origin,Count,shown,Conflict);
    }

    public readonly struct ClaimScore
    {
        public readonly bool Spoken, Hit;
        public readonly Provenance Origin;
        public readonly int Weakness, Story, Goods;
        public int Delta => Weakness + Story + Goods;
        public bool Persuaded => Spoken && Delta < 0;
        public bool LastChance => Spoken && Hit && Story <= 0 && Goods < 0;
        public string Evidence => "약점 " + (Hit ? "적중" : "빗나감") +
            "   ·   앞말 " + (Story > 0 ? "모순" : Story < 0 ? "일치" : "모순 없음") +
            "   ·   금괴 " + (Goods > 0 ? "불일치" : Goods < 0 ? "일치" : "수량 누락");

        internal ClaimScore(bool hit, Provenance prior, Provenance origin, int count, int shown,
            bool both = false, bool contradicted = false)
        {
            Spoken = true;
            Hit = hit;
            Origin = both ? Provenance.Unknown : origin;
            Weakness = hit ? -20 : 20;
            Story = both || contradicted ? 30 :
                prior == Provenance.Unknown || origin == Provenance.Unknown ? 0 : origin == prior ? -5 : 30;
            Goods = count < 0 ? 0 : count == shown ? -5 : 30;
        }

        public static string Signed(int value) => value > 0 ? "+" + value : value.ToString();
        public string Breakdown => "약점 " + Signed(Weakness) + "   앞말 " + Signed(Story) + "   금괴 " + Signed(Goods);
        public string Answer => !Spoken ? "침묵" : Persuaded ? "설득 " + Signed(Delta) : "거짓말 들킴 " + Signed(Delta);
    }

    public static class CounterClaim
    {
        public static string Source(Provenance p) => p == Provenance.Inherited ? "상속" :
            p == Provenance.Bought ? "매입" : "없음";

        // The hint, possible answers, text matcher and receipts use one lexicon.
        public static string Hint(string id)
        {
            switch (id)
            {
                case Stage2Content.AppraiserId: return "금에 섞인 불순물의 반대";
                case Stage2Content.CaptainId: return "배가 짐을 내리는 곳";
                case Stage2Content.ZealotId: return "제단에 바치는 돈";
                case Stage2Content.DevilId: return "악마가 노리는 대가";
                default: return "빌린 돈에 붙는 몫";
            }
        }

        public static string Word(string id)
        {
            switch (id)
            {
                case Stage2Content.AppraiserId: return "순도";
                case Stage2Content.CaptainId: return "항구";
                case Stage2Content.ZealotId: return "헌금";
                case Stage2Content.DevilId: return "영혼";
                default: return "이자";
            }
        }

        static string English(string id)
        {
            switch (id)
            {
                case Stage2Content.AppraiserId: return "purity";
                case Stage2Content.CaptainId: return "port";
                case Stage2Content.ZealotId: return "offering";
                case Stage2Content.DevilId: return "soul";
                default: return "interest";
            }
        }

        static readonly string[] Particles =
            { "이","가","와","과","의","을","를","은","는","에","엔","도","만","로","로는","로도",
              "으로","으로는","으로도",
              "부터","까지","까지도","라도","라면","라서","라고","입니다","요","부터는","부터라도","에서","하고","이요" };

        static bool Tail(string s,int j,bool korean)
        {
            if (j == s.Length || !char.IsLetterOrDigit(s[j])) return true;
            if (korean)
                foreach (string suffix in Particles)
                    if (s.IndexOf(suffix,j,StringComparison.Ordinal)==j &&
                        (j+suffix.Length==s.Length || !char.IsLetterOrDigit(s[j+suffix.Length]))) return true;
            return false;
        }

        static bool Token(string s, string key)
        {
            for (int i=0;i<s.Length;)
            {
                int pos=s.IndexOf(key,i,StringComparison.OrdinalIgnoreCase);
                if (pos<0) break;
                i=pos+key.Length;
                if (pos>0 && char.IsLetterOrDigit(s[pos-1])) continue;
                if (Tail(s,i,key[0]>='가')) return true;
            }
            return false;
        }

        static readonly string[] CountsKo = { "영","한","두","세","네","다섯","여섯","일곱","여덟","아홉","열" };
        static readonly string[] CountsEn = { "zero","one","two","three","four","five","six","seven","eight","nine","ten" };
        static int ReadNumber(string s,ref int j)
        {
            int start=j,n=0;
            while (j<s.Length && s[j]>='0' && s[j]<='9') n=Math.Min(100,n*10+s[j++]-'0');
            if (start!=j) return n;
            if (start>0 && char.IsLetterOrDigit(s[start-1])) return -1;
            for (int k=0;k<CountsKo.Length;k++)
            {
                if (s.IndexOf(CountsKo[k],start,StringComparison.Ordinal)==start) { j+=CountsKo[k].Length; return k; }
                if (s.IndexOf(CountsEn[k],start,StringComparison.OrdinalIgnoreCase)==start) { j+=CountsEn[k].Length; return k; }
            }
            return -1;
        }

        static int Pieces(string s)
        {
            int result=-1;
            for (int i=0;i<s.Length;i++)
            {
                int start=i,j=i;
                int n=ReadNumber(s,ref j);
                if (n<0) continue;
                i=j-1;
                while (j<s.Length && s[j]==' ') j++;
                bool bars=false;
                if (s.IndexOf("gold ",j,StringComparison.OrdinalIgnoreCase)==j) j+=5;
                if (s.IndexOf("bar",j,StringComparison.OrdinalIgnoreCase)==j)
                {
                    int p=j+3;
                    if (p<s.Length && (s[p]=='s'||s[p]=='S')) p++;
                    bars=Tail(s,p,false);
                }
                if (j<s.Length && (s[j]=='개'||s.IndexOf("덩이",j,StringComparison.Ordinal)==j))
                {
                    int prev=start;
                    while (prev>0 && s[prev-1]==' ') prev--;
                    int after=j+(s[j]=='개'?1:2);
                    string suffix=s.Substring(after).TrimStart();
                    bars=(prev>=2 && s.Substring(prev-2,2)=="금괴" && Tail(s,after,true)) ||
                        suffix.StartsWith("금괴",StringComparison.Ordinal) || suffix.StartsWith("의 금괴",StringComparison.Ordinal);
                }
                if (!bars) continue;
                if (result>=0 && result!=n) return 100;
                result=n;
            }
            return result;
        }

        public static ClaimFacts Observe(string id, string claim)
        {
            bool inherited = claim.Contains("상속") || claim.Contains("물려받") || Token(claim, "inherited");
            bool bought = claim.Contains("매입") || claim.Contains("사들인") || Token(claim, "bought");
            return new ClaimFacts(Token(claim, Word(id)) || Token(claim, English(id)),
                inherited ? Provenance.Inherited : bought ? Provenance.Bought : Provenance.Unknown,
                Pieces(claim), inherited && bought);
        }

        public static ClaimScore Read(string id, Provenance prior, int shown, string claim, bool contradiction = false)
        {
            if (string.IsNullOrWhiteSpace(claim)) return default;
            var facts=Observe(id,claim);
            return new ClaimScore(facts.Hit,prior,facts.Origin,facts.Count,shown,facts.Conflict,contradiction);
        }
    }
}
