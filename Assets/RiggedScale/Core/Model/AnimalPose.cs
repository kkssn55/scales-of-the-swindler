using System;

namespace RiggedScale.Core
{
    /// <summary>추 위 발밑을 기준으로 한 연출. 판단에는 물리 틱과 입력만 쓴다.</summary>
    public readonly struct AnimalPose
    {
        public readonly Vec3f Foot;
        public readonly float Pitch, Yaw, Roll, Height, Flap, Lid;
        public readonly bool Visible;

        public AnimalPose(Animal species, NoiseMeter gauge, int step, float time, float escapeAge, bool still)
        {
            bool loose = escapeAge >= 0f;
            float speed = gauge.Covered ? .24f : 1f;
            float warn = gauge.Level >= NoiseMeter.Warning ? 1f : .23f;
            float kick = 1f - V3.Step(0f, .32f, (step-gauge.SoundStep)*ScaleGeometry.Dt);
            float beat = V3.Sin(time*(species==Animal.Rat ? 33 : 15));
            float life = still ? 0 : (warn*.65f+kick) * speed;
            float x=0,y=0,z=0, pitch=0, yaw=0, roll=0;
            float flap=-53f, height=1f;
            float t = loose ? Math.Max(0f,escapeAge) : 0;
            Visible = t < (still ? .08f : 1.12f);
            float close = gauge.Covered ? V3.Step(0,11,step-gauge.LidStep) : 0;
            Lid = loose ? (1-V3.Step(0,.12f,t))*close : close;
            if (!loose)
            {
                if (species==Animal.Frog)
                {
                    float squat = Math.Max(0,beat)*life;
                    height -= .11f*squat;
                    pitch = 4f*life*beat;
                    y = .012f * Math.Max(0,-beat) * life;
                }
                else if (species==Animal.Rat || species==Animal.Other)
                {
                    yaw = 9f-13f*life;
                    pitch = -6f + life*beat*9f;
                    z = .003f*life*beat;
                }
                else
                {
                    yaw = -16f;
                    flap = -47f+(24f+beat*32f)*life;
                    y = .007f*life*Math.Max(0,beat);
                }
            }
            else if (!still)
            {
                switch (species)
                {
                    case Animal.Frog:
                        // 웅크림 → 앞으로 도약 → 포물선 낙하.
                        float leap=Math.Max(0,t-.09f);
                        height=1f-.22f*(1-V3.Step(.055f,.12f,t))+.12f*V3.Step(.08f,.15f,t);
                        x=-.68f*leap;
                        y=2.12f*leap-3.8f*leap*leap;
                        z=-.96f*leap;
                        pitch=31f*V3.Sin(8f*leap);
                        yaw=31f*V3.Step(0,.1f,t);
                        break;
                    case Animal.Other:
                    case Animal.Rat:
                        // 가죽 바닥에 착지, 좌측 가장자리로 질주.
                        float run=Math.Max(t-.19f,0);
                        z=-.22f*V3.Step(.03f,.32f,t)-.39f*run;
                        x=-.12f*t-1.2f*run;
                        y=Math.Max(-.211f,.5f*t-6.6f*t*t)+.012f*Math.Abs(V3.Sin(32f*run));
                        pitch=-23f*V3.Sin(14*t)*(1-V3.Step(.14f,.26f,t));
                        yaw=63f*V3.Step(.02f,.32f,t);
                        roll=5f*V3.Sin(30f*run);
                        break;
                    default:
                        flap=78f*V3.Sin(t*35f);
                        x=-.62f*t;
                        y=1.45f*t+.03f*V3.Sin(t*24f);
                        z=-.65f*t;
                        yaw=37f;
                        pitch=22f;
                        break;
                }
            }
            Foot = V3.Of(x,y,z);
            Pitch=pitch; Yaw=yaw; Roll=roll; Height=height; Flap=flap;
        }
    }
}
