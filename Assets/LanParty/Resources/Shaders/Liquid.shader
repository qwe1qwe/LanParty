Shader "LanParty/Liquid"
{
    // Milch, Badewasser, Teiche und Lava: flache Farbbänder mit wandernden Schaumlinien
    Properties
    {
        _ColA ("Tief", Color) = (0.1, 0.4, 0.8, 1)
        _ColB ("Hell", Color) = (0.3, 0.7, 1, 1)
        _ColC ("Schaum", Color) = (1, 1, 1, 1)
        _Params ("Maßstab, Tempo, Wellenhöhe, Leuchten", Vector) = (0.35, 0.6, 0.08, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "LanPartyCommon.cginc"
            float4 _ColA, _ColB, _ColC, _Params;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; SHADOW_COORDS(1) };

            float Wave(float2 p, float t) { return sin(p.x * 0.55 + t) * 0.5 + sin(p.y * 0.7 - t * 1.2) * 0.3 + sin((p.x + p.y) * 0.4 + t * 0.7) * 0.4; }
            float2 Hash(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453); }
            // Abstand zur nächsten Zellgrenze eines wandernden Voronoi-Musters
            float2 Cells(float2 p, float t)
            {
                float2 c = floor(p), f = frac(p); float d1 = 9, d2 = 9;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y); float2 o = Hash(c + g); o = 0.5 + 0.42 * sin(t + 6.2831 * o); float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return float2(d1, d2 - d1);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                float4 w = mul(unity_ObjectToWorld, v.vertex);
                w.y += Wave(w.xz, _Time.y * _Params.y * 2) * _Params.z;
                o.world = w.xyz;
                o.pos = mul(UNITY_MATRIX_VP, w);
                TRANSFER_SHADOW(o);
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Params.y;
                float2 p = i.world.xz * _Params.x;
                float2 warp = float2(sin(p.y * 1.7 + t), cos(p.x * 1.5 - t)) * 0.22;
                float2 c = Cells(p + warp, t * 1.3);
                float2 c2 = Cells(p * 0.43 - warp + 7.3, t * 0.8);
                float line1 = 1 - smoothstep(0.03, 0.075, c.y);
                float band = smoothstep(0.25, 0.7, c2.x);
                float3 col = lerp(ToLinear(_ColB.rgb), ToLinear(_ColA.rgb), band);
                col = lerp(col, ToLinear(_ColC.rgb), line1 * _ColC.a);
                float shadow = SHADOW_ATTENUATION(i);
                float3 lit = col * (lerp(_LP_GroundAmb.rgb, _LP_SkyAmb.rgb, 0.9) + _LP_Sun.rgb * (0.25 + 0.75 * shadow) * 0.8);
                col = lerp(lit, col * _Params.w, saturate(_Params.w));
                return float4(ApplyFog(col, i.world), 1);
            }
            ENDCG
        }
    }
}
