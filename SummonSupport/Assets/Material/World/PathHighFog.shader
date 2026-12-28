// The high fog of an elemental path (PathEffects): it fills the path from its floor to far above the walls, thinning
// upwards, and the camera can be inside it. Drawn as the inside of one box round the whole path, so each pixel is
// shaded once. The pixel walks along its line of sight, from where that enters the box to what stands in the scene,
// in a few steps, and adds up the fog; the path's map says at each step whether it is in the path, and how high.
//
// Everything a biome sets comes in a property block from PathEffects. The material holds the noise and the number of
// steps, which is what the fog costs: every step reads two textures.
// _PathMap: r, 0 at the path's walls to 1 at its middle (below 0 outside); g, the floor's height above the box's
// lowest; b, fades its ends.
Shader "SummonSupport/PathHighFog"
{
    Properties
    {
        [NoScaleOffset] _NoiseMap("Noise (tiling; R used)", 2D) = "gray" {}
        [IntRange] _Steps("Steps (fewer is faster, more is smoother)", Range(4, 32)) = 12
        [HideInInspector] [NoScaleOffset] _PathMap("Path Map", 2D) = "black" {}
        [HideInInspector] _BoxOrigin("Box Origin, height", Vector) = (0, 0, 0, 1)
        [HideInInspector] _BoxAxes("Box Axes", Vector) = (1, 0, 0, 1)
        [HideInInspector] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Density("Density", Float) = 0.05
        [HideInInspector] _Height("Height", Float) = 15
        [HideInInspector] _Thinning("Thinning per metre", Float) = 0.1
        [HideInInspector] _MaxOpacity("Max Opacity", Float) = 0.7
        [HideInInspector] _EdgeFade("Edge Fade", Float) = 0.4
        [HideInInspector] _Patchiness("Patchiness", Float) = 0.4
        [HideInInspector] _PatchSize("Patch Size", Float) = 12
        [HideInInspector] _DriftSpeed("Drift Speed", Float) = 0.5
        [HideInInspector] _Brightness("Brightness", Float) = 2.2
        [HideInInspector] _Glow("Glow", Float) = 0
        [HideInInspector] _ClearDistance("Clear Distance", Float) = 12
        [HideInInspector] _ViewDistance("View Distance", Float) = 90
    }

    SubShader
    {
        // Over the low fog, under the particles and every ability and attack warning.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-15" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PathHighFog"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            // The box's far sides, whatever stands before them: seen from outside and from inside alike.
            Cull Front
            ZTest Always
            ZClip False

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BoxOrigin; // the box's lowest corner, w its height
                float4 _BoxAxes;   // xz along the path over its length, xz across it over its width
                half4 _BaseColor;
                float _Steps;
                float _Density;
                float _Height;
                float _Thinning;
                half _MaxOpacity;
                half _EdgeFade;
                half _Patchiness;
                float _PatchSize;
                float _DriftSpeed;
                half _Brightness;
                half _Glow;
                float _ClearDistance;
                float _ViewDistance;
            CBUFFER_END

            TEXTURE2D(_PathMap); SAMPLER(sampler_PathMap);
            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 light : TEXCOORD1;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                // Lit as the low fog (PathFog), times the biome's brightness, up to its full colour.
                output.light = min((SampleSH(half3(0, 1, 0)) * 1.6 + GetMainLight().color * 0.5) * _Brightness, 1.0);
                return output;
            }

            // A direction as the box measures it: 0..1 along the path, up, and across it.
            float3 ToBox(float3 v)
            {
                return float3(dot(v.xz, _BoxAxes.xy), v.y / _BoxOrigin.w, dot(v.xz, _BoxAxes.zw));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.positionWS - _WorldSpaceCameraPos);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float sceneDistance = sceneDepth / max(dot(ray, -UNITY_MATRIX_V[2].xyz), 0.01);

                // Where the line of sight enters and leaves the box.
                float3 start = ToBox(_WorldSpaceCameraPos - _BoxOrigin.xyz);
                float3 direction = ToBox(ray);
                direction = abs(direction) < 1e-6 ? 1e-6 : direction;
                float3 a = -start / direction, b = (1.0 - start) / direction;
                float3 near3 = min(a, b), far3 = max(a, b);
                float from = max(max(near3.x, max(near3.y, near3.z)), 0.0);
                float to = min(min(far3.x, min(far3.y, far3.z)), min(sceneDistance, _ViewDistance));
                clip(to - from - 0.01);

                // The first step is shifted by a fine pattern over the screen, so the steps show no bands.
                int steps = (int)_Steps;
                float stepLength = (to - from) / steps;
                float t = from + stepLength * InterleavedGradientNoise(input.positionCS.xy, 0);
                float2 drift = float2(1.0, 0.4) * (_Time.y * _DriftSpeed);
                float noiseScale = 1.0 / (_PatchSize * 8.0);
                float fog = 0.0;
                for (int i = 0; i < steps; i++, t += stepLength)
                {
                    float3 inBox = start + direction * t;
                    float3 map = SAMPLE_TEXTURE2D_LOD(_PathMap, sampler_PathMap, inBox.xz, 0).rgb;
                    float above = inBox.y * _BoxOrigin.w - map.g;
                    float3 position = _WorldSpaceCameraPos + ray * t;
                    half noise = SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, (position.xz + position.y * float2(0.6, -0.8) + drift) * noiseScale, 0).r;
                    half patches = lerp(1.0, saturate((noise - 0.5) * 3.0 + 0.5) * 1.8, _Patchiness);
                    half height = exp(-max(above, 0.0) * _Thinning) * (1.0 - smoothstep(0.6, 1.0, above / _Height));
                    half edge = smoothstep(0.0, max(_EdgeFade, 0.02), map.r);
                    half distances = smoothstep(_ClearDistance * 0.4, _ClearDistance + 0.01, t) * (1.0 - smoothstep(0.7, 1.0, t / _ViewDistance));
                    fog += height * patches * edge * map.b * distances;
                }
                half opacity = min(1.0 - exp(-_Density * fog * stepLength), _MaxOpacity) * _BaseColor.a;
                return half4(_BaseColor.rgb * (input.light + _Glow), opacity);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
