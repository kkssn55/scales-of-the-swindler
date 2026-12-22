// 깎은 보석. 메시는 테의 반지름이 1인 돌(TreasureParts.Gem)이고, 물체의 크기로 줄인다.
// 눈에서 들어간 빛을 돌 안에서 세 번 튕겨 내보내고, 지난 길이만큼 붉게 물들인다.
Shader "RiggedScale/Gem"
{
    Properties
    {
        _Color ("Tint", Color) = (0.86, 0.05, 0.10, 1)
        _Dim ("Dim", Float) = 1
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
            float _Dim;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
                float3 localN : TEXCOORD3;
                float3 localEye : TEXCOORD4;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.local = v.vertex.xyz;
                o.localN = v.normal;
                o.localEye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos.xyz, 1)).xyz;
                return o;
            }

            // 돌의 면 열일곱 장 가운데 가장 먼저 닿는 면: 거리와 법선
            float4 Exit(float3 p, float3 d)
            {
                float best = d.y > 1e-4 ? (0.36 - p.y) / d.y : 99;
                float3 n = float3(0, 1, 0);
                for (int i = 0; i < 8; i++)
                {
                    float a = (i + 0.5) * 0.78539816;
                    float2 c = float2(cos(a), sin(a));
                    float3 up = float3(c.x * 0.576, 0.817, c.y * 0.576), low = float3(c.x * 0.6, -0.8, c.y * 0.6);
                    float du = dot(d, up), dl = dot(d, low);
                    float tu = du > 1e-4 ? (0.590 - dot(p, up)) / du : 99, tl = dl > 1e-4 ? (0.612 - dot(p, low)) / dl : 99;
                    if (tu < best) { best = tu; n = up; }
                    if (tl < best) { best = tl; n = low; }
                }
                return float4(n, max(best, 0));
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normal), v = normalize(_WorldSpaceCameraPos.xyz - i.world);
                float3 ln = normalize(i.localN), ld = normalize(i.local - i.localEye);
                float3 stone = RsTint(_Color.rgb);
                float3 sink = -log(max(stone, 0.004)) * 0.62;       // 지난 길이 1마다 흡수되는 정도

                float3 d = refract(ld, ln, 1 / 1.77), p = i.local * 0.985;
                float along = 0;
                float3 inside = float3(0, 0, 0);
                float left = 1;
                for (int k = 0; k < 3; k++)
                {
                    float4 e = Exit(p, d);
                    along += e.w;
                    p += d * e.w * 0.995;
                    float cosi = saturate(dot(d, e.xyz));
                    float3 outd = refract(d, -e.xyz, 1.77);
                    float pass = dot(outd, outd) > 0.01 ? 1 - pow(1 - cosi, 3) : 0;     // 전반사면 0
                    if (pass > 0)
                    {
                        float3 w = normalize(mul((float3x3)unity_ObjectToWorld, outd));
                        inside += RsRoom(i.world, w, 0.26) * exp(-sink * along) * (left * pass);
                        left *= 1 - pass;
                    }
                    d = reflect(d, e.xyz);
                }
                inside += RsRoom(i.world, normalize(mul((float3x3)unity_ObjectToWorld, d)), 0.30) * exp(-sink * along) * left;

                float lit = RsKeyShadow(i.world, n, i.pos.xy);
                float3 l = _RsKeyPos.xyz - i.world;
                float dist2 = dot(l, l);
                l /= sqrt(dist2);
                float cone = smoothstep(_RsKeyDir.w, _RsKeyColor.w, -dot(l, _RsKeyDir.xyz));
                float3 key = _RsKeyColor.rgb * (cone * cone * lit / (dist2 + 0.03));

                // 속에 고인 빛: 등이 비추는 만큼 붉게 배어 나온다
                float3 body = stone * (key * (0.012 + 0.055 * saturate(dot(n, l))) + _RsAmbUp.rgb * 0.35);
                float f = 0.075 + 0.925 * pow(1 - saturate(dot(n, v)), 5);
                float3 c = inside * (0.25 + 0.75 * lit) * 1.1 + body;
                c = lerp(c, RsRoom(i.world, reflect(-v, n), 0.04) * (0.4 + 0.6 * lit), f);
                // 등이 면에 맞아 번쩍인다
                float3 h = normalize(l + v);
                float glint = pow(saturate(dot(n, h)), 420) * 34 + pow(saturate(dot(n, h)), 60) * 0.7;
                c += key * glint * f * 4;
                return RsOut(c * _Dim, i.world);
            }
            ENDCG
        }
    }
    Fallback Off
}
