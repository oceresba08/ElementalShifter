Shader "ElementalShifter/DionysusFullscreenDistortion"
{
    Properties
    {
        _Intensity ("Toxicity Intensity", Range(0,1)) = 0
        _WaveStrength ("Wave Strength", Range(0,0.03)) = 0.012
        _WaveSpeed ("Wave Speed", Range(0,10)) = 2.5
        _WaveFrequency ("Wave Frequency", Range(1,80)) = 24
        _ColorSplit ("RGB Separation", Range(0,0.02)) = 0.004
        _BlurStrength ("Smear Blur", Range(0,0.01)) = 0.002
        _PurpleTint ("Purple Tint", Color) = (0.7,0.2,0.8,1)
        _TintAmount ("Tint Strength", Range(0,0.6)) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Name "Dionysus Fullscreen Pass"
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Intensity;
            float _WaveStrength;
            float _WaveSpeed;
            float _WaveFrequency;
            float _ColorSplit;
            float _BlurStrength;
            float4 _PurpleTint;
            float _TintAmount;

            half4 SampleScene(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float intensity = saturate(_Intensity);

                // Two moving waves give an unstable, liquid-like image.
                float t = _Time.y * _WaveSpeed;
                float2 centered = uv - float2(0.5, 0.5);
                float radial = saturate(length(centered) * 1.4);
                float2 ripple = float2(
                    sin(uv.y * _WaveFrequency + t + sin(uv.x * 9.0 - t * 0.7)),
                    cos(uv.x * (_WaveFrequency * 0.75) - t * 0.83)
                );
                float2 warpedUV = saturate(uv + ripple * (_WaveStrength * intensity * (0.45 + 0.55 * radial)));

                // Three independently sampled channels create chromatic fringing.
                float split = _ColorSplit * intensity;
                half3 color;
                color.r = SampleScene(warpedUV + float2(split, 0)).r;
                color.g = SampleScene(warpedUV).g;
                color.b = SampleScene(warpedUV - float2(split, 0)).b;

                // Four extra samples for a lightweight smear at high toxicity.
                float blur = _BlurStrength * intensity;
                half3 smear = (
                    SampleScene(warpedUV + float2(blur, 0)).rgb +
                    SampleScene(warpedUV - float2(blur, 0)).rgb +
                    SampleScene(warpedUV + float2(0, blur)).rgb +
                    SampleScene(warpedUV - float2(0, blur)).rgb
                ) * 0.25;
                color = lerp(color, smear, intensity * 0.6);

                float tint = intensity * _TintAmount;
                color = lerp(color, color * _PurpleTint.rgb, tint);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
