// Luz falsa calculada por vertice: unico costo por pixel = una textura por un color. Pensado para GPU GLES2.
Shader "Tablet/VertexLitAlpha"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _EmissionColor ("Emission", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "TabletLight.cginc"
            v2f vert (appdata_base v) { return Shade(v.vertex, v.normal, v.texcoord.xy, fixed3(1, 1, 1)); }
            fixed4 frag (v2f i) : SV_Target { return Paint(i, tex2D(_MainTex, i.uv) * _Color); }
            ENDCG
        }
    }
}
