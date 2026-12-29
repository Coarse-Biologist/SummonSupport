using System;
using System.Collections.Generic;
using UnityEngine;
using SummonSupportEvents;
using UnityEngine.UIElements;

/// <summary>The level's gameplay UI document (GamePlayUI.uxml), which the HUD, the bench and the pause menu use.</summary>
public class UI_DocHandler : MonoBehaviour
{
    /// <summary>The look of every menu button (CraftingMenu.uss).</summary>
    public const string MenuButtonClass = "menu-button";

    // On the UI's root while a menu or a tutorial line is up: the rest of the HUD fades out behind it (ResourceBarStyle.uss).
    private const string MenuOpenClass = "menu-open";
    private const string TutorialLineClass = "tutorial-line";

    public static UI_DocHandler Instance { private set; get; }
    public UIDocument ui;

    private readonly HashSet<object> openMenus = new();
    private DialogueBox dialogue;
    /// <summary>The game UI's dialogue box; null until the UI is built.</summary>
    public DialogueBox Dialogue => dialogue ??= ui != null && ui.rootVisualElement != null ? DialogueBox.Find(ui.rootVisualElement) : null;

    /// <summary>
    /// Every menu over the game (the pause menu, the death screen, a bench) says here when it opens and closes: while
    /// any is open the HUD's bars are faded out behind it.
    /// </summary>
    public void SetMenuOpen(object menu, bool open)
    {
        if (open) openMenus.Add(menu);
        else openMenus.Remove(menu);
        ui.rootVisualElement?.EnableInClassList(MenuOpenClass, openMenus.Count > 0);
    }

    /// <summary>While the tutorial shows a line, everything but the dialogue box is faded out, an open bench too.</summary>
    public void SetTutorialLineShown(bool shown) => ui.rootVisualElement?.EnableInClassList(TutorialLineClass, shown);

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
