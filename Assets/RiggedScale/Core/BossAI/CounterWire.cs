#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
using System;
using System.Globalization;

namespace RiggedScale.Core
{
    /// <summary>Wire format of /v1/boss/claim. This role has no authority over contracts.</summary>
    public static class CounterWire
    {
        static readonly string[] Origins={"none","inherited","bought","conflict"};

        // Keep the same narrow transport alphabet. Allow two sentences without
        // treating e.g. "two bars. Interest first." as a bare domain.
        public static TalkInput Check(string text)
        {
            var input = BossTalk.Check(text);
            if (input != TalkInput.Contact || text.Length > BossTalk.Limit) return input;
            string checkedText = System.Text.RegularExpressions.Regex.Replace(text,
                @"(?<=[A-Za-z])\. (?=[A-Z][a-z]*(?: |[.!?,]))", ", ");
            return BossTalk.Check(checkedText);
        }

        public static string Body(RunController game, string text)
        {
            var t=game?.Table;
            if (t==null || !t.HasQuestion || !t.Typed || t.Sending || Check(text)!=TalkInput.Ready ||
                game.DealNumber<1 || game.DealNumber>20 || game.ActIndex!=(game.DealNumber-1)/4 ||
                t.Shown<0 || t.Shown>18 || t.Asking!=(t.Now==t.Line)) return null;
            return "{\"deal\":"+game.DealNumber.ToString(CultureInfo.InvariantCulture)+
                ",\"phase\":\""+(t.Asking?"last":"offer")+"\",\"prior\":\""+Origins[(int)t.Before]+
                "\",\"bars\":"+t.Shown.ToString(CultureInfo.InvariantCulture)+
                ",\"risk\":"+t.Now.ToString(CultureInfo.InvariantCulture)+",\"claim\":\""+text+"\"}";
        }

        // Unity and the Worker each check the consequences of the three
        // observations. The canonical order prevents duplicate or extra fields.
        public static bool Read(RunController game,string json,out ClaimFacts facts,out BossDecision reply)
        {
            facts=default;
            reply=default;
            var t=game?.Table;
            if (t==null || !t.Sending || string.IsNullOrEmpty(json) || json.Length>BossDecision.MaxBytes ||
                json[json.Length-1]!='}') return false;
            int pos=0;
            bool Take(string text)
            {
                if (pos>json.Length-text.Length || string.CompareOrdinal(json,pos,text,0,text.Length)!=0)
                    return false;
                pos+=text.Length;
                return true;
            }
            if (!Take("{\"weakness\":")) return false;
            bool hit=Take("true");
            if (!hit && !Take("false")) return false;
            if (!Take(",\"origin\":\"")) return false;
            int source=0;
            while (source<Origins.Length && !Take(Origins[source])) source++;
            if (source==Origins.Length || !Take("\",\"bars\":")) return false;
            int end=json.IndexOf(',',pos);
            if (end<=pos || end-pos>3) return false;
            string n=json.Substring(pos,end-pos);
            if (!int.TryParse(n,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int count) ||
                count< -1 || count>100 || n!=count.ToString(CultureInfo.InvariantCulture)) return false;
            pos=end;
            var observations=new ClaimFacts(hit,source==3 ? Provenance.Unknown : (Provenance)source,count,source==3);
            var score=observations.Compare(t.Before,t.Shown);
            bool accepted=t.Asking ? score.LastChance : score.Persuaded;
            string expected=t.Asking ? (accepted ? "calm" : "furious") : accepted ? "pleased" :
                score.Story>0 ? "threatening" : score.Goods>0 ? "mocking" : "suspicious";
            if (!Take(",\"accepted\":"+(accepted ? "true" : "false")+",\"reply\":") || pos>=json.Length-1) return false;
            if (!BossDecision.TryRead(json.Substring(pos,json.Length-pos-1),false,out var decision) ||
                decision.Mood != expected || decision.Proposal.Kind!=BossActionKind.None || decision.Proposal.Magnitude!=0 ||
                BossSpeech.Body(game.ActIndex+1,decision.Spoken)==null) return false;
            facts=observations;
            reply=decision;
            return true;
        }
    }
}
#endif
