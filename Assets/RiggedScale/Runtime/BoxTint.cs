using UnityEngine;

namespace RiggedScale
{
    // 기본 큐브의 색만 덮어쓴다. Unity가 블록을 복사하므로 메인 스레드에서 하나를 재사용한다.
    static class BoxTint
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        public static void Set(Renderer renderer, Color color)
        {
            Block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(Block);
        }

        public static Color Get(Renderer renderer)
        {
            renderer.GetPropertyBlock(Block);
            return Block.GetColor(ColorId);
        }
    }
}
