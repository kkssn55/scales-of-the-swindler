namespace RiggedScale.Core
{
    /// <summary>The head turns on the neck. The sleeve, scale, evidence and solver never move with it.</summary>
    public static class DealerGaze
    {
        static Xform Turn(string boss, float yaw, float pitch, float tilt)
        {
            // Inside the cowl only the mask moves. A full turn would cut through the cloth.
            float amount = boss == Stage2Content.ZealotId ? .21f : boss == Stage2Content.DevilId ? .66f : 1f;
            Vec3f neck = V3.Of(0, .434f, -.008f);
            return Xform.Move(neck) * Xform.RotY(yaw * amount) * Xform.RotX(pitch * amount) *
                Xform.RotZ(tilt * amount) * Xform.Move(V3.Mul(neck, -1f));
        }

        public const float FirstLook = .575f;
        public const float Near = .309f;
        public static readonly Vec3f Face = V3.Of(0, .502f, -.107f);

        // Both the live lens and the framing tests use the transformed
        // cheekbone as their reference. Leave room for the captain's crown.
        public static CameraPose Portrait(string boss, Vec3f at, float t, bool still)
        {
            bool tall = boss == Stage2Content.AppraiserId;
            bool cap = boss == Stage2Content.CaptainId;
            float move = still ? .75f : V3.Step(0, 1, t);
            float side = tall ? .16f : .096f;
            float back = (tall ? .776f : cap ? .752f : .692f) - move * .063f;
            return new CameraPose(V3.Add(at, V3.Of(side + .056f * (1f - move), -.062f, -back)),
                V3.Add(at, V3.Of(0, tall ? -.022f : boss == Stage2Content.DevilId ? -.034f : -.041f, 0)));
        }

        public static Xform Entrance(string boss, float time, bool still)
        {
            float glance = still ? 1f : V3.Step(.08f, .48f, time);
            bool listen = boss == Stage2Content.AppraiserId;
            return Turn(boss, V3.Mix(-19, listen ? -9 : 1, glance), V3.Mix(-6, 5, glance), listen ? -8 : 1.3f * glance);
        }

#if RIGGEDSCALE_COMON
        // Fit the dealer within the uncovered part of the room. Keep a
        // steady lens across the spoken reply instead of chasing the nod.
        public static float ParleyFov(string boss, float visibleAspect)
        {
            float half = boss == PrototypeContent.MoneylenderId ? .32f :
                boss == Stage2Content.DevilId ? .307f : .286f;
            float slope = V3.Clamp(half / System.Math.Max(.1f, visibleAspect), .382f, .88f);
            return 2f * (float)System.Math.Atan(slope) / V3.Deg;
        }

        public static Xform Parley(string boss, string mood, float t, float answerTime, bool still,
            float voiceLevel = 0f)
        {
            float approach = still ? 1f : V3.Step(0, .45f, t);
            float answer = answerTime < 0 ? 0f : still ? 1f : V3.Step(0, .28f, answerTime);
            float nod = still || answerTime < 0 ? 0 :
                V3.Step(0, .16f, answerTime) * (1f - V3.Step(.16f, .57f, answerTime));
            bool glare = mood == "threatening" || mood == "furious";
            float cant = boss == Stage2Content.AppraiserId ? -8f : -1f;
            float tilt = (mood == "suspicious" ? 7f : mood == "mocking" ? -6f : 0f) * answer;
            float breathe = still ? 0f : .65f * V3.Sin(t * 1.9f);
            return Turn(boss, V3.Mix(-12f, -1f, approach) + tilt * .42f,
                4f + (glare ? 5f : mood == "pleased" ? -3f : 0f) * answer + nod * (glare ? -3f : 4f) +
                    (still ? 0f : voiceLevel * (glare ? -1.5f : 1.1f)),
                cant + tilt + breathe);
        }
#endif

        public static Xform Live(RunController rc, bool door, bool still, float clock)
        {
            string boss = rc.boss.id;
            if (rc.InFall)
                return rc.LossKind == Fall.Abyss ? Turn(Stage2Content.DevilId, 5, 5, -1) : Turn(boss, 5, 8, -1);
            if (door) return Turn(boss, -1, 4, still ? 0 : .76f * V3.Sin(clock * 1.2f));
            bool listening = boss == Stage2Content.AppraiserId;
            if (rc.State == DealState.DealIntro) return Entrance(boss, rc.StateTime, still);
            if (rc.State == DealState.Countdown && rc.HasRaid)
            {
                if (rc.Phase == CountdownPhase.RewindPlayback) return Xform.Identity;
                if (rc.Phase == CountdownPhase.Inspection)
                {
                    float t = rc.StateTime;
                    return rc.Defended ? Avert(boss, still ? 1 : V3.Step(0, .21f, t - rc.DistractedAt))
                        : Turn(boss, -18, 8, listening ? -9 : 1);
                }
                return Watch(boss, rc.StepIndex, rc.StrikeStep, rc.Guard, rc.GuardStep, rc.RecallStep, still);
            }
            if (rc.State == DealState.Placement)
            {
                // Read the right-hand pan, then look directly back at the player.
                float look = still ? .6f : V3.Step(-.42f, .39f, V3.Sin(clock * 1.81f + .24f * rc.layout.placed.Count));
                return Turn(boss, -19f * look, 5 - 7 * look, listening ? -6f : -2.5f * look);
            }
            if (rc.State == DealState.CollapseJudge && rc.Guard == Parry.Beaten)
                return Turn(boss, 2, 7, -3);
            return Xform.Identity;
        }

        static Xform Avert(string boss, float a)
        {
            bool listener = boss == Stage2Content.AppraiserId;
            return Turn(boss, V3.Mix(-18, 23, a), V3.Mix(5, 13, a), listener ? V3.Mix(-9, 10, a) : 3.5f * a);
        }

        static Xform Watch(string boss, int step, int hit, Parry guard, int when, int recall, bool still)
        {
            if (recall > 0 && step < recall + 20 && (guard == Parry.Waiting || step < when))
                return Avert(boss, 1f - V3.Step(recall, recall + 20, step));
            if (guard != Parry.Waiting && step >= when)
            {
                if (guard == Parry.Beaten)
                {
                    float up = still ? 1f : V3.Step(when + 11, when + 39, step);
                    return Turn(boss, -25 + up * 26, 3 + up * 8, 2 - up * 6);
                }
                float away = still || when == 0 ? 1f : V3.Step(when, when + 20, step);
                return Avert(boss, away * (1f - V3.Step(when + 102, when + 153, step)));
            }
            float focus = still ? 1f : V3.Step(hit - 67, hit, step);
            return Turn(boss, -18 - 7 * focus, 6 - 3 * focus,
                boss == Stage2Content.AppraiserId ? -10 : 1 + 3 * focus);
        }

        public static Xform Replay(ReplayClip clip, float time)
        {
            if (clip.strikeStep <= 0 || time < ReplayCut.PlacementEnd || time >= ReplayCut.CountdownEnd) return Xform.Identity;
            return Watch(clip.bossId, ReplayCut.StepAt(clip, time), clip.strikeStep,
                clip.guard, clip.guardStep, clip.recallStep, false);
        }
    }
}
