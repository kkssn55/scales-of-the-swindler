// 되감기 화면 효과 (2단계 명세 4.1): 색수차와 채도 낮추기. 카메라의 FxPost가 되감는 0.6초 동안만 건다.
// 비네트, 스캔라인, 화이트 플래시는 IMGUI 쪽에서 그린다 (셰이더가 안 돌아가는 환경에서도 보이게).
Shader "Hidden/RiggedScale/Fx"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Chromatic ("Chromatic", Float) = 0
        _Saturation ("Saturation", Float) = 1
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Chromatic;       // 화면 중심에서 모서리로 갈수록 R과 B를 벌리는 양 (UV 단위, 중심에서 0.5 떨어진 곳 기준의 두 배)
            float _Saturation;      // 1이면 그대로, 0이면 흑백

            fixed4 frag (v2f_img i) : SV_Target
            {
                float2 d = (i.uv - 0.5) * _Chromatic;
                fixed4 c = tex2D(_MainTex, i.uv);
                c.r = tex2D(_MainTex, i.uv + d).r;
                c.b = tex2D(_MainTex, i.uv - d).b;
                float g = dot(c.rgb, float3(0.299, 0.587, 0.114));
                c.rgb = lerp(float3(g, g, g), c.rgb, _Saturation);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
