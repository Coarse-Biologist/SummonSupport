using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SummonSupport.Sky.Editor
{
    /// <summary>Menu items that bake the sky's noise textures and drop a ready-made Sky Cycle rig into the open scene.</summary>
    public static class SkyCycleSetup
    {
        const string Root = "Assets/SkyCycle";
        const string NoisePath = Root + "/Textures/SkyNoise.png";
        const string CookiePath = Root + "/Textures/CloudShadowCookie.png";
        const string MaterialPath = Root + "/Materials/OminousPixelSky.mat";
        const string ProfilePath = Root + "/Profiles/OminousSky.asset";
        const string ShaderName = "SummonSupport/Sky/OminousPixelSky";

        [MenuItem("Tools/Sky Cycle/Create Sky Cycle Rig In Scene")]
        public static void CreateRig()
        {
            var existing = Object.FindFirstObjectByType<SkyCycleController>();
            if (existing != null)
            {
                Selection.activeObject = existing.gameObject;
                Debug.Log("[SkyCycle] Scene already has a Sky Cycle rig; selected it.", existing);
                return;
            }

            EnsureAssets(out var noise, out var cookie, out var mat, out var profile);

            var rig = new GameObject("Sky Cycle");
            Undo.RegisterCreatedObjectUndo(rig, "Create Sky Cycle Rig");

            Light sun = CreateDirectional("Sun", rig.transform, new Color(0.85f, 0.85f, 0.8f), LightShadows.Soft);
            Light moon = CreateDirectional("Moon", rig.transform, new Color(0.55f, 0.62f, 0.8f), LightShadows.None);

            var c = rig.AddComponent<SkyCycleController>();
            c.profile = profile;
            c.skyMaterial = mat;
            c.noiseTexture = noise;
            c.cloudShadowCookie = cookie;
            c.sunLight = sun;
            c.moonLight = moon;

            RenderSettings.skybox = mat;
            RenderSettings.fog = true;
            c.enabled = false; c.enabled = true; // re-run OnEnable now that references are assigned

            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional && l != sun && l != moon && l.enabled && l.lightmapBakeType != LightmapBakeType.Baked)
                    Debug.LogWarning($"[SkyCycle] '{l.name}' is another realtime directional light and will fight the cycle. Disable it or set it to Baked.", l);
            }

            Selection.activeObject = rig;
            EditorSceneManager.MarkSceneDirty(rig.scene);
            Debug.Log("[SkyCycle] Rig created. Tweak the look in " + ProfilePath + ", scrub time on the Sky Cycle object.");
        }

        [MenuItem("Tools/Sky Cycle/Rebake Noise Textures")]
        public static void RebakeTextures()
        {
            BakeNoise(NoisePath);
            BakeCookie(CookiePath);
            AssetDatabase.Refresh();
            ConfigureImporters();
        }

        static Light CreateDirectional(string name, Transform parent, Color color, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.shadows = shadows;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            if (go.GetComponent<UniversalAdditionalLightData>() == null) go.AddComponent<UniversalAdditionalLightData>();
            return l;
        }

        public static void EnsureAssets(out Texture2D noise, out Texture2D cookie, out Material mat, out SkyCycleProfile profile)
        {
            Directory.CreateDirectory(Root + "/Textures");
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Profiles");

            bool baked = false;
            if (!File.Exists(NoisePath)) { BakeNoise(NoisePath); baked = true; }
            if (!File.Exists(CookiePath)) { BakeCookie(CookiePath); baked = true; }
            if (baked) { AssetDatabase.Refresh(); ConfigureImporters(); }

            noise = AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
            cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(CookiePath);

            mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find(ShaderName)) { name = "OminousPixelSky" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }

            profile = AssetDatabase.LoadAssetAtPath<SkyCycleProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<SkyCycleProfile>();
                profile.LoadOminousDefaults();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            AssetDatabase.SaveAssets();
        }

        static void ConfigureImporters()
        {
            Configure(NoisePath, true);
            Configure(CookiePath, false);
        }

        static void Configure(string path, bool alpha)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = !alpha;                 // sky samples LOD0 explicitly; cookie benefits from mips
            ti.textureCompression = TextureImporterCompression.Uncompressed; // noise compresses badly, and it is small
            ti.SaveAndReimport();
        }

        // ---------------- Procedural tileable noise ----------------

        const int Size = 256;

        static void BakeNoise(string path)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (float)x / Size, v = (float)y / Size;
                float r = Fbm(u, v, 4, 5, 11);                 // big billows
                float g = Fbm(u, v, 8, 4, 23);                 // mid detail
                float b = 1f - Worley(u, v, 8, 37);             // cellular puffs / moon craters
                float a = Fbm(u, v, 24, 3, 51);                 // fine erosion
                px[y * Size + x] = new Color(Contrast(r), Contrast(g), b, Contrast(a));
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static void BakeCookie(string path)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (float)x / Size, v = (float)y / Size;
                float n = Contrast(Fbm(u, v, 3, 5, 77));
                float shadow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.62f, n));
                // Quantise to 4 levels for pixel-art shadow edges; never fully black.
                shadow = Mathf.Round(shadow * 3f) / 3f;
                float lightVal = Mathf.Lerp(1f, 0.38f, shadow);
                px[y * Size + x] = new Color(lightVal, lightVal, lightVal, 1f);
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static float Contrast(float n) => Mathf.Clamp01((n - 0.5f) * 1.6f + 0.5f);

        static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int p = period << o;
                sum += Perlin(u * p, v * p, p, seed + o * 101) * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return Mathf.Clamp01(sum / norm * 0.5f + 0.5f);
        }

        static float Perlin(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            float a = Grad(x0, y0, period, seed, fx, fy);
            float b = Grad(x0 + 1, y0, period, seed, fx - 1, fy);
            float c = Grad(x0, y0 + 1, period, seed, fx, fy - 1);
            float d = Grad(x0 + 1, y0 + 1, period, seed, fx - 1, fy - 1);
            float sx = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            float sy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy) * 1.41f;
        }

        static float Grad(int ix, int iy, int period, int seed, float dx, float dy)
        {
            uint h = Hash((uint)Mod(ix, period), (uint)Mod(iy, period), (uint)seed);
            float ang = (h & 0xFFFF) / 65535f * Mathf.PI * 2f;
            return Mathf.Cos(ang) * dx + Mathf.Sin(ang) * dy;
        }

        static float Worley(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float best = 10f;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int gx = cx + i, gy = cy + j;
                uint h = Hash((uint)Mod(gx, period), (uint)Mod(gy, period), (uint)seed);
                float px = gx + (h & 0xFF) / 255f;
                float py = gy + ((h >> 8) & 0xFF) / 255f;
                float d = (px - x) * (px - x) + (py - y) * (py - y);
                if (d < best) best = d;
            }
            return Mathf.Clamp01(Mathf.Sqrt(best));
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        static uint Hash(uint x, uint y, uint s)
        {
            uint h = x * 374761393u + y * 668265263u + s * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }
}
