// Iluminacion comun: cielo y suelo, sol, borde de luz y cuatro luces puntuales. Todo lo fija LightRig.
#include "UnityCG.cginc"
fixed4 _SkyLight, _GroundLight, _SunColor, _RimColor, _NightColor;
float4 _SunDir;
float _Dark;            // 0 = de dia; 1 = solo se ve donde hay luz
float4 _LPos[5];        // xyz posicion, w radio
fixed4 _LCol[5];

sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color; fixed4 _EmissionColor;

struct v2f
{
    float4 pos : SV_POSITION; half2 uv : TEXCOORD0; fixed3 light : COLOR0; fixed3 rim : COLOR1; float3 world : TEXCOORD1;
};

v2f Shade(float4 vertex, float3 normal, float2 uv, fixed3 tint)
{
    v2f o;
    o.pos = UnityObjectToClipPos(vertex);
    o.uv = TRANSFORM_TEX(uv, _MainTex);
    o.world = mul(unity_ObjectToWorld, vertex).xyz;
    half3 n = normalize(UnityObjectToWorldNormal(normal));
    half3 view = normalize(_WorldSpaceCameraPos - o.world);
    half3 ambient = lerp(_GroundLight.rgb, _SkyLight.rgb, n.y * 0.5 + 0.5);
    half sun = saturate(dot(n, _SunDir.xyz));
    o.light = tint * (ambient + _SunColor.rgb * sun);
    half edge = 1.0 - saturate(dot(n, view));
    o.rim = _RimColor.rgb * (edge * edge * edge);
    return o;
}

fixed4 Paint(v2f i, fixed4 albedo)
{
    half3 lamps = 0;
    for (int k = 0; k < 5; k++)
    {
        float3 d = _LPos[k].xyz - i.world;
        half fall = saturate(1.0 - dot(d, d) / max(0.01, _LPos[k].w * _LPos[k].w));
        lamps += _LCol[k].rgb * fall;
    }
    lamps = min(lamps, 0.62);   // dos haces encima no queman el dibujo
    fixed4 c = albedo;
    c.rgb = c.rgb * (i.light + lamps) + i.rim + _EmissionColor.rgb;
    // De noche, fuera de la luz los colores y los bordes se funden con la niebla.
    half seen = saturate(dot(lamps, half3(0.45, 0.45, 0.45)));
    c.rgb = lerp(c.rgb, lerp(_NightColor.rgb + _EmissionColor.rgb, c.rgb, seen), _Dark);
    return c;
}
