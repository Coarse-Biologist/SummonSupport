// The particles drifting in an elemental path (PathEffects): quads baked into one mesh per stretch of path, moved,
// turned to the camera, faded and coloured here from the time and each quad's own random numbers. The graphics card
// does all of it: nothing is simulated, updated or uploaded while the game runs.
//
// Everything a biome sets comes in a property block from PathEffects. Give a biome a material of its own to show a
// texture (_BaseMap) on its particles.
// Mesh: position, where the particle floats on average; normal, the way the path runs there; uv0, the quad's corner
// (-1..1) and how high above the floor it floats; uv1, four random numbers.
Shader "SummonSupport/PathParticles"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Texture (optional, multiplies the shape)", 2D) = "white" {}
        [HideInInspector] _ColorA("Color A", Color) = (1, 1, 1, 1)
        [HideInInspector] _ColorB("Color B", Color) = (1, 1, 1, 1)
        [HideInInspector] _SizeLife("Size min, max, lifetime, glow", Vector) = (0.05, 0.1, 6, 0)
        [HideInInspector] _Motion("Rise, drift, sway, twinkle", Vector) = (0.2, 0, 0.3, 0)
        [HideInInspector] _Shape("Shape", Float) = 0
        [HideInInspector] _ViewDistance("View Distance", Float) = 45
    }

    SubShader
    {
        // After the path's fog, before abilities.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PathParticles"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA;
                half4 _ColorB;
                float4 _SizeLife;
                float4 _Motion;
                float _Shape;
                float _ViewDistance;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 along : NORMAL;
                float3 cornerAndHeight : TEXCOORD0;
                float4 random : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 corner : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float4 random = input.random;
                float lifetime = _SizeLife.z;
                float age = frac(_Time.y / lifetime + random.x);
                float sinceMiddle = (age - 0.5) * lifetime;

                float3 center = TransformObjectToWorld(input.positionOS.xyz);
                // Never into the floor: a falling particle comes to rest on it.
                center.y += max(_Motion.x * sinceMiddle, 0.05 - input.cornerAndHeight.z);
                center += input.along * (_Motion.y * sinceMiddle);
                float2 swing = _Time.y * lerp(0.5, 1.1, random.yz) + random.zw * 6.2832;
                center.xz += float2(sin(swing.x), cos(swing.y)) * _Motion.z;

                float cameraDistance = distance(center, _WorldSpaceCameraPos);
                half fade = smoothstep(0.0, 0.2, age) * smoothstep(1.0, 0.8, age);
                fade *= 1.0 - smoothstep(0.7, 1.0, cameraDistance / _ViewDistance);
                fade *= lerp(1.0, saturate(sin(_Time.y * lerp(2.0, 9.0, random.w) + random.y * 6.2832) * 0.5 + 0.5), _Motion.w);

                // Turned to the camera; a streak is long and thin. A faded one collapses to a point and draws no pixels.
                float size = lerp(_SizeLife.x, _SizeLife.y, random.y) * 0.5 * step(0.004, fade);
                float2 extent = _Shape > 2.5 ? float2(0.25, 2.0) : float2(1.0, 1.0);
                float2 offset = input.cornerAndHeight.xy * extent * size;
                float3 positionWS = center + UNITY_MATRIX_V[0].xyz * offset.x + UNITY_MATRIX_V[1].xyz * offset.y;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.corner = input.cornerAndHeight.xy;
                Light mainLight = GetMainLight();
                half3 light = SampleSH(half3(0, 1, 0)) + mainLight.color * 0.5;
                half4 color = lerp(_ColorA, _ColorB, random.z);
                color.rgb = MixFog(color.rgb * (light + _SizeLife.w), ComputeFogFactor(output.positionCS.z));
                output.color = half4(color.rgb, color.a * fade);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.corner;
                half shape;
                if (_Shape < 0.5) shape = smoothstep(1.0, 0.0, length(p));                                  // SoftDot
                else if (_Shape < 1.5) shape = 1.0;                                                          // Square
                else if (_Shape < 2.5) shape = step(min(abs(p.x), abs(p.y)), 0.3) * step(abs(p.x) + abs(p.y), 1.2); // Star
                else shape = saturate((1.0 - abs(p.x) - abs(p.y)) * 2.0);                                    // Streak
                half4 color = input.color * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p * 0.5 + 0.5);
                color.a *= shape;
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
