// 반투명 예측 빔 (1단계 명세 3.5): θ*(3.0) 자세로 겹쳐 그리는 빔. 빛을 받지 않는 한 색에 알파를 섞는다.
// 실제 빔과 같은 자리에 겹칠 때 깜빡이지 않게 깊이를 조금 당기고(Offset), 깊이 버퍼에는 쓰지 않는다.
Shader "Hidden/RiggedScale/Ghost"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 0.35)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 윗면이 조금 밝게: 한 색으로만 칠하면 상자의 모서리가 안 보인다
                float shade = 0.75 + 0.25 * abs(normalize(i.normal).y);
                return fixed4(_Color.rgb * shade, _Color.a);
            }
            ENDCG
        }
    }
}
