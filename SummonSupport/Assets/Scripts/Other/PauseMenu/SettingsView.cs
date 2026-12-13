using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The pause menu's Settings screen and the screens under it: audio, saving, controls and the join code.</summary>
public class SettingsView
{
    private readonly PauseMenuPanel panel;

    public SettingsView(PauseMenuPanel panel) => this.panel = panel;

    public void Show()
    {
        panel.ShowFresh();
        panel.AddButton("Audio Settings").clicked += ShowAudioSettings;
        // Online, saving belongs to the host. Saves are loaded from the start screen, when a game starts.
        if (!NetworkSession.IsClientOnly) panel.AddButton("Save Game").clicked += () => ShowSaveScreen();
        panel.AddButton("Controls").clicked += ShowControls;
        panel.AddButton("Join Code").clicked += ShowJoinCode;
    }

    private void ShowControls()
    {
        panel.Info.Clear();
        panel.Info.text = "Ability 1: Left Mouse Click  /   Right Bumper \nAbility 2: Right mouse Click   /   Left Bumper\n Ability 3: E   /   Right Trigger\n Ability 4: F   /   Left Trigger\n Ability 5: Q   /   Y (Triangle)\n Ability 6: 1   /   B (Circle)\n Command Minion: Mouse Wheel   /   Press Right Thumbstick \n Command Minions Follow Player: X   /   D-Pad Down\n Interact: Z   /   D-Pad up\n";
    }

    private void ShowJoinCode()
    {
        panel.ShowFresh();

        RelayConnectionManager relay = RelayConnectionManager.Instance;
        string joinCode = relay != null ? relay.ActiveJoinCode : null;
        if (string.IsNullOrEmpty(joinCode))
        {
            panel.AddLabel("Not in an online session.\nHost a game from the start screen to get a join code.", 30);
            return;
        }

        bool isHost = NetworkSession.IsHost;
        panel.AddLabel(isHost ? "Your join code" : "Session join code", 30);
        Label codeLabel = panel.AddLabel(joinCode, 96);
        codeLabel.style.letterSpacing = 12;
        codeLabel.selection.isSelectable = true;
        panel.AddLabel(isHost ? "Share it so friends can join your game." : "You joined with this code. Share it so others can join too.", 24);

        Button copyButton = panel.AddButton("Copy Code");
        copyButton.clicked += () =>
        {
            GUIUtility.systemCopyBuffer = joinCode;
            copyButton.text = "Copied!";
        };
    }

    private void ShowAudioSettings()
    {
        panel.ShowFresh();
        PauseGameHandler.EaseInOpacity(panel.Container, 350);
        Button volumeUpButton = panel.AddButton("Volume Up");
        Button volumeDownButton = panel.AddButton("Volume Down");

        volumeDownButton.clicked += () => AudioHandler.Instance.AdjustGeneralGameVolume(false);
        volumeUpButton.clicked += () => AudioHandler.Instance.AdjustGeneralGameVolume(true);
        volumeDownButton.clicked += DisplayVolume;
        volumeUpButton.clicked += DisplayVolume;

        DisplayVolume();
    }

    private void DisplayVolume()
    {
        panel.Info.text = $"\n \n \n \n {AudioHandler.Instance.GetGeneralGameVolume()}\n";
    }

    private void ShowSaveScreen(string status = null)
    {
        if (NetworkSession.IsClientOnly) return;
        panel.ShowFresh();

        int activeSlot = GameSession.ActiveSlot;
        panel.AddLabel(status ?? (activeSlot == GameSession.NoSlot ? "Choose a slot to save this game to." : $"This game saves to slot {activeSlot}."), 26);
        if (NetworkSession.IsHost) panel.AddLabel("Saves every player's character.", 20);

        for (int slot = 1; slot <= SaveHandler.SlotCount; slot++)
        {
            int slotNumber = slot;
            string description = SaveHandler.DescribeSlot(slotNumber) + (slotNumber == activeSlot ? " (current)" : "");
            bool needsConfirm = slotNumber != activeSlot && SaveHandler.ReadSlot(slotNumber) != null;
            Button slotButton = panel.AddButton(description);
            bool confirming = false;
            bool saving = false;
            slotButton.clicked += () =>
            {
                if (saving) return;
                if (needsConfirm && !confirming)
                {
                    confirming = true;
                    slotButton.text = $"Click again to overwrite slot {slotNumber}";
                    return;
                }
                saving = true;
                slotButton.text = "Saving...";
                NetworkPlayer.SaveSession(slotNumber, saved =>
                    ShowSaveScreen(saved ? $"Saved to slot {slotNumber}." : "Could not save; see the console."));
            };
        }
    }
}
