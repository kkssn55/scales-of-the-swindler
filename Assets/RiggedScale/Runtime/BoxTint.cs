using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 물건 하나의 색과 빛. 재질은 모두가 같이 쓰고 값만 덮어쓴다 (RsLit의 _Color, _Dim, _Glow, _Heat, _Wash).
    /// Unity가 블록을 복사하므로 메인 스레드에서 하나를 재사용한다.
    /// </summary>
    static class BoxTint
    {
        static readonly int ColorId = Shader.PropertyToID("_Color"), DimId = Shader.PropertyToID("_Dim"), GlowId = Shader.PropertyToID("_Glow"),
            HeatId = Shader.PropertyToID("_Heat"), WashId = Shader.PropertyToID("_Wash");
        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        public static void Set(Renderer renderer, Color color)
        {
            Block.Clear();
            Block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(Block);
        }

        /// <summary>소품의 지금 모습을 옮긴다. color는 외곽선을 못 쓰는 환경에서 물들인 바탕색.</summary>
        public static void Set(Renderer renderer, ItemMood mood, Color color)
        {
            Block.Clear();
            Block.SetColor(ColorId, color);
            Block.SetFloat(DimId, mood.dim);
            Block.SetFloat(GlowId, mood.glow);
            Block.SetVector(HeatId, new Vector4(mood.heat.x, mood.heat.y, mood.heat.z, 0f));
            Block.SetVector(WashId, new Vector4(mood.wash.x, mood.wash.y, mood.wash.z, mood.wash.w));
            renderer.SetPropertyBlock(Block);
        }

        /// <summary>제 색 그대로, 스스로 내는 빛의 세기만 (네온, 전등).</summary>
        public static void Glow(Renderer renderer, float glow)
        {
            Block.Clear();
            Block.SetColor(ColorId, Color.white);
            Block.SetFloat(GlowId, glow);
            renderer.SetPropertyBlock(Block);
        }

        public static Color Get(Renderer renderer)
        {
            renderer.GetPropertyBlock(Block);
            return Block.GetColor(ColorId);
        }

        /// <summary>모습을 그대로 옮긴다 (소품이 파편으로 바뀔 때).</summary>
        public static void Copy(Renderer from, Renderer to)
        {
            from.GetPropertyBlock(Block);
            to.SetPropertyBlock(Block);
        }
    }
}
