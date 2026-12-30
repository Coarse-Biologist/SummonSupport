using SummonSupportEvents;
using UnityEngine;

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

    public bool IsOpen => open;

    private void Awake() => open = openAtStart;

    public void SetOpen(bool isOpen) => open = isOpen;

    private void OnTriggerEnter(Collider other)
    {
        if (leaving || !other.TryGetComponent(out PlayerStats player) || player != PlayerStats.Instance) return;
        if (!open)
        {
            DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
            if (box != null) box.Say(this, player.Name, notYetLine);
            return;
        }
        if (NetworkSession.IsOnline)
        {
            Debug.LogWarning("Leaving a level along a path is single player only; online the party travels between villages.", this);
            return;
        }
        Leave();
    }

    private void Leave()
    {
        leaving = true;
        EventDeclarer.UsingUI?.Invoke(true);
        GameSession.CarryToNextLevel();
        LoadScreen.LoadScene(nextScene, loadingTitle);
    }
}
