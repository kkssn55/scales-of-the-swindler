using System;

namespace RiggedScale.Core
{
    public enum Animal : byte { None, Frog, Rat, Bird, Other }
    public enum Mask : byte { None, Lid, Cough, Chime }

    /// <summary>A false weight on the centre hook. The weight includes its brass case.</summary>
    public readonly struct Trick
    {
        public readonly Animal Kind;
        public readonly string Name, Sound, Escape;
        public readonly int Gold, Cost, Rate, Loud;
        public const float Kilograms = .60f;
        public const int Count = 3;

        Trick(Animal species, string name, string sound, string escape, int gold, int cost, int rate, int loud)
        {
            Kind = species; Name = name; Sound = sound; Escape = escape;
            Gold = gold; Cost = cost; Rate = rate; Loud = loud;
        }

        public static Trick Of(Animal kind)
        {
            switch (kind)
            {
                case Animal.Frog: return new Trick(kind, "개구리", "개굴!", "개구리가 튀었다", 30, 15, 56, 5);
                case Animal.Rat: return new Trick(kind, "쥐", "갉작갉작", "쥐가 달아났다", 15, 5, 44, 4);
                case Animal.Bird: return new Trick(kind, "새", "푸드덕!", "새가 날아갔다", 80, 35, 68, 8);
                case Animal.Other: return new Trick(kind, "생물", "바스락", "생물이 빠져나왔다", 0, 0, 42, 4);
                default: return default;
            }
        }

        public static float Sway(Animal kind, int step, bool latched)
        {
            float t = Math.Max(0, step) * ScaleGeometry.Dt;
            float wobble = kind == Animal.Frog ? .030f * (float)Math.Sin(5f * t) :
                kind == Animal.Rat ? .019f * (float)Math.Sin(3.5f * t) : .043f * (float)Math.Sin(6f * t);
            return latched ? wobble * .25f : wobble;
        }

        public static Animal Species(ItemDef def)
        {
            if (def == null || def.category != ItemCategory.Living) return Animal.None;
            if (def.id == PrototypeContent.Rat) return Animal.Rat;
            if (def.id == Stage2Items.Toad) return Animal.Frog;
            return Animal.Other;
        }
    }

    // One shared noise meter. Advance only on 10 ms physics steps, never from a
    // wall clock, a dialogue callback, a render frame, or a random number.
    public sealed class NoiseMeter
    {
        public const int Warning = 25, First = 60, Second = 85, Escape = 100;
        public int Level => ticks / 100;
        public bool Warned { get; private set; }
        public bool Escaped { get; private set; }
        public int Sounds { get; private set; }
        public int Added { get; private set; }
        public int SoundStep { get; private set; }
        public int WarningStep { get; private set; }
        public int ResponseStep { get; private set; }
        public int LidStep { get; private set; }
        public Mask Response { get; private set; }
        public int Removed { get; private set; }
        public bool Covered => Used(Mask.Lid);
        public bool Used(Mask m) => (used & (1 << (int)m)) != 0;
        public int Rate => Covered ? (rate + 1) / 2 : rate;
        public Trick Voice { get; private set; }
        public bool Active => Voice.Kind != Animal.None;
        int used, ticks, rate;

        internal void Reset()
        {
            Voice = default;
            Response = Mask.None;
            Warned = Escaped = false;
            WarningStep = SoundStep = ResponseStep = LidStep = -1000;
            used = ticks = rate = Sounds = Removed = Added = 0;
        }

        internal void Add(Animal species)
        {
            if (species == Animal.None) return;
            Trick t = Trick.Of(species);
            if (!Active || t.Rate > Voice.Rate) Voice = t;
            // Multiple animals share the warning, and always leave time to react.
            rate = Math.Min(74, rate == 0 ? t.Rate : Math.Max(rate, t.Rate) + 6);
        }

        public static int Relief(Mask m) => m == Mask.Lid ? 50 : m == Mask.Cough ? 40 : m == Mask.Chime ? 30 : 0;

        internal bool Quiet(Mask m, int step)
        {
            if (!Active || Relief(m) == 0 || Used(m) || Escaped || Level <= 0) return false;
            used |= 1 << (int)m;
            Removed = Math.Min(Level, Relief(m));
            ticks = Math.Max(0, ticks - Relief(m) * 100);
            if (m == Mask.Lid) LidStep = step;
            ResponseStep = step;
            Response = m;
            return true;
        }

        internal void Step(int step)
        {
            if (!Active || Escaped) return;
            ticks = Math.Min(Escape * 100, ticks + Rate);
            if (!Warned && Level >= Warning)
            {
                Warned = true;
                WarningStep = step;
            }
            if (!Warned || step <= WarningStep) return;
            if ((Sounds == 0 && Level >= First) || (Sounds == 1 && Level >= Second))
            {
                Sounds++;
                SoundStep = step;
                Added += Voice.Loud;
            }
            if (Level >= Escape) Escaped = true;
        }
    }
}
