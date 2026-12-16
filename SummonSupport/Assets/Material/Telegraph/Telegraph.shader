// The warning on the ground before a telegraphed attack lands (TelegraphIndicator). uv.x runs from the attack's
// origin (0) to its far edge (1), uv.y across it (0 and 1 at its side edges). The area shows faintly with a bright
// outline, and fills up to _Fill along uv.x, with a bright front edge, until the attack lands.
Shader "SummonSupport/Telegraph"
{
    Properties
    {
        _BaseColor("Color", Color) = (1, 0.35, 0.1, 1)
        _Fill("Fill", Range(0, 1)) = 0
        _AreaAlpha("Area Alpha", Range(0, 1)) = 0.16
        _FillAlpha("Fill Alpha", Range(0, 1)) = 0.38
        _EdgeAlpha("Edge Alpha", Range(0, 1)) = 0.9
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Telegraph"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Fill;
                half _AreaAlpha;
                half _FillAlpha;
                half _EdgeAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float along = input.uv.x;
                float across = input.uv.y;
                float edge = max(smoothstep(0.92, 0.98, along), max(1.0 - smoothstep(0.015, 0.05, across), smoothstep(0.95, 0.985, across)));
                float filled = step(along, _Fill);
                float front = filled * smoothstep(_Fill - 0.05, _Fill, along);
                half alpha = _AreaAlpha + _FillAlpha * filled + 0.4 * front;
                alpha = max(alpha, edge * _EdgeAlpha);
                half3 color = _BaseColor.rgb * (1.0 + 0.6 * edge + 0.8 * front);
                return half4(color, saturate(alpha) * _BaseColor.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
