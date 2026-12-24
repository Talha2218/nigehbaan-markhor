// Thermal-style view ("white hot" / iron palette).
// Used as a camera REPLACEMENT shader: every opaque object is drawn with the first pass,
// every transparent effect (fire, smoke, tracers) with the second.
// Each object's temperature comes from a per-renderer value "_Heat" (0 = cold ground, 1 = fire),
// set by ThermalView.cs with a MaterialPropertyBlock. Objects without _Heat count as cold ground.
Shader "NIGEHBAAN/Thermal"
{
    Properties
    {
        _Heat ("Heat", Range(0, 1)) = 0
        _MainTex ("Texture", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    float _Heat;

    // iron palette: black -> indigo -> magenta -> orange -> yellow -> white
    fixed3 Palette(float t)
    {
        t = saturate(t);
        fixed3 c0 = fixed3(0.02, 0.02, 0.05);
        fixed3 c1 = fixed3(0.18, 0.05, 0.42);
        fixed3 c2 = fixed3(0.72, 0.08, 0.45);
        fixed3 c3 = fixed3(0.98, 0.45, 0.05);
        fixed3 c4 = fixed3(1.00, 0.88, 0.25);
        fixed3 c5 = fixed3(1.00, 1.00, 0.95);
        if (t < 0.2) return lerp(c0, c1, t / 0.2);
        if (t < 0.45) return lerp(c1, c2, (t - 0.2) / 0.25);
        if (t < 0.65) return lerp(c2, c3, (t - 0.45) / 0.2);
        if (t < 0.85) return lerp(c3, c4, (t - 0.65) / 0.2);
        return lerp(c4, c5, (t - 0.85) / 0.15);
    }
    ENDCG

    // ---------------- solid objects (terrain, rocks, vehicles, people, robots)
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float facing = saturate(dot(n, view));          // 1 = surface faces the camera
                float t;
                if (_Heat > 0.01)
                {
                    // warm body: hottest where it faces the camera, cooler at the edges
                    t = _Heat * (0.72 + 0.28 * facing);
                }
                else
                {
                    // cold ground: sun-facing (upward) slopes a little warmer, high ground colder
                    t = 0.035 + 0.06 * saturate(n.y) - saturate((i.world.y - 2.0) / 120.0) * 0.03;
                }
                // far away objects fade into the cold background
                float dist = length(_WorldSpaceCameraPos - i.world);
                t = lerp(t, 0.015, saturate((dist - 120.0) / 300.0));
                return fixed4(Palette(t), 1);
            }
            ENDCG
        }
    }

    // ---------------- particles, tracers, trails (additive glow)
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float a = tex2D(_MainTex, i.uv).a * i.color.a;
                return fixed4(Palette(_Heat) * a * 0.8, 1);
            }
            ENDCG
        }
    }
}
