using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 붕괴 연출용 파편 강체 풀 (명세 2.2, 3.1). 판정이 끝난 뒤 소품의 모양을 파편으로 옮겨 떨어뜨린다.
    /// 판정은 이미 끝난 뒤라 결과에는 영향을 주지 않는다. 파편이 부딪히는 것은 테이블과 다른 파편뿐이고,
    /// 빔과 접시에는 콜라이더가 없다. y가 −1 m 아래로 떨어진 파편은 풀로 회수한다.
    /// </summary>
    public sealed class DebrisPool : MonoBehaviour
    {
        public const int Capacity = 16;
        const int MaxStepsPerFrame = 5;

        readonly Rigidbody[] bodies = new Rigidbody[Capacity];
        readonly MeshFilter[] filters = new MeshFilter[Capacity];
        readonly Renderer[] renderers = new Renderer[Capacity];
        float accumulator;
        bool dirty;

        /// <summary>지금 떨어지고 있는 파편 수.</summary>
        public int ActiveCount { get; private set; }

        /// <summary>테이블 밖으로 떨어져 회수한 파편 수 (누계).</summary>
        public int RecycledCount { get; private set; }

        public static DebrisPool Create(Transform parent, NoirLook look, Vector3 tableCenter, Vector3 tableSize)
        {
            var go = new GameObject("DebrisPool");
            go.transform.SetParent(parent, false);
            var pool = go.AddComponent<DebrisPool>();
            pool.Build(look, tableCenter, tableSize);
            return pool;
        }

        void Build(NoirLook look, Vector3 tableCenter, Vector3 tableSize)
        {
            var table = new GameObject("Table Collider");
            table.transform.SetParent(transform, false);
            table.transform.position = tableCenter;
            table.AddComponent<BoxCollider>().size = tableSize;

            for (int i = 0; i < Capacity; i++)
            {
                // 소품의 메시는 크기 1짜리라서 한 변이 1인 상자 콜라이더가 그대로 맞는다
                GameObject go = look.Make("Debris " + i, transform, null, Skin.Painted);
                go.AddComponent<BoxCollider>().size = Vector3.one;
                Rigidbody rb = go.AddComponent<Rigidbody>();
                rb.mass = 0.3f;
                rb.useGravity = true;
                rb.linearDamping = 0.05f;
                rb.angularDamping = 0.3f;
                rb.maxDepenetrationVelocity = 0.5f;     // 겹쳐서 생겨도 튕겨 나가지 않게
                rb.interpolation = RigidbodyInterpolation.None;
                bodies[i] = rb;
                filters[i] = go.GetComponent<MeshFilter>();
                renderers[i] = go.GetComponent<Renderer>();
                go.SetActive(false);
            }
        }

        /// <summary>보이는 물건의 자리, 모양, 색을 그대로 옮긴 파편을 던진다. 풀이 비었으면 false (그 소품은 떨어지지 않고 사라진다).</summary>
        public bool Spawn(GameObject like, Vector3 velocity, Vector3 angularVelocity)
        {
            Transform t = like.transform;
            var renderer = like.GetComponent<Renderer>();
            return Spawn(t.position, t.rotation, t.lossyScale, like.GetComponent<MeshFilter>().sharedMesh, renderer.sharedMaterial, renderer, velocity, angularVelocity);
        }

        /// <summary>파편 하나를 꺼내 던진다. tint가 있으면 그 물건의 색과 빛을 옮긴다.</summary>
        public bool Spawn(Vector3 position, Quaternion rotation, Vector3 size, Mesh mesh, Material material, Renderer tint, Vector3 velocity, Vector3 angularVelocity)
        {
            for (int i = 0; i < Capacity; i++)
            {
                GameObject go = bodies[i].gameObject;
                if (go.activeSelf) continue;
                go.transform.SetPositionAndRotation(position, rotation);
                go.transform.localScale = size;
                filters[i].sharedMesh = mesh;
                renderers[i].sharedMaterial = material;
                if (tint != null) BoxTint.Copy(tint, renderers[i]);
                else BoxTint.Glow(renderers[i], 1f);
                go.SetActive(true);
                bodies[i].linearVelocity = velocity;
                bodies[i].angularVelocity = angularVelocity;
                ActiveCount++;
                dirty = true;
                return true;
            }
            return false;
        }

        /// <summary>붕괴 연출의 물리 스텝. 일시정지 동안에는 부르지 않는다.</summary>
        public void Step(float deltaTime)
        {
            if (ActiveCount == 0)
            {
                accumulator = 0f;
                return;
            }
            if (dirty)
            {
                Physics.SyncTransforms();
                dirty = false;
            }
            accumulator += deltaTime;
            int steps = 0;
            while (accumulator >= ScaleGeometry.Dt && steps < MaxStepsPerFrame)
            {
                Physics.Simulate(ScaleGeometry.Dt);
                accumulator -= ScaleGeometry.Dt;
                steps++;
            }
            if (accumulator >= ScaleGeometry.Dt) accumulator = 0f;      // 프레임이 길었으면 밀린 시간은 버린다

            for (int i = 0; i < Capacity; i++)
            {
                GameObject go = bodies[i].gameObject;
                if (!go.activeSelf || !CollapsePlan.ShouldRecycle(go.transform.position.y)) continue;
                go.SetActive(false);
                ActiveCount--;
                RecycledCount++;
            }
        }

        /// <summary>판정 화면을 떠날 때나 되감을 때: 파편을 전부 풀로 돌린다.</summary>
        public void Clear()
        {
            for (int i = 0; i < Capacity; i++) bodies[i].gameObject.SetActive(false);
            ActiveCount = 0;
            accumulator = 0f;
            dirty = false;
        }
    }
}
