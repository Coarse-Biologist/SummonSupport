using UnityEngine.UIElements;

/// <summary>
/// A label whose wrapped text takes the largest font size, between MinFontSize and MaxFontSize, that fits the
/// label's area. It refits when the area or the text changes. (USS -unity-text-auto-size does not resize this
/// wrapped text in Unity 6000.2.)
/// </summary>
[UxmlElement]
public partial class FittedLabel : Label
{
    [UxmlAttribute] public int MinFontSize { get; set; } = 12;
    [UxmlAttribute] public int MaxFontSize { get; set; } = 40;

    public FittedLabel()
    {
        RegisterCallback<GeometryChangedEvent>(_ => Fit());
    }

    public override string text
    {
        get => base.text;
        set
        {
            base.text = value;
            Fit();
        }
    }

    /// <summary> Binary search for the largest size at which the text's wrapped height fits the content area. </summary>
    private void Fit()
    {
        if (panel == null || string.IsNullOrEmpty(text)) return;
        float width = contentRect.width;
        float height = contentRect.height;
        if (width <= 0 || height <= 0) return;

        int low = MinFontSize;
        int high = MaxFontSize;
        while (low < high)
        {
            int size = (low + high + 1) / 2;
            style.fontSize = size;
            if (MeasureTextSize(text, width, MeasureMode.Exactly, 0, MeasureMode.Undefined).y <= height) low = size;
            else high = size - 1;
        }
        style.fontSize = low;
    }
}
