Shader "LanParty/Glow"
{
    // Leuchtende bzw. weiche Flächen: Partikel, Lichtkegel, Schattenflecken, Ringe
    Properties { [HideInInspector] _Src ("Src", Float) = 1  [HideInInspector] _Dst ("Dst", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend [_Src] [_Dst]
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "LanPartyCommon.cginc"
            float _Dst;
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Fx)      // x = Stärke, y = Form (0 weich, 1 Scheibe, 2 Ring, 3 Fläche, 4 Verlauf, 5 Stern), z = Deckkraft, w = Formwert
            UNITY_INSTANCING_BUFFER_END(Props)
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : TEXCOORD1; float4 fx : TEXCOORD2; float3 world : TEXCOORD3; };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                o.fx = UNITY_ACCESS_INSTANCED_PROP(Props, _Fx);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv.xy;
                o.col = float4(ToLinear(v.color.rgb * tint.rgb), tint.a);
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float r = length(p);
                float a = 1;
                float aa = max(fwidth(r), 0.001);
                if (i.fx.y < 0.5) { a = saturate(1 - r); a = a * a * (3 - 2 * a); }
                else if (i.fx.y < 1.5) a = saturate((1 - r) / aa);
                else if (i.fx.y < 2.5) a = saturate((1 - r) / aa) * saturate((r - (1 - i.fx.w)) / aa);
                else if (i.fx.y < 3.5) a = 1;
                else if (i.fx.y < 4.5) a = saturate(i.uv.y) * saturate(i.uv.y);
                else { float an = atan2(p.y, p.x); float s = 0.62 + 0.38 * cos(an * 5); a = saturate((s - r) / aa); }
                a *= i.fx.z * i.col.a;
                float3 c = i.col.rgb * i.fx.x;
                if (_Dst > 0.5 && _Dst < 1.5) return float4(c * a, a);       // additiv
                return float4(ApplyFog(c, i.world), a);
            }
            ENDCG
        }
    }
}
