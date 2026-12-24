// Night-vision post effect (image intensifier look).
// Applied to a camera's finished image with Graphics.Blit (see NightVisionCam.cs):
//   1. brightness of each pixel (luminance)            -> one value
//   2. amplified by _Gain, then soft-clipped            -> dark night becomes visible
//   3. random grain that changes every frame + faint scan lines
//   4. round tube vignette (dark edges)
//   5. coloured phosphor green
Shader "NIGEHBAAN/NightVision"
{
    Properties
    {
        _MainTex ("Image", 2D) = "white" {}
        _Gain ("Gain", Float) = 7
        _Grain ("Grain", Float) = 0.12
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Gain;
            float _Grain;

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            fixed4 frag (v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float lum = dot(c, float3(0.299, 0.587, 0.114));
                lum = 1.0 - exp(-lum * _Gain);                       // amplify + soft clip (no harsh white)
                float2 px = i.uv * _ScreenParams.xy;
                lum += (Hash(floor(px * 0.7) + frac(_Time.y * 13.7) * 91.0) - 0.5) * _Grain;
                lum *= 0.93 + 0.07 * sin(px.y * 1.6);                 // scan lines
                float2 d = (i.uv - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                float vig = smoothstep(0.95, 0.45, length(d));       // tube edge
                lum = saturate(lum) * vig;
                float3 phosphor = float3(0.32, 1.0, 0.42);
                return fixed4(phosphor * lum + float3(0.0, 0.03, 0.01) * vig, 1);
            }
            ENDCG
        }
    }
}
