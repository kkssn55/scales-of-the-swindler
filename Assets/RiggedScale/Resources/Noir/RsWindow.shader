// 비 내리는 창 한 장: 흐릿한 도시의 불빛, 유리에 맺혀 흐르는 빗방울, 젖은 유리에 번진 네온.
// uv는 창 전체에서 0~1. 초점 밖이라 처음부터 흐리게 그린다.
Shader "RiggedScale/Window"
{
    Properties { _Dim ("Dim", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RsNoir.cginc"

            float _Dim;
            float4 _RsCity;     // rgb: 불 켜진 창의 색, a: 번개 (0~1)

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            v2f vert (float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.world = mul(unity_ObjectToWorld, vertex).xyz;
                o.uv = uv;
                return o;
            }

            float Pane(float2 p, float2 half_, float blur)
            {
                float2 d = smoothstep(half_ + blur, half_ - blur, abs(p));
                return d.x * d.y;
            }

            // 건물 한 줄: 어두운 몸체와 불 켜진 창
            float3 Block(float2 p, float seed, float wide, float2 grid, float blur, float roof, out float body)
            {
                float col = floor(p.x / wide);
                float2 h = RsHash2(float2(col, seed));
                float top = roof + h.x * 0.34;
                float x = p.x / wide - col;
                body = smoothstep(top + blur, top - blur, p.y);
                float2 g = float2(x * grid.x, p.y * grid.y + h.y * 7);
                float2 id = floor(g) + float2(col * 17, seed * 31);
                float2 r = RsHash2(id);
                float lit = step(0.60, r.x) * (0.35 + 0.65 * r.y);
                float2 q = frac(g) - 0.5;
                float pane = Pane(q, float2(0.26, 0.30), blur * grid.y * 0.8);
                pane *= 1 - 0.35 * smoothstep(0.05, 0.0, abs(q.x)) - 0.35 * smoothstep(0.05, 0.0, abs(q.y));
                float3 warm = lerp(_RsCity.rgb, _RsCity.rgb * float3(0.75, 1.0, 1.05), RsHash2(id + 5).x);
                return warm * (pane * lit * step(p.y, top - 0.02));
            }

            float3 City(float2 uv)
            {
                float2 p = float2(uv.x * 2.4, uv.y * 1.7);
                float3 sky = _RsSky.rgb * (0.55 + 0.75 * uv.y);
                float b0, b1;
                float3 far_ = Block(p + float2(1.3, 0), 3, 0.42, float2(4, 9), 0.014, 1.02, b0);
                float3 near_ = Block(p * 0.9 + float2(4.7, 0), 8, 0.70, float2(4, 5.6), 0.022, 0.62, b1);
                float3 c = lerp(sky, _RsSky.rgb * 0.42 + far_ * 0.8, b0 * 0.85);
                c = lerp(c, _RsSky.rgb * 0.20 + near_ * 1.5, b1 * 0.92);
                // 먼 가로등의 둥근 빛
                for (int i = 0; i < 5; i++)
                {
                    float2 h = RsHash2(float2(i, 77));
                    float2 at = float2(0.1 + h.x * 0.85, 0.16 + h.y * 0.45);
                    float d = length((uv - at) * float2(1.4, 1));
                    c += lerp(_RsCity.rgb, _RsNeon.rgb * 0.4, h.y) * smoothstep(0.034, 0.024, d) * (0.35 + 0.5 * h.x);
                }
                return c;
            }

            // 유리의 물방울이 뒤를 얼마나 비트는가. z: 방울의 짙기
            float3 Drops(float2 uv, float t)
            {
                // 천천히 흘러내리는 방울과 그 꼬리
                float2 g = float2(uv.x * 26, uv.y * 6);
                float col = floor(g.x);
                float2 h = RsHash2(float2(col, 3));
                g.y += h.x * 9 + t * (0.10 + 0.22 * h.y);
                float row = floor(g.y);
                float2 r = RsHash2(float2(col, row));
                float2 q = float2(frac(g.x) - 0.5, frac(g.y) - 0.5);
                q.x += (r.x - 0.5) * 0.5 + sin(g.y * 5 + h.y * 20) * 0.08;
                float slide = 0.36 - 0.30 * frac(t * 0.13 * (0.5 + h.x) + r.y);
                float2 d = float2(q.x * 0.55, (q.y + slide) * 1.7);
                float drop = smoothstep(0.17, 0.05, length(d)) * step(0.35, r.x);
                float tail = smoothstep(0.10, 0.0, abs(q.x)) * smoothstep(-slide, 0.45, q.y) * smoothstep(0.5, 0.3, q.y) * step(0.35, r.x);
                float3 o = float3(d * drop * 2.2 + float2(q.x * tail * 0.5, 0), drop + tail * 0.35);
                // 맺혀 있는 잔 방울
                float2 s = uv * float2(62, 40);
                float2 sr = RsHash2(floor(s)), sq = frac(s) - 0.5 + (sr - 0.5) * 0.5;
                float dot_ = smoothstep(0.24 * sr.x + 0.04, 0.0, length(sq)) * step(0.45, sr.y);
                o += float3(sq * dot_ * 1.2, dot_ * 0.6);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = _RsClock.x;
                float3 d = Drops(i.uv, t);
                float3 c = City(i.uv - d.xy * float2(0.05, 0.11));
                // 빗줄기
                float2 rain = float2(i.uv.x * 90 + i.uv.y * 7, i.uv.y * 3.2 + t * 3.1);
                float2 rh = RsHash2(floor(rain));
                c += _RsSky.rgb * smoothstep(0.35, 0.0, abs(frac(rain.x) - 0.5)) * step(0.82, rh.x) * smoothstep(0, 0.4, frac(rain.y)) * smoothstep(1, 0.5, frac(rain.y)) * 0.35;
                c *= 1 + d.z * 0.35;
                // 젖은 유리에 번진 네온
                float2 q = i.uv * 2 - 1;
                float band = exp(-RsSq((q.y - _RsWinHalf.z) / 0.30)) * smoothstep(_RsWinHalf.w + 0.45, _RsWinHalf.w - 0.15, abs(q.x));
                float below = exp(-max(0, _RsWinHalf.z - q.y) * 1.8) * smoothstep(_RsWinHalf.w + 0.3, 0, abs(q.x)) * 0.25;
                c += _RsNeon.rgb * (band * 0.30 + below * (0.35 + d.z)) * (0.8 + 0.5 * d.z);
                c += _RsCity.a * float3(0.75, 0.85, 1.0) * (0.35 + 0.65 * i.uv.y);
                return RsOut(c * _Dim, i.world);
            }
            ENDCG
        }
    }
    Fallback Off
}
