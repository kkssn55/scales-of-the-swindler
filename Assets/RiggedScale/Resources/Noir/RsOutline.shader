// 내구도 1 경고의 외곽선 (2단계 명세 4.1 "소품 외곽선이 2 Hz로 붉게 뛴다").
// 소품보다 조금 큰 같은 모양의 안쪽 면만 그린다(Cull Front). 앞면은 원래 소품이 가리고, 가장자리로 삐져나온 띠만 보인다.
// 제 빛으로 타올라서 어두운 방에서도 읽히고 빛 번짐도 탄다.
Shader "RiggedScale/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.1, 0.05, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Front

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RsNoir.cginc"

            float4 _Color;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            v2f vert (float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.world = mul(unity_ObjectToWorld, vertex).xyz;
                return o;
            }

            float4 frag (v2f i) : SV_Target { return RsOut(RsTint(_Color.rgb) * 2.6, i.world); }
            ENDCG
        }
    }
    Fallback Off
}
