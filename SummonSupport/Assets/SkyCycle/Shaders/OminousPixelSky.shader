// Ominous pixel-art skybox for the Sky Cycle system.
//
// Every value is a GLOBAL shader property pushed each frame by SkyCycleController
// (Shader.SetGlobal*), so the material asset never changes at runtime and never dirties git.
// Edit the look through the SkyCycleProfile asset, not this material.
//
// Cost: one pass, ~12 texture fetches per sky pixel (3 cloud layers x 4) + ALU for sun/moon/stars.
// No loops over unknown counts, no branches on per-pixel data beyond cheap selects.
Shader "SummonSupport/Sky/OminousPixelSky"
{
    Properties
    {
        // Intentionally empty: all inputs are globals owned by SkyCycleController.
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            // ---------- Sky gradient ----------
            float4 _Sky_Zenith;          // rgb
            float4 _Sky_Horizon;         // rgb
            float4 _Sky_Ground;          // rgb
            float4 _Sky_Glow;            // rgb = sunrise/sunset glow color, a = strength
            float4 _Sky_GradientParams;  // x = zenith exponent, y = glow falloff, z = glow height, w = horizon haze

            // ---------- Sun / Moon ----------
            float4 _Sky_SunDir;          // xyz = direction TO sun, w = visibility 0..1
            float4 _Sky_SunColor;        // rgb (HDR)
            float4 _Sky_SunParams;       // x = cos(disc radius), y = halo power, z = halo strength
            float4 _Sky_MoonDir;         // xyz = direction TO moon, w = visibility 0..1
            float4 _Sky_MoonColor;       // rgb (HDR)
            float4 _Sky_MoonParams;      // x = sin(radius), y = phase 0..1 (0.5 = full), z = glow power, w = glow strength
            float4 _Sky_MoonRight;       // xyz moon-local right axis
            float4 _Sky_MoonUp;          // xyz moon-local up axis

            // ---------- Stars ----------
            float4 _Sky_StarParams;      // x = visibility, y = density (cells/radian), z = threshold 0..1, w = twinkle speed
            float4 _Sky_StarColor;       // rgb tint, a = brightness
            float4x4 _Sky_StarRotation;  // rotates the star field through the night
            float4 _Sky_Nebula;          // rgb = nebula tint, a = strength

            // ---------- Clouds ----------
            sampler2D _Sky_NoiseTex;     // RGBA tileable noise, 3 frequencies + detail
            float4 _Sky_CloudLit;        // rgb lit top color
            float4 _Sky_CloudShadow;     // rgb dark belly color
            float4 _Sky_CloudRim;        // rgb silver lining color, a = rim strength
            float4 _Sky_CloudParams;     // x = coverage 0..1, y = sharpness, z = darkness, w = horizon blend
            float4 _Sky_CloudLightDir;   // xyz = dominant light direction (sun or moon), w = light step
            float4 _Sky_Wind;            // xy = wind dir, z = time accumulator, w = dome curve
            float4 _Sky_Layer0;          // x = scale, y = speed, z = coverage bias, w = opacity
            float4 _Sky_Layer1;
            float4 _Sky_Layer2;

            // ---------- Weather ----------
            float4 _Sky_Lightning;       // xyz = flash direction, w = flash intensity 0..1
            float4 _Sky_LightningColor;  // rgb

            // ---------- Pixel style ----------
            float4 _Sky_PixelParams;     // x = vertical sky pixels, y = color steps, z = dither strength, w = exposure

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            // ---------- helpers ----------
            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = float3(dot(p, float3(127.1, 311.7, 74.7)),
                           dot(p, float3(269.5, 183.3, 246.1)),
                           dot(p, float3(113.5, 271.9, 124.6)));
                return frac(sin(p) * 43758.5453123);
            }

            // 4x4 ordered (Bayer) dither in [0,1)
            float Bayer4(float2 p)
            {
                uint2 i = (uint2)p & 3u;
                static const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                return (m[i.y * 4u + i.x] + 0.5) / 16.0;
            }

            float CloudDensity(float2 uv, float4 layer)
            {
                // 3 octaves packed in RGB of one tileable texture; detail octave from A at a skewed scale.
                float4 a = tex2Dlod(_Sky_NoiseTex, float4(uv, 0, 0));
                float4 b = tex2Dlod(_Sky_NoiseTex, float4(uv * 2.37 + float2(0.31, 0.17), 0, 0));
                float n = a.r * 0.55 + a.g * 0.25 + b.b * 0.12 + b.a * 0.08;
                float cov = saturate(_Sky_CloudParams.x + layer.z);
                return saturate((n - (1.0 - cov)) * _Sky_CloudParams.y);
            }

            // Returns rgb = cloud color, a = coverage for one dome layer.
            float4 CloudLayer(float3 dir, float4 layer, float layerIndex, float horizonFade, float3 skyBehind)
            {
                float curve = _Sky_Wind.w;
                float2 baseUV = dir.xz / (dir.y + curve);               // dome projection: compresses toward horizon = depth
                float2 drift = _Sky_Wind.xy * _Sky_Wind.z * layer.y;
                float2 uv = baseUV * layer.x + drift + layerIndex * 0.37;

                float d = CloudDensity(uv, layer);

                // Cheap self-shadowing: one extra tap toward the light in projected space.
                float3 L = _Sky_CloudLightDir.xyz;
                float2 lightOffset = normalize(L.xz + 1e-4) * _Sky_CloudLightDir.w;
                float dl = CloudDensity(uv + lightOffset, layer);
                float lit = saturate(0.55 + (d - dl) * 2.2);              // lit side brighter, far side darker

                float thickness = saturate(d * _Sky_CloudParams.z);
                float3 col = lerp(_Sky_CloudLit.rgb, _Sky_CloudShadow.rgb, thickness);
                col *= lerp(0.55, 1.15, lit);

                // Silver lining: thin edges facing the light glow.
                float facing = pow(saturate(dot(dir, L)), 14.0);
                float edge = saturate(1.0 - d * 1.6) * saturate(d * 6.0);
                col += _Sky_CloudRim.rgb * _Sky_CloudRim.a * edge * (0.15 + facing * 2.0) * saturate(L.y * 4.0 + 0.6);

                // Aerial perspective: distant clouds melt into the horizon color.
                float distant = 1.0 - saturate(dir.y * 3.0);
                col = lerp(col, skyBehind, distant * _Sky_CloudParams.w);

                // Lightning lights clouds from inside.
                float flashMask = pow(saturate(dot(dir, _Sky_Lightning.xyz) * 0.5 + 0.5), 4.0);
                col += _Sky_LightningColor.rgb * _Sky_Lightning.w * flashMask * (0.4 + thickness);

                return float4(col, d * layer.w * horizonFade);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // ---- Pixel snapping in screen space (resolution independent, flip-safe) ----
                float pixelSize = max(1.0, _ScreenParams.y / max(_Sky_PixelParams.x, 16.0));
                float2 px = i.pos.xy;
                float2 cellId = floor(px / pixelSize);
                float2 snapped = (cellId + 0.5) * pixelSize;
                float3 rawDir = i.dir;
                float3 dir = normalize(rawDir + ddx(rawDir) * (snapped.x - px.x) + ddy(rawDir) * (snapped.y - px.y));
                float pixelAngle = length(ddx(normalize(rawDir))) * pixelSize;   // angular size of one sky pixel

                float h = dir.y;
                float up = saturate(h);

                // ---- Base gradient ----
                float3 sky = lerp(_Sky_Horizon.rgb, _Sky_Zenith.rgb, pow(up, _Sky_GradientParams.x));
                sky = lerp(sky, _Sky_Ground.rgb, saturate(-h * 6.0));

                // Sunrise / sunset glow wraps around the sun, hugging the horizon.
                float sunDot = dot(dir, _Sky_SunDir.xyz);
                float glowAround = pow(saturate(sunDot * 0.5 + 0.5), _Sky_GradientParams.y);
                float glowBand = exp(-abs(h) * _Sky_GradientParams.z) * saturate(h * 10.0 + 1.0);
                sky += _Sky_Glow.rgb * _Sky_Glow.a * glowAround * glowBand;
                float3 horizonSky = sky;

                // ---- Stars (rotate with the night, one sky-pixel each) ----
                float3 sDir = mul((float3x3)_Sky_StarRotation, dir);
                float3 p = sDir * _Sky_StarParams.y;
                float3 cell = floor(p);
                float3 rnd = Hash33(cell);
                float exists = step(_Sky_StarParams.z, Hash31(cell + 17.0));
                float3 starPos = cell + 0.2 + rnd * 0.6;
                float dist = length(p - starPos) / _Sky_StarParams.y;
                float big = step(0.93, rnd.z);
                float starR = pixelAngle * lerp(0.55, 1.1, big);
                float star = exists * step(dist, starR);
                float twinkle = 0.55 + 0.45 * sin(_Time.y * _Sky_StarParams.w * (0.6 + rnd.x) + rnd.y * 40.0);
                twinkle = floor(twinkle * 3.0 + 0.5) / 3.0;                    // stepped pixel twinkle
                float3 starTint = lerp(float3(0.75, 0.85, 1.2), float3(1.2, 0.8, 0.7), rnd.x) * _Sky_StarColor.rgb;
                float horizonStarFade = saturate(h * 5.0);
                float3 stars = starTint * star * twinkle * _Sky_StarColor.a * _Sky_StarParams.x * horizonStarFade;

                // Faint ominous nebula band.
                float neb = tex2Dlod(_Sky_NoiseTex, float4(sDir.xz * 0.6 + sDir.y * 0.3, 0, 0)).g;
                float band = exp(-abs(sDir.y + sDir.x * 0.35) * 4.0);
                stars += _Sky_Nebula.rgb * _Sky_Nebula.a * band * saturate(neb * 1.6 - 0.5) * _Sky_StarParams.x * horizonStarFade;

                // ---- Sun ----
                float sunVis = _Sky_SunDir.w * saturate(h * 30.0 + 0.6);
                float sunDisc = step(_Sky_SunParams.x, sunDot);
                float sunHalo = pow(saturate(sunDot), _Sky_SunParams.y) * _Sky_SunParams.z;
                float3 sun = _Sky_SunColor.rgb * (sunDisc + sunHalo) * sunVis;

                // ---- Moon (disc with phase shadow, craters, glow) ----
                float moonDot = dot(dir, _Sky_MoonDir.xyz);
                float3 rel = dir - _Sky_MoonDir.xyz;
                float2 muv = float2(dot(rel, _Sky_MoonRight.xyz), dot(rel, _Sky_MoonUp.xyz)) / max(_Sky_MoonParams.x, 1e-4);
                float inDisc = step(length(muv), 1.0) * step(0.0, moonDot);
                float k = _Sky_MoonParams.y * 2.0 - 1.0;                       // -1..1
                float litAmt = 1.0 - abs(k);
                float shadowX = litAmt * 2.2 * (k < 0.0 ? 1.0 : -1.0);
                float inShadow = step(length(muv - float2(shadowX, 0.0)), 1.0);
                float crater = tex2Dlod(_Sky_NoiseTex, float4(muv * 0.35 + 0.5, 0, 0)).b;
                float moonSurface = lerp(0.65, 1.0, crater) * lerp(1.0, 0.06, inShadow);
                float moonVis = _Sky_MoonDir.w * saturate(h * 30.0 + 0.6);
                float moonGlow = pow(saturate(moonDot), _Sky_MoonParams.z) * _Sky_MoonParams.w;
                float3 moon = _Sky_MoonColor.rgb * (inDisc * moonSurface + moonGlow) * moonVis;
                stars *= 1.0 - inDisc * moonVis;                                // moon occludes stars

                // ---- Clouds (three dome layers, far -> near) ----
                float horizonFade = smoothstep(-0.02, 0.10, h);
                float4 c0 = CloudLayer(dir, _Sky_Layer0, 0.0, horizonFade, horizonSky);  // high, thin, slow
                float4 c1 = CloudLayer(dir, _Sky_Layer1, 1.0, horizonFade, horizonSky);  // mid
                float4 c2 = CloudLayer(dir, _Sky_Layer2, 2.0, horizonFade, horizonSky);  // low, heavy, fast
                float cloudCover = saturate(1.0 - (1.0 - c0.a) * (1.0 - c1.a) * (1.0 - c2.a));

                // Pinpoint lights (stars) vanish behind even thin cloud; sun/moon discs are only dimmed.
                stars *= saturate(1.0 - cloudCover * 2.5);

                // ---- Compose celestial layer, then clouds over it ----
                float3 col = sky + stars + sun + moon;
                col = lerp(col, c0.rgb, saturate(c0.a));
                col = lerp(col, c1.rgb, saturate(c1.a));
                col = lerp(col, c2.rgb, saturate(c2.a));

                // Sun/moon burn faintly through thin cloud (ominous diffused disc).
                col += (_Sky_SunColor.rgb * sunHalo * sunVis + _Sky_MoonColor.rgb * moonGlow * moonVis) * 0.35 * cloudCover;

                // Horizon haze matches scene fog so geometry blends into the sky.
                float haze = exp(-abs(h) * 18.0) * _Sky_GradientParams.w;
                col = lerp(col, horizonSky, saturate(haze));

                // Lightning sheet flash over everything.
                col += _Sky_LightningColor.rgb * _Sky_Lightning.w * 0.08;

                col *= _Sky_PixelParams.w;

                // ---- Pixel-art palette: posterize in perceptual space with ordered dither ----
                float steps = max(_Sky_PixelParams.y, 2.0);
                #ifndef UNITY_COLORSPACE_GAMMA
                    float3 g = LinearToGammaSpace(max(col, 0.0));
                #else
                    float3 g = max(col, 0.0);
                #endif
                float dither = (Bayer4(cellId) - 0.5) * _Sky_PixelParams.z;
                g = floor(g * steps + 0.5 + dither) / steps;
                #ifndef UNITY_COLORSPACE_GAMMA
                    col = GammaToLinearSpace(max(g, 0.0));
                #else
                    col = max(g, 0.0);
                #endif

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
