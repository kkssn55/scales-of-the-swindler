// 느와르 셰이더를 못 쓰는 장치의 대체 재질. 정점 색에 물건 색을 곱하고, 위에서 비스듬히 오는 따뜻한 빛 하나와 차가운 바탕빛만 준다.
Shader "RiggedScale/Basic"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Dim ("Dim", Float) = 1
        _Glow ("Glow", Float) = 1
        _Wash ("Wash (a: amount)", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            CGPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _Wash;
            half _Dim;
            half _Glow;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 mat : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed3 color : COLOR0;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                float3 n = UnityObjectToWorldNormal(v.normal);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 base = lerp(v.color.rgb, v.color.rgb * _Color.rgb, v.color.a);
                base = lerp(base, _Wash.rgb, _Wash.a);
                float key = saturate(dot(n, normalize(float3(0.02, 0.60, -0.02) - world)));
                float3 light = float3(1.25, 0.95, 0.62) * key + lerp(float3(0.10, 0.08, 0.09), float3(0.20, 0.20, 0.26), n.y * 0.5 + 0.5);
                o.color = base * light * _Dim + base * (v.mat.z * _Glow);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return fixed4(i.color * tex2D(_MainTex, i.uv).rgb, 1); }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
