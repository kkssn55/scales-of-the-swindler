// 내구도 1 경고의 외곽선 (2단계 명세 4.1 "소품 외곽선이 2 Hz로 붉게 뛴다").
// 소품 상자보다 조금 큰 상자의 안쪽 면만 그린다(Cull Front). 앞면은 원래 소품이 가리고, 가장자리로 삐져나온 띠만 보인다.
// 빛을 받지 않는 한 색이라 어두운 방에서도 붉은 띠가 읽힌다.
Shader "Hidden/RiggedScale/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.1, 0.05, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Front
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            float4 vert (float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }

            fixed4 frag () : SV_Target
            {
                return fixed4(_Color.rgb, 1);
            }
            ENDCG
        }
    }
}
