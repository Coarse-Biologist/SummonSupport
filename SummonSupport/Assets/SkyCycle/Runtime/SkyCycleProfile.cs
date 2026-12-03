using System;
using System.Collections.Generic;
using UnityEngine;

namespace SummonSupport.Sky
{
    /// <summary>
    /// One palette snapshot at a time of day. The controller blends between neighbouring keyframes,
    /// so you can add as many moments (blue hour, blood dusk, witching hour...) as you like.
    /// </summary>
    [Serializable]
    public class SkyKeyframe
    {
        public string name = "Key";
        [Range(0f, 24f)] public float hour = 12f;

        [Header("Sky")]
        [ColorUsage(false, true)] public Color zenith = new Color(0.20f, 0.23f, 0.27f);
        [ColorUsage(false, true)] public Color horizon = new Color(0.42f, 0.42f, 0.42f);
        [ColorUsage(false, true)] public Color ground = new Color(0.12f, 0.12f, 0.13f);
        [Tooltip("Glow that wraps the horizon around the sun. Alpha = strength.")]
        [ColorUsage(true, true)] public Color horizonGlow = new Color(1f, 0.4f, 0.2f, 0f);

        [Header("Sun & Moon")]
        [ColorUsage(false, true)] public Color sunDiscColor = new Color(2f, 1.8f, 1.5f);
        public Color sunLightColor = new Color(0.85f, 0.85f, 0.82f);
        [Min(0f)] public float sunLightIntensity = 0.9f;
        public Color moonLightColor = new Color(0.55f, 0.62f, 0.8f);
        [Min(0f)] public float moonLightIntensity = 0f;

        [Header("Ambient & Fog")]
        public Color ambientSky = new Color(0.35f, 0.37f, 0.40f);
        public Color ambientEquator = new Color(0.28f, 0.28f, 0.29f);
        public Color ambientGround = new Color(0.12f, 0.12f, 0.12f);
        public Color fogColor = new Color(0.4f, 0.4f, 0.41f);
        [Min(0f)] public float fogDensity = 0.004f;

        [Header("Clouds")]
        public Color cloudLit = new Color(0.45f, 0.46f, 0.48f);
        public Color cloudShadow = new Color(0.16f, 0.16f, 0.18f);
        [ColorUsage(false, true)] public Color cloudRim = new Color(0.8f, 0.8f, 0.8f);
        [Range(0f, 1f)] public float cloudCoverage = 0.7f;

        [Header("Night")]
        [Range(0f, 1f)] public float starVisibility = 0f;

        public SkyKeyframe Clone() => (SkyKeyframe)MemberwiseClone();
    }

    [Serializable]
    public struct CloudLayerSettings
    {
        [Tooltip("Noise tiling. Bigger = smaller cloud puffs.")] public float scale;
        [Tooltip("Multiplier on the global wind speed. Lower layers should move faster (parallax).")] public float speed;
        [Range(-0.5f, 0.5f)] public float coverageBias;
        [Range(0f, 1f)] public float opacity;

        public Vector4 Pack() => new Vector4(scale, speed, coverageBias, opacity);
    }

    /// <summary>
    /// All look-and-feel data for the sky cycle. Swap profiles to change the whole mood of a level.
    /// </summary>
    [CreateAssetMenu(menuName = "SummonSupport/Sky Cycle Profile", fileName = "SkyCycleProfile")]
    public class SkyCycleProfile : ScriptableObject
    {
        [Header("Palette keyframes (blended by hour, wraps at midnight)")]
        public List<SkyKeyframe> keyframes = new List<SkyKeyframe>();
        [Tooltip("Ease between keyframes instead of linear blending.")]
        public bool smoothBlend = true;

        [Header("Pixel style")]
        [Tooltip("Vertical resolution of the sky in 'art pixels'. Lower = chunkier.")]
        [Range(60, 720)] public int skyPixelResolution = 200;
        [Tooltip("Posterize steps per colour channel.")]
        [Range(4, 64)] public int colorSteps = 20;
        [Range(0f, 1.5f)] public float ditherStrength = 0.55f;
        [Range(0.2f, 3f)] public float exposure = 1f;

        [Header("Gradient")]
        [Range(0.1f, 3f)] public float zenithExponent = 0.6f;
        [Tooltip("How tightly the sunrise/sunset glow wraps around the sun.")]
        [Range(0.5f, 16f)] public float glowFalloff = 3f;
        [Tooltip("How tightly the glow hugs the horizon.")]
        [Range(0.5f, 20f)] public float glowHeight = 4f;
        [Range(0f, 1f)] public float horizonHaze = 0.55f;

        [Header("Sun")]
        [Range(0.5f, 10f)] public float sunSizeDegrees = 2.6f;
        [Range(4f, 2000f)] public float sunHaloPower = 60f;
        [Range(0f, 4f)] public float sunHaloStrength = 0.6f;

        [Header("Moon")]
        [Range(0.5f, 15f)] public float moonSizeDegrees = 6f;
        [ColorUsage(false, true)] public Color moonColor = new Color(1.1f, 1.15f, 1.3f);
        [Range(4f, 2000f)] public float moonGlowPower = 120f;
        [Range(0f, 2f)] public float moonGlowStrength = 0.35f;
        [Tooltip("Degrees the moon's path is offset from directly opposite the sun.")]
        [Range(-60f, 60f)] public float moonOrbitOffset = 18f;

        [Header("Stars")]
        [Range(20f, 400f)] public float starDensity = 110f;
        [Tooltip("Higher = fewer stars.")]
        [Range(0.5f, 0.999f)] public float starThreshold = 0.86f;
        [Range(0f, 10f)] public float starTwinkleSpeed = 2.2f;
        [ColorUsage(false, true)] public Color starColor = new Color(1.4f, 1.4f, 1.5f, 1f);
        [ColorUsage(true, true)] public Color nebulaColor = new Color(0.35f, 0.12f, 0.45f, 0.35f);

        [Header("Clouds")]
        public Vector2 windDirection = new Vector2(1f, 0.35f);
        [Range(0f, 0.2f)] public float windSpeed = 0.012f;
        [Range(1f, 20f)] public float cloudSharpness = 2.6f;
        [Range(0f, 3f)] public float cloudDarkness = 1.3f;
        [Range(0f, 1f)] public float cloudHorizonBlend = 0.6f;
        [Tooltip("Dome curvature. Smaller = clouds stretch harder toward the horizon (more depth).")]
        [Range(0.02f, 1f)] public float cloudDomeCurve = 0.14f;
        [Range(0f, 0.3f)] public float cloudLightStep = 0.06f;
        [Range(0f, 2f)] public float cloudRimStrength = 0.55f;
        public CloudLayerSettings highLayer = new CloudLayerSettings { scale = 0.16f, speed = 0.45f, coverageBias = -0.1f, opacity = 0.6f };
        public CloudLayerSettings midLayer = new CloudLayerSettings { scale = 0.3f, speed = 1.0f, coverageBias = 0f, opacity = 0.9f };
        public CloudLayerSettings lowLayer = new CloudLayerSettings { scale = 0.55f, speed = 1.8f, coverageBias = -0.04f, opacity = 0.95f };

        [Header("Cloud shadows on the ground (main light cookie)")]
        [Tooltip("World-space size of one cookie tile.")]
        public Vector2 cloudShadowTileSize = new Vector2(90f, 90f);
        [Tooltip("World units per second the shadows travel per unit of wind speed.")]
        public float cloudShadowSpeed = 160f;

        [Header("Lightning (ominous flashes)")]
        public bool lightningEnabled = true;
        public bool lightningNightOnly = false;
        [Tooltip("Lightning only fires when coverage is above this.")]
        [Range(0f, 1f)] public float lightningMinCoverage = 0.6f;
        public Vector2 lightningIntervalSeconds = new Vector2(25f, 70f);
        [ColorUsage(false, true)] public Color lightningColor = new Color(0.75f, 0.8f, 1.2f);
        [Range(0f, 8f)] public float lightningLightBoost = 1.6f;

        /// <summary>Evaluate the palette at an hour (0-24). Result is written into <paramref name="into"/> to avoid allocations.</summary>
        public void Evaluate(float hour, SkyKeyframe into)
        {
            int n = keyframes.Count;
            if (n == 0) return;
            if (n == 1) { Copy(keyframes[0], into); return; }

            hour = Mathf.Repeat(hour, 24f);
            // Keyframes are kept sorted by OnValidate; find the pair surrounding hour (with wrap).
            int next = 0;
            while (next < n && keyframes[next].hour <= hour) next++;
            int prev = (next - 1 + n) % n;
            next %= n;

            SkyKeyframe a = keyframes[prev], b = keyframes[next];
            float span = Mathf.Repeat(b.hour - a.hour, 24f);
            if (span < 1e-4f) span = 24f;
            float t = Mathf.Repeat(hour - a.hour, 24f) / span;
            if (smoothBlend) t = t * t * (3f - 2f * t);
            Lerp(a, b, t, into);
        }

        static void Copy(SkyKeyframe s, SkyKeyframe d) => Lerp(s, s, 0f, d);

        static void Lerp(SkyKeyframe a, SkyKeyframe b, float t, SkyKeyframe o)
        {
            o.zenith = Color.Lerp(a.zenith, b.zenith, t);
            o.horizon = Color.Lerp(a.horizon, b.horizon, t);
            o.ground = Color.Lerp(a.ground, b.ground, t);
            o.horizonGlow = Color.Lerp(a.horizonGlow, b.horizonGlow, t);
            o.sunDiscColor = Color.Lerp(a.sunDiscColor, b.sunDiscColor, t);
            o.sunLightColor = Color.Lerp(a.sunLightColor, b.sunLightColor, t);
            o.sunLightIntensity = Mathf.Lerp(a.sunLightIntensity, b.sunLightIntensity, t);
            o.moonLightColor = Color.Lerp(a.moonLightColor, b.moonLightColor, t);
            o.moonLightIntensity = Mathf.Lerp(a.moonLightIntensity, b.moonLightIntensity, t);
            o.ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t);
            o.ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t);
            o.ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t);
            o.fogColor = Color.Lerp(a.fogColor, b.fogColor, t);
            o.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t);
            o.cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, t);
            o.cloudShadow = Color.Lerp(a.cloudShadow, b.cloudShadow, t);
            o.cloudRim = Color.Lerp(a.cloudRim, b.cloudRim, t);
            o.cloudCoverage = Mathf.Lerp(a.cloudCoverage, b.cloudCoverage, t);
            o.starVisibility = Mathf.Lerp(a.starVisibility, b.starVisibility, t);
        }

        void OnValidate()
        {
            keyframes.Sort((x, y) => x.hour.CompareTo(y.hour));
        }

        void Reset() => LoadOminousDefaults();

        /// <summary>The default "overcast and ominous" palette: grey-green days, bruised sunsets, cold moonlit nights.</summary>
        [ContextMenu("Load Ominous Defaults")]
        public void LoadOminousDefaults()
        {
            keyframes = new List<SkyKeyframe>
            {
                new SkyKeyframe {
                    name = "Midnight", hour = 0f,
                    zenith = Hex("05060B"), horizon = Hex("181B26"), ground = Hex("06070A"), horizonGlow = new Color(0.1f, 0.12f, 0.2f, 0.15f),
                    sunDiscColor = Color.black, sunLightColor = Hex("3A4258"), sunLightIntensity = 0f,
                    moonLightColor = Hex("7D8DB8"), moonLightIntensity = 0.32f,
                    ambientSky = Hex("1B2133"), ambientEquator = Hex("12141C"), ambientGround = Hex("07080B"),
                    fogColor = Hex("141722"), fogDensity = 0.006f,
                    cloudLit = Hex("1C2130"), cloudShadow = Hex("040508"), cloudRim = Hex("5E6A90"), cloudCoverage = 0.66f,
                    starVisibility = 1f },
                new SkyKeyframe {
                    name = "Pre-dawn", hour = 4.8f,
                    zenith = Hex("0B0E1A"), horizon = Hex("2E2638"), ground = Hex("09090D"), horizonGlow = new Color(0.45f, 0.18f, 0.32f, 0.35f),
                    sunDiscColor = Color.black, sunLightColor = Hex("5A4A6A"), sunLightIntensity = 0f,
                    moonLightColor = Hex("7682A8"), moonLightIntensity = 0.22f,
                    ambientSky = Hex("231F33"), ambientEquator = Hex("1A1620"), ambientGround = Hex("0A090C"),
                    fogColor = Hex("231E2C"), fogDensity = 0.007f,
                    cloudLit = Hex("2E2638"), cloudShadow = Hex("08070C"), cloudRim = Hex("9A6A88"), cloudCoverage = 0.7f,
                    starVisibility = 0.65f },
                new SkyKeyframe {
                    name = "Sunrise", hour = 6.2f,
                    zenith = Hex("2A2E40"), horizon = Hex("8A4A3C"), ground = Hex("1C1414"), horizonGlow = new Color(1.6f, 0.55f, 0.25f, 0.9f),
                    sunDiscColor = new Color(3.2f, 1.4f, 0.55f), sunLightColor = Hex("E08A55"), sunLightIntensity = 0.55f,
                    moonLightColor = Hex("6A7090"), moonLightIntensity = 0.04f,
                    ambientSky = Hex("4A3A48"), ambientEquator = Hex("5A3A32"), ambientGround = Hex("1A1312"),
                    fogColor = Hex("6A4038"), fogDensity = 0.006f,
                    cloudLit = Hex("9A5440"), cloudShadow = Hex("1C1219"), cloudRim = new Color(2.2f, 1.1f, 0.5f), cloudCoverage = 0.8f,
                    starVisibility = 0.08f },
                new SkyKeyframe {
                    name = "Morning", hour = 8.5f,
                    zenith = Hex("3E4650"), horizon = Hex("7A7A74"), ground = Hex("23241F"), horizonGlow = new Color(0.9f, 0.7f, 0.45f, 0.15f),
                    sunDiscColor = new Color(2.2f, 2.0f, 1.6f), sunLightColor = Hex("C9C1A8"), sunLightIntensity = 0.85f,
                    moonLightColor = Hex("6A7090"), moonLightIntensity = 0f,
                    ambientSky = Hex("5C6268"), ambientEquator = Hex("4C4E4A"), ambientGround = Hex("20211E"),
                    fogColor = Hex("6E706C"), fogDensity = 0.0045f,
                    cloudLit = Hex("777A78"), cloudShadow = Hex("2A2C2E"), cloudRim = Hex("CFCBBF"), cloudCoverage = 0.74f,
                    starVisibility = 0f },
                new SkyKeyframe {
                    name = "Overcast Noon", hour = 12.5f,
                    zenith = Hex("434C52"), horizon = Hex("80847E"), ground = Hex("262722"), horizonGlow = new Color(0.8f, 0.8f, 0.7f, 0.05f),
                    sunDiscColor = new Color(2.0f, 2.0f, 1.8f), sunLightColor = Hex("C6C6B8"), sunLightIntensity = 0.95f,
                    moonLightColor = Hex("6A7090"), moonLightIntensity = 0f,
                    ambientSky = Hex("646A6E"), ambientEquator = Hex("54564F"), ambientGround = Hex("23241F"),
                    fogColor = Hex("767A74"), fogDensity = 0.004f,
                    cloudLit = Hex("7E827F"), cloudShadow = Hex("2C2F31"), cloudRim = Hex("D8D6CC"), cloudCoverage = 0.78f,
                    starVisibility = 0f },
                new SkyKeyframe {
                    name = "Brooding Afternoon", hour = 16f,
                    zenith = Hex("383F48"), horizon = Hex("6F6B62"), ground = Hex("22201C"), horizonGlow = new Color(1.0f, 0.6f, 0.35f, 0.2f),
                    sunDiscColor = new Color(2.2f, 1.7f, 1.1f), sunLightColor = Hex("BFA88A"), sunLightIntensity = 0.75f,
                    moonLightColor = Hex("6A7090"), moonLightIntensity = 0f,
                    ambientSky = Hex("565A60"), ambientEquator = Hex("4E4A44"), ambientGround = Hex("201E1B"),
                    fogColor = Hex("67635C"), fogDensity = 0.0045f,
                    cloudLit = Hex("706A62"), cloudShadow = Hex("25252A"), cloudRim = Hex("E0C49A"), cloudCoverage = 0.8f,
                    starVisibility = 0f },
                new SkyKeyframe {
                    name = "Blood Sunset", hour = 18.2f,
                    zenith = Hex("241E30"), horizon = Hex("9A3A2A"), ground = Hex("1A0F10"), horizonGlow = new Color(2.0f, 0.45f, 0.15f, 1f),
                    sunDiscColor = new Color(3.5f, 0.9f, 0.3f), sunLightColor = Hex("D86A3E"), sunLightIntensity = 0.5f,
                    moonLightColor = Hex("6A7090"), moonLightIntensity = 0.02f,
                    ambientSky = Hex("3E2C3C"), ambientEquator = Hex("5A2E26"), ambientGround = Hex("180E0E"),
                    fogColor = Hex("5E2C26"), fogDensity = 0.0055f,
                    cloudLit = Hex("A0402A"), cloudShadow = Hex("160A16"), cloudRim = new Color(2.6f, 0.9f, 0.35f), cloudCoverage = 0.82f,
                    starVisibility = 0.05f },
                new SkyKeyframe {
                    name = "Dusk", hour = 19.4f,
                    zenith = Hex("0D0E1C"), horizon = Hex("3B2234"), ground = Hex("0A080C"), horizonGlow = new Color(0.8f, 0.2f, 0.35f, 0.45f),
                    sunDiscColor = Color.black, sunLightColor = Hex("6A3A5A"), sunLightIntensity = 0f,
                    moonLightColor = Hex("7682A8"), moonLightIntensity = 0.18f,
                    ambientSky = Hex("221A2E"), ambientEquator = Hex("24161E"), ambientGround = Hex("0A080A"),
                    fogColor = Hex("261A26"), fogDensity = 0.0065f,
                    cloudLit = Hex("2E1E32"), cloudShadow = Hex("07050A"), cloudRim = Hex("8A5078"), cloudCoverage = 0.7f,
                    starVisibility = 0.6f },
                new SkyKeyframe {
                    name = "Nightfall", hour = 20.8f,
                    zenith = Hex("06070D"), horizon = Hex("1A1826"), ground = Hex("06060A"), horizonGlow = new Color(0.3f, 0.1f, 0.25f, 0.2f),
                    sunDiscColor = Color.black, sunLightColor = Hex("3A4258"), sunLightIntensity = 0f,
                    moonLightColor = Hex("7682A8"), moonLightIntensity = 0.28f,
                    ambientSky = Hex("1A1C2C"), ambientEquator = Hex("121219"), ambientGround = Hex("07070A"),
                    fogColor = Hex("15141E"), fogDensity = 0.0065f,
                    cloudLit = Hex("1A1C2A"), cloudShadow = Hex("040407"), cloudRim = Hex("566088"), cloudCoverage = 0.68f,
                    starVisibility = 0.95f },
            };
            ditherStrength = 0.55f;
            cloudSharpness = 2.6f;
            cloudDarkness = 1.3f;
            cloudRimStrength = 0.55f;
            cloudDomeCurve = 0.14f;
            moonSizeDegrees = 6f;
            highLayer = new CloudLayerSettings { scale = 0.16f, speed = 0.45f, coverageBias = -0.1f, opacity = 0.6f };
            midLayer = new CloudLayerSettings { scale = 0.3f, speed = 1.0f, coverageBias = 0f, opacity = 0.9f };
            lowLayer = new CloudLayerSettings { scale = 0.55f, speed = 1.8f, coverageBias = -0.04f, opacity = 0.95f };
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }
    }
}
