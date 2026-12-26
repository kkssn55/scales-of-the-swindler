// 느와르 화면의 공용 식: 빛, 그림자, 되비침. 유니티의 조명 대신 여기 적은 빛만 쓴다.
//  - 등 하나 (그림자와 부드러운 반그늘), 점광원 여섯, 비 내리는 창과 네온 (넓은 면광원), 테이블이 되비추는 빛
//  - 패스가 하나라 키워드 변형이 없다: 빌드에서 셰이더 변형이 빠질 일이 없다
// 값은 NoirLook이 프레임마다 전역으로 넣는다. RS_PREVIEW는 유니티 밖 미리보기(tools/NoirPreview)가 켠다.
#ifndef RS_NOIR_INCLUDED
#define RS_NOIR_INCLUDED

#include "UnityCG.cginc"

#ifdef RS_PREVIEW
    #define RS_TEX(n) Texture2D n; SamplerState sampler##n;
    #define RS_SAMPLE(n, uv) n.Sample(sampler##n, uv)
    #define RS_SAMPLE_LOD(n, uv, l) n.SampleLevel(sampler##n, uv, l)
#else
    #define RS_TEX(n) sampler2D n;
    #define RS_SAMPLE(n, uv) tex2D(n, uv)
    #define RS_SAMPLE_LOD(n, uv, l) tex2Dlod(n, float4(uv, 0, l))
#endif

#define RS_PI 3.14159265

float4 _RsKeyPos;       // 등의 자리, w: 등의 반지름 (m)
float4 _RsKeyDir;       // 비추는 방향, w: 바깥 각의 cos
float4 _RsKeyColor;     // 1 m 앞의 밝기, w: 안쪽 각의 cos
float4x4 _RsKeyVP;      // 월드 → 그림자 지도 (0~1)
float4 _RsShadowInfo;   // x: 지도의 한 칸, y: 치우침 (m), z: 등에서 1 m 앞의 지도 폭 (m), w: 그림자 짙기
RS_TEX(_RsShadowMap)    // 등에서 잰 거리 (m)
float4 _RsPtPos[6];     // 점광원의 자리, w: 1 / 닿는 거리^2
float4 _RsPtCol[6];
float4 _RsWinPos;       // 창의 가운데, w: 창빛의 세기
float4 _RsWinHalf;      // xy: 창의 절반 크기, z: 네온의 높이 (창 안에서 −1~1), w: 네온의 가로 폭 (0~1)
float4 _RsSky;          // 창밖의 빛
float4 _RsNeon;         // 네온의 빛
float4 _RsAmbUp;
float4 _RsAmbDown;
float4 _RsTable;        // 테이블이 되비추는 색, w: 테이블 높이
float4 _RsHaze;         // 먼 곳에 끼는 색, w: 1 m마다 짙어지는 정도
float4 _RsFill;         // 카메라 쪽에서 금속에 비치는 옅은 빛 (사진가의 반사판), w: 금속의 산란
float4 _RsClock;        // x: 초
RS_TEX(_RsNoise)        // r: 구름, g: 고운 알갱이, b: 결(가로로 긴 흠집), a: 얼룩

float RsLuma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }
float RsSq(float x) { return x * x; }

// 정점 색과 텍스처는 sRGB로 적혀 있다. 재질 색(_Color)은 프로젝트가 리니어면 유니티가 이미 바꿔서 준다.
float3 RsToLinear(float3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
float3 RsTint(float3 c)
{
#ifdef UNITY_COLORSPACE_GAMMA
    return RsToLinear(c);
#else
    return c;
#endif
}

float2 RsHash2(float2 p)
{
    float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.xx + q.yz) * q.zy);
}

// 화면 점마다 다른 0~1 (반그늘과 빛줄기의 층을 흩는다)
float RsDither(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }

float2 RsDisk(int i, float2 rot)
{
    // 해바라기 배열 12점
    float r = sqrt((i + 0.5) / 12.0), a = i * 2.3999632;
    float2 d = float2(cos(a), sin(a)) * r;
    return float2(d.x * rot.x - d.y * rot.y, d.x * rot.y + d.y * rot.x);
}

/// 등에서 보이는 정도 (0 그늘, 1 밝음). 가리는 것이 멀수록 그늘 가장자리가 번진다.
float RsKeyShadow(float3 p, float3 n, float2 px)
{
    float3 l = _RsKeyPos.xyz - p;
    float slope = 1 - saturate(dot(n, normalize(l)));       // 빛을 스치는 면일수록 제 그늘에 걸리기 쉽다
    float3 q = p + n * _RsShadowInfo.y * (1 + slope * 1.5);
    float4 c = mul(_RsKeyVP, float4(q, 1));
    float2 uv = c.xy / max(c.w, 1e-3);
    if (c.w <= 0 || uv.x < 0.002 || uv.y < 0.002 || uv.x > 0.998 || uv.y > 0.998) return 1;
    float d = length(q - _RsKeyPos.xyz);
    float turn = RsDither(px) * 6.2831853;
    float2 rot = float2(cos(turn), sin(turn));
    float perM = 1.0 / (_RsShadowInfo.z * d);           // 이 거리에서 1 m가 지도의 얼마인가

    // 가리는 것까지의 평균 거리
    float sum = 0, hits = 0;
    float look = clamp(_RsKeyPos.w * 0.35 * perM, _RsShadowInfo.x * 2, 0.03);
    float near_ = 0.004 + look / perM * slope * 0.8;
    for (int i = 0; i < 12; i += 2)
    {
        float b = RS_SAMPLE_LOD(_RsShadowMap, uv + RsDisk(i, rot) * look, 0).r;
        if (b < d - near_) { sum += b; hits += 1; }
    }
    if (hits < 0.5) return 1;
    float blocker = sum / hits;
    float wide = clamp(_RsKeyPos.w * (d - blocker) / blocker * perM, _RsShadowInfo.x * 1.2, 0.05);
    float bias = 0.0022 + min(wide / perM * slope * 0.9, 0.012);
    float lit = 0;
    for (int k = 0; k < 12; k++)
        lit += RS_SAMPLE_LOD(_RsShadowMap, uv + RsDisk(k, rot) * wide, 0).r < d - bias ? 0 : 1;
    return lerp(1, lit / 12.0, _RsShadowInfo.w);
}

/// 방 안에서 r 쪽을 보면 보이는 빛: 어두운 방, 창과 네온, 등 아래 밝은 테이블. rough가 크면 뭉개진다.
float3 RsRoom(float3 p, float3 r, float rough)
{
    float up = saturate(r.y * 0.5 + 0.5);
    float3 c = lerp(_RsAmbDown.rgb, _RsAmbUp.rgb, smoothstep(0.15, 0.95, up));
    float soft = 0.05 + rough * 1.1;

    // 앞쪽의 반사판: 위쪽 절반이 밝고 아래로 갈수록 어둡다
    float card = smoothstep(-0.15 - rough * 0.4, 0.75, -r.z) * smoothstep(-0.55 - rough * 0.3, 0.65, r.y);
    c += _RsFill.rgb * card;

    // 창: z = 창의 평면에 닿는 자리를 창 안의 좌표로
    float ahead = r.z;
    if (ahead > 0.01)
    {
        float2 q = (p.xy + r.xy * ((_RsWinPos.z - p.z) / ahead) - _RsWinPos.xy) / _RsWinHalf.xy;
        float2 e = 1 - smoothstep(1 - soft * 0.5, 1 + soft, abs(q));
        float bar = 1 - 0.6 * (1 - smoothstep(0.02, 0.06 + soft * 0.5, abs(abs(q.x) - 0.36))) * saturate(1 - rough * 1.6);
        float neon = exp(-RsSq((q.y - _RsWinHalf.z) / (0.13 + soft * 0.55))) * (1 - smoothstep(_RsWinHalf.w, _RsWinHalf.w + 0.1 + soft, abs(q.x)));
        c += e.x * e.y * bar * saturate(ahead * 6) * (_RsSky.rgb * (0.75 + 0.25 * q.y) + _RsNeon.rgb * neon * (0.24 / (0.6 + soft)));
    }

    // 등: 갓 안쪽의 밝은 동그라미
    float3 l = _RsKeyPos.xyz - p;
    float d = length(l);
    float cosr = dot(r, l / d), size = _RsKeyPos.w * 1.5 / d;
    float glow = smoothstep(cos(size + soft * 0.55), cos(max(0, size - soft * 0.2)), cosr);
    c += _RsKeyColor.rgb * glow * 1.1 / (1 + rough * rough * 26);

    // 아래: 등이 비추는 테이블
    if (r.y < -0.02)
    {
        float2 h = p.xz + r.xz * ((_RsTable.w - p.y) / r.y);
        float2 center = _RsKeyPos.xz + _RsKeyDir.xz * ((_RsTable.w - _RsKeyPos.y) / _RsKeyDir.y);
        float pool = exp(-dot(h - center, h - center) * 3.2);
        c += _RsTable.rgb * pool * saturate(-r.y * 5);
    }
    return c;
}

struct RsSurface
{
    float3 albedo;
    float3 n;
    float metal;
    float rough;
    float open;         // 1 트인 곳, 0 틈
    float sheen;        // 벨벳의 솜털
    float3 glow;
};

float3 RsSpec(float3 f0, float rough, float3 n, float3 v, float3 l, float nl, float widen)
{
    float a = max(0.0025, rough * rough), wide = saturate(a + widen);
    float3 h = normalize(v + l);
    float nh = saturate(dot(n, h)), nv = saturate(dot(n, v)) + 1e-3, lh = saturate(dot(l, h));
    float a2 = wide * wide, t = nh * nh * (a2 - 1) + 1;
    float d = a * a / (RS_PI * t * t);                  // 등이 큰 만큼 넓어지고 그만큼 옅어진다
    float k = a * 0.5;
    float vis = 0.25 / ((nl * (1 - k) + k) * (nv * (1 - k) + k));
    return (f0 + (1 - f0) * pow(1 - lh, 5)) * (d * vis * RS_PI);
}

float3 RsLight(RsSurface s, float3 p, float3 v, float2 px)
{
    float3 f0 = lerp(float3(0.04, 0.04, 0.04), s.albedo, s.metal), diff = s.albedo * (1 - s.metal);
    float nv = saturate(dot(s.n, v));
    float3 o = s.glow;

    // 등
    float3 l = _RsKeyPos.xyz - p;
    float d2 = dot(l, l), d = sqrt(d2);
    l /= d;
    float cone = smoothstep(_RsKeyDir.w, _RsKeyColor.w, -dot(l, _RsKeyDir.xyz));
    float nl = saturate(dot(s.n, l));
    if (cone > 0.001)
    {
        float lit = RsKeyShadow(p, s.n, px);
        float3 e = _RsKeyColor.rgb * (cone * cone / (d2 + 0.03) * lit);
        o += e * ((diff + s.albedo * s.metal * _RsFill.w) * nl + RsSpec(f0, s.rough, s.n, v, l, nl, _RsKeyPos.w / d * 0.35) * nl * lerp(0.4, 1, s.open));
        // 솜털: 비스듬히 볼수록, 빛을 스칠수록 밝다
        o += e * s.albedo * s.sheen * pow(1 - nv, 2.5) * saturate(dot(s.n, l) * 0.6 + 0.4) * 1.6;
    }

    for (int i = 0; i < 6; i++)
    {
        float3 w = _RsPtPos[i].xyz - p;
        float w2 = dot(w, w);
        float fade = RsSq(saturate(1 - w2 * _RsPtPos[i].w)) / (w2 + 0.012);
        if (fade <= 0.0005) continue;
        w /= sqrt(w2 + 1e-6);
        float wn = saturate(dot(s.n, w));
        o += _RsPtCol[i].rgb * (fade * s.open) * (diff * (wn * 0.85 + 0.15 * saturate(dot(s.n, w) * 0.5 + 0.5)) + RsSpec(f0, s.rough, s.n, v, w, wn, 0.03) * wn);
        o += _RsPtCol[i].rgb * fade * s.albedo * s.sheen * pow(1 - nv, 3) * 0.6;
    }

    // 창빛: 넓은 면이라 뒤에서 감싸며 들어온다
    float3 t = _RsWinPos.xyz - p;
    float t2 = dot(t, t);
    t /= sqrt(t2);
    float wrap = saturate(dot(s.n, t) * 0.7 + 0.3);
    float3 win = (_RsSky.rgb + _RsNeon.rgb * 0.30) * (_RsWinPos.w / (0.6 + t2));
    o += win * s.open * (diff * wrap * wrap + s.albedo * s.sheen * pow(1 - nv, 2.5) * wrap * 1.2);

    // 방의 어둠과 되비침
    o += diff * lerp(_RsAmbDown.rgb, _RsAmbUp.rgb, s.n.y * 0.5 + 0.5) * s.open;
    float3 bounce = _RsTable.rgb * saturate(-s.n.y * 0.6 + 0.35) * exp(-dot(p.xz, p.xz) * 2.2) * 0.35;
    o += diff * bounce * s.open;
    float3 room = RsRoom(p, reflect(-v, s.n), s.rough);
    float4 c0 = s.rough * float4(-1, -0.0275, -0.572, 0.022) + float4(1, 0.0425, 1.04, -0.04);
    float a004 = min(c0.x * c0.x, exp2(-9.28 * nv)) * c0.x + c0.y;
    float2 ab = float2(-1.04, 1.04) * a004 + c0.zw;
    o += room * (f0 * ab.x + ab.y) * lerp(0.15, 1, s.open * s.open);
    return o;
}

/// 얼음과 유리: 뒤가 비틀려 비치고, 속에 등빛이 고이고, 겉은 방을 되비춘다.
float3 RsClear(RsSurface s, float3 p, float3 v, float2 px, float4 crack)
{
    float nv = saturate(dot(s.n, v));
    float3 bent = refract(-v, s.n, 0.76);
    float3 behind = RsRoom(p, normalize(bent + (crack.rgb - 0.5) * 0.22), 0.22 + s.rough * 0.5);
    float3 thick = lerp(s.albedo, float3(1, 1, 1), 0.25 + 0.55 * nv * nv);

    float3 l = _RsKeyPos.xyz - p;
    float d2 = dot(l, l);
    l /= sqrt(d2);
    float cone = smoothstep(_RsKeyDir.w, _RsKeyColor.w, -dot(l, _RsKeyDir.xyz));
    float lit = lerp(0.35, 1, RsKeyShadow(p, s.n, px));
    float3 key = _RsKeyColor.rgb * (cone * cone * lit / (d2 + 0.03));
    float through = 0.5 + 0.5 * dot(s.n, l);
    float vein = smoothstep(0.66, 0.92, crack.a * 0.6 + crack.r * 0.5);
    float3 c = behind * thick * 0.85 + key * s.albedo * (0.10 + 0.16 * through * through + 0.30 * vein + 0.10 * (1 - nv));

    for (int i = 1; i < 6; i++)
    {
        float3 w = _RsPtPos[i].xyz - p;
        float w2 = dot(w, w);
        c += _RsPtCol[i].rgb * s.albedo * (RsSq(saturate(1 - w2 * _RsPtPos[i].w)) / (w2 + 0.012)) * 0.35;
    }
    float f = 0.05 + 0.95 * pow(1 - nv, 5);
    c = lerp(c, RsRoom(p, reflect(-v, s.n), s.rough), f);
    float3 h = normalize(l + v);
    c += key * (pow(saturate(dot(s.n, h)), lerp(700, 40, s.rough)) * lerp(9, 1.2, s.rough)) * 0.5;
    return c + s.glow;
}

/// 먼 곳은 방의 연기에 잠긴다. 알파에는 카메라에서 잰 깊이(m)를 넣는다: 심도와 빛줄기가 이 값을 쓴다.
float4 RsOut(float3 c, float3 p)
{
    float depth = max(0.01, -mul(UNITY_MATRIX_V, float4(p, 1)).z);
    c = lerp(c, _RsHaze.rgb, 1 - exp(-_RsHaze.w * max(0, depth - 0.7)));
    return float4(min(c, 60), depth);
}

#endif
