using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The pause menu's info panel: where each pause menu screen (QuestsView, StatsView, InventoryView, SettingsView,
/// HostOptionsView) shows its text, labels and buttons.
/// </summary>
public class PauseMenuPanel
{
    /// <summary>The panel's text; labels and buttons a screen adds go inside it.</summary>
    public Label Info { get; }
    /// <summary>What holds the info text; screens that hide the text put their buttons here.</summary>
    public VisualElement Container { get; }

    private readonly VisualTreeAsset uiPrefabAssets;
    private readonly List<Button> containerButtons = new();

    public PauseMenuPanel(VisualElement mainUI, VisualTreeAsset uiPrefabAssets)
    {
        Container = mainUI.Q<VisualElement>("PlayerOptions");
        Info = Container.Q<Label>("Info");
        this.uiPrefabAssets = uiPrefabAssets;
        Info.text = "";
    }

    /// <summary>
    /// Every screen starts here: removes whatever the previous screen added (buttons, labels, text) and shows the
    /// panel and its text again, since some screens hide the text.
    /// </summary>
    public void ShowFresh()
    {
        Clear();
        Info.text = "";
        Container.style.display = DisplayStyle.Flex;
        Info.style.display = DisplayStyle.Flex;
    }

    public void Clear()
    {
        // RemoveFromHierarchy rather than Container.Remove, which throws for a button that is no longer in it.
        foreach (Button button in containerButtons) button.RemoveFromHierarchy();
        containerButtons.Clear();
        Info.Clear();
    }

    /// <summary>A button under the info text.</summary>
    public Button AddButton(string text)
    {
        Button button = NewButton(text);
        Info.Add(button);
        return button;
    }

    /// <summary>A button beside the info text, for screens that hide the text.</summary>
    public Button AddContainerButton(string text)
    {
        Button button = NewButton(text);
        Container.Add(button);
        containerButtons.Add(button);
        return button;
    }

    public Label AddLabel(string text, float fontSize)
    {
        Label label = new Label(text);
        label.style.fontSize = fontSize;
        label.style.color = Color.white;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        label.style.whiteSpace = WhiteSpace.Normal;
        label.style.marginBottom = 10;
        Info.Add(label);
        return label;
    }

    private Button NewButton(string text)
    {
        Button button = uiPrefabAssets.Instantiate().Q<Button>("ButtonPrefab");
        button.text = text;
        return button;
    }
}
