using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How a villager looks: a colour for each part of its body and clothes (skin, shirt, hat, pants), and how tall and how
/// broad it is. Each villager's look comes from a seed drawn when its village houses it (VillagerStats.Configure);
/// online the host shares the seed (NetworkCreature), so every machine shows the same villager.
///
/// The parts are found by the names of the model's materials. A recoloured material is made once per material and
/// colour and shared by every villager wearing that colour, so villagers still batch together.
/// </summary>
public class VillagerAppearance : MonoBehaviour
{
    [Serializable]
    private class ColorSlot
    {
        [Tooltip("The name of the model's material this slot recolours (case is ignored), e.g. Skin, shirt, hat, pants.")]
        public string materialName;
        [Tooltip("The colours a villager can have here; each villager gets one of them.")]
        public Color[] colors = new Color[0];
    }

    /// <summary>A size from a least to a greatest value, most often near its middle value.</summary>
    [Serializable]
    private struct SizeRange
    {
        [Min(0.1f)] public float min;
        [Tooltip("The most common size: villagers are more often near it than near the least or the greatest.")]
        [Min(0.1f)] public float mid;
        [Min(0.1f)] public float max;

        public SizeRange(float min, float mid, float max)
        {
            this.min = min;
            this.mid = mid;
            this.max = max;
        }

        public void Validate()
        {
            max = Mathf.Max(max, min);
            mid = Mathf.Clamp(mid, min, max);
        }

        // A triangular distribution: anywhere from min to max, most likely mid.
        public float Draw(System.Random random)
        {
            if (max <= min) return min;
            double u = random.NextDouble();
            double range = max - min;
            return u < (mid - min) / range
                ? (float)(min + Math.Sqrt(u * range * (mid - min)))
                : (float)(max - Math.Sqrt((1 - u) * range * (max - mid)));
        }
    }

    [Tooltip("The model to size: the child holding the villager's mesh. Empty: the first child with a renderer in it.")]
    [SerializeField] private Transform model;

    [Header("Colours")]
    [SerializeField] private ColorSlot[] colorSlots =
    {
        new() { materialName = "Skin", colors = new[] { Hex("F2D3B3"), Hex("E0AC85"), Hex("C68A5E"), Hex("A8693F"), Hex("7C4A2B"), Hex("4E2E1C") } },
        new() { materialName = "shirt", colors = new[] { Hex("D0E797"), Hex("8E3B2E"), Hex("3E5E8C"), Hex("6D7F3A"), Hex("C9B98F"), Hex("7A4E7E"), Hex("D9D2C3"), Hex("4F6B62") } },
        new() { materialName = "hat", colors = new[] { Hex("D9E728"), Hex("7A5230"), Hex("3B3B3B"), Hex("A33B2B"), Hex("C9B07A"), Hex("2F4F3A") } },
        new() { materialName = "pants", colors = new[] { Hex("90682F"), Hex("4A3B2A"), Hex("3A4456"), Hex("5E5A3A"), Hex("6B4B3E"), Hex("2E2E2E") } },
    };

    [Header("Size, times the model's own")]
    [Tooltip("How tall a villager is.")]
    [SerializeField] private SizeRange height = new(0.85f, 1f, 1.15f);
    [Tooltip("How broad (fat) a villager is, across and front to back.")]
    [SerializeField] private SizeRange width = new(0.8f, 1f, 1.35f);

    // Recoloured copies of the model's materials, by material and colour, shared by every villager.
    private static readonly Dictionary<(Material, Color), Material> tinted = new();
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private Renderer[] renderers;
    private Material[][] originalMaterials;
    private Vector3 modelScale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => tinted.Clear();

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
        originalMaterials = new Material[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++) originalMaterials[i] = renderers[i].sharedMaterials;
        if (model == null) model = FindModel();
        if (model != null) modelScale = model.localScale;
    }

    private void OnValidate()
    {
        height.Validate();
        width.Validate();
    }

    private Transform FindModel()
    {
        foreach (Transform child in transform)
            if (child.GetComponentInChildren<Renderer>(true) != null) return child;
        return null;
    }

    /// <summary>Dresses and sizes the villager as the seed says: the same seed always gives the same villager.</summary>
    public void Apply(int seed)
    {
        System.Random random = new(seed);
        Color[] chosen = new Color[colorSlots.Length];
        for (int slot = 0; slot < colorSlots.Length; slot++)
        {
            Color[] colors = colorSlots[slot].colors;
            chosen[slot] = colors.Length > 0 ? colors[random.Next(colors.Length)] : Color.white;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Material[] original = originalMaterials[i];
            Material[] dressed = new Material[original.Length];
            for (int m = 0; m < original.Length; m++)
            {
                int slot = SlotOf(original[m]);
                dressed[m] = slot >= 0 && colorSlots[slot].colors.Length > 0 ? Tinted(original[m], chosen[slot]) : original[m];
            }
            renderers[i].sharedMaterials = dressed;
        }

        if (model != null)
        {
            float broad = width.Draw(random);
            model.localScale = Vector3.Scale(modelScale, new Vector3(broad, height.Draw(random), broad));
        }
    }

    private int SlotOf(Material material)
    {
        if (material == null) return -1;
        for (int slot = 0; slot < colorSlots.Length; slot++)
            if (string.Equals(material.name, colorSlots[slot].materialName, StringComparison.OrdinalIgnoreCase)) return slot;
        return -1;
    }

    private static Material Tinted(Material source, Color color)
    {
        if (tinted.TryGetValue((source, color), out Material material) && material != null) return material;
        material = new Material(source) { name = source.name }; // keeps the name, which finds the part
        material.SetColor(BaseColorId, color);
        tinted[(source, color)] = material;
        return material;
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color color) ? color : Color.white;
}
