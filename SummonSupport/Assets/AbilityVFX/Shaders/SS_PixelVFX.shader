// Pixel-art particle shader for the Ability VFX kit (see Assets/AbilityVFX/README.md).
//
// One tiny unlit shader draws every shape the kit needs procedurally, so no textures are sampled:
//  - the quad's UVs are snapped to a _Pixels x _Pixels grid, so every particle reads as chunky pixels at any size;
//  - the shape's brightness is posterized into _Bands flat colour bands built from the particle colour
//    (dark / mid / light), which keeps each element to a small palette;
//  - fading is a hard, per-pixel dissolve driven by the particle colour's alpha (Colour over Lifetime),
//    never a soft alpha blend, so effects erode pixel by pixel like hand-made sprite animation;
//  - additive variants output HDR (x _Intensity) so the existing Bloom volume picks them up.
//
// Cost: one ALU-only fragment program with a uniform branch on _Shape; no texture fetches, no depth reads.
Shader "SummonSupport/PixelVFX"
{
    Properties
    {
        [Enum(Orb,0,Ring,1,Spark,2,Star,3,Crescent,4,Square,5,Plus,6)] _Shape ("Shape", Float) = 0
        _Pixels ("Pixels across the quad", Range(2, 64)) = 12
        _Bands ("Colour bands", Range(2, 5)) = 3
        _Intensity ("HDR intensity", Range(0, 8)) = 2
        _Thickness ("Ring / crescent thickness", Range(0.05, 0.6)) = 0.2
        _DarkMul ("Dark band brightness", Range(0, 1)) = 0.45
        _LightMix ("Light band whiteness", Range(0, 1)) = 0.55
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "PixelVFX"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                float _Pixels;
                float _Bands;
                float _Intensity;
                float _Thickness;
                float _DarkMul;
                float _LightMix;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Brightness of the shape at p (-1..1 on both axes); <= 0 means "not part of the shape".
            float ShapeValue(float2 p, float shape, float fade)
            {
                float r = length(p);
                if (shape < 0.5)        // Orb: bright core, shrinks as it fades
                    return 1.0 - r - fade * 0.45;
                if (shape < 1.5)        // Ring: a band at the edge of the quad
                {
                    float centre = 1.0 - _Thickness;
                    return 1.0 - abs(r - centre) / _Thickness - fade * 0.3;
                }
                if (shape < 2.5)        // Spark: diamond (stretched billboards turn it into a streak)
                    return 1.0 - (abs(p.x) + abs(p.y)) - fade * 0.3;
                if (shape < 3.5)        // Star: four-point flash
                {
                    float arms = max(1.0 - abs(p.x) * 5.0 - abs(p.y), 1.0 - abs(p.y) * 5.0 - abs(p.x));
                    return max(arms, 0.55 - r * 1.6) - fade * 0.4;
                }
                if (shape < 4.5)        // Crescent: upper half of a ring, tapered at the tips
                {
                    float centre = 1.0 - _Thickness;
                    float band = 1.0 - abs(r - centre) / _Thickness;
                    return band * saturate(p.y * 2.5 + 0.2) - fade * 0.3;
                }
                if (shape < 5.5)        // Square: a solid pixel block, darker towards its edge
                    return 1.0 - max(abs(p.x), abs(p.y)) * 0.6 - fade * 0.2;
                // Plus: a healing cross
                float bar = min(max(abs(p.x), abs(p.y) * 0.32), max(abs(p.y), abs(p.x) * 0.32));
                return (1.0 - bar * 3.2) - fade * 0.2;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float pixels = max(_Pixels, 2.0);
                float2 cell = floor(input.uv * pixels);
                float2 uv = (cell + 0.5) / pixels;        // pixel snap
                float2 p = uv * 2.0 - 1.0;

                float alpha = input.color.a;
                float fade = 1.0 - alpha;

                float v = ShapeValue(p, _Shape, fade);
                clip(v);

                // Hard per-pixel dissolve: pixels drop out in a fixed random order as alpha falls.
                float n = Hash21(cell + floor(_Shape) * 17.0);
                clip(alpha * 1.08 - n - 0.04);

                float bands = max(_Bands, 2.0);
                float band = floor(saturate(v * 1.15) * bands * 0.999) / (bands - 1.0);

                half3 baseCol = input.color.rgb;
                half3 dark = baseCol * _DarkMul;
                half3 light = lerp(baseCol, half3(1, 1, 1), _LightMix);
                half3 col = band < 0.5 ? lerp(dark, baseCol, band * 2.0) : lerp(baseCol, light, band * 2.0 - 1.0);

                return half4(col * _Intensity, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
