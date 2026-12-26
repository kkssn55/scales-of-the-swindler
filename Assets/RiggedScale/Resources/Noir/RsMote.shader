// 등 불빛에 떠다니는 먼지. 메시는 사각형 여러 장이고 자리는 전부 여기서 정한다 (정점마다 uv: 모서리, uv1: 제비뽑기 네 개).
Shader "RiggedScale/Mote"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" }

        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            ColorMask RGB

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RsNoir.cginc"

            float4 _RsMoteBox;      // xyz: 떠다니는 상자의 절반 크기, w: 크기의 배율
            float4 _RsMoteAt;       // 상자의 가운데

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 tone : TEXCOORD1;
            };

            v2f vert (float4 vertex : POSITION, float2 uv : TEXCOORD0, float4 pick : TEXCOORD1)
            {
                v2f o;
                float t = _RsClock.x;
                float3 seed = pick.xyz * 2 - 1;
                float3 drift = float3(sin(t * 0.11 + pick.w * 40) * 0.10, 0, cos(t * 0.09 + pick.w * 57) * 0.10);
                float3 p = seed + drift;
                p.y = frac(pick.y + t * (0.004 + 0.010 * pick.w)) * 2 - 1;
                p = _RsMoteAt.xyz + p * _RsMoteBox.xyz;
                p.xz += sin(p.yy * 9 + pick.w * 30 + t * 0.3) * 0.012;
                float size = _RsMoteBox.w * (0.35 + 1.65 * pick.w * pick.w * pick.w);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 w = p + (right * (uv.x - 0.5) + up * (uv.y - 0.5)) * size;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                o.uv = uv * 2 - 1;
                float3 l = p - _RsKeyPos.xyz;
                float d2 = dot(l, l);
                float cone = smoothstep(_RsKeyDir.w, _RsKeyColor.w, dot(l / sqrt(d2), _RsKeyDir.xyz));
                float shade = RsKeyShadow(p, float3(0, 0, 0), float2(0, 0));
                float blink = 0.55 + 0.45 * sin(t * (0.6 + pick.x) + pick.y * 60);
                o.tone = _RsKeyColor.rgb * (cone * shade * blink / (d2 + 0.05)) * 0.16 + _RsSky.rgb * 0.02;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float d = dot(i.uv, i.uv);
                return float4(min(i.tone * RsSq(saturate(1 - d)), 8), 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
