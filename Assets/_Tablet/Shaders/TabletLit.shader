// Texturas de la ciudad llevadas a la paleta pastel, con la iluminacion comun.
Shader "Tablet/VertexLit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _EmissionColor ("Emission", Color) = (0,0,0,0)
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
            sampler2D _PastelLut;
            float _PastelOn;
            v2f vert (appdata_base v) { return Shade(v.vertex, v.normal, v.texcoord.xy, fixed3(1, 1, 1)); }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;
                // Tabla de 16x16x16 en una tira de 256x16; el azul elige el cuadro.
                half blue = floor(c.b * 15.0 + 0.5);
                half2 at = half2((blue * 16.0 + c.r * 15.0 + 0.5) / 256.0, (c.g * 15.0 + 0.5) / 16.0);
                c.rgb = lerp(c.rgb, tex2D(_PastelLut, at).rgb, _PastelOn);
                // El piso de la ciudad queda liso y oscuro (sin baldosas ni rayas), como en los demas mapas.
                if (_PastelOn > 0.5 && i.world.y < 0.3) c.rgb = fixed3(0.25, 0.28, 0.4);
                return Paint(i, c);
            }
            ENDCG
        }
    }
}
