Shader "ElementalShifter/UnderwaterVolumeURP"
{
    Properties
    {
        _WaterColor ("Water Color", Color) = (0.035,0.32,0.58,1)
        _Strength ("Effect Strength", Range(0,1)) = 1
        _SurfaceAlpha ("Shell Opacity", Range(0,1)) = .3
        _MinTint ("Near Tint", Range(0,1)) = .24
        _MaxFog ("Far Fog", Range(0,1)) = .78
        _Density ("Fog Density", Float) = .095
        _UseDepth ("Use Scene Depth", Float) = 1
        _ScreenMode ("Screen Mode", Float) = 0
        _WaterCameraWS ("Target Camera", Vector) = (0,0,0,0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "UnderwaterTint"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull [_Cull]
            ZTest [_ZTest]
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _WaterColor;
                float4 _WaterCameraWS;
                float _Strength, _SurfaceAlpha, _MinTint, _MaxFog, _Density, _UseDepth, _ScreenMode;
                float _Cull, _ZTest;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                if (_ScreenMode > .5) o.positionCS = float4(input.positionOS.xy, .5, 1);
                else o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }
            half4 frag(Varyings input) : SV_Target
            {
                // Suppress the effect in other cameras (e.g. scene view or previews).
                clip(.05 - distance(_WorldSpaceCameraPos, _WaterCameraWS.xyz));
                float a = _SurfaceAlpha;
                if (_ScreenMode > .5)
                {
                    a = _MinTint;
                    if (_UseDepth > .5)
                    {
                        float rawDepth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                        float eye = LinearEyeDepth(rawDepth, _ZBufferParams);
                        if (unity_OrthoParams.w > .5)
                        {
                            #if UNITY_REVERSED_Z
                                rawDepth = 1.0 - rawDepth;
                            #endif
                            eye = lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
                        }
                        float fog = 1.0 - exp(-max(0.0, eye) * max(0.0, _Density));
                        a = lerp(_MinTint, _MaxFog, saturate(fog));
                    }
                }
                return half4(_WaterColor.rgb, saturate(a * _Strength));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
