using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SummonSupport.Sky
{
    public enum SkyPhase { Night, Sunrise, Day, Sunset }

    /// <summary>
    /// Drives the day/night cycle: time of day, sun & moon lights, ambient, fog, the skybox shader
    /// globals, scrolling cloud shadows and lightning flashes.
    ///
    /// Performance notes:
    ///  - All per-frame work is a handful of Shader.SetGlobal calls and RenderSettings writes; no allocations.
    ///  - Ambient uses Trilight mode (no skybox probe re-bakes / DynamicGI.UpdateEnvironment).
    ///  - Only one directional light is enabled at a time (sun by day, moon by night) so URP only
    ///    ever processes one main light.
    ///  - In Edit mode, RenderSettings/lights are only touched when the inspector changes, so the
    ///    scene does not get dirtied every frame.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class SkyCycleController : MonoBehaviour
    {
        public static SkyCycleController Instance { get; private set; }

        [Header("Setup")]
        public SkyCycleProfile profile;
        [Tooltip("Material using SummonSupport/Sky/OminousPixelSky. Assigned to RenderSettings.skybox on enable.")]
        public Material skyMaterial;
        [Tooltip("RGBA tileable noise used for clouds, nebula and moon craters.")]
        public Texture2D noiseTexture;
        [Tooltip("Greyscale cookie projected by the sun light to make scrolling cloud shadows on the ground.")]
        public Texture cloudShadowCookie;
        public Light sunLight;
        public Light moonLight;

        [Header("Time")]
        [Range(0f, 24f)] public float timeOfDay = 9f;
        public bool autoAdvance = true;
        [Tooltip("Real-time minutes for one full 24h cycle.")]
        [Min(0.1f)] public float dayLengthMinutes = 15f;
        [Tooltip("Extra multiplier for night length. >1 makes nights pass faster.")]
        [Min(0.1f)] public float nightSpeedMultiplier = 1.4f;

        [Header("Orbit")]
        [Tooltip("Compass direction the sun rises from (degrees around world up).")]
        [Range(-180f, 180f)] public float orbitYaw = 20f;
        [Tooltip("Tilts the sun's path; 0 = passes straight overhead.")]
        [Range(0f, 70f)] public float orbitTilt = 30f;
        [Tooltip("0 = new moon, 0.5 = full, 1 = new again.")]
        [Range(0f, 1f)] public float moonPhase = 0.42f;
        [Tooltip("If > 0, the moon phase advances by 1/days each in-game day.")]
        public float moonCycleDays = 0f;

        [Header("Overrides (multiply / add on top of the profile)")]
        [Range(-1f, 1f)] public float coverageOffset = 0f;
        [Range(0f, 2f)] public float saturation = 1f;
        public Color tint = Color.white;
        [Range(0f, 2f)] public float lightIntensityMultiplier = 1f;

        [Header("What this controller owns")]
        public bool controlLights = true;
        public bool controlAmbient = true;
        public bool controlFog = true;
        public bool cloudShadows = true;
        public bool lightning = true;

        [Header("Events")]
        public SkyPhaseEvent onPhaseChanged = new SkyPhaseEvent();
        /// <summary>C# event for code listeners (fires with the new phase).</summary>
        public event Action<SkyPhase> PhaseChanged;

        [Serializable] public class SkyPhaseEvent : UnityEvent<SkyPhase> { }

        public SkyPhase CurrentPhase { get; private set; } = SkyPhase.Day;
        /// <summary>Elevation of the sun above the horizon in degrees (negative = below).</summary>
        public float SunElevation { get; private set; }
        public float NormalizedTime => timeOfDay / 24f;
        public bool IsNight => CurrentPhase == SkyPhase.Night;
        /// <summary>Evaluated palette for the current frame. Read-only for listeners (e.g. tinting UI, VFX).</summary>
        public SkyKeyframe Current => _current;

        readonly SkyKeyframe _current = new SkyKeyframe();
        float _cloudTime;
        float _lightningValue;
        float _nextLightning = 10f;
        float _lightningT = -1f;
        Vector3 _lightningDir = Vector3.forward;
        bool _phaseInitialised;
        UniversalAdditionalLightData _sunLightData;

        #region Shader IDs
        static readonly int ID_Zenith = Shader.PropertyToID("_Sky_Zenith");
        static readonly int ID_Horizon = Shader.PropertyToID("_Sky_Horizon");
        static readonly int ID_Ground = Shader.PropertyToID("_Sky_Ground");
        static readonly int ID_Glow = Shader.PropertyToID("_Sky_Glow");
        static readonly int ID_GradientParams = Shader.PropertyToID("_Sky_GradientParams");
        static readonly int ID_SunDir = Shader.PropertyToID("_Sky_SunDir");
        static readonly int ID_SunColor = Shader.PropertyToID("_Sky_SunColor");
        static readonly int ID_SunParams = Shader.PropertyToID("_Sky_SunParams");
        static readonly int ID_MoonDir = Shader.PropertyToID("_Sky_MoonDir");
        static readonly int ID_MoonColor = Shader.PropertyToID("_Sky_MoonColor");
        static readonly int ID_MoonParams = Shader.PropertyToID("_Sky_MoonParams");
        static readonly int ID_MoonRight = Shader.PropertyToID("_Sky_MoonRight");
        static readonly int ID_MoonUp = Shader.PropertyToID("_Sky_MoonUp");
        static readonly int ID_StarParams = Shader.PropertyToID("_Sky_StarParams");
        static readonly int ID_StarColor = Shader.PropertyToID("_Sky_StarColor");
        static readonly int ID_StarRotation = Shader.PropertyToID("_Sky_StarRotation");
        static readonly int ID_Nebula = Shader.PropertyToID("_Sky_Nebula");
        static readonly int ID_NoiseTex = Shader.PropertyToID("_Sky_NoiseTex");
        static readonly int ID_CloudLit = Shader.PropertyToID("_Sky_CloudLit");
        static readonly int ID_CloudShadow = Shader.PropertyToID("_Sky_CloudShadow");
        static readonly int ID_CloudRim = Shader.PropertyToID("_Sky_CloudRim");
        static readonly int ID_CloudParams = Shader.PropertyToID("_Sky_CloudParams");
        static readonly int ID_CloudLightDir = Shader.PropertyToID("_Sky_CloudLightDir");
        static readonly int ID_Wind = Shader.PropertyToID("_Sky_Wind");
        static readonly int ID_Layer0 = Shader.PropertyToID("_Sky_Layer0");
        static readonly int ID_Layer1 = Shader.PropertyToID("_Sky_Layer1");
        static readonly int ID_Layer2 = Shader.PropertyToID("_Sky_Layer2");
        static readonly int ID_Lightning = Shader.PropertyToID("_Sky_Lightning");
        static readonly int ID_LightningColor = Shader.PropertyToID("_Sky_LightningColor");
        static readonly int ID_PixelParams = Shader.PropertyToID("_Sky_PixelParams");
        #endregion

        void OnEnable()
        {
            Instance = this;
            if (skyMaterial != null) RenderSettings.skybox = skyMaterial;
            if (sunLight != null) _sunLightData = sunLight.GetComponent<UniversalAdditionalLightData>();
            _phaseInitialised = false;
            ScheduleLightning();
            Apply(true);
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void OnValidate()
        {
            if (isActiveAndEnabled) Apply(true);
        }

        void Update()
        {
            float dt = Application.isPlaying ? Time.deltaTime : 0f;

            if (Application.isPlaying && autoAdvance && dayLengthMinutes > 0f)
            {
                float hoursPerSecond = 24f / (dayLengthMinutes * 60f);
                if (CurrentPhase == SkyPhase.Night) hoursPerSecond *= nightSpeedMultiplier;
                float before = timeOfDay;
                timeOfDay += hoursPerSecond * dt;
                if (timeOfDay >= 24f)
                {
                    timeOfDay -= 24f;
                    if (moonCycleDays > 0f) moonPhase = Mathf.Repeat(moonPhase + 1f / moonCycleDays, 1f);
                }
                else if (before < 0f) timeOfDay = Mathf.Repeat(timeOfDay, 24f);
            }

            if (profile != null)
            {
                // Cloud drift accumulates so changing wind speed never makes clouds jump.
                _cloudTime += (Application.isPlaying ? dt : Time.unscaledDeltaTime) * profile.windSpeed * 60f;
                if (_cloudTime > 10000f) _cloudTime -= 10000f; // keep float precision; noise tiles at integer UVs
            }

            if (Application.isPlaying) UpdateLightning(dt);

            // In edit mode only push shader globals every frame (cheap, never dirties the scene).
            Apply(Application.isPlaying);
        }

        /// <summary>Jump to an hour (0-24). Use this from a network sync, cutscene or debug menu.</summary>
        public void SetTime(float hour)
        {
            timeOfDay = Mathf.Repeat(hour, 24f);
            Apply(true);
        }

        /// <summary>Force a lightning strike now (e.g. for a boss entrance).</summary>
        public void TriggerLightning()
        {
            _lightningT = 0f;
            float yaw = UnityEngine.Random.Range(0f, 360f) * Mathf.Deg2Rad;
            _lightningDir = new Vector3(Mathf.Sin(yaw), UnityEngine.Random.Range(0.15f, 0.5f), Mathf.Cos(yaw)).normalized;
        }

        void ScheduleLightning()
        {
            if (profile == null) return;
            var r = profile.lightningIntervalSeconds;
            _nextLightning = UnityEngine.Random.Range(Mathf.Min(r.x, r.y), Mathf.Max(r.x, r.y));
        }

        void UpdateLightning(float dt)
        {
            if (profile == null) return;
            bool allowed = lightning && profile.lightningEnabled
                           && _current.cloudCoverage + coverageOffset >= profile.lightningMinCoverage
                           && (!profile.lightningNightOnly || IsNight);

            if (_lightningT < 0f && allowed)
            {
                _nextLightning -= dt;
                if (_nextLightning <= 0f) { TriggerLightning(); ScheduleLightning(); }
            }

            if (_lightningT >= 0f)
            {
                _lightningT += dt;
                // Two-stroke flicker: quick flash, dip, stronger return stroke, fade.
                float t = _lightningT;
                _lightningValue = t < 0.06f ? t / 0.06f
                                : t < 0.12f ? Mathf.Lerp(1f, 0.15f, (t - 0.06f) / 0.06f)
                                : t < 0.17f ? Mathf.Lerp(0.15f, 1f, (t - 0.12f) / 0.05f)
                                : t < 0.6f ? Mathf.Lerp(1f, 0f, (t - 0.17f) / 0.43f)
                                : 0f;
                if (t >= 0.6f) _lightningT = -1f;
            }
            else _lightningValue = 0f;
        }

        /// <param name="touchSceneState">When false, only shader globals are written (safe every frame in Edit mode).</param>
        public void Apply(bool touchSceneState)
        {
            if (profile == null || profile.keyframes == null || profile.keyframes.Count == 0) return;

            profile.Evaluate(timeOfDay, _current);
            ApplyOverrides(_current);

            // ---- Orbit ----
            float angle = timeOfDay / 24f * 360f - 90f;       // 6:00 = 0 deg (rising), 12:00 = 90 deg (overhead)
            Quaternion orbit = Quaternion.Euler(0f, orbitYaw, 0f) * Quaternion.Euler(0f, 0f, orbitTilt);
            Quaternion sunRot = orbit * Quaternion.Euler(angle, 0f, 0f);
            Quaternion moonRot = orbit * Quaternion.Euler(0f, profile.moonOrbitOffset, 0f) * Quaternion.Euler(angle + 180f, 0f, 0f);
            Vector3 sunDir = -(sunRot * Vector3.forward);
            Vector3 moonDir = -(moonRot * Vector3.forward);

            SunElevation = Mathf.Asin(Mathf.Clamp(sunDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float sunVis = Mathf.Clamp01((SunElevation + 2f) / 6f);
            float moonElev = Mathf.Asin(Mathf.Clamp(moonDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float moonVis = Mathf.Clamp01((moonElev + 2f) / 6f) * Mathf.Clamp01(1f - sunVis * 0.85f);

            UpdatePhase();

            // ---- Shader globals ----
            Shader.SetGlobalColor(ID_Zenith, _current.zenith);
            Shader.SetGlobalColor(ID_Horizon, _current.horizon);
            Shader.SetGlobalColor(ID_Ground, _current.ground);
            Shader.SetGlobalVector(ID_Glow, _current.horizonGlow);
            Shader.SetGlobalVector(ID_GradientParams, new Vector4(profile.zenithExponent, profile.glowFalloff, profile.glowHeight, profile.horizonHaze));

            Shader.SetGlobalVector(ID_SunDir, new Vector4(sunDir.x, sunDir.y, sunDir.z, sunVis));
            Shader.SetGlobalVector(ID_SunColor, _current.sunDiscColor);
            Shader.SetGlobalVector(ID_SunParams, new Vector4(Mathf.Cos(profile.sunSizeDegrees * 0.5f * Mathf.Deg2Rad), profile.sunHaloPower, profile.sunHaloStrength, 0f));

            Vector3 moonRight = Vector3.Cross(Vector3.up, moonDir);
            if (moonRight.sqrMagnitude < 1e-4f) moonRight = Vector3.right;
            moonRight.Normalize();
            // Point the lit side of the moon toward the sun for believable phases.
            Vector3 toSun = Vector3.ProjectOnPlane(sunDir, moonDir);
            if (toSun.sqrMagnitude > 1e-4f) moonRight = -toSun.normalized;
            Vector3 moonUp = Vector3.Cross(moonDir, moonRight).normalized;
            Shader.SetGlobalVector(ID_MoonDir, new Vector4(moonDir.x, moonDir.y, moonDir.z, moonVis));
            Shader.SetGlobalVector(ID_MoonColor, profile.moonColor);
            Shader.SetGlobalVector(ID_MoonParams, new Vector4(Mathf.Sin(profile.moonSizeDegrees * 0.5f * Mathf.Deg2Rad), moonPhase, profile.moonGlowPower, profile.moonGlowStrength));
            Shader.SetGlobalVector(ID_MoonRight, moonRight);
            Shader.SetGlobalVector(ID_MoonUp, moonUp);

            Shader.SetGlobalVector(ID_StarParams, new Vector4(_current.starVisibility, profile.starDensity, profile.starThreshold, profile.starTwinkleSpeed));
            Shader.SetGlobalVector(ID_StarColor, profile.starColor);
            // Stars wheel around the same axis as the sun.
            Shader.SetGlobalMatrix(ID_StarRotation, Matrix4x4.Rotate(Quaternion.Inverse(sunRot) * orbit));
            Shader.SetGlobalVector(ID_Nebula, profile.nebulaColor);

            if (noiseTexture != null) Shader.SetGlobalTexture(ID_NoiseTex, noiseTexture);
            Shader.SetGlobalColor(ID_CloudLit, _current.cloudLit);
            Shader.SetGlobalColor(ID_CloudShadow, _current.cloudShadow);
            Vector4 rim = _current.cloudRim; rim.w = profile.cloudRimStrength;
            Shader.SetGlobalVector(ID_CloudRim, rim);
            float coverage = Mathf.Clamp01(_current.cloudCoverage + coverageOffset);
            Shader.SetGlobalVector(ID_CloudParams, new Vector4(coverage, profile.cloudSharpness, profile.cloudDarkness, profile.cloudHorizonBlend));
            Vector3 cloudLight = sunVis > 0.05f || moonVis < 0.05f ? sunDir : moonDir;
            Shader.SetGlobalVector(ID_CloudLightDir, new Vector4(cloudLight.x, cloudLight.y, cloudLight.z, profile.cloudLightStep));
            Vector2 wind = profile.windDirection.sqrMagnitude > 1e-6f ? profile.windDirection.normalized : Vector2.right;
            Shader.SetGlobalVector(ID_Wind, new Vector4(wind.x, wind.y, _cloudTime * 0.01f, profile.cloudDomeCurve));
            Shader.SetGlobalVector(ID_Layer0, profile.highLayer.Pack());
            Shader.SetGlobalVector(ID_Layer1, profile.midLayer.Pack());
            Shader.SetGlobalVector(ID_Layer2, profile.lowLayer.Pack());

            Shader.SetGlobalVector(ID_Lightning, new Vector4(_lightningDir.x, _lightningDir.y, _lightningDir.z, _lightningValue));
            Shader.SetGlobalVector(ID_LightningColor, profile.lightningColor);
            Shader.SetGlobalVector(ID_PixelParams, new Vector4(profile.skyPixelResolution, profile.colorSteps, profile.ditherStrength, profile.exposure));

            // Cloud shadow drift is pure transform data, safe to update every frame.
            if (cloudShadows && _sunLightData != null && profile.cloudShadowTileSize.x > 0f)
            {
                Vector2 offset = wind * (_cloudTime * 0.01f * profile.cloudShadowSpeed);
                _sunLightData.lightCookieOffset = offset;
            }

            if (!touchSceneState) return;

            // ---- Lights ----
            if (controlLights)
            {
                float flash = _lightningValue * profile.lightningLightBoost;
                if (sunLight != null)
                {
                    sunLight.transform.rotation = sunRot;
                    sunLight.color = _current.sunLightColor;
                    sunLight.intensity = _current.sunLightIntensity * sunVis * lightIntensityMultiplier;
                }
                if (moonLight != null)
                {
                    moonLight.transform.rotation = moonRot;
                    moonLight.color = _current.moonLightColor;
                    moonLight.intensity = _current.moonLightIntensity * moonVis * lightIntensityMultiplier;
                }
                // Only one directional light active => URP keeps a single main light (cheapest path).
                bool sunMain = sunLight != null && (moonLight == null || sunLight.intensity >= moonLight.intensity);
                Light main = sunMain ? sunLight : moonLight;
                Light other = sunMain ? moonLight : sunLight;
                if (main != null)
                {
                    main.enabled = true;
                    if (flash > 0f) { main.intensity += flash; main.color = Color.Lerp(main.color, profile.lightningColor, Mathf.Clamp01(_lightningValue)); }
                    RenderSettings.sun = main;
                }
                if (other != null) other.enabled = false;
            }

            if (sunLight != null)
            {
                Texture wanted = cloudShadows ? cloudShadowCookie : null;
                if (sunLight.cookie != wanted) sunLight.cookie = wanted;
                if (_sunLightData != null) _sunLightData.lightCookieSize = profile.cloudShadowTileSize;
            }

            if (controlAmbient)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                float boost = 1f + _lightningValue * 0.6f;
                RenderSettings.ambientSkyColor = _current.ambientSky * boost;
                RenderSettings.ambientEquatorColor = _current.ambientEquator * boost;
                RenderSettings.ambientGroundColor = _current.ambientGround;
            }

            if (controlFog)
            {
                RenderSettings.fogColor = _current.fogColor;
                if (RenderSettings.fogMode != FogMode.Linear) RenderSettings.fogDensity = _current.fogDensity;
            }
        }

        void ApplyOverrides(SkyKeyframe k)
        {
            if (Mathf.Approximately(saturation, 1f) && tint == Color.white) return;
            k.zenith = Grade(k.zenith); k.horizon = Grade(k.horizon); k.ground = Grade(k.ground);
            k.horizonGlow = Grade(k.horizonGlow); k.sunDiscColor = Grade(k.sunDiscColor);
            k.sunLightColor = Grade(k.sunLightColor); k.moonLightColor = Grade(k.moonLightColor);
            k.ambientSky = Grade(k.ambientSky); k.ambientEquator = Grade(k.ambientEquator); k.ambientGround = Grade(k.ambientGround);
            k.fogColor = Grade(k.fogColor); k.cloudLit = Grade(k.cloudLit); k.cloudShadow = Grade(k.cloudShadow); k.cloudRim = Grade(k.cloudRim);
        }

        Color Grade(Color c)
        {
            float a = c.a;
            float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            Color g = Color.LerpUnclamped(new Color(lum, lum, lum), c, saturation) * tint;
            g.a = a;
            return g;
        }

        void UpdatePhase()
        {
            bool morning = timeOfDay < 12f;
            SkyPhase phase = SunElevation < -6f ? SkyPhase.Night
                           : SunElevation < 10f ? (morning ? SkyPhase.Sunrise : SkyPhase.Sunset)
                           : SkyPhase.Day;
            if (!_phaseInitialised) { CurrentPhase = phase; _phaseInitialised = true; return; }
            if (phase == CurrentPhase) return;
            CurrentPhase = phase;
            if (!Application.isPlaying) return;
            onPhaseChanged?.Invoke(phase);
            PhaseChanged?.Invoke(phase);
        }
    }
}
