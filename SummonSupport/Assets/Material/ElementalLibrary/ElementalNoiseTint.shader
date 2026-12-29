// Elemental tint for creature models with a baked noise texture (see ElementalVisuals/README.md).
// The slot keeps its own base color; ElementalMaterialCache drives the tint at runtime through
//   _RampMap         the element's gradient (looked up with the noise, so the color varies across the surface)
//   _ElementBlend    0..1 slot tint strength from the creature's affinity: the tint spreads from the
//                    brightest noise areas to the darkest as it rises
//   _ElementEmission glow multiplier
// _TintStrength is authored per material: how strongly this slot ever takes the element color.
// A material can be see-through (a gas): blend SrcAlpha / OneMinusSrcAlpha, ZWrite off, a transparent render queue and
// _Opacity below 1. It thins out toward its outline (_EdgeOpacity) and in dark noise (_ThinOpacity), so the wisps of the
// noise that carry the element's gradient show in the gas too. The defaults are opaque.
Shader "SummonSupport/ElementalNoiseTint"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.5, 0.35, 0.2, 1)
        [HDR] _BaseEmission("Base Emission (untinted glow)", Color) = (0, 0, 0, 1)
        [NoScaleOffset] _NoiseMap("Tint Noise (R)", 2D) = "gray" {}
        [NoScaleOffset] _RampMap("Element Ramp", 2D) = "white" {}
        _ElementColor("Element Color", Color) = (1, 1, 1, 1)
        _ElementBlend("Element Blend", Range(0, 1)) = 0
        _ElementEmission("Element Emission", Float) = 0
        _TintStrength("Tint Strength", Range(0, 1)) = 1
        _SpreadSoftness("Spread Softness", Range(0.01, 0.5)) = 0.15
        _GlowFloor("Glow In Dark Noise", Range(0, 1)) = 0.35
        _Smoothness("Smoothness", Range(0, 1)) = 0.35
        _Metallic("Metallic", Range(0, 1)) = 0

        [Header(See through)]
        _Opacity("Opacity", Range(0, 1)) = 1
        _EdgeOpacity("Opacity At The Outline (share)", Range(0, 1)) = 1
        _ThinOpacity("Opacity In Dark Noise (share)", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination Blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite("Depth Write", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _BaseEmission;
            half4 _ElementColor;
            half _ElementBlend;
            half _ElementEmission;
            half _TintStrength;
            half _SpreadSoftness;
            half _GlowFloor;
            half _Smoothness;
            half _Metallic;
            half _Opacity;
            half _EdgeOpacity;
            half _ThinOpacity;
            half _SrcBlend;
            half _DstBlend;
            half _ZWrite;
        CBUFFER_END

        TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
        TEXTURE2D(_RampMap);  SAMPLER(sampler_RampMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  fogAndVertexLight : TEXCOORD3; // x fog, yzw vertex lights
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = nrm.normalWS;
                output.uv = input.uv;
                output.fogAndVertexLight = half4(ComputeFogFactor(pos.positionCS.z), VertexLighting(pos.positionWS, nrm.normalWS));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.uv).r;
                half3 tint = SAMPLE_TEXTURE2D(_RampMap, sampler_RampMap, float2(noise, 0.5)).rgb;

                // Rises from the brightest noise to the darkest as _ElementBlend goes 0 -> 1.
                half threshold = 1.0h - _ElementBlend;
                half coverage = smoothstep(threshold - _SpreadSoftness, threshold + _SpreadSoftness, noise) * step(0.001h, _ElementBlend);
                half amount = coverage * _TintStrength;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(_BaseColor.rgb, tint, amount);
                surface.metallic = _Metallic;
                surface.smoothness = _Smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                // The slot's own glow fades out where the element takes over.
                surface.emission = _BaseEmission.rgb * (1.0h - amount)
                                  + tint * (_ElementEmission * amount * lerp(_GlowFloor, 1.0h, noise));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = NormalizeNormalPerPixel(input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogAndVertexLight.x;
                inputData.vertexLighting = input.fogAndVertexLight.yzw;
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half facing = saturate(dot(inputData.normalWS, inputData.viewDirectionWS));
                surface.alpha = _Opacity * lerp(_EdgeOpacity, 1.0h, facing) * lerp(_ThinOpacity, 1.0h, noise);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
