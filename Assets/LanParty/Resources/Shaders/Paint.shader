Shader "LanParty/Paint"
{
    // Ein Shader für die gesamte Oberfläche und alle 2D-Spiele: Formen als Abstandsfelder, Schrift aus dem SDF-Atlas, Avatarbilder
    Properties { _MainTex ("Schrift", 2D) = "white" {}  _Sprites ("Avatare", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Sprites;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; float4 clip : TEXCOORD2; float4 at : TEXCOORD3; };
            struct v2f { float4 pos : SV_POSITION; float4 color : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; float4 clip : TEXCOORD3; float4 at : TEXCOORD4; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.a = v.a; o.b = v.b; o.clip = v.clip; o.at = v.at; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float4 col = i.color; float al = 1; float mode = i.b.w; float2 p = i.a.xy, h = i.a.zw;
                float font = tex2D(_MainTex, p).r;
                float4 spr = tex2D(_Sprites, p);
                if (mode < 0.5)          // Rechteck mit runden Ecken; b = Radius, Rahmenbreite, Weichheit
                {
                    float r = min(i.b.x, min(h.x, h.y));
                    float2 q = abs(p) - h + r;
                    float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - r;
                    float w = max(fwidth(d), 0.0001);
                    if (i.b.y > 0) d = abs(d + i.b.y * 0.5) - i.b.y * 0.5;
                    if (i.b.z > 0) { al = saturate(0.5 - d / (2 * i.b.z)); al = al * al * (3 - 2 * al); }
                    else al = saturate(0.5 - d / w);
                }
                else if (mode < 1.5)     // Schrift; b.x = Schwelle, b.y = zusätzliche Weichheit
                {
                    float w = max(fwidth(font) * 0.75, 0.002) + i.b.y;
                    al = smoothstep(i.b.x - w, i.b.x + w, font);
                }
                else if (mode < 2.5)     // Bogen; a.zw = Radius, Dicke; b.xy = Mitte, halbe Öffnung (Bogenmaß)
                {
                    float s = sin(i.b.x), c = cos(i.b.x); float2 q = float2(p.x * c + p.y * s, -p.x * s + p.y * c);
                    q.y = abs(q.y); float2 e = float2(cos(i.b.y), sin(i.b.y)); float d = (e.y * q.x > e.x * q.y || i.b.y > 3.14) ? abs(length(q) - h.x) : length(q - e * h.x);
                    d -= h.y * 0.5; al = saturate(0.5 - d / max(fwidth(d), 0.0001));
                }
                else if (mode < 3.5) { col.rgb = lerp(spr.rgb, spr.rgb * col.rgb, i.b.x) + i.b.y; al = spr.a; }      // Bild; b.x = Einfärben, b.y = Aufhellen
                // mode 4: einfache Farbe
                float2 c0 = i.at.xy - i.clip.xy, c1 = i.clip.zw - i.at.xy;
                al *= step(0, min(min(c0.x, c0.y), min(c1.x, c1.y)));
                col.a *= al;
                return col;
            }
            ENDCG
        }
    }
}
