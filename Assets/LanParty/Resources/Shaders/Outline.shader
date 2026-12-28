Shader "LanParty/Outline"
{
    Properties { _Width ("Breite", Float) = 0.0035  _Icon ("Direkt nach sRGB ausgeben", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+5" }
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "LanPartyCommon.cginc"
            float _Width, _Icon;
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Fx)
            UNITY_INSTANCING_BUFFER_END(Props)
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float4 col : TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                float4 fx = UNITY_ACCESS_INSTANCED_PROP(Props, _Fx);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wn = UnityObjectToWorldNormal(v.normal);
                float2 dir = mul((float3x3)UNITY_MATRIX_VP, wn).xy;
                dir /= max(length(dir), 1e-4);
                dir.x *= _ScreenParams.y / _ScreenParams.x;
                // Kontur bleibt auf dem Bildschirm etwa gleich breit, wird in der Ferne aber dünner
                o.pos.xy += dir * _Width * (1 + fx.x) * min(o.pos.w, 14.0);
                o.col = tint;
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                if (_Icon > 0.5) return float4(i.col.rgb, 1);
                return float4(ApplyFog(ToLinear(i.col.rgb), i.world), 1);
            }
            ENDCG
        }
    }
}
