// glTF PBR data in the same light, exposure, HDR and depth as the scale.
Shader "RiggedScale/Patina"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Relief ("Tangent normal", 2D) = "bump" {}
        _Finish ("G Roughness B Metallic", 2D) = "white" {}
        _Detail ("Has maps", Float) = 0
        _Glow ("Glow", Float) = 1
        _Kind ("Kind", Float) = 4
    }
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

            float _Glow, _Detail;
            RS_TEX(_MainTex)
            RS_TEX(_Relief)
            RS_TEX(_Finish)

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float4 mat : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 n : TEXCOORD1;
                float4 t : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float emission : TEXCOORD4;
            };

            v2f vert(appdata a)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(a.vertex);
                o.world = mul(unity_ObjectToWorld, a.vertex).xyz;
                o.n = UnityObjectToWorldNormal(a.normal);
                o.t.xyz = mul((float3x3)unity_ObjectToWorld, a.tangent.xyz);
                o.t.w = a.tangent.w * unity_WorldTransformParams.w;
                o.uv = a.uv;
                o.emission = a.mat.z;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                RsSurface s;
                float3 v = normalize(_WorldSpaceCameraPos.xyz - i.world);
                float3 n = normalize(i.n);
                float3 t = i.t.xyz - n * dot(n, i.t.xyz);
                t *= rsqrt(max(0.000001, dot(t,t)));
                float3 b = cross(n,t) * i.t.w;
                float3 fine = RS_SAMPLE(_Relief, i.uv).xyz * 2 - 1;
                float3 detail = t * fine.x + b * fine.y + n * max(0.1, fine.z);
                s.n = normalize(lerp(n, detail, _Detail));
                float2 finishGB = RS_SAMPLE(_Finish, i.uv).gb;
                s.metal = finishGB.y * _Detail;
                s.rough = lerp(0.9, max(0.12, finishGB.x), _Detail);
                // Reduce glints from tiny links and filigree near the horizon.
                float3 dx = ddx(s.n), dy = ddy(s.n);
                s.rough = sqrt(saturate(s.rough * s.rough + min(0.22, 0.45 * (dot(dx,dx) + dot(dy,dy)))));
                s.albedo = RsTint(RS_SAMPLE(_MainTex, i.uv).rgb);
                s.sheen = 0;
                s.open = 1;
                s.glow = s.albedo * i.emission * _Glow;
                return RsOut(RsLight(s, i.world, v, i.pos.xy), i.world);
            }
            ENDCG
        }
    }
    Fallback Off
}
