using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 흩어지는 것의 풀: 먼지, 불티, 금가루, 연기. 모양은 Core의 Puffs 표가 정하고, 움직임은 셰이더(RsPuff)가 나이만 보고 그린다.
    /// 셰이더를 못 쓰는 장치에서는 아무것도 그리지 않는다.
    /// </summary>
    sealed class PuffPool
    {
        const int Capacity = 14;
        static readonly int ColorId = Shader.PropertyToID("_Color"), ShapeId = Shader.PropertyToID("_Shape"), MoveId = Shader.PropertyToID("_Move"),
            AgeId = Shader.PropertyToID("_Age"), PowerId = Shader.PropertyToID("_Power");

        sealed class Slot
        {
            public GameObject go;
            public MeshRenderer renderer;
            public PuffLook puff;
            public float age, power;
        }

        readonly NoirLook look;
        readonly Transform home;
        readonly Slot[] slots = new Slot[Capacity];
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        int next;

        public PuffPool(NoirLook look, Transform home)
        {
            this.look = look;
            this.home = home;
        }

        public bool Works { get { return look.Puff != null; } }

        static Vector4 V(Vec4f v) { return new Vector4(v.x, v.y, v.z, v.w); }

        void Dress(MeshRenderer renderer, PuffLook puff, float age, float power)
        {
            block.Clear();
            block.SetVector(ColorId, V(puff.color));
            block.SetVector(ShapeId, V(puff.shape));
            block.SetVector(MoveId, V(puff.move));
            block.SetFloat(AgeId, age);
            block.SetFloat(PowerId, puff.power * power);
            renderer.SetPropertyBlock(block);
        }

        MeshRenderer Make(string name, Transform parent, PuffLook puff)
        {
            GameObject go = look.Make(name, parent, puff != null ? MeshBank.Get(puff.mesh, puff.build) : null, look.Puff, false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 100f);       // 자리는 셰이더가 정한다
            return renderer;
        }

        /// <summary>한 번 터진다. size는 둘레나 판의 크기 (Puffs의 메시는 크기 1짜리다). delay초 뒤에 시작한다.</summary>
        public void Play(PuffKind kind, Vector3 at, Vector3 size, float delay = 0f, float power = 1f)
        {
            if (!Works) return;
            Slot slot = slots[next];
            if (slot == null)
            {
                MeshRenderer renderer = Make("Puff " + next, home, null);
                slots[next] = slot = new Slot { go = renderer.gameObject, renderer = renderer };
            }
            next = (next + 1) % Capacity;
            slot.puff = Puffs.Of(kind);
            slot.go.GetComponent<MeshFilter>().sharedMesh = MeshBank.Get(slot.puff.mesh, slot.puff.build);
            slot.age = -delay;
            slot.power = power;
            slot.go.transform.position = at;
            slot.go.transform.localScale = size;
            Dress(slot.renderer, slot.puff, slot.age, power);
            slot.go.SetActive(true);
        }

        /// <summary>끝없이 피어오르는 것. 붙인 물건이 꺼지면 같이 꺼진다.</summary>
        public GameObject Loop(string name, PuffKind kind, Transform parent)
        {
            if (!Works)
            {
                var empty = new GameObject(name);
                empty.transform.SetParent(parent, false);
                return empty;
            }
            PuffLook puff = Puffs.Of(kind);
            MeshRenderer renderer = Make(name, parent, puff);
            Dress(renderer, puff, 0f, 1f);
            return renderer.gameObject;
        }

        /// <summary>시간을 흘린다. 다 사라진 것은 끈다.</summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = slots[i];
                if (slot == null || !slot.go.activeSelf) continue;
                slot.age += dt;
                if (slot.age > slot.puff.LifeSec) slot.go.SetActive(false);
                else Dress(slot.renderer, slot.puff, slot.age, slot.power);
            }
        }

        /// <summary>터지던 것을 전부 치운다 (되감기, 리플레이, 새 판).</summary>
        public void Clear()
        {
            for (int i = 0; i < Capacity; i++) if (slots[i] != null) slots[i].go.SetActive(false);
        }
    }
}
