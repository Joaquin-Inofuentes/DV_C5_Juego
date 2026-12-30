// Color de la tira pastel (o del vertice) con la iluminacion comun. Pensado para GPU GLES2.
Shader "Tablet/VertexColor"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _EmissionColor ("Emission", Color) = (0,0,0,0)
        _Walk ("Walk", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "TabletLight.cginc"
            float _Walk;
            v2f vert (appdata_full v)
            {
                float4 p = v.vertex;
                if (_Walk > 0)
                {
                    // Patas: abajo de la cintura, cada lado al reves del otro. Brazos: los costados, contra las patas.
                    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                    float phase = _Time.y * 8.0 + (origin.x + origin.z) * 0.7;
                    float side = step(0.0, p.x) * 2.0 - 1.0;
                    float leg = saturate((1.0 - p.y) / 0.75);
                    float arm = saturate((abs(p.x) - 0.42) * 4.0) * step(1.0, p.y) * saturate((2.5 - p.y) * 0.8);
                    float swing = sin(phase) * side;
                    p.z += swing * leg * 0.55 - swing * arm * 0.35;
                    p.y += max(0.0, cos(phase) * side) * leg * 0.3;
                }
                return Shade(p, v.normal, v.texcoord.xy, v.color.rgb);
            }
            fixed4 frag (v2f i) : SV_Target { return Paint(i, tex2D(_MainTex, i.uv) * _Color); }
            ENDCG
        }
    }
}
