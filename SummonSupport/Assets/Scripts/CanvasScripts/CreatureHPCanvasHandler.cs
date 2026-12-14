using UnityEngine;
using UnityEngine.UI;

public class CreatureHPCanvasHandler : MonoBehaviour, I_ResourceBar
{
    //[field: SerializeField] public Sprite statusEffectSprite;
    // Bars in the HP canvas prefabs: Minion_HP_Canvas (minions, players, turrets) has both; HP_Canvas (enemies) has only HP_Bar.
    private const string HealthBarName = "HP_Bar";
    private const string PowerBarName = "Mana_Bar";
    private const string OvershieldBarName = "Overshield_Bar";
    private static readonly Color OvershieldColor = new(1f, 0.85f, 0.3f, 0.8f);

    private LivingBeing livingBeing;
    private Slider hpSlider;
    private Image[] sliderImage;
    private Color[] sliderNormalColors;
    private Canvas canvas;
    private GameObject powerBar;
    private Slider powerSlider;
    private Slider overshieldSlider;

    void Awake()
    {
        livingBeing = gameObject.GetComponent<LivingBeing>();
        canvas = GetComponentInChildren<Canvas>(true);
        hpSlider = FindBarSlider(HealthBarName, out _);
        powerSlider = FindBarSlider(PowerBarName, out powerBar);

        sliderImage = hpSlider != null ? hpSlider.GetComponentsInChildren<Image>(true) : new Image[0];
        sliderNormalColors = new Color[sliderImage.Length];
        for (int i = 0; i < sliderImage.Length; i++) sliderNormalColors[i] = sliderImage[i].color;
        overshieldSlider = CreateOvershieldSlider();
    }

    /// <summary>
    /// The overshield as a segment over the HP bar: a copy of the HP slider on top of it that shows only its fill,
    /// the overshield as a share of the maximum hitpoints (it never grows past them).
    /// </summary>
    private Slider CreateOvershieldSlider()
    {
        if (hpSlider == null || hpSlider.fillRect == null) return null;
        Slider slider = Instantiate(hpSlider, hpSlider.transform.parent);
        slider.name = OvershieldBarName;
        slider.interactable = false;
        foreach (Graphic graphic in slider.GetComponentsInChildren<Graphic>(true)) graphic.enabled = false;
        Graphic fill = slider.fillRect.GetComponent<Graphic>();
        fill.enabled = true;
        fill.color = OvershieldColor;
        slider.value = 0;
        return slider;
    }

    void OnEnable() => livingBeing.ResourceChanged += OnResourceChanged;

    void OnDisable() => livingBeing.ResourceChanged -= OnResourceChanged;

    void Start()
    {
        // Only beings that pay power for their abilities show it (turrets' shots are free).
        AbilityHandler abilityHandler = GetComponent<AbilityHandler>();
        bool usesPower = abilityHandler != null && abilityHandler.UsesPower;
        if (powerBar != null) powerBar.SetActive(usesPower);
        if (!usesPower) powerSlider = null;

        OnResourceChanged(livingBeing, AttributeType.MaxHitpoints);
        OnResourceChanged(livingBeing, AttributeType.CurrentHitpoints);
        OnResourceChanged(livingBeing, AttributeType.Overshield);
        OnResourceChanged(livingBeing, AttributeType.MaxPower);
        OnResourceChanged(livingBeing, AttributeType.CurrentPower);
    }

    /// <summary>The slider of the child with this name (active or not), and that child; null if there is none.
    /// The bars are sibling canvases, so the whole creature is searched.</summary>
    private Slider FindBarSlider(string barName, out GameObject bar)
    {
        bar = null;
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name != barName) continue;
            bar = child.gameObject;
            return child.GetComponentInChildren<Slider>(true);
        }
        return null;
    }
    private void OnResourceChanged(LivingBeing being, AttributeType attributeType)
    {
        if (overshieldSlider != null)
        {
            if (attributeType == AttributeType.MaxHitpoints) overshieldSlider.maxValue = being.GetAttribute(attributeType);
            else if (attributeType == AttributeType.Overshield) overshieldSlider.value = being.GetAttribute(attributeType);
        }

        Slider slider = attributeType switch
        {
            AttributeType.CurrentHitpoints or AttributeType.MaxHitpoints => hpSlider,
            AttributeType.CurrentPower or AttributeType.MaxPower => powerSlider,
            _ => null
        };
        if (slider == null) return;

        float value = being.GetAttribute(attributeType);
        if (attributeType == AttributeType.MaxHitpoints || attributeType == AttributeType.MaxPower) slider.maxValue = value;
        else slider.value = value;
    }

    public void AddStatusEffectSymbol(StatusEffects status, int stacks)
    {
        if (status != null && status.Icon != null)
        {
            GameObject statusImage = new GameObject("StatusEffectImage");

            // Parent it to the Canvas
            statusImage.transform.SetParent(canvas.transform, false);

            // Add Image component
            Image img = statusImage.AddComponent<Image>();
            img.sprite = status.Icon;

            // Configure RectTransform
            RectTransform rt = img.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(.5f, .5f);
            Destroy(statusImage, 5f);
        }
    }

    public void HighlightHealthbar(float duration)
    {
        if (hpSlider != null)
        {
            foreach (Image i in sliderImage)
                i.color = Color.yellow;
        }
        Invoke("UnHighlightHealthBar", duration);
    }
    private void UnHighlightHealthBar()
    {
        if (hpSlider != null)
        {
            for (int i = 0; i < sliderImage.Length; i++)
                sliderImage[i].color = sliderNormalColors[i];
        }
    }

    public void AlterHPBarColorForPlayer(Color color)
    {
        hpSlider.fillRect.GetComponent<Graphic>().color = color;
    }
}
