using System;

namespace RiggedScale.Core
{
    /// <summary>3초 동안 빔 각도를 한 스텝씩 푼다. PhysX 구현과 해석 적분기 구현을 바꿔 끼운다 (명세 3.1).</summary>
    public interface IScaleSolver
    {
        void Begin(ScaleModel model, float rustyInertiaMul);

        /// <summary>step번째 스텝 (t = step × 0.01초)을 진행하고 그 뒤의 각도 (도)를 돌려준다.</summary>
        float Step(int step);

        float ThetaDeg { get; }
    }

    /// <summary>
    /// 해석 적분기. 명세 3.3의 식을 0.01초 간격으로 그대로 적분한다.
    /// I·θ'' = −g·(Sx·cosθ − Sy·sinθ) + τ_extra + τ_env, 감쇠는 스텝마다 ω × (1 − 2.0·dt).
    /// </summary>
    public sealed class AnalyticScaleSolver : IScaleSolver
    {
        const float Deg2Rad = (float)(Math.PI / 180.0);
        const float Rad2Deg = (float)(180.0 / Math.PI);

        ScaleModel model;
        float theta;            // rad
        float omega;            // rad/s
        float rustyMul = 1f;    // 1이면 [녹슨 축] 없음
        bool rustyActive;

        public float ThetaDeg { get { return theta * Rad2Deg; } }

        public void Begin(ScaleModel model, float rustyInertiaMul)
        {
            this.model = model;
            model.Reset();
            theta = 0f;
            omega = 0f;
            rustyMul = rustyInertiaMul > 0f ? rustyInertiaMul : 1f;
            rustyActive = false;
        }

        public float Step(int step)
        {
            float t = step * ScaleGeometry.Dt;
            float thDeg = theta * Rad2Deg;
            Composite c = model.Evaluate(t, thDeg);

            // [녹슨 축]: 3°를 넘으면 관성 1.5배, 2.5° 안으로 돌아오면 해제
            float abs = Math.Abs(thDeg);
            if (abs > 3f) rustyActive = true;
            else if (abs < 2.5f) rustyActive = false;
            float iz = c.Iz * (rustyActive ? rustyMul : 1f);

            float tau = -ScaleGeometry.G * (c.Sx * (float)Math.Cos(theta) - c.Sy * (float)Math.Sin(theta)) + c.TauExtra;
            tau += model.EnvTorque(t, c, theta);            // 2단계: 전차, 파도
            omega += tau / iz * ScaleGeometry.Dt;
            omega += c.Impulse / iz;                        // 2단계: 화약, 두꺼비 착지의 각충격
            omega *= 1f - ScaleGeometry.AngularDamping * ScaleGeometry.Dt;
            if (omega > ScaleGeometry.MaxAngularVelocity) omega = ScaleGeometry.MaxAngularVelocity;
            else if (omega < -ScaleGeometry.MaxAngularVelocity) omega = -ScaleGeometry.MaxAngularVelocity;
            theta += omega * ScaleGeometry.Dt;
            return theta * Rad2Deg;
        }
    }
}
