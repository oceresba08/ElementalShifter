Shader "Elemental Shifter/Nyx Mote Glow"
{
    Properties
    {
        _GlowBrightness("Glow Brightness", Range(0.1,12)) = 3.5
        _CoreSize("Core Size", Range(0.05,1)) = 0.24
        _HaloStrength("Halo Strength", Range(0.02,1)) = 0.32
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" "IgnoreProjector"="True" }
        Pass
        {
            Name "NyxMoteGlow"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _GlowBrightness;
                float _CoreSize;
                float _HaloStrength;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float r = length(input.uv * 2.0 - 1.0);
                float edge = 1.0 - smoothstep(0.68, 1.0, r);
                float core = 1.0 - smoothstep(0.0, max(0.05, _CoreSize), r);
                float halo = exp(-5.0 * r * r) * _HaloStrength;
                float glow = (core + halo) * edge * input.color.a * _GlowBrightness;
                // No lighting or fog sampling. Normal depth testing still occludes behind walls.
                return half4(input.color.rgb * glow, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
