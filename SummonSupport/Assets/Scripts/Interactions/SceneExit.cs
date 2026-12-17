using System.Collections;
using SummonSupportEvents;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The end of a path out of a level into another (the tutorial's path to the first village): walking into it shows
/// the loading screen and the next level loads, the player's character and the quests going on with them
/// (GameSession.CarryToNextLevel). Single player only. It stays shut until it is opened (<see cref="SetOpen"/>);
/// walking into it before then, the player only says <see cref="notYetLine"/>.
/// Needs a trigger collider.
/// </summary>
public class SceneExit : MonoBehaviour
{
    [SerializeField] private string nextScene = "generatedMap1";
    [SerializeField] private string loadingTitle = "Travelling to the village";
    [SerializeField] private bool openAtStart = false;
    [SerializeField] private string notYetLine = "Not yet. I should look around first.";

    private bool open;
    private bool leaving;
    private float nextNotYetTime;

    public bool IsOpen => open;

    private void Awake() => open = openAtStart;

    public void SetOpen(bool isOpen) => open = isOpen;

    private void OnTriggerEnter(Collider other)
    {
        if (leaving || !other.TryGetComponent(out PlayerStats player) || player != PlayerStats.Instance) return;
        if (!open)
        {
            if (Time.time < nextNotYetTime || FloatingInfoHandler.Instance == null) return;
            nextNotYetTime = Time.time + 4f;
            FloatingInfoHandler.Instance.ShowDialogue(player.transform, notYetLine);
            return;
        }
        if (NetworkSession.IsOnline)
        {
            Debug.LogWarning("Leaving a level along a path is single player only; online the party travels between villages.", this);
            return;
        }
        StartCoroutine(Leave());
    }

    private IEnumerator Leave()
    {
        leaving = true;
        EventDeclarer.UsingUI?.Invoke(true);
        ShowLoading(0f);
        yield return null; // the screen shows before the work starts

        GameSession.CarryToNextLevel();
        AsyncOperation loading = SceneManager.LoadSceneAsync(nextScene);
        if (loading == null)
        {
            Debug.LogError($"There is no scene '{nextScene}' in the build settings to travel to.", this);
            EventDeclarer.UsingUI?.Invoke(false);
            if (PlayerUIHandler.Instance != null) PlayerUIHandler.Instance.HideLoadingScreen();
            leaving = false;
            yield break;
        }
        while (!loading.isDone)
        {
            ShowLoading(Mathf.Clamp01(loading.progress / 0.9f));
            yield return null;
        }
    }

    private void ShowLoading(float progress)
    {
        if (PlayerUIHandler.Instance != null) PlayerUIHandler.Instance.ShowLoadingScreen(loadingTitle, progress);
    }
}
