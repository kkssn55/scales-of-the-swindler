using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    // An id is a recording, never a line assembled from arbitrary user input.
    public sealed class VoiceLine
    {
        public readonly string Id, Speaker, Name, Category, Text, Caption, Resource;
        public readonly int LimitMs;

        internal VoiceLine(string id, string speaker, string name, string category, string text, int limit)
        {
            Id = id;
            Speaker = speaker;
            Name = name;
            Category = category;
            Text = text;
            Caption = OnScreen(id, speaker, category, text);
            LimitMs = limit;
            Resource = "Voice/ko/" + speaker + "/" + id;
        }

        // The recording sheet preserves the reading. The player needs to match
        // the dial, purse and board at a glance. Restrict substitutions to their cues.
        static string OnScreen(string id, string speaker, string category, string text)
        {
            switch (id)
            {
                case "lender_intro_first": return text.Replace("이 킬로", "2kg");
                case "inspector_search_clear": return text.Replace("의심을 이십", "의심을 20");
                case "narrator_tutorial_welcome": return text.Replace("팔백 그램", "800g").Replace("이 킬로예요.", "2kg.");
                case "narrator_tutorial_rear": return text.Replace("삼 번", "3번");
                case "narrator_tutorial_wait": return text.Replace("삼십 골드예요.", "30G.").Replace("십 골드", "10G");
            }
            return category == "tutorial" && speaker == "narrator"
                ? text.Replace("씨 일", "C1").Replace("비 삼", "B3").Replace("에이 일", "A1").Replace("비 일", "B1")
                : text;
        }

        public bool Fits(int samples, int rate)
        {
            return rate > 0 && samples > 0 && samples * 1000L <= rate * (LimitMs == 0 ? 20000L : LimitMs);
        }

        public bool Allowed(DealState state, CountdownPhase phase)
        {
            if (state != DealState.Countdown) return Category != "inspect";
            if (phase == CountdownPhase.RewindPlayback) return false;
            return phase == CountdownPhase.Inspection
                ? Category == "inspect" && LimitMs > 0 && LimitMs <= 780
                : Category == "bark" && LimitMs > 0 && LimitMs <= 1000;
        }
    }

    public static partial class Dialogue
    {
        static readonly VoiceLine[] lines = Rows();
        static readonly Dictionary<string, VoiceLine> byId = Index();
        static readonly string[] rivals = { "lender", "appraiser", "captain", "zealot", "devil" };
        public static int Count => lines.Length;
        public static bool HasAssignedCast(string cast) =>
            ReactionCache.Hex(cast, 64) && cast != UnassignedCastHash;
        public static VoiceLine At(int index) => lines[index];
        public static VoiceLine Find(string id) => id != null && byId.TryGetValue(id, out VoiceLine line) ? line : null;
        public static string Rival(RunController run)
        {
            int i = BossCoin.Index(run.boss.id);
            return i >= 0 && i < rivals.Length ? rivals[i] : null;
        }
        static Dictionary<string, VoiceLine> Index()
        {
            var index = new Dictionary<string, VoiceLine>(lines.Length, StringComparer.Ordinal);
            foreach (var line in lines) index.Add(line.Id, line);
            return index;
        }
    }

    public sealed class VoiceSettings
    {
        public const int Steps = 4;
        public int Level { get; private set; } = Steps;
        public bool Muted { get; private set; }
        public bool Online { get; private set; }
        public float Gain => Muted ? 0f : Level / (float)Steps;
        public int Packed => 1 + Level + (Muted ? 8 : 0) + (Online ? 16 : 0);
        public void SetLevel(int level) { Level = Math.Max(0, Math.Min(Steps, level)); }
        public void ToggleMute() { Muted = !Muted; }
        public void ToggleOnline() { Online = !Online; }

        public static bool Valid(int value) => value > 0 && value < 32 && ((value - 1) & 7) <= Steps;
        public static VoiceSettings Read(int packed)
        {
            if (!Valid(packed)) return new VoiceSettings();
            int flags = packed - 1;
            return new VoiceSettings { Level = flags & 7, Muted = (flags & 8) != 0, Online = (flags & 16) != 0 };
        }
    }
}
