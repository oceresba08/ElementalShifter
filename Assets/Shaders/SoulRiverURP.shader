Shader "ElementalShifter/SoulRiverURP"
{
    Properties
    {
        [HDR] _DeepColor ("Deep Soul Color", Color) = (0.015,0.16,0.075,1)
        [HDR] _GlowColor ("Soul Glow", Color) = (0.15,1.4,0.48,1)
        _FlowSpeed ("Flow Speed", Range(0,3)) = 0.35
        _StreakScale ("Streak Scale", Range(1,40)) = 12
        _GlowStrength ("Glow Strength", Range(0,3)) = 0.85
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "SoulRiver"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _DeepColor;
            float4 _GlowColor;
            float _FlowSpeed;
            float _StreakScale;
            float _GlowStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float t = _Time.y * _FlowSpeed;
                float a = sin(uv.x * _StreakScale + sin(uv.y * 2.5 - t * 3.0) * 1.7 + t);
                float b = sin(uv.y * 5.0 - t * 4.0 + cos(uv.x * 15.0) * 1.8);
                float threads = pow(saturate(a * 0.5 + 0.5), 5.0) * (0.3 + 0.7 * saturate(b * 0.5 + 0.5));
                float banks = pow(saturate(abs(uv.x - 0.5) * 2.0), 8.0) * 0.22;
                float3 color = _DeepColor.rgb + _GlowColor.rgb * (threads + banks + 0.09) * _GlowStrength;
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
