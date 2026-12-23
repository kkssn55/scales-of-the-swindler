// 렌즈와 필름: 빛줄기, 초점, 빛 번짐, 노출과 색, 비네팅, 알갱이. 장면의 알파에는 깊이(m)가 들어 있다 (RsNoir의 RsOut).
//  패스 0 흐림 정도와 반 크기 장면 / 1 초점 흐림 / 2 빛줄기 / 3 밝은 곳만 / 4 줄이기 / 5 키우기 / 6 마무리
Shader "Hidden/RiggedScale/Post"
{
    Properties { _MainTex ("Scene", 2D) = "black" {} }

    CGINCLUDE
    #pragma target 3.0
    #include "RsNoir.cginc"

    RS_TEX(_MainTex)
    float4 _MainTex_TexelSize;
    RS_TEX(_RsBokeh)
    RS_TEX(_RsBeams)
    RS_TEX(_RsBloom)
    float4 _RsCamPos;       // w: 화면 세로 절반의 tan
    float4 _RsCamRight;     // w: 가로 세로 비
    float4 _RsCamUp;
    float4 _RsCamFwd;
    float4 _RsLens;         // x: 초점 거리 (m), y: 초점이 맞는 깊이의 절반 (m), z: 멀 때 흐림의 끝 (화면 세로의 비율), w: 1 m 벗어날 때의 흐림
    float4 _RsBeam;         // x: 빛줄기의 세기, y: 연기의 얼룩, z: 걸음 수
    float4 _RsBloomInfo;    // x: 문턱, y: 무릎, z: 세기, w: 퍼짐
    float4 _RsGrade;        // x: 노출, y: 채도, z: 대비, w: 알갱이
    float4 _RsLift;         // rgb: 그늘의 색, w: 비네팅
    float4 _RsGain;         // rgb: 밝은 곳의 색, w: 가장자리 색 갈라짐
    float4 _RsFx;           // x: 되감기의 색 갈라짐, y: 되감기의 채도, z: 섬광, w: 붉게 조이는 정도
    float4 _RsFlash;        // 섬광의 색

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert (float4 vertex : POSITION, float2 uv : TEXCOORD0)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(vertex);
        o.uv = uv;
        return o;
    }

    // 깊이가 depth인 점이 흐려지는 반지름 (화면 세로의 비율). 앞쪽은 음수
    float Coc(float depth)
    {
        float off = depth - _RsLens.x;
        float k = max(0, abs(off) - _RsLens.y) / max(depth, 0.05) * _RsLens.w;
        return (off < 0 ? -1 : 1) * min(k, _RsLens.z);
    }

    float4 fragCoc (v2f i) : SV_Target
    {
        float2 e = _MainTex_TexelSize.xy * 0.5;
        float4 a = RS_SAMPLE(_MainTex, i.uv + float2(-e.x, -e.y)), b = RS_SAMPLE(_MainTex, i.uv + float2(e.x, -e.y));
        float4 c = RS_SAMPLE(_MainTex, i.uv + float2(-e.x, e.y)), d = RS_SAMPLE(_MainTex, i.uv + float2(e.x, e.y));
        // 번쩍이는 점 하나가 반 크기에서 깜빡이지 않게 밝을수록 덜 센다
        float4 w = 1 / (1 + float4(RsLuma(a.rgb), RsLuma(b.rgb), RsLuma(c.rgb), RsLuma(d.rgb)));
        float3 col = (a.rgb * w.x + b.rgb * w.y + c.rgb * w.z + d.rgb * w.w) / dot(w, float4(1, 1, 1, 1));
        float near_ = min(min(a.a, b.a), min(c.a, d.a)), far_ = max(max(a.a, b.a), max(c.a, d.a));
        float cn = Coc(near_), cf = Coc(far_);
        return float4(col, -cn > cf ? cn : cf);
    }

    float4 fragBokeh (v2f i) : SV_Target
    {
        float4 center = RS_SAMPLE_LOD(_MainTex, i.uv, 0);
        float aspect = _MainTex_TexelSize.x / _MainTex_TexelSize.y;
        float turn = RsDither(i.pos.xy) * 0.7;
        float4 back = float4(center.rgb, 1) * 0.6, front = float4(0, 0, 0, 0);
        for (int k = 0; k < 36; k++)
        {
            float r = sqrt((k + 0.5) / 36.0), a = k * 2.3999632 + turn;
            float2 o = float2(cos(a), sin(a)) * r * _RsLens.z;
            float4 s = RS_SAMPLE_LOD(_MainTex, i.uv + o * float2(aspect, 1), 0);
            float dist = r * _RsLens.z, soft = _RsLens.z * 0.16;
            // 뒤: 제 흐림이 여기까지 닿고, 가운데 점보다 앞의 또렷한 것이 번지지 않는다
            float reach = saturate((max(0, min(s.a, max(center.a, 0) * 1.6 + soft)) - dist) / soft + 1);
            reach *= saturate(s.a / soft + 0.05);
            back += float4(s.rgb, 1) * reach;
            float nearReach = saturate((-s.a - dist) / soft + 1) * step(s.a, -soft * 0.25);
            front += float4(s.rgb, 1) * nearReach;
        }
        float3 c = back.rgb / max(back.a, 1e-3);
        float cover = saturate(front.a / 36.0 * 2.2);
        c = lerp(c, front.rgb / max(front.a, 1e-3), cover);
        // 알파: 원래 장면 위에 이 그림을 얼마나 덮는가
        return float4(c, saturate(max(smoothstep(0.0008, 0.0035, center.a), cover)));
    }

    // 등에서 나온 빛이 연기에 걸려 보이는 빛줄기
    float4 fragBeams (v2f i) : SV_Target
    {
        float depth = RS_SAMPLE_LOD(_MainTex, i.uv, 0).a;
        if (depth < 0.02) depth = 6;
        float2 q = i.uv * 2 - 1;
        float3 ray = _RsCamFwd.xyz + _RsCamRight.xyz * (q.x * _RsCamPos.w * _RsCamRight.w) + _RsCamUp.xyz * (q.y * _RsCamPos.w);
        float len = length(ray);
        ray /= len;
        float reach = depth * len;

        // 등의 원뿔과 만나는 구간만 걷는다
        float3 o = _RsCamPos.xyz - _RsKeyPos.xyz;
        float c2 = _RsKeyDir.w * _RsKeyDir.w, dv = dot(ray, _RsKeyDir.xyz), ov = dot(o, _RsKeyDir.xyz);
        float a = dv * dv - c2, b = 2 * (dv * ov - dot(ray, o) * c2), c = ov * ov - dot(o, o) * c2;
        float disc = b * b - 4 * a * c;
        float t0 = 0.05, t1 = min(reach, 4);
        if (disc < 0 && a < 0) return float4(0, 0, 0, 0);
        if (a < 0)
        {
            float s = sqrt(disc);
            float r0 = (-b + s) / (2 * a), r1 = (-b - s) / (2 * a);
            t0 = max(t0, min(r0, r1));
            t1 = min(t1, max(r0, r1));
        }
        if (t1 <= t0) return float4(0, 0, 0, 0);

        float steps = _RsBeam.z, dt = (t1 - t0) / steps, t = t0 + dt * RsDither(i.pos.xy);
        float sum = 0;
        for (int k = 0; k < 24; k++)
        {
            if (k >= steps) break;
            float3 p = _RsCamPos.xyz + ray * t;
            float3 l = p - _RsKeyPos.xyz;
            float d2 = dot(l, l), d = sqrt(d2);
            float cone = smoothstep(_RsKeyDir.w, _RsKeyColor.w, dot(l / d, _RsKeyDir.xyz));
            if (cone > 0.001)
            {
                float4 s = mul(_RsKeyVP, float4(p, 1));
                float2 uv = s.xy / max(s.w, 1e-3);
                float lit = RS_SAMPLE_LOD(_RsShadowMap, uv, 0).r < d - 0.004 ? 0 : 1;
                float n = RS_SAMPLE_LOD(_RsNoise, p.xy * 0.55 + float2(_RsClock.x * 0.012, -_RsClock.x * 0.018) + p.z * 0.31, 0).r;
                float n2 = RS_SAMPLE_LOD(_RsNoise, p.zy * 1.30 + float2(-_RsClock.x * 0.021, _RsClock.x * 0.009), 0).a;
                float smoke = lerp(1, smoothstep(0.18, 0.80, n * 0.65 + n2 * 0.35) * 1.8, _RsBeam.y);
                sum += cone * lit * smoke / (d2 + 0.10);
            }
            t += dt;
        }
        return float4(_RsKeyColor.rgb * (sum * dt * _RsBeam.x), 1);
    }

    float4 fragBright (v2f i) : SV_Target
    {
        float3 c = RS_SAMPLE(_MainTex, i.uv).rgb;
        float m = max(c.r, max(c.g, c.b));
        float soft = clamp(m - _RsBloomInfo.x + _RsBloomInfo.y, 0, 2 * _RsBloomInfo.y);
        soft = soft * soft / (4 * _RsBloomInfo.y + 1e-4);
        return float4(min(c * (max(soft, m - _RsBloomInfo.x) / max(m, 1e-4)), 24), 1);
    }

    float4 fragDown (v2f i) : SV_Target
    {
        float2 e = _MainTex_TexelSize.xy;
        float3 c = RS_SAMPLE(_MainTex, i.uv).rgb * 4;
        c += RS_SAMPLE(_MainTex, i.uv + e * float2(-1, -1)).rgb + RS_SAMPLE(_MainTex, i.uv + e * float2(1, -1)).rgb;
        c += RS_SAMPLE(_MainTex, i.uv + e * float2(-1, 1)).rgb + RS_SAMPLE(_MainTex, i.uv + e * float2(1, 1)).rgb;
        return float4(c / 8, 1);
    }

    float4 fragUp (v2f i) : SV_Target
    {
        // _MainTex는 더 작은 단계, _RsBloom은 이 크기의 단계
        float2 e = _MainTex_TexelSize.xy * 0.5;
        float3 c = RS_SAMPLE(_MainTex, i.uv + e * float2(-2, 0)).rgb + RS_SAMPLE(_MainTex, i.uv + e * float2(2, 0)).rgb;
        c += RS_SAMPLE(_MainTex, i.uv + e * float2(0, -2)).rgb + RS_SAMPLE(_MainTex, i.uv + e * float2(0, 2)).rgb;
        c += (RS_SAMPLE(_MainTex, i.uv + e * float2(-1, -1)).rgb + RS_SAMPLE(_MainTex, i.uv + e * float2(1, -1)).rgb) * 2;
        c += (RS_SAMPLE(_MainTex, i.uv + e * float2(-1, 1)).rgb + RS_SAMPLE(_MainTex, i.uv + e * float2(1, 1)).rgb) * 2;
        return float4(lerp(RS_SAMPLE(_RsBloom, i.uv).rgb, c / 12, _RsBloomInfo.w), 1);
    }

    float3 Film(float3 x)
    {
        // 어깨가 부드러운 필름 곡선
        x = max(0, x);
        return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
    }

    float3 Scene(float2 uv)
    {
        float4 s = RS_SAMPLE_LOD(_MainTex, uv, 0), b = RS_SAMPLE_LOD(_RsBokeh, uv, 0);
        return lerp(s.rgb, b.rgb, b.a);
    }

    float4 fragFinal (v2f i) : SV_Target
    {
        float2 q = i.uv - 0.5;
        float aspect = _MainTex_TexelSize.y / _MainTex_TexelSize.x;
        float2 split = q * dot(q, q) * _RsGain.w + float2(_RsFx.x, 0);
        float3 c;
        c.r = Scene(i.uv + split).r;
        c.g = Scene(i.uv).g;
        c.b = Scene(i.uv - split).b;
        c += RS_SAMPLE(_RsBeams, i.uv).rgb;
        c = lerp(c, RS_SAMPLE(_RsBloom, i.uv).rgb * _RsBloomInfo.z, 0) + RS_SAMPLE(_RsBloom, i.uv).rgb * _RsBloomInfo.z;

        c *= _RsGrade.x * (1 + _RsFx.z * 3.2 * _RsFlash.rgb);
        // 비네팅은 노출 앞에서 건다: 어두워진 가장자리도 필름 곡선을 탄다
        float2 vq = q * float2(lerp(1, aspect, 0.35), 1);
        float edge = dot(vq, vq);
        c *= lerp(1, smoothstep(0.92, 0.06, edge), _RsLift.w);
        c *= lerp(float3(1, 1, 1), float3(1.0, 0.42, 0.30), _RsFx.w * smoothstep(0.02, 0.42, edge));
        c = Film(c);

        float l = RsLuma(c);
        c = lerp(float3(l, l, l), c, _RsGrade.y * _RsFx.y);
        c = saturate(c);
        c = lerp(c, c * c * (3 - 2 * c), _RsGrade.z);
        c = c * _RsGain.rgb + _RsLift.rgb * RsSq(1 - saturate(l * 1.6));

        // 섬광은 저울 둘레에서 터진다: 어두운 구석까지 덮으면 화면이 잿빛으로 뜬다
        c = lerp(c, _RsFlash.rgb, _RsFx.z * 0.24 * smoothstep(0.42, 0.02, edge));
        // 알갱이: 중간 밝기에서 가장 잘 보인다
        float2 g = i.pos.xy + float2(frac(_RsClock.x * 7.13) * 311, frac(_RsClock.x * 5.77) * 173);
        float n = frac(52.9829189 * frac(dot(floor(g), float2(0.06711056, 0.00583715)))) + frac(sin(dot(floor(g * 0.5), float2(12.9898, 78.233))) * 43758.5453) - 1;
        c = max(0, c);
    #ifdef UNITY_COLORSPACE_GAMMA
        c = max(1.055 * pow(c, 0.41666667) - 0.055, 0);
        c += n * _RsGrade.w;
    #else
        c += n * _RsGrade.w * (c * 1.6 + 0.01);
    #endif
        return float4(c, 1);
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragCoc
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBokeh
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBeams
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBright
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDown
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUp
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragFinal
            ENDCG }
    }
    Fallback Off
}
