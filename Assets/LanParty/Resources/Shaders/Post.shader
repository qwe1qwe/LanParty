Shader "Hidden/LanParty/Post"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "LanPartyCommon.cginc"
    sampler2D _MainTex, _Bloom;
    float4 _MainTex_TexelSize;
    float4 _PostA;      // x = Schwelle, y = Bloom-Stärke, z = Vignette, w = Belichtung
    float4 _PostB;      // x = Sättigung, y = Kontrast, z = Farbversatz, w = Abdunklung (Pause)
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
    float3 Box(float2 uv, float s) { float4 o = _MainTex_TexelSize.xyxy * float4(-s, -s, s, s); return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25; }
    float4 fragBright(v2f i) : SV_Target { float3 c = min(Box(i.uv, 1), 12); float b = max(c.r, max(c.g, c.b)); return float4(c * max(0, b - _PostA.x) / max(b, 1e-4), 1); }
    float4 fragDown(v2f i) : SV_Target { return float4(Box(i.uv, 1), 1); }
    float4 fragUp(v2f i) : SV_Target { return float4(Box(i.uv, 0.5), 1); }
    // Filmische Kurve, die kräftige Farben behält
    float3 Tone(float3 c) { float3 x = c * _PostA.w; return saturate((x * (2.2 * x + 0.10)) / (x * (2.05 * x + 0.62) + 0.13)); }
    float4 fragFinal(v2f i) : SV_Target
    {
        float2 d = i.uv - 0.5;
        float3 c;
        c.r = tex2D(_MainTex, i.uv - d * _PostB.z).r; c.g = tex2D(_MainTex, i.uv).g; c.b = tex2D(_MainTex, i.uv + d * _PostB.z).b;
        // Mit Kantenglättung liefert Direct3D das Kamerabild unter Umständen kopfstehend; der Glanz steht dann richtig herum und muss angepasst werden.
        float2 ub = i.uv;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) ub.y = 1 - ub.y;
        #endif
        c += tex2D(_Bloom, ub).rgb * _PostA.y;
        c = Tone(c);
        float g = dot(c, float3(0.2126, 0.7152, 0.0722));
        c = max(0, lerp(float3(g, g, g), c, _PostB.x));
        c = ToGamma(c);
        c = saturate((c - 0.5) * _PostB.y + 0.5);
        float v = 1 - dot(d, d) * _PostA.z;
        c *= v * (1 - _PostB.w);
        return float4(c, 1);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBright
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDown
            ENDCG }
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUp
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragFinal
            ENDCG }
    }
}
