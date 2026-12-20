using UnityEngine;

/// <summary>
/// How one element colors a creature: its colors, emission and tint material. One asset per element, shared by
/// every library (see <see cref="ElementalVisualLibrary"/>); the models a body takes on at high affinity are its
/// library's (<see cref="ElementalVisualLibrary.GetElementModel"/>).
/// </summary>
[CreateAssetMenu(fileName = "ElementalVisualProfile", menuName = "Elemental Visuals/Element Profile")]
public class ElementalVisualProfile : ScriptableObject
{
    [field: SerializeField] public Element Element { get; private set; } = Element.None;

    [field: Header("Color")]
    [field: SerializeField, ColorUsage(false, false)] public Color PrimaryColor { get; private set; } = Color.white;

    [field: Tooltip("If on, each tint slot picks a color from the gradient below (the same on every machine), so creatures get some variety. If off, Primary Color is used.")]
    [field: SerializeField] public bool UseColorVariation { get; private set; } = false;

    [field: SerializeField] public Gradient ColorVariation { get; private set; }

    [field: Tooltip("Emission multiplier at the lowest visible affinity.")]
    [field: SerializeField, Min(0)] public float MinEmission { get; private set; } = 0.25f;

    [field: Tooltip("Emission multiplier at full affinity.")]
    [field: SerializeField, Min(0)] public float MaxEmission { get; private set; } = 2f;

    [field: Header("Materials")]
    [field: Tooltip("Material copied onto 'Replace' tint slots. Should support _BaseColor/_EmissionColor (URP Lit does).")]
    [field: SerializeField] public Material TintMaterial { get; private set; }

    /// <summary>
    /// Picks one of <paramref name="sampleCount"/> evenly spaced colors from the variation gradient;
    /// a negative index (<see cref="ElementalMaterialCache.PrimaryColorIndex"/>) gives the primary color.
    /// </summary>
    public Color GetColorSample(int sampleIndex, int sampleCount)
    {
        if (sampleIndex < 0 || !UseColorVariation || ColorVariation == null || sampleCount <= 1) return PrimaryColor;
        float t = sampleIndex / (float)(sampleCount - 1);
        return ColorVariation.Evaluate(t);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Element == Element.None) Debug.LogWarning($"{name}: ElementalVisualProfile has no element set.", this);
    }
#endif
}
