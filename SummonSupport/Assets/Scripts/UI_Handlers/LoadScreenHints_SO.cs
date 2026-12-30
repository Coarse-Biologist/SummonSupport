using UnityEngine;

/// <summary>
/// What the load screen shows (LoadScreen, on the LoadScreen prefab): its pictures, the gameplay tips under them, and
/// how long it stays.
/// </summary>
[CreateAssetMenu(fileName = "LoadScreenHints", menuName = "UI/Load Screen Hints")]
public class LoadScreenHints_SO : ScriptableObject
{
    [Tooltip("The tips, one of which is shown at random; on a long load another takes its place. Add as many as you like.")]
    [SerializeField, TextArea(1, 4)] private string[] hints = new string[0];

    [Tooltip("Full-screen pictures, one of which is picked at random for each load. They fill the screen, cropped at the edges on screens that are not 16:9. " +
             "Import pixel art with Filter Mode Point, Compression None and Non-Power of 2 None.")]
    [SerializeField] private Texture2D[] pictures = new Texture2D[0];

    [field: Tooltip("The load screen stays at least this many seconds, and longer if loading takes longer.")]
    [field: SerializeField, Min(0)] public float MinimumSeconds { get; private set; } = 4f;

    [field: Tooltip("Seconds until another tip takes the place of the one shown, on a long load.")]
    [field: SerializeField, Min(1)] public float SecondsPerHint { get; private set; } = 7f;

    /// <summary>A random picture, or null if there is none.</summary>
    public Texture2D RandomPicture() => pictures.Length > 0 ? pictures[Random.Range(0, pictures.Length)] : null;

    /// <summary>A random tip other than the one shown before, or an empty one if there are none.</summary>
    public string RandomHint(string previous)
    {
        if (hints.Length == 0) return "";
        int index = Random.Range(0, hints.Length);
        if (hints[index] == previous) index = (index + 1) % hints.Length;
        return hints[index];
    }
}
