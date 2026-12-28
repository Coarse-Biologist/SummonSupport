// The fog lying in an elemental path (PathEffects): a lid over the path's floor, Fog Height above it. Each pixel of
// the lid asks the depth texture how far its line of sight runs on through the fog before it meets the ground, a wall
// or a creature, so the fog thickens with depth and has no hard edges where things stand in it. One layer, two
// texture reads: no ray march, no stacked planes.
//
// Everything a biome sets comes in a property block from PathEffects; the material holds only the noise texture.
// Mesh: positions on the path's floor, and its slope as normals; uv.x across the path (-1 and 1 at its walls), uv.y 0..1 fades its ends.
Shader "SummonSupport/PathFog"
{
    Properties
    {
        [NoScaleOffset] _NoiseMap("Noise (tiling; R and G used)", 2D) = "gray" {}
        [HideInInspector] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Density("Density", Float) = 0.3
        [HideInInspector] _Height("Height", Float) = 1.5
        [HideInInspector] _MaxOpacity("Max Opacity", Float) = 0.6
        [HideInInspector] _EdgeFade("Edge Fade", Float) = 0.4
        [HideInInspector] _Patchiness("Patchiness", Float) = 0.5
        [HideInInspector] _PatchSize("Patch Size", Float) = 6
        [HideInInspector] _DriftSpeed("Drift Speed", Float) = 0.4
        [HideInInspector] _Glow("Glow", Float) = 0
        [HideInInspector] _ViewDistance("View Distance", Float) = 90
    }

    SubShader
    {
        // Before the other transparents, so abilities and attack warnings always show on top of the fog.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PathFog"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            // With the camera low the lid passes nearer than the near plane (2 m): still drawn there, not cut off in a line.
            ZClip False

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Density;
                float _Height;
                half _MaxOpacity;
                half _EdgeFade;
                half _Patchiness;
                float _PatchSize;
                float _DriftSpeed;
                half _Glow;
                float _ViewDistance;
            CBUFFER_END

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionAndLid : TEXCOORD0; // xyz world, w the lid's height above the floor here
                half3 uvAndFog : TEXCOORD1;        // x across, y end fade, z scene fog
                half3 light : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 floorWS = TransformObjectToWorld(input.positionOS.xyz);
                // A camera down in the fog would be under the lid and see none: near it, the lid sinks below it.
                float cameraDistance = distance(floorWS.xz, _WorldSpaceCameraPos.xz);
                float belowCamera = clamp(_WorldSpaceCameraPos.y - floorWS.y - 0.3, 0.1, _Height);
                float lid = lerp(belowCamera, _Height, smoothstep(6.0, 20.0, cameraDistance));
                float3 positionWS = floorWS + float3(0, lid, 0);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionAndLid = float4(positionWS, lid);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uvAndFog = half3(input.uv, ComputeFogFactor(output.positionCS.z));
                // Lit by the sky and the sun or moon, so it darkens at night. Fog scatters light from all around, so
                // it takes more of the sky than the floor does and stands out paler than it.
                output.light = SampleSH(half3(0, 1, 0)) * 1.6 + GetMainLight().color * 0.5;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 lidWS = input.positionAndLid.xyz;
                float3 normal = normalize(input.normalWS);
                float lid = input.positionAndLid.w * normal.y; // square to the floor
                float3 fromCamera = lidWS - _WorldSpaceCameraPos;
                float cameraDistance = length(fromCamera);
                float3 ray = fromCamera / cameraDistance;

                // How far the line of sight runs through the fog: to what stands behind the lid, or to the floor.
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float cosine = max(dot(ray, -UNITY_MATRIX_V[2].xyz), 0.01);
                float descent = max(-dot(ray, normal), 0.05);
                float through = min(max(sceneDepth / cosine - cameraDistance, 0.0), lid / descent);

                // Drifting patches, read where the sight enters the fog and halfway through it, so they have depth.
                float drift = _Time.y * _DriftSpeed;
                float scale = 1.0 / (_PatchSize * 8.0);
                float2 enter = lidWS.xz, middle = enter + ray.xz * (through * 0.5);
                half noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, (enter + float2(drift, drift * 0.4)) * scale).r
                           + SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, (middle - float2(drift * 0.3, drift * 0.7)) * scale * 1.7).g;
                half patches = saturate((noise - 1.0) * 2.2 + 0.5);
                half amount = lerp(1.0, patches * 1.6, _Patchiness);

                // Thin at the lid, full at the floor: on average over the sight, by how deep it reaches.
                half profile = 0.5 * saturate(through * descent / lid);
                half opacity = 1.0 - exp(-_Density * _Height / input.positionAndLid.w * through * profile * amount);

                // The walls' sides, ragged by the patches; the path's ends; and the distance.
                half toWall = 1.0 - abs(input.uvAndFog.x);
                half edge = smoothstep(0.0, max(_EdgeFade, 0.02), toWall - (1.0 - patches) * 0.25 * _EdgeFade);
                half far = 1.0 - smoothstep(0.6, 1.0, cameraDistance / _ViewDistance);
                half alpha = min(opacity, _MaxOpacity) * edge * input.uvAndFog.y * far * _BaseColor.a;

                half3 color = _BaseColor.rgb * (input.light + _Glow);
                return half4(MixFog(color, input.uvAndFog.z), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
