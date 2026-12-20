using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// PhysX로 빔 하나만 돌리는 구현 (명세 3.1~3.3). 소품은 강체가 아니라 ScaleModel의 질량 분포다.
    /// 무게중심을 피벗에 고정하고 중력 토크를 매 스텝 직접 넣는다. useGravity는 끈다.
    /// </summary>
    public sealed class ScaleSimulator : MonoBehaviour, IScaleSolver
    {
        [SerializeField] Rigidbody beam;
        [SerializeField] HingeJoint hinge;
        [SerializeField] Transform pivot;

        /// <summary>명세 3.7 대처: angularDamping을 0으로 두고 감쇠 토크 −2.0 × I × ω를 직접 넣는다.</summary>
        public bool manualDamping;

        /// <summary>같은 3초를 해석 적분기로도 돌려 차이를 잰다 (1~2일차 대조용).</summary>
        public bool compareWithAnalytic = true;
        public float MaxDiffDeg { get; private set; }

        readonly AnalyticScaleSolver shadow = new AnalyticScaleSolver();
        ScaleModel model;
        float rustyMul = 1f;
        bool rustyActive;

        public float ThetaDeg { get { return Mathf.DeltaAngle(0f, beam.rotation.eulerAngles.z); } }

        /// <summary>피벗 위치에 빔 강체와 힌지를 만들고 명세 3.2의 값으로 설정한다.</summary>
        public static ScaleSimulator Create(Transform pivot)
        {
            var go = new GameObject("BeamBody");
            go.transform.SetPositionAndRotation(pivot.position, Quaternion.identity);
            var sim = go.AddComponent<ScaleSimulator>();
            sim.pivot = pivot;
            sim.beam = go.AddComponent<Rigidbody>();
            sim.hinge = go.AddComponent<HingeJoint>();
            sim.Configure();
            return sim;
        }

        public static void ConfigureProject()
        {
            Time.fixedDeltaTime = ScaleGeometry.Dt;
            Physics.simulationMode = SimulationMode.Script;     // Countdown에서만 Physics.Simulate를 호출한다
            Physics.autoSyncTransforms = false;
        }

        public void Configure()
        {
            beam.mass = 3.0f;                                   // 회전에는 쓰이지 않는다
            beam.useGravity = false;
            beam.isKinematic = true;
            beam.automaticCenterOfMass = false;
            beam.centerOfMass = Vector3.zero;
            beam.automaticInertiaTensor = false;
            beam.inertiaTensor = Vector3.one * ScaleGeometry.BeamInertia;
            beam.inertiaTensorRotation = Quaternion.identity;
            beam.linearDamping = 0f;
            beam.angularDamping = manualDamping ? 0f : ScaleGeometry.AngularDamping;
            beam.maxAngularVelocity = ScaleGeometry.MaxAngularVelocity;
            beam.constraints = RigidbodyConstraints.FreezePosition
                | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
            beam.interpolation = RigidbodyInterpolation.None;
            beam.sleepThreshold = 0f;
            beam.solverIterations = 12;
            beam.solverVelocityIterations = 4;

            hinge.connectedBody = null;                         // 월드
            hinge.anchor = Vector3.zero;
            hinge.axis = new Vector3(0f, 0f, 1f);
            hinge.autoConfigureConnectedAnchor = false;
            hinge.connectedAnchor = pivot.position;
            JointLimits limits = hinge.limits;
            limits.min = -ScaleGeometry.HingeLimitDeg;
            limits.max = ScaleGeometry.HingeLimitDeg;
            limits.bounciness = 0f;
            hinge.limits = limits;
            hinge.useLimits = true;
            hinge.useSpring = false;
            hinge.useMotor = false;
            hinge.enablePreprocessing = true;
            hinge.enableCollision = false;
            hinge.breakForce = Mathf.Infinity;
            hinge.breakTorque = Mathf.Infinity;
        }

        /// <summary>Placement로 돌아갈 때: 키네마틱, 0°, 각속도 0.</summary>
        public void Park()
        {
            if (!beam.isKinematic)
            {
                beam.angularVelocity = Vector3.zero;
                beam.isKinematic = true;
            }
            beam.transform.SetPositionAndRotation(pivot.position, Quaternion.identity);
            Physics.SyncTransforms();
        }

        /// <summary>판정 화면: 마지막 각도 그대로 멈춘다. 붕괴 연출의 Physics.Simulate가 빔을 움직이지 않게 한다.</summary>
        public void Hold()
        {
            if (beam.isKinematic) return;
            beam.angularVelocity = Vector3.zero;
            beam.isKinematic = true;
        }

        public void Begin(ScaleModel model, float rustyInertiaMul)
        {
            this.model = model;
            model.Reset();
            rustyMul = rustyInertiaMul > 0f ? rustyInertiaMul : 1f;
            rustyActive = false;
            MaxDiffDeg = 0f;
            if (compareWithAnalytic) shadow.Begin(model, rustyInertiaMul);

            beam.angularDamping = manualDamping ? 0f : ScaleGeometry.AngularDamping;
            beam.transform.SetPositionAndRotation(pivot.position, Quaternion.identity);
            Physics.SyncTransforms();
            beam.isKinematic = false;
            beam.angularVelocity = Vector3.zero;
            beam.WakeUp();
        }

        public float Step(int step)
        {
            float t = step * ScaleGeometry.Dt;
            float thDeg = ThetaDeg;
            float th = thDeg * Mathf.Deg2Rad;
            Composite c = model.Evaluate(t, thDeg);            // 얼음 질량, 쥐 위치, 자석 힘을 t 시점으로 갱신

            // [녹슨 축]: 저주가 있을 때만 관성이 1.5배가 된다
            if (Mathf.Abs(thDeg) > 3f) rustyActive = true;
            else if (Mathf.Abs(thDeg) < 2.5f) rustyActive = false;
            float iz = c.Iz * (rustyActive ? rustyMul : 1f);
            beam.inertiaTensor = new Vector3(iz, iz, iz);

            float tau = -ScaleGeometry.G * (c.Sx * Mathf.Cos(th) - c.Sy * Mathf.Sin(th)) + c.TauExtra;
            tau += model.EnvTorque(t, c, th);                   // 2단계: 전차, 파도
            if (manualDamping) tau -= ScaleGeometry.AngularDamping * iz * beam.angularVelocity.z;
            beam.AddTorque(pivot.forward * tau, ForceMode.Force);
            if (c.Impulse != 0f) beam.AddTorque(pivot.forward * c.Impulse, ForceMode.Impulse);     // 2단계: 화약, 두꺼비 착지
            Physics.Simulate(ScaleGeometry.Dt);

            float result = ThetaDeg;
            if (compareWithAnalytic)
            {
                float expected = shadow.Step(step);
                float diff = Mathf.Abs(result - expected);
                if (diff > MaxDiffDeg) MaxDiffDeg = diff;
            }
            return result;
        }
    }
}
