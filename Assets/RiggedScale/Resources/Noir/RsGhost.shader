// 비치는 것: 놓기 전의 소품, 3초 뒤의 저울. 물건의 모양 그대로 가장자리가 빛나는 유리처럼 그린다.
// 첫 패스가 깊이만 채워서, 안쪽 면이 겹쳐 비치지 않는다. 알파(장면의 깊이)에는 쓰지 않는다.
Shader "RiggedScale/Ghost"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 0.35)
        _Rim ("Rim", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" }
        Offset -1, -1

        Pass
        {
            ZWrite On
            ColorMask 0

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 vert (float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(vertex); }
            float4 frag () : SV_Target { return float4(0, 0, 0, 0); }
            ENDCG
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            ColorMask RGB

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RsNoir.cginc"

            float4 _Color;
            float _Rim;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            v2f vert (float4 vertex : POSITION, float3 normal : NORMAL)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.world = mul(unity_ObjectToWorld, vertex).xyz;
                o.normal = UnityObjectToWorldNormal(normal);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 v = normalize(_WorldSpaceCameraPos.xyz - i.world);
                float edge = pow(1 - abs(dot(normalize(i.normal), v)), 2.2);
                float sweep = 0.86 + 0.14 * sin(i.world.y * 520 - _RsClock.x * 7);
                float3 c = RsTint(_Color.rgb) * (0.42 + 1.9 * edge * _Rim) * sweep;
                return float4(c, saturate(_Color.a * (0.75 + 1.6 * edge)));
            }
            ENDCG
        }
    }
    Fallback Off
}
