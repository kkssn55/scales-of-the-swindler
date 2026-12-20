using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 되감기의 화면 효과 (2단계 명세 4.1): 색수차 0.6과 채도 −40%. 카메라에 붙이고 되감는 동안만 켠다.
    /// 셰이더는 Resources/RiggedScaleFx. 못 찾거나 이 그래픽 장치에서 못 쓰면 아무것도 하지 않고 화면을 그대로 넘긴다.
    /// </summary>
    public sealed class FxPost : MonoBehaviour
    {
        public const string ShaderResource = "RiggedScaleFx";

        Material material;
        bool tried;

        /// <summary>색수차 강도 (0~1). 0.6이면 화면 모서리에서 R과 B가 화면 폭의 0.9%씩 벌어진다.</summary>
        public float chromatic;
        /// <summary>채도 배율. 1이면 그대로.</summary>
        public float saturation = 1f;

        /// <summary>셰이더를 찾았고 이 장치에서 쓸 수 있는가.</summary>
        public bool Supported
        {
            get
            {
                Prepare();
                return material != null;
            }
        }

        /// <summary>화면에 실제로 효과를 건 프레임 수 (테스트와 스크린샷 확인용).</summary>
        public int Applied { get; private set; }

        void Prepare()
        {
            if (tried) return;
            tried = true;
            Shader shader = Resources.Load<Shader>(ShaderResource);
            if (shader == null || !shader.isSupported)
            {
                Debug.Log("[연출] 되감기 화면 셰이더를 쓸 수 없다 (" + (shader == null ? "못 찾음" : "지원 안 됨") + "). 색수차와 채도 효과 없이 진행한다");
                return;
            }
            material = new Material(shader);
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            Prepare();
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }
            material.SetFloat("_Chromatic", chromatic * RewindFx.ChromaticUvPerUnit);
            material.SetFloat("_Saturation", saturation);
            Graphics.Blit(source, destination, material);
            Applied++;
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
