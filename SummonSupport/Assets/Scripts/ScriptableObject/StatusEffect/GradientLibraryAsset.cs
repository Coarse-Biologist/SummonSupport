using UnityEngine;

[CreateAssetMenu(fileName = "GradientLibrary", menuName = "Gradient/Gradient Library")]
public class GradientLibraryAsset : ScriptableObject
{
    [System.Serializable]
    public struct Entry
    {
        public Element Element;
        public Gradient gradient;
    }
    [System.Serializable]
    public struct SimpleColorEntry
    {
        public Element Element;
        public Color SimpleColor;
    }

    public SimpleColorEntry[] simpleColorEntries;

    public Entry[] entries;

    // Lookup convenience
    public Gradient GetGradientByElement(Element element)
    {
        foreach (var entry in entries)
        {
            if (entry.Element == element)
            {
                //Debug.Log($"returning {entry.gradient} for the strongest element: {element}");
                return entry.gradient;
            }
        }
        //Debug.LogWarning($"GradientLibrary: No gradient found with name '{element}'");
        return null;
    }
    public Color GetColorByElement(Element element)
    {
        foreach (var entry in simpleColorEntries)
        {
            if (entry.Element == element)
            {
                //Debug.Log($"returning {entry.gradient} for the strongest element: {element}");
                return entry.SimpleColor;
            }
        }
        //Debug.LogWarning($"GradientLibrary: No gradient found with name '{element}'");
        return Color.red;
    }

}
