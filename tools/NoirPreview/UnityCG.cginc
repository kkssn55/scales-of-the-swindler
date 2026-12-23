// 미리보기에서 UnityCG.cginc를 대신한다: 셰이더가 쓰는 이름만 있다.
#define UNITY_COLORSPACE_GAMMA

float4x4 unity_ObjectToWorld;
float4x4 unity_WorldToObject;
float4x4 UNITY_MATRIX_VP;
float4x4 UNITY_MATRIX_V;
float4x4 UNITY_MATRIX_P;
float3 _WorldSpaceCameraPos;

float4 UnityObjectToClipPos(float4 v) { return mul(UNITY_MATRIX_VP, mul(unity_ObjectToWorld, v)); }
float3 UnityObjectToWorldNormal(float3 n) { return normalize(mul(n, (float3x3)unity_WorldToObject)); }
