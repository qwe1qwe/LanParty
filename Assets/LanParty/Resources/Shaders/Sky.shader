Shader "LanParty/Sky"
{
    Properties
    {
        _Top ("Oben", Color) = (0.2, 0.5, 1, 1)
        _Mid ("Horizont", Color) = (0.8, 0.9, 1, 1)
        _Low ("Unten", Color) = (0.4, 0.5, 0.6, 1)
        _SkyFx ("Strahlen, Sterne, Wolken, Drehung", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" }
        Pass
        {
            Cull Off
            ZWrite Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "LanPartyCommon.cginc"
            float4 _Top, _Mid, _Low, _SkyFx;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y); }
            v2f vert(appdata v) { v2f o; o.dir = v.vertex.xyz; o.pos = UnityObjectToClipPos(v.vertex); return o; }
            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 col = d.y > 0 ? lerp(ToLinear(_Mid.rgb), ToLinear(_Top.rgb), pow(saturate(d.y), 0.55)) : lerp(ToLinear(_Mid.rgb), ToLinear(_Low.rgb), pow(saturate(-d.y), 0.45));
                float an = atan2(d.x, d.z);
                if (_SkyFx.x > 0) { float s = step(0.5, frac(an / 6.2831853 * 14 + _SkyFx.w)); col *= 1 + _SkyFx.x * (s - 0.5) * saturate(1.2 - abs(d.y)); }
                if (_SkyFx.z > 0 && d.y > 0.02) { float2 q = d.xz / (d.y + 0.25) * 1.6 + _SkyFx.w * 3; float n = Noise(q) * 0.55 + Noise(q * 2.1 + 3.7) * 0.3 + Noise(q * 4.3) * 0.15; col = lerp(col, float3(1, 1, 1) * 1.05, smoothstep(0.52, 0.62, n) * _SkyFx.z * saturate(d.y * 5)); }
                if (_SkyFx.y > 0) { float2 g = float2(an * 26, d.y * 48); float2 c = floor(g); float h = Hash(c); float2 o = float2(Hash(c + 3.1), Hash(c + 7.7)) * 0.6 + 0.2; float s = saturate(1 - length(frac(g) - o) * (9 + h * 10)); col += step(0.72, h) * s * _SkyFx.y * (0.6 + 0.4 * sin(_Time.y * (1 + h * 3) + h * 40)) * 1.6; }
                return float4(col, 1);
            }
            ENDCG
        }
    }
}
