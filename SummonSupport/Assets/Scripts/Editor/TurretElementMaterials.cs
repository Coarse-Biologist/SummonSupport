using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Element-colored materials for turrets baked in Grayscale mode by the Blender turret baker
/// (Tools/Blender/summonsupport_turret_baker.py), whose pattern texture holds:
///   R = position on the element's gradient, G = tone (white Bright, black Dark), B = glow.
///
/// A Gradient can't be a material property, so each element's gradient from the GradientLibraryAsset is baked into a
/// small ramp texture (Ramps/Ramp_Element.png) that the TurretGradient shader graph looks up with R.
///
/// Materials, per turret model (folder named after the model):
///   M_Model_Pattern.mat: parent; holds the pattern and the shared look (bright/dark/glow intensity, smoothness).
///   M_Model_Element.mat: Material Variant of it that only swaps the ramp, so tuning the parent tunes every element.
///
/// Color variants (any turret, e.g. one whose tank contents change color per element):
///   M_Turret_Material.mat: copy of a material stored inside the model file (such a material can't be a parent).
///   M_Turret_Material_Element.mat: Material Variant that only overrides the color (and glow) with the element color (ColorChanger).
///
/// Used by TurretFromMeshSetup. Menu: SummonSupport > Turrets > Update Element Ramps (after editing gradients).
/// </summary>
public static class TurretElementMaterials
{
    public const string MaterialsFolder = "Assets/Material/Turrets";
    private const string RampsFolder = MaterialsFolder + "/Ramps";
    private const string ShaderName = "SummonSupport/TurretGradient";
    private const string PatternSuffix = "_Pattern";
    private const int RampWidth = 256;

    private static readonly int PatternMapId = Shader.PropertyToID("_PatternMap");
    private static readonly int RampMapId = Shader.PropertyToID("_RampMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    /// <summary>
    /// One color for the element: ColorChanger's element color. (Not a gradient sample: several element gradients,
    /// e.g. Acid, Virus and Water, start and end on the same colors, so their variants would look the same.)
    /// </summary>
    public static Color GetElementColor(Element element)
    {
        Color color = ColorChanger.GetColorFromElementDict(element);
        color.a = 1f;
        return color;
    }

    /// <summary>
    /// The parent material of a turret's color variants: the material itself if it is a .mat asset, else (a material
    /// stored inside the model file, which can't be a parent) a copy of it, made once in the turret's folder.
    /// The source turret should use this parent too, so its own color is edited in the same place.
    /// </summary>
    public static Material GetColorVariantParent(Material source, string turretName)
    {
        if (AssetDatabase.GetAssetPath(source).EndsWith(".mat")) return source;
        string folder = $"{MaterialsFolder}/{turretName}";
        EnsureFolder(folder);
        return LoadOrCreate($"{folder}/M_{turretName}_{source.name}.mat", () => new Material(source), out _);
    }

    /// <summary>
    /// The element's version of one of a turret's materials, in the turret's folder: a Material Variant of
    /// <see cref="GetColorVariantParent"/> whose only overrides are its color and glow, so everything else follows the
    /// parent. The element color and glow are set when it is made; after that its colors are yours to tune (running the
    /// tool again keeps them).
    /// </summary>
    /// <param name="glow">0 for no emission; otherwise the element color is also emitted at this strength.</param>
    public static Material GetColorVariantMaterial(Material source, string turretName, Element element, float glow)
    {
        Material parent = GetColorVariantParent(source, turretName);
        string prefix = $"M_{turretName}_";
        string baseName = parent.name.StartsWith(prefix) ? parent.name.Substring(prefix.Length) : parent.name;
        Material variant = LoadOrCreate($"{MaterialsFolder}/{turretName}/M_{turretName}_{baseName}_{element}.mat",
            () => new Material(parent) { parent = parent }, out bool created);
        if (variant.parent != parent)
        {
            variant.parent = parent;
            EditorUtility.SetDirty(variant);
        }
        if (!created) return variant;

        Color color = GetElementColor(element);
        if (variant.HasProperty(BaseColorId))
        {
            color.a = parent.GetColor(BaseColorId).a;
            variant.SetColor(BaseColorId, color);
        }
        if (variant.HasProperty(EmissionColorId))
        {
            if (glow > 0f)
            {
                variant.EnableKeyword("_EMISSION");
                variant.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                variant.SetColor(EmissionColorId, new Color(color.r * glow, color.g * glow, color.b * glow, 1f));
            }
            else if (variant.IsPropertyOverriden(EmissionColorId))
            {
                variant.RevertPropertyOverride(EmissionColorId);
                if (!parent.IsKeywordEnabled("_EMISSION")) variant.DisableKeyword("_EMISSION");
            }
        }
        EditorUtility.SetDirty(variant);
        return variant;
    }

    [MenuItem("SummonSupport/Turrets/Update Element Ramps")]
    private static void UpdateAllRamps()
    {
        GradientLibraryAsset library = FindGradientLibrary();
        if (library == null)
        {
            Debug.LogError("No GradientLibraryAsset found.");
            return;
        }
        int count = 0;
        foreach (GradientLibraryAsset.Entry entry in library.entries)
            if (entry.gradient != null && GetRamp(library, entry.Element) != null) count++;
        Debug.Log($"Updated {count} turret element ramp(s) in {RampsFolder}.");
    }

    /// <summary>The pattern texture the model's renderers use (a texture whose name ends in _Pattern), or null.</summary>
    public static Texture2D FindPattern(GameObject model)
    {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            foreach (Material material in renderer.sharedMaterials)
                if (material != null && material.mainTexture is Texture2D texture && texture.name.EndsWith(PatternSuffix))
                    return texture;
        return null;
    }

    /// <summary>
    /// The element's variant material for a model's pattern texture, created or updated (with its parent and ramp).
    /// Null, with the reason, if the element has no gradient or the shader is missing.
    /// </summary>
    public static Material GetElementMaterial(Texture2D pattern, Element element, out string problem)
    {
        problem = null;
        GradientLibraryAsset library = FindGradientLibrary();
        Texture2D ramp = library != null ? GetRamp(library, element) : null;
        if (ramp == null)
        {
            problem = $"No gradient for {element} in the GradientLibraryAsset.";
            return null;
        }
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            problem = $"Shader {ShaderName} not found.";
            return null;
        }

        string modelName = pattern.name.Substring(0, pattern.name.Length - PatternSuffix.Length);
        string folder = $"{MaterialsFolder}/{modelName}";
        EnsureFolder(folder);

        MakeLinear(pattern);
        Material parent = LoadOrCreate($"{folder}/M_{modelName}_Pattern.mat", () => new Material(shader));
        if (parent.shader != shader) parent.shader = shader;
        if (parent.GetTexture(PatternMapId) != pattern)
        {
            parent.SetTexture(PatternMapId, pattern);
            EditorUtility.SetDirty(parent);
        }

        // Made as a copy of the parent so it starts with no overrides; the pattern must always come from the parent.
        Material variant = LoadOrCreate($"{folder}/M_{modelName}_{element}.mat", () => new Material(parent) { parent = parent });
        if (variant.parent != parent) variant.parent = parent;
        if (variant.IsPropertyOverriden(PatternMapId))
        {
            variant.RevertPropertyOverride(PatternMapId);
            EditorUtility.SetDirty(variant);
        }
        if (variant.GetTexture(RampMapId) != ramp)
        {
            variant.SetTexture(RampMapId, ramp);
            EditorUtility.SetDirty(variant);
        }
        return variant;
    }

    /// <summary>The element's ramp texture, rewritten when its gradient changed; null if it has no gradient.</summary>
    private static Texture2D GetRamp(GradientLibraryAsset library, Element element)
    {
        Gradient gradient = library.GetGradientByElement(element);
        if (gradient == null) return null;

        var pixels = new Color32[RampWidth];
        for (int x = 0; x < RampWidth; x++)
        {
            Color color = gradient.Evaluate(x / (RampWidth - 1f));
            color.a = 1f;
            pixels[x] = color;
        }
        var texture = new Texture2D(RampWidth, 1, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        byte[] png = texture.EncodeToPNG();
        Object.DestroyImmediate(texture);

        EnsureFolder(RampsFolder);
        string path = $"{RampsFolder}/Ramp_{element}.png";
        bool exists = File.Exists(path);
        if (!exists || !File.ReadAllBytes(path).SequenceEqual(png))
        {
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }
        if (!exists)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // The pattern holds data, not colors: sampled as-is.
    private static void MakeLinear(Texture2D pattern)
    {
        var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(pattern)) as TextureImporter;
        if (importer == null || !importer.sRGBTexture) return;
        importer.sRGBTexture = false;
        importer.SaveAndReimport();
    }

    private static Material LoadOrCreate(string path, System.Func<Material> create) => LoadOrCreate(path, create, out _);

    private static Material LoadOrCreate(string path, System.Func<Material> create, out bool created)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        created = material == null;
        if (!created) return material;
        material = create();
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GradientLibraryAsset FindGradientLibrary()
    {
        SetupManager setup = Object.FindFirstObjectByType<SetupManager>(FindObjectsInactive.Include);
        if (setup != null && setup.colorGradientLibrary != null) return setup.colorGradientLibrary;
        string[] guids = AssetDatabase.FindAssets($"t:{nameof(GradientLibraryAsset)}");
        return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<GradientLibraryAsset>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
