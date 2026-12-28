// Gemeinsame Beleuchtung aller 3D-Shader. Gerechnet wird linear in HDR; die Umrechnung nach sRGB passiert erst in Post.shader.
#ifndef LANPARTY_COMMON
#define LANPARTY_COMMON

float4 _LP_SkyAmb;      // Umgebungslicht von oben (linear)
float4 _LP_GroundAmb;   // Umgebungslicht von unten (linear)
float4 _LP_Sun;         // rgb = Sonnenfarbe * Stärke (linear)
float4 _LP_Fog;         // rgb = Nebelfarbe (linear), a = Dichte
float4 _LP_FogParams;   // x = Beginn, y = Höhenabfall, z = Nullhöhe, w = maximale Deckung
float4 _LP_Rim;         // rgb = Randlicht (linear), a = Breite

float3 ToLinear(float3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
float3 ToGamma(float3 c) { c = max(c, 0); return max(1.055 * pow(c, 0.416666667) - 0.055, 0); }

float3 ApplyFog(float3 col, float3 world)
{
    float d = max(0, distance(world, _WorldSpaceCameraPos) - _LP_FogParams.x);
    float f = 1 - exp(-d * _LP_Fog.a);
    f *= saturate(exp(-(world.y - _LP_FogParams.z) * _LP_FogParams.y));
    return lerp(col, _LP_Fog.rgb, min(f, _LP_FogParams.w));
}

// Weiche Zweiton-Schattierung mit Randlicht und kleinem Glanzpunkt: Spielzeug-Look
float3 ShadeWith(float3 albedo, float3 n, float3 v, float shadow, float gloss, float3 l, float3 sun, float3 sky, float3 ground, float4 rimc)
{
    float nl = dot(n, l);
    float lit = smoothstep(-0.08, 0.42, nl) * shadow;
    float3 amb = lerp(ground, sky, n.y * 0.5 + 0.5);
    float3 col = albedo * (amb + sun * lit);
    float rim = pow(1 - saturate(dot(n, v)), rimc.a) * saturate(n.y * 0.6 + 0.55);
    col += rimc.rgb * rim * (0.35 + 0.65 * albedo);
    float3 h = normalize(l + v);
    col += sun * smoothstep(0.90, 0.99, dot(n, h)) * gloss * shadow;
    return col;
}
float3 Shade(float3 albedo, float3 n, float3 v, float shadow, float gloss)
{
    return ShadeWith(albedo, n, v, shadow, gloss, normalize(_WorldSpaceLightPos0.xyz), _LP_Sun.rgb, _LP_SkyAmb.rgb, _LP_GroundAmb.rgb, _LP_Rim);
}
// Feste Studiobeleuchtung für Avatarbilder, unabhängig von der aktuellen Szene
float3 ShadeIcon(float3 albedo, float3 n, float3 v)
{
    return ShadeWith(albedo, n, v, 1, 0.2, normalize(float3(-0.35, 0.75, -0.65)), float3(0.78, 0.74, 0.70), float3(0.42, 0.44, 0.52), float3(0.26, 0.22, 0.30), float4(0.20, 0.24, 0.32, 3.0));
}
#endif
