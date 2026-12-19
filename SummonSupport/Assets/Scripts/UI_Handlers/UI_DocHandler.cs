using System;
using UnityEngine;
using SummonSupportEvents;
using UnityEngine.UIElements;

/// <summary>The level's gameplay UI document (GamePlayUI.uxml), which the HUD, the bench and the pause menu use.</summary>
public class UI_DocHandler : MonoBehaviour
{
    /// <summary>The look of every menu button (CraftingMenu.uss).</summary>
    public const string MenuButtonClass = "menu-button";

    public static UI_DocHandler Instance { private set; get; }
    public UIDocument ui;

    private DialogueBox dialogue;
    /// <summary>The game UI's dialogue box; null until the UI is built.</summary>
    public DialogueBox Dialogue => dialogue ??= ui != null && ui.rootVisualElement != null ? DialogueBox.Find(ui.rootVisualElement) : null;

    void Awake()
    {
        ui = GetComponent<UIDocument>();
        Instance = this;
    }

    private void OnEnable() => EventDeclarer.PlayerDialogue?.AddListener(SayPlayerDialogue);

    private void OnDisable() => EventDeclarer.PlayerDialogue?.RemoveListener(SayPlayerDialogue);

    // What the player says aloud (e.g. on reaching a quest's place), in the dialogue box.
    private void SayPlayerDialogue(DialogueAndAudio_SO dialogue)
    {
        if (PlayerStats.Instance != null) Dialogue?.Say(dialogue, PlayerStats.Instance.Name, dialogue.playerDialogue);
    }

    /// <summary>A menu button, for the menus that add their buttons as they are used.</summary>
    public static Button NewButton(string text, Action onClick = null)
    {
        Button button = new(onClick) { text = text };
        button.AddToClassList(MenuButtonClass);
        return button;
    }
}
