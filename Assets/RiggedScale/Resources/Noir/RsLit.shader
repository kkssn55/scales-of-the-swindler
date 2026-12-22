// 불투명한 것 전부: 놋쇠, 금, 납, 털, 벨벳, 나무, 금화. 재질의 차이는 정점이 들고 있어서 재질 하나로 다 그린다.
//  정점 색 rgb: 제 색, a: 물건 색(_Color)을 곱하는 정도 / uv1: 금속성, 거칠기, 발광, 트임
Shader "RiggedScale/Lit"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Kind ("Kind (0 painted, 1 velvet, 2 wood, 3 coin, 4 textured)", Float) = 0
        _Dim ("Dim", Float) = 1
        _Glow ("Glow", Float) = 1
        _Heat ("Added Light", Color) = (0, 0, 0, 0)
        _Wash ("Wash (a: amount)", Color) = (0, 0, 0, 0)
        _MainTex ("Texture (kind 4)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RsCast" = "1" }

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RsNoir.cginc"

            float4 _Color;
            float4 _Heat;
            float4 _Wash;           // 얼거나 타서 덮인 색, a: 덮은 정도
            float _Kind;
            float _Dim;
            float _Glow;
            RS_TEX(_MainTex)
            RS_TEX(_RsRelief)       // 금화의 새김. rg: 기울기, b: 높이, a: 트임

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 mat : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;       // 실제 크기의 물체 좌표 (m)
                float3 localN : TEXCOORD3;
                float4 color : TEXCOORD4;
                float4 mat : TEXCOORD5;
                float2 uv : TEXCOORD6;
            };

            // 물체의 축이 월드에서 향하는 쪽 (길이는 크기)
            float3 Axis(float3 a) { return mul((float3x3)unity_ObjectToWorld, a); }

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                float3 size = float3(length(Axis(float3(1, 0, 0))), length(Axis(float3(0, 1, 0))), length(Axis(float3(0, 0, 1))));
                o.local = v.vertex.xyz * size;
                o.localN = v.normal / size;
                o.color = v.color;
                o.mat = v.mat;
                o.uv = v.uv;
                return o;
            }

            // 가장 넓게 보이는 면으로 잡음을 덮는다
            float4 Grain(float3 p, float3 n, float scale)
            {
                float3 a = abs(n);
                float2 uv = a.y >= a.x && a.y >= a.z ? p.xz : (a.x >= a.z ? p.zy : p.xy);
                return RS_SAMPLE(_RsNoise, uv * scale);
            }

            float4 frag (v2f i) : SV_Target
            {
                RsSurface s;
                float3 v = normalize(_WorldSpaceCameraPos.xyz - i.world);
                s.n = normalize(i.normal);
                s.albedo = RsToLinear(saturate(i.color.rgb)) * lerp(float3(1, 1, 1), RsTint(_Color.rgb), i.color.a);
                s.metal = saturate(i.mat.x);
                s.rough = i.mat.y;
                s.open = i.mat.w;
                s.sheen = saturate(i.mat.y * 10 - 9) * 0.45;
                float glow = i.mat.z, clear_ = saturate(-i.mat.x);

                if (_Kind > 0.5 && _Kind < 1.5)
                {
                    // 벨벳: 결을 쓸어 놓은 자국이 넓게 지고, 솜털이 빛을 스치며 빛난다
                    float4 wide = RS_SAMPLE(_RsNoise, i.world.xz * 1.3 + i.world.y * 0.7);
                    float4 fine = RS_SAMPLE(_RsNoise, i.world.xz * 14.0);
                    float nap = wide.r * 0.65 + wide.a * 0.35;
                    s.n = normalize(s.n + float3(wide.a - 0.5, 0, wide.r - 0.5) * 0.35 + float3(fine.g - 0.5, 0, fine.r - 0.5) * 0.30);
                    s.albedo *= lerp(0.45, 1.35, smoothstep(0.30, 0.72, nap)) * lerp(0.75, 1.2, fine.g);
                    s.albedo += smoothstep(0.93, 1.02, fine.g * 0.6 + fine.r * 0.5) * float3(0.05, 0.035, 0.03);     // 먼지
                    s.sheen = 0.55;
                    s.rough = 0.92;
                }
                else if (_Kind > 1.5 && _Kind < 2.5)
                {
                    // 나무: 길게 늘인 잡음이 결이 되고, 닳은 칠이 군데군데 번들거린다
                    float2 g = float2(i.uv.x * 0.55, i.uv.y * 5.5);
                    float4 a = RS_SAMPLE(_RsNoise, g + float2(0.13, 0.37)), b = RS_SAMPLE(_RsNoise, g * float2(1.7, 6.1));
                    float ring = 0.5 + 0.5 * sin((i.uv.y * 95.0 + a.r * 9.0));
                    float dark = lerp(0.42, 1.15, ring * 0.45 + a.r * 0.55) * lerp(0.72, 1.1, b.b);
                    s.albedo *= dark;
                    s.rough = lerp(0.30, 0.62, a.a) + (1 - b.b) * 0.12;
                    s.n = normalize(s.n + float3(0, 0, (b.b - 0.5) * 0.10));
                }
                else if (_Kind > 2.5 && _Kind < 3.5)
                {
                    float4 grime = Grain(i.local, i.localN, 21.0);
                    if (i.uv.x >= 0)
                    {
                        float4 r = RS_SAMPLE(_RsRelief, i.uv);
                        float2 g = (r.rg * 2 - 1) * 1.15;
                        float side = i.localN.y > 0 ? 1 : -1;
                        float3 tx = normalize(Axis(float3(1, 0, 0))) * side, tz = normalize(Axis(float3(0, 0, 1)));
                        s.n = normalize(s.n - tx * g.x - tz * g.y);
                        s.open *= r.a;
                        s.albedo *= lerp(0.42, 1.08, r.a);
                    }
                    s.rough = saturate(s.rough + (grime.r - 0.5) * 0.22 + (grime.b - 0.5) * 0.10);
                }
                else if (_Kind > 3.5)
                {
                    float3 t = RS_SAMPLE(_MainTex, i.uv).rgb;
                    s.albedo = RsTint(t) * RsTint(_Color.rgb);
                    s.rough = 0.72;
                    s.metal = 0;
                }
                else
                {
                    // 칠한 것과 금속: 손때와 흠집, 틈의 녹
                    float4 grime = Grain(i.local, i.localN, 9.0), fine = Grain(i.local, i.localN, 31.0);
                    float worn = lerp(1, smoothstep(0.25, 0.75, grime.r), 0.35 + 0.4 * (1 - s.open));
                    s.rough = saturate(s.rough + (grime.a - 0.5) * 0.17 * s.metal + (fine.b - 0.5) * 0.10 + (1 - s.open) * 0.18);
                    s.albedo *= lerp(0.62, 1.06, worn * (0.35 + 0.65 * s.open));
                    s.n = normalize(s.n + (float3(fine.r, fine.g, fine.a) - 0.5) * (0.05 + 0.05 * s.rough));
                }

                float3 wash = RsTint(_Wash.rgb);
                s.albedo = lerp(s.albedo, wash, _Wash.a);
                s.metal *= 1 - _Wash.a;
                clear_ *= 1 - _Wash.a;
                s.glow = s.albedo * glow * _Glow * (1 - _Wash.a) + _Heat.rgb;
                s.rough = clamp(s.rough, 0.06, 1);
                // 멀어서 한 점에 여러 면이 모이면 그만큼 뭉갠다 (사슬과 잎이 반짝이며 깨지지 않게)
                float3 dx = ddx(s.n), dy = ddy(s.n);
                s.rough = sqrt(saturate(s.rough * s.rough + min(0.22, 0.45 * (dot(dx, dx) + dot(dy, dy)))));
                float3 c = RsLight(s, i.world, v, i.pos.xy);
                if (clear_ > 0.001) c = lerp(c, RsClear(s, i.world, v, i.pos.xy, Grain(i.local, i.localN, 17.0)), clear_);
                return RsOut(c * _Dim, i.world);
            }
            ENDCG
        }
    }
    Fallback Off
}
