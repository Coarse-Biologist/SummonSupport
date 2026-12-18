using UnityEngine;

/// <summary>
/// The look of an egg a brood laid (see StatusEffectHandler.ShowEgg): it takes its element's colours, grows in as it is
/// laid and wobbles more and more until it hatches. Only a visual: the host hatches the hatchling where it lies.
/// A renderer whose material uses the ElementalNoiseTint shader (the hatchling body egg) takes the element's whole
/// gradient from the library, through the same shared materials that tint minions; any other renderer takes the
/// element's colour.
/// </summary>
public class HatchlingEgg : MonoBehaviour
{
    [SerializeField, Tooltip("Renderers tinted with the element's colour. Empty: every renderer of the egg.")]
    private Renderer[] tinted;
    [SerializeField, Tooltip("Where the element gradients come from (the minion library).")]
    private ElementalVisualLibrary library;
    [SerializeField, Tooltip("Seconds the egg takes to grow to its full size after it is laid.")]
    private float growSeconds = 0.25f;
    [SerializeField, Tooltip("How far it tilts, in degrees, just before it hatches.")]
    private float wobbleDegrees = 20f;
    [SerializeField, Tooltip("Wobbles per second.")]
    private float wobbleSpeed = 3f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private Vector3 fullScale;
    private Quaternion laidRotation;
    private float laidAt;
    private float hatchSeconds = 1f;

    /// <summary>Takes the element's colours; it hatches after <paramref name="secondsToHatch"/>.</summary>
    public void Begin(Element element, float secondsToHatch)
    {
        hatchSeconds = Mathf.Max(0.01f, secondsToHatch);
        ElementalVisualProfile profile = null;
        if (library != null) library.TryGetProfile(element, out profile);
        Color colour = ColorChanger.GetColorFromElementDict(element);
        MaterialPropertyBlock block = null;
        foreach (Renderer part in tinted != null && tinted.Length > 0 ? tinted : GetComponentsInChildren<Renderer>())
        {
            Material material = part.sharedMaterial;
            if (profile != null && material != null && material.HasProperty(ElementalMaterialCache.RampMapId))
            {
                part.sharedMaterial = ElementalMaterialCache.Get(material, profile, ElementalModel.TintMode.Blend, 1f,
                    library.StrengthSteps, ElementalMaterialCache.PrimaryColorIndex, library.ColorSamples);
                continue;
            }
            block ??= new MaterialPropertyBlock();
            part.GetPropertyBlock(block);
            block.SetColor(BaseColorId, colour);
            block.SetColor(ColorId, colour);
            part.SetPropertyBlock(block);
        }
    }

    void Awake()
    {
        fullScale = transform.localScale;
        laidRotation = transform.rotation;
        laidAt = Time.time;
        transform.localScale = Vector3.zero;
    }

    void Update()
    {
        float age = Time.time - laidAt;
        transform.localScale = fullScale * Mathf.Clamp01(growSeconds > 0f ? age / growSeconds : 1f);
        float tilt = wobbleDegrees * Mathf.Clamp01(age / hatchSeconds) * Mathf.Sin(age * wobbleSpeed * 2f * Mathf.PI);
        transform.rotation = laidRotation * Quaternion.Euler(tilt, 0f, 0f);
    }
}
