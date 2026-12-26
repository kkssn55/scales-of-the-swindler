// 등에서 본 거리만 그린다. 그림자 카메라가 RsCast 태그가 붙은 셰이더를 이것으로 바꿔 그린다.
Shader "Hidden/RiggedScale/Shadow"
{
    SubShader
    {
        Tags { "RsCast" = "1" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _RsKeyPos;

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

            float4 frag (v2f i) : SV_Target
            {
                float d = length(i.world - _RsKeyPos.xyz);
                return float4(d, d, d, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
