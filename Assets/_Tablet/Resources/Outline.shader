// Borde oscuro (casco invertido): separa del piso a los soldados y a lo que se puede romper.
Shader "Tablet/Outline"
{
    Properties { _Color ("Color", Color) = (0.12, 0.08, 0.2, 1) _Width ("Width", Float) = 0.05 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" }
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Width;
            float4 vert(float4 vertex : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 world = mul(unity_ObjectToWorld, vertex).xyz + normalize(UnityObjectToWorldNormal(normal)) * _Width;
                return mul(UNITY_MATRIX_VP, float4(world, 1));
            }
            fixed4 frag() : SV_Target { return _Color; }
            ENDCG
        }
    }
}
