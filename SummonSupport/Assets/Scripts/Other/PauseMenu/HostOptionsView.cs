using Unity.Netcode;
using UnityEngine.UIElements;

/// <summary>The pause menu's Host Options screen (host only): the difficulty, and removing players.</summary>
public class HostOptionsView
{
    private readonly PauseMenuPanel panel;

    public HostOptionsView(PauseMenuPanel panel) => this.panel = panel;

    public void Show()
    {
        if (!NetworkSession.IsHost) return;
        panel.ShowFresh();

        panel.AddLabel($"Difficulty: {GameSession.Difficulty?.ToString() ?? "set by the level"}", 24);

        panel.AddLabel("Players", 30);
        bool anyGuests = false;
        foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
        {
            if (client.ClientId == NetworkManager.ServerClientId) continue;
            anyGuests = true;
            ulong clientId = client.ClientId;
            string playerName = GetPlayerName(client);
            Button removeButton = panel.AddButton($"Remove {playerName}");
            bool confirming = false;
            removeButton.clicked += () =>
            {
                if (!confirming)
                {
                    confirming = true;
                    removeButton.text = $"Click again to remove {playerName}";
                    return;
                }
                // Their newest character is saved as they go (see NetworkPlayer.RemovePlayerAfterSaving).
                removeButton.text = $"Saving and removing {playerName}...";
                removeButton.SetEnabled(false);
                NetworkPlayer.RemovePlayerAfterSaving(clientId);
            };
        }
        if (!anyGuests) panel.AddLabel("No one else has joined yet.", 20);
    }

    private static string GetPlayerName(NetworkClient client)
    {
        PlayerStats stats = client.PlayerObject != null ? client.PlayerObject.GetComponent<PlayerStats>() : null;
        string name = stats != null && !string.IsNullOrEmpty(stats.Name) ? stats.Name : "Player";
        return $"{name} ({client.ClientId})";
    }
}
