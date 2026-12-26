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
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color; fixed4 _EmissionColor;
            struct v2f { float4 pos : SV_POSITION; half2 uv : TEXCOORD0; fixed3 light : COLOR0; };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                half3 n = UnityObjectToWorldNormal(v.normal);
                o.light = 0.55 + 0.6 * saturate(dot(n, normalize(half3(0.4, 0.8, -0.45))));
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;
                c.rgb = c.rgb * i.light + _EmissionColor.rgb;
                return c;
            }
            ENDCG
        }
    }
}
