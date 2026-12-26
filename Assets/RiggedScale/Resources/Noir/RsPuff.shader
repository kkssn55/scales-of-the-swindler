// 흩어지는 것 전부: 먼지, 연기, 불꽃, 불티, 금가루. 메시는 사각형 여러 장이고 나이(_Age)만 넘기면 제자리를 스스로 찾는다.
//  POSITION: 태어나는 자리, NORMAL: 날아가는 쪽, uv: 모서리, uv1: 제비뽑기 네 개
//  _Shape: 처음 크기(m), 끝 크기(m), 수명(초), 되풀이(1이면 끝없이 피어오른다)
//  _Move: 퍼지는 거리(m), 떠오르는 거리(m), 떨어지는 빠르기(m/s²), 빛을 받는 정도(0이면 제 빛)
Shader "RiggedScale/Puff"
{
    Properties
    {
        _Color ("Color (a: density)", Color) = (0.6, 0.55, 0.5, 0.3)
        _Shape ("Shape", Vector) = (0.02, 0.06, 1, 0)
        _Move ("Move", Vector) = (0.1, 0.05, 0, 1)
        _Age ("Age", Float) = 0
        _Power ("Power", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" }

        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            ColorMask RGB

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RsNoir.cginc"

            float4 _Color;
            float4 _Shape;
            float4 _Move;
            float _Age;
            float _Power;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 pick : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 light : TEXCOORD1;
                float4 look : TEXCOORD2;        // x: 짙기, y: 나이 (0~1), zw: 잡음의 자리
            };

            v2f vert (appdata v)
            {
                v2f o;
                float life = _Shape.z * (0.65 + 0.7 * v.pick.x);
                float age = _Shape.w > 0.5 ? frac(_RsClock.x / life + v.pick.w) * life : _Age;
                float k = saturate(age / life);
                float gone = _Shape.w > 0.5 ? 1 : step(age, life) * step(0, age);

                float3 p = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 dir = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                p += dir * (_Move.x * (0.4 + v.pick.y) * (1 - exp(-3.5 * k)));
                p.y += _Move.y * k * (0.5 + v.pick.z) - 0.5 * _Move.z * age * age;
                p.xz += float2(sin(age * 2.1 + v.pick.x * 40), cos(age * 1.7 + v.pick.y * 40)) * _Move.y * 0.10 * k;

                float size = lerp(_Shape.x, _Shape.y, sqrt(k)) * (0.6 + 0.8 * v.pick.y) * gone;
                float turn = v.pick.z * 6.28 + k * (v.pick.x - 0.5) * 2.5;
                float2 q = v.uv - 0.5, r = float2(q.x * cos(turn) - q.y * sin(turn), q.x * sin(turn) + q.y * cos(turn));
                float3 w = p + (UNITY_MATRIX_V[0].xyz * r.x + UNITY_MATRIX_V[1].xyz * r.y) * size;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                o.uv = v.uv * 2 - 1;

                float3 l = p - _RsKeyPos.xyz;
                float d2 = dot(l, l);
                float cone = smoothstep(_RsKeyDir.w, _RsKeyColor.w, dot(l / sqrt(d2), _RsKeyDir.xyz));
                float lit = RsKeyShadow(p, float3(0, 0, 0), float2(0, 0));
                float3 e = _RsKeyColor.rgb * (cone * lit / (d2 + 0.06)) * 0.30 + _RsSky.rgb * 0.8 + _RsNeon.rgb * 0.05 + _RsAmbUp.rgb;
                for (int i = 1; i < 6; i++)
                {
                    float3 t = _RsPtPos[i].xyz - p;
                    float t2 = dot(t, t);
                    e += _RsPtCol[i].rgb * (RsSq(saturate(1 - t2 * _RsPtPos[i].w)) / (t2 + 0.02)) * 0.4;
                }
                o.light = lerp(float3(1, 1, 1), e, saturate(_Move.w));
                o.look = float4(smoothstep(0, 0.10, k) * (1 - k) * (1 - k), k, v.pick.xy * 7);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float d = dot(i.uv, i.uv);
                float n = RS_SAMPLE(_RsNoise, i.uv * 0.16 + i.look.zw - float2(0, _RsClock.x * 0.05)).r;
                float soft = saturate(1 - d);
                float a = soft * soft * lerp(1, smoothstep(0.30, 0.75, n + soft * 0.35), saturate(_Move.w * 0.8 + 0.1)) * i.look.x * _Color.a;
                float3 c = RsTint(_Color.rgb) * i.light * _Power;
                // 제 빛으로 타는 것은 속이 희고, 덮지 않고 더해진다
                float own = 1 - saturate(_Move.w);
                c = lerp(c, c * (0.6 + 1.6 * soft * soft) + own * soft * soft * soft * 0.30 * _Power * float3(1, 0.62, 0.16), own);
                return float4(min(c * a, 30), a * saturate(_Move.w));
            }
            ENDCG
        }
    }
    Fallback Off
}
