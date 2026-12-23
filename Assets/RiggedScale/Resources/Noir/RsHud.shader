// 화면의 글, 판, 단추 전부. HudPainter가 만든 메시 하나를 한 번에 그린다: 앞뒤 순서가 곧 사각형의 순서다.
//  POSITION: 픽셀 자리, COLOR: 칠하는 색 (위아래로 바뀐다), TEXCOORD2: 테두리의 색
//  종류(TEXCOORD1.w)에 따라 읽는 법이 다르다. 길이는 모두 픽셀이다.
//   0 상자   uv0: 가운데에서 본 자리와 반쪽 크기, uv1: 모서리의 반지름, 테두리의 굵기, 번지는 폭
//   1 고리   uv0: 가운데에서 본 자리, 바깥 반지름, 굵기, uv1: 시작과 도는 양 (바퀴)
//   2 번짐   uv0: 가운데에서 본 자리 (가장자리가 1)
//   3, 4, 5 글자 (Sans, Black, Serif)   uv0: 글꼴 그림의 자리
//   6 그림   uv0: 소품 그림의 자리
Shader "RiggedScale/Hud"
{
    Properties
    {
        _FontSans ("Sans", 2D) = "black" {}
        _FontBlack ("Black", 2D) = "black" {}
        _FontSerif ("Serif", 2D) = "black" {}
        _Icons ("Icons (premultiplied)", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Overlay" "Queue" = "Overlay" }

        Pass
        {
            Blend One OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off
            ColorMask RGB

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            // 갈래 안에서 읽으므로 밉 단계를 직접 준다. 유니티 밖 미리보기(RS_PREVIEW)의 번역기는 tex2Dlod를 몰라 새 문법으로 적는다
            #ifdef RS_PREVIEW
                #define HUD_MAP(n) Texture2D n; SamplerState sampler##n
                #define HUD_GLYPH(n, uv) n.SampleLevel(sampler##n, uv, 0).a
                #define HUD_PICTURE(n, uv, dx, dy) n.SampleGrad(sampler##n, uv, dx, dy)
            #else
                #define HUD_MAP(n) sampler2D n
                #define HUD_GLYPH(n, uv) tex2Dlod(n, float4(uv, 0, 0)).a
                #define HUD_PICTURE(n, uv, dx, dy) tex2Dgrad(n, uv, dx, dy)
            #endif

            HUD_MAP(_FontSans);
            HUD_MAP(_FontBlack);
            HUD_MAP(_FontSerif);
            HUD_MAP(_Icons);

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 rim : TEXCOORD2;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 rim : TEXCOORD2;
            };

            // 화면의 색은 sRGB로 적혀 있다. 리니어 프로젝트에서는 유니티가 정점 색을 바꿔 주지 않으므로 여기서 바꾼다 (그대로 두면 어두운 판이 회색으로 뜬다)
            float4 Tone (float4 c)
            {
            #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = GammaToLinearSpace(c.rgb);
            #endif
                return c;
            }

            v2f vert (appdata v)
            {
                v2f o;
                // 정점은 이미 화면의 픽셀이다. 카메라의 자리는 읽지 않는다: OnGUI 밖에서 부른 Graphics.DrawMeshNow에는 마지막 카메라의 것이 남아 있어
                // UnityObjectToClipPos를 쓰면 글과 단추가 비스듬히 누워 잘려 나간다
                o.pos = mul(UNITY_MATRIX_P, float4(v.vertex.xyz, 1));
                o.color = Tone(v.color);
                o.uv0 = v.uv0;
                o.uv1 = v.uv1;
                o.rim = Tone(v.rim);
                return o;
            }

            float4 Ink (float4 c, float cover)
            {
                float a = c.a * cover;
                return float4(c.rgb * a, a);
            }

            float4 Box (float2 p, float2 size, float radius, float border, float soft, float4 fill, float4 rim)
            {
                float2 q = abs(p) - size + radius;
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
                if (soft > 0.01) return Ink(fill, 1 - smoothstep(-soft, soft, d));
                float inside = saturate(0.5 - d);
                float4 c = Ink(fill, inside);
                float4 r = Ink(rim, border > 0 ? inside * saturate(d + border + 0.5) : 0);
                return r + c * (1 - r.a);
            }

            float4 Ring (float2 p, float radius, float thick, float from, float sweep, float4 fill)
            {
                float r = length(p);
                float cover = saturate(0.5 - (abs(r - radius + thick * 0.5) - thick * 0.5));
                if (sweep < 0.9999)
                {
                    float at = frac(atan2(p.x, -p.y) / 6.2831853 - from + 2);
                    // 끝이 칼로 자른 듯하게: 두 끝까지의 거리 가운데 짧은 쪽을 픽셀로 잰다. 토막의 바깥이면 음수다
                    float left = at <= sweep ? min(at, sweep - at) : -min(at - sweep, 1 - at);
                    cover *= saturate(left * 6.2831853 * r + 0.5);
                }
                return Ink(fill, cover);
            }

            float4 frag (v2f i) : SV_Target
            {
                float kind = i.uv1.w;
                // 기울기는 그림에만 쓴다. 다른 종류의 uv0은 픽셀 길이라 그대로 두면 그림을 터무니없이 넓게 읽는다 (갈래를 다 셈하는 장치에서는 그 값을 치른다)
                float drawn = kind > 5.5 ? 1 : 0;
                float2 across = ddx(i.uv0.xy) * drawn, down = ddy(i.uv0.xy) * drawn;
                if (kind < 0.5) return Box(i.uv0.xy, i.uv0.zw, i.uv1.x, i.uv1.y, i.uv1.z, i.color, i.rim);
                if (kind < 1.5) return Ring(i.uv0.xy, i.uv0.z, i.uv0.w, i.uv1.x, i.uv1.y, i.color);
                if (kind < 2.5)
                {
                    float t = saturate(1 - length(i.uv0.xy));
                    return float4(i.color.rgb * (i.color.a * t * t), 0);
                }
                if (kind < 3.5) return Ink(i.color, HUD_GLYPH(_FontSans, i.uv0.xy));
                if (kind < 4.5) return Ink(i.color, HUD_GLYPH(_FontBlack, i.uv0.xy));
                if (kind < 5.5) return Ink(i.color, HUD_GLYPH(_FontSerif, i.uv0.xy));
                float4 c = HUD_PICTURE(_Icons, i.uv0.xy, across, down);
                return float4(c.rgb * i.color.rgb, c.a) * i.color.a;
            }
            ENDCG
        }
    }
}
