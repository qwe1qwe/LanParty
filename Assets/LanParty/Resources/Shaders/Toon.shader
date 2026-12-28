Shader "LanParty/Toon"
{
    Properties
    {
        _Gloss ("Glanz", Float) = 0.25
        _Alpha ("Deckkraft", Float) = 1
        _Icon ("Direkt nach sRGB ausgeben (Symbolbilder)", Float) = 0
        [HideInInspector] _Src ("Src", Float) = 1
        [HideInInspector] _Dst ("Dst", Float) = 0
        [HideInInspector] _ZW ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend [_Src] [_Dst]
            ZWrite [_ZW]
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "LanPartyCommon.cginc"

            float _Gloss, _Alpha, _Icon;
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Fx)      // x = Leuchten, y = Aufblitzen, z = Deckkraft, w frei
            UNITY_INSTANCING_BUFFER_END(Props)

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 albedo : TEXCOORD2;      // rgb linear, a = Deckkraft
                float3 glow : TEXCOORD3;
                SHADOW_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_SETUP_INSTANCE_ID(v);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                float4 fx = UNITY_ACCESS_INSTANCED_PROP(Props, _Fx);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                float3 base = v.color.rgb * lerp(float3(1, 1, 1), tint.rgb, v.color.a * tint.a);
                base = ToLinear(lerp(base, float3(1, 1, 1), fx.y));
                o.albedo = float4(base, fx.z * _Alpha);
                o.glow = base * (v.uv.z + fx.x);
                TRANSFER_SHADOW(o);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                if (_Icon > 0.5) return float4(ToGamma(min(ShadeIcon(i.albedo.rgb, n, float3(0, 0, -1)) + i.glow * 0.6, 1)), 1);
                float shadow = SHADOW_ATTENUATION(i);
                float3 col = Shade(i.albedo.rgb, n, view, shadow, _Gloss) + i.glow;
                col = ApplyFog(col, i.world);
                return float4(col, i.albedo.a);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
