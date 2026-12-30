using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// The full-screen load screen: a picture, a gameplay tip and how far the load is (LoadScreenHints_SO). It is made from
/// Resources/LoadScreen the first time it is needed and outlives every scene, so it covers the load from one to the next.
/// It stays at least LoadScreenHints_SO.MinimumSeconds.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class LoadScreen : MonoBehaviour
{
    private const string ResourceName = "LoadScreen";

    [SerializeField] private LoadScreenHints_SO content;

    private static LoadScreen instance;

    private VisualElement screen, picture;
    private Label titleLabel, hintLabel;
    private ProgressBar progressBar;
    private float shownAt;
    private float hintSeconds;
    private bool shown;
    private bool loadingScene;

    private static LoadScreen Instance
    {
        get
        {
            if (instance != null) return instance;
            instance = Instantiate(Resources.Load<LoadScreen>(ResourceName));
            DontDestroyOnLoad(instance.gameObject);
            return instance;
        }
    }

    // The UIDocument builds its elements in its own OnEnable, which Unity runs before this one.
    private void OnEnable()
    {
        screen = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("LoadScreen");
        picture = screen.Q<VisualElement>("LoadPicture");
        titleLabel = screen.Q<Label>("LoadTitle");
        hintLabel = screen.Q<Label>("LoadHint");
        progressBar = screen.Q<ProgressBar>("LoadProgress");
        screen.style.display = DisplayStyle.None;
    }

    private void Update()
    {
        if (!shown) return;
        // Capped, so a tip isn't replaced right after a scene's start has frozen the screen.
        hintSeconds += Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
        if (hintSeconds >= content.SecondsPerHint) NextHint();
    }

    private void NextHint()
    {
        hintSeconds = 0f;
        hintLabel.text = content.RandomHint(hintLabel.text);
    }

    /// <summary>Shows the load screen, or updates it if it is up; progress from 0 to 1.</summary>
    public static void Show(string title, float progress)
    {
        LoadScreen load = Instance;
        load.titleLabel.text = title;
        load.progressBar.value = progress * 100f;
        if (load.shown) return;

        load.shown = true;
        load.shownAt = Time.realtimeSinceStartup;
        load.picture.style.backgroundImage = new StyleBackground(load.content.RandomPicture());
        load.NextHint();
        load.screen.style.display = DisplayStyle.Flex;
    }

    public static void Hide()
    {
        if (instance == null) return;
        instance.shown = false;
        instance.screen.style.display = DisplayStyle.None;
    }

    /// <summary>Waits until the load screen has been up for its minimum time.</summary>
    public static IEnumerator WaitMinimum()
    {
        while (Time.realtimeSinceStartup - Instance.shownAt < Instance.content.MinimumSeconds) yield return null;
    }

    /// <summary>
    /// Offline: loads a scene behind the load screen. The old scene stands still meanwhile, and so does the new one if it
    /// is ready before the minimum time is over, so nothing happens unseen in either.
    /// </summary>
    public static void LoadScene(string sceneName, string title)
    {
        if (Instance.loadingScene) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[LoadScreen] There is no scene '{sceneName}' in the build settings to load.");
            return;
        }
        Instance.StartCoroutine(Instance.Load(sceneName, title));
    }

    private IEnumerator Load(string sceneName, string title)
    {
        loadingScene = true;
        // The old scene's menus take no more input; its EventSystem goes with it.
        if (EventSystem.current != null) EventSystem.current.enabled = false;
        Time.timeScale = 0f;
        Show(title, 0f);
        yield return null; // the screen shows before the work starts

        AsyncOperation loading = SceneManager.LoadSceneAsync(sceneName);
        yield return ShowUntilLoaded(loading, title);

        DialogueBox dialogue = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        dialogue?.HoldBack(true); // what is said at the start waits too: it doesn't follow the game's time
        yield return WaitMinimum();
        dialogue?.HoldBack(false);
        Time.timeScale = 1f;
        Hide();
        loadingScene = false;
    }

    /// <summary>Online: shows the load screen over a scene Netcode is already loading.</summary>
    public static void Cover(AsyncOperation loading, string title)
    {
        Show(title, 0f);
        Instance.StartCoroutine(CoverLoad(loading, title));
    }

    private static IEnumerator CoverLoad(AsyncOperation loading, string title)
    {
        yield return ShowUntilLoaded(loading, title);
        yield return WaitMinimum();
        Hide();
    }

    private static IEnumerator ShowUntilLoaded(AsyncOperation loading, string title)
    {
        while (!loading.isDone)
        {
            Show(title, loading.progress);
            yield return null;
        }
        Show(title, 1f);
        yield return null; // the scene's Start methods run
    }
}
