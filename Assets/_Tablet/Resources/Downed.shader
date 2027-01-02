// Columna que late sobre un soldado caido: bandas que suben y se desvanecen hacia arriba.
Shader "Tablet/Downed"
{
    Properties { _Color ("Color", Color) = (1, 0.1, 0.1, 1) }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct v2f { float4 pos : SV_POSITION; float height : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.height = vertex.y;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float rise = frac(i.height * 0.45 - _Time.y * 0.9);
                float pulse = 0.65 + 0.35 * sin(_Time.y * 7.0);
                float fade = saturate(1.0 - i.height / 6.0);
                return fixed4(_Color.rgb, (0.12 + 0.35 * rise * rise) * fade * pulse);
            }
            ENDCG
        }
    }
    Fallback Off
}
