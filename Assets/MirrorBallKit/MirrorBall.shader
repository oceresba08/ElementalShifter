Shader "Elemental Shifter/Mirror Ball"
{
    Properties
    {
        [HideInInspector] _MirrorSceneCube ("Captured Scene", Cube) = "black" {}
        [HideInInspector] _MirrorSceneHDR ("Capture HDR Decode", Vector) = (1,1,0,0)
        [HideInInspector] _MirrorCaptureReady ("Capture Ready", Float) = 0
        _BaseColor ("Mirror Tint", Color) = (0.84,0.92,1,1)
        _Smoothness ("Mirror Smoothness", Range(0,1)) = 0.96
        _ReflectionStrength ("Reflection Strength", Range(0,2)) = 1.15
        _VisibilityFloor ("Minimum Body Brightness", Range(0,0.5)) = 0.07
        [HDR] _RimColor ("Rim Color", Color) = (0.38,0.72,1,1)
        _RimStrength ("Rim Strength", Range(0,3)) = 0.65
        _RimPower ("Rim Thinness", Range(1,10)) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURECUBE(_MirrorSceneCube);
        SAMPLER(sampler_MirrorSceneCube);
        CBUFFER_START(UnityPerMaterial)
            float4 _MirrorSceneHDR;
            float _MirrorCaptureReady;
            float4 _BaseColor;
            float4 _RimColor;
            float _Smoothness;
            float _ReflectionStrength;
            float _VisibilityFloor;
            float _RimStrength;
            float _RimPower;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "MirrorForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 r = reflect(-v, n);
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 sceneReflection = GlossyEnvironmentReflection(r, i.positionWS,
                    1.0h - saturate(_Smoothness), 1.0h, uv);
                // Prefer the ball's own captured cube over URP probe selection.
                if (_MirrorCaptureReady > 0.5)
                {
                    half mip = (1.0h - saturate(_Smoothness)) * 5.0h;
                    half4 captured = SAMPLE_TEXTURECUBE_LOD(_MirrorSceneCube,
                        sampler_MirrorSceneCube, r, mip);
                    sceneReflection = DecodeHDREnvironment(captured, _MirrorSceneHDR);
                }
                half3 reflected = sceneReflection * _BaseColor.rgb * _ReflectionStrength;
                // A restrained body floor preserves the silhouette without washing out reflections.
                half3 color = max(reflected, _BaseColor.rgb * _VisibilityFloor);
                half rim = pow(saturate(1.0h - dot(n, v)), _RimPower);
                color += _RimColor.rgb * (_RimStrength * rim);
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V DepthVert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half4 DepthFrag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
