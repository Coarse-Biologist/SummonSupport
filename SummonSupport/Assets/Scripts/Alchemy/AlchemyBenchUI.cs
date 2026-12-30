using System;
using System.Collections.Generic;
using System.Linq;
using SummonSupportEvents;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The alchemy bench's UI (the CraftingUI element of GamePlayUI.uxml): opening and leaving the bench, which screen
/// is open, and the panels the screens draw in. Each screen is a BenchScreen (Alchemy/BenchScreens) that keeps its
/// own choices. Menus (BenchMenu) list their entries in the center panel and stay there while the screen they opened
/// uses the others. Screens open over each other; B / Circle or Back returns to the one below, and from the main
/// menu leaves the bench.
///
/// A bench is only the place: crafting itself is the AlchemyHandler's (AlchemyHandler.Instance), which is the same
/// whichever bench the player uses. The world generator places one at the centre of every village (WorldGenerator).
/// </summary>
public class AlchemyBenchUI : MonoBehaviour, I_Interactable
{
    #region Fields

    [SerializeField] Sprite alchemyBackground;
    [Tooltip("Elemental knowledge needed before an element can be selected for crafting minions.")]
    [SerializeField] private int minKnowledgeForElementToggle = 10;
    [Tooltip("Where the minions crafted here appear (empty: by the player).")]
    [SerializeField] private Transform minionSpawnPoint;
    [Tooltip("Height of the interaction prompt above the bench's feet (its pivot), in metres: low enough to be seen when standing at the bench.")]
    [SerializeField, Min(0)] private float promptHeight = 1.3f;

    // The bench's looks (CraftingMenu.uss).
    private const string BenchButtonClass = "bench-button";
    private const string SmallBenchButtonClass = "bench-button--small";
    private const string SelectedButtonClass = "menu-button--selected";
    private const string SuccessTextClass = "bench-text--success";
    private const string RefusalTextClass = "bench-text--refusal";
    private const string ChoiceToggleClass = "menu-toggle";
    private const string ReadyButtonClass = "bench-button--ready";
    private const string IdeaButtonClass = "bench-button--idea";
    private const string RowClass = "bench-row";
    private const string RowHeaderClass = "bench-row__header";

    private VisualElement interactWindow;
    private VisualElement craftingUI;
    private Label instructions;

    /// <summary>Where the open menu lists its entries.</summary>
    public VisualElement CenterPanel { get; private set; }

    /// <summary>Where a screen puts its actions: Confirm, Clear Selection, and the Back the bench adds.</summary>
    public VisualElement ActionsPanel { get; private set; }
    /// <summary>The scrolling list a screen puts its choices in.</summary>
    public ScrollView ListPanel { get; private set; }

    /// <summary>Where the minions crafted here appear.</summary>
    public Vector3 MinionSpawnPosition => minionSpawnPoint != null ? minionSpawnPoint.position : PlayerStats.Instance.transform.position;
    /// <summary>Whether a player is using the bench.</summary>
    public bool InUse => inUse;
    /// <summary>Whether the bench offers nothing but crafting a minion (e.g. in the tutorial, TutorialDirector).</summary>
    public bool CraftOnly { get; set; }
    /// <summary>The ability handler of the player using the bench.</summary>
    public PlayerAbilityHandler PlayerAbilityHandler { get; private set; }

    // The open screens, the main menu first; the last one is the one shown.
    private readonly List<BenchScreen> screens = new();
    // The menu whose entries are in the center panel, and the screen whose contents are in the other panels.
    private BenchMenu drawnMenu;
    private BenchScreen drawnScreen;
    private bool inUse = false;

    // Where controller focus and the list scroll were before a screen redrew itself.
    private readonly struct BenchState
    {
        public readonly VisualElement FocusPanel;
        public readonly int FocusIndex;
        public readonly Vector2 ListOffset;

        public BenchState(VisualElement focusPanel, int focusIndex, Vector2 listOffset)
        {
            FocusPanel = focusPanel;
            FocusIndex = focusIndex;
            ListOffset = listOffset;
        }
    }

    #endregion

    #region Setup

    void Start()
    {
        VisualElement root = UI_DocHandler.Instance.ui.rootVisualElement;
        interactWindow = root.Q<VisualElement>("Interact");
        craftingUI = root.Q<VisualElement>("CraftingUI");
        CenterPanel = craftingUI.Q<VisualElement>("CenterPanel");
        ActionsPanel = craftingUI.Q<VisualElement>("TopRightPanel");
        ListPanel = craftingUI.Q<ScrollView>("BottomLeftPanel");
        MenuNavigation.KeepFocusInView(ListPanel);
        instructions = craftingUI.Q<VisualElement>("BottomRightPanel").Q<Label>("CraftingResults");
        interactWindow.style.display = DisplayStyle.None;
        craftingUI.style.display = DisplayStyle.None;
    }

    void Update()
    {
        if (!inUse) return;
        // Online the game goes on around the bench (PauseGameHandler), so its user can fall there.
        if (PlayerStats.Instance == null || PlayerStats.Instance.Dead) QuitAlchemyUI();
        else if (MenuNavigation.CancelPressedThisFrame()) Back();
    }

    #endregion

    #region Interaction

    public void ShowInteractionOption() => CreatureBarOverlay.ShowPrompt(transform, Vector3.up * promptHeight, "{Interact}: Alchemy");

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    private void OnEnable() => PartyLessons.ToolsChanged += OnToolsChanged;

    private void OnDisable()
    {
        PartyLessons.ToolsChanged -= OnToolsChanged;
        CreatureBarOverlay.HidePrompt(transform);
    }

    // The menu offers the party's ideas and the screen lists them; any player may have had or used one. Other screens
    // keep what is being chosen there.
    private void OnToolsChanged()
    {
        if (inUse && screens[^1] is BenchMenu or ToolCreateScreen) Redraw();
    }

    public void Interact(GameObject player)
    {
        if (TryGetComponent(out AlchemyObjectInteraction potions)) potions.HoldPotions(player);

        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;

        if (!player.TryGetComponent(out PlayerAbilityHandler abilityHandler)) return;
        PlayerAbilityHandler = abilityHandler;
        inUse = true;

        HideInteractionOption();
        TogglePlayerUsingUI(true, player.GetComponent<AnimationControllerScript>());
        craftingUI.style.display = DisplayStyle.Flex;
        UI_DocHandler.Instance.SetMenuOpen(this, true);
        screens.Clear();
        drawnScreen = null;
        Open(MainMenu());
    }

    private void QuitAlchemyUI()
    {
        inUse = false;
        screens.Clear();
        drawnScreen = null;
        ClearPanels(true);
        craftingUI.style.display = DisplayStyle.None;
        UI_DocHandler.Instance.SetMenuOpen(this, false);
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        UnityEngine.Cursor.visible = false;
        if (TryGetComponent(out AlchemyObjectInteraction potions)) potions.PutPotionsAway();

        TogglePlayerUsingUI(false);
        PauseGameHandler.ShowSharedPause();
    }

    private void TogglePlayerUsingUI(bool isUsing, AnimationControllerScript anim = null)
    {
        EventDeclarer.UsingUI?.Invoke(isUsing);

        if (isUsing)
        {
            EventDeclarer.PauseGame?.Invoke();

            if (anim != null)
            {
                anim.SetUpdateMode(AnimatorUpdateMode.UnscaledTime);
                anim.ChangeAnimation("Crafting");
            }
            else Debug.Log("No animation script found");
        }
        else
        {
            EventDeclarer.UnpauseGame?.Invoke();

            if (anim != null)
            {
                anim.SetUpdateMode(AnimatorUpdateMode.Normal);
                anim.gameObject.transform.rotation = Quaternion.Euler(0, Camera.main.transform.rotation.eulerAngles.y, 0);
            }
        }
    }

    #endregion

    #region Menus

    // While the party has ideas for tools it has not made (PartyLessons), "Create new tools" is apart below Quit.
    // While a storm is coming, "All ready", beside it, says the local player is ready for it (and leaves the
    // bench): once every player is, it comes in a few seconds (VillageStorms.ReadyUp).
    private BenchMenu MainMenu()
    {
        if (CraftOnly)
            return new BenchMenu(this, "Craft a minion from the parts you have gathered.")
                .Opens("Craft Minion", () => new MinionCraftScreen(this))
                .Does("Quit", QuitAlchemyUI);

        return new BenchMenu(this, "Manage minions or abilities here at your alchemy station")
            .Opens("Player", () => new PlayerUpgradeScreen(this))
            .Opens("Abilities", AbilityMenu)
            .Opens("Minions", MinionMenu)
            .Does("Quit", QuitAlchemyUI)
            .DoesApart("All ready", ReadyForStorm, () => VillageStorms.Instance != null && VillageStorms.Instance.CountingDown, ReadyButtonClass)
            .OpensApart("Create new tools", () => new ToolCreateScreen(this), () => PartyLessons.ToolsToMake().Count > 0, IdeaButtonClass);
    }

    private void ReadyForStorm()
    {
        VillageStorms.Instance.ReadyUp();
        QuitAlchemyUI();
    }

    private BenchMenu MinionMenu() => new BenchMenu(this, "Craft, upgrade or recycle minions for parts.")
        .Opens("Craft", () => new MinionCraftScreen(this))
        .Opens("Upgrade", () => new MinionUpgradeScreen(this))
        .Opens("Recycle", () => new MinionRecycleScreen(this))
        .WithBack();

    private BenchMenu AbilityMenu() => new BenchMenu(this, "Would you like to concoct new abilities, combine two into one, modify them, or control their use slots?")
        .Opens("Concoct", () => new AbilityConcoctScreen(this))
        .Opens("Combine", () => new AbilityCombineScreen(this))
        .Opens("Modify", () => new AbilityModScreen(this))
        .Opens("Set Slot", () => new AbilitySlotScreen(this, null))
        .WithBack();

    #endregion

    #region Navigation

    /// <summary>Opens a screen over the open one, which Back returns to.</summary>
    public void Open(BenchScreen screen)
    {
        screens.Add(screen);
        Redraw();
    }

    /// <summary>Opens a screen from a menu, in place of whatever that menu had open.</summary>
    public void OpenFrom(BenchMenu menu, BenchScreen screen)
    {
        CloseAbove(menu);
        Open(screen);
    }

    /// <summary>Returns to the screen below the open one; from the main menu, leaves the bench.</summary>
    public void Back() => Close(screens[^1]);

    /// <summary>Closes a screen and those opened over it; closing the main menu leaves the bench.</summary>
    public void Close(BenchScreen screen)
    {
        int index = screens.IndexOf(screen);
        if (index <= 0)
        {
            QuitAlchemyUI();
            return;
        }
        screens.RemoveRange(index, screens.Count - index);
        Redraw();
    }

    private void CloseAbove(BenchScreen screen)
    {
        int index = screens.IndexOf(screen);
        screens.RemoveRange(index + 1, screens.Count - index - 1);
    }

    /// <summary>
    /// Draws the open screen again, from its current choices: after it is opened or returned to, and after a choice
    /// or a purchase changes what it shows. The menu in the center panel is only drawn again when it changes.
    /// </summary>
    public void Redraw()
    {
        BenchScreen open = screens[^1];
        BenchMenu menu = (BenchMenu)screens.FindLast(screen => screen is BenchMenu);
        bool newMenu = menu != drawnMenu || open == menu;
        // A screen redrawing itself (after a choice or purchase) keeps the controller's place in the list. Opening,
        // closing or returning to a screen starts its list from the top.
        bool sameScreen = open == drawnScreen;
        BenchState state = CaptureState();
        ClearPanels(newMenu);
        if (newMenu)
        {
            drawnMenu = menu;
            menu.Show();
        }
        if (open != menu)
        {
            open.Show();
            CreateButton("Back", ActionsPanel, Back);
        }
        if (sameScreen)
        {
            RestoreState(state);
        }
        else
        {
            ListPanel.scrollOffset = Vector2.zero;
            // A screen opened from a list entry starts on its own first entry instead of letting the old focused
            // button's removal send controller focus back to the bench menu.
            if (state.FocusPanel == ListPanel)
            {
                VisualElement first = NavigableAt(ListPanel, 0);
                if (first != null) first.Focus();
            }
        }
        drawnScreen = open;
    }

    // Captures the focused button's panel and index among that panel's navigable items, plus the list's scroll.
    private BenchState CaptureState()
    {
        VisualElement focused = ListPanel.panel != null ? ListPanel.panel.focusController.focusedElement as VisualElement : null;
        VisualElement panel = PanelContaining(focused);
        int index = panel != null ? NavigableIndex(panel, focused) : -1;
        return new BenchState(panel, index, ListPanel.scrollOffset);
    }

    private void RestoreState(BenchState state)
    {
        ListPanel.scrollOffset = state.ListOffset;
        VisualElement target = NavigableAt(state.FocusPanel, state.FocusIndex);
        if (target != null) target.Focus();
    }

    private VisualElement PanelContaining(VisualElement element)
    {
        if (element == null) return null;
        if (CenterPanel.Contains(element)) return CenterPanel;
        if (ActionsPanel.Contains(element)) return ActionsPanel;
        if (ListPanel.Contains(element)) return ListPanel;
        return null;
    }

    private static int NavigableIndex(VisualElement panel, VisualElement target)
    {
        int index = 0;
        foreach (VisualElement element in panel.Query<VisualElement>().Where(MenuNavigation.IsNavigable).ToList())
        {
            if (element == target) return index;
            index++;
        }
        return -1;
    }

    // The item at that index, or the nearest earlier one if the rebuilt list is shorter; null if there are none.
    private static VisualElement NavigableAt(VisualElement panel, int index)
    {
        if (panel == null || index < 0) return null;
        VisualElement target = null;
        int current = 0;
        foreach (VisualElement element in panel.Query<VisualElement>().Where(MenuNavigation.IsNavigable).ToList())
        {
            target = element;
            if (current == index) return element;
            current++;
        }
        return target;
    }

    #endregion

    #region Panel helpers for the screens

    /// <summary>What the player can do now, in the usual colour. add: after what is already there.</summary>
    public void SetInstructionsText(string words, bool add = false)
    {
        if (add) instructions.text += words;
        else ShowText(words, null);
    }

    /// <summary>Says what the player's choice did (succeeded), or why it did nothing, each in its own colour (CraftingMenu.uss).</summary>
    public void ShowResult(bool succeeded, string words) => ShowText(words, succeeded ? SuccessTextClass : RefusalTextClass);

    private void ShowText(string words, string resultClass)
    {
        instructions.style.display = DisplayStyle.Flex;
        instructions.EnableInClassList(SuccessTextClass, resultClass == SuccessTextClass);
        instructions.EnableInClassList(RefusalTextClass, resultClass == RefusalTextClass);
        instructions.SetPrompt(words);
    }

    /// <summary> Button widths, as a share of their panel's width. </summary>
    public enum ButtonSize
    {
        Small,  // ~4 per row: slot pickers, compact entries
        Medium, // ~2 per row: most list entries
    }

    /// <summary> A menu button in a panel, as wide as a share of the panel and as tall as its text. </summary>
    public Button CreateButton(string buttonText, VisualElement panel, Action onClick = null, ButtonSize size = ButtonSize.Medium)
    {
        Button button = UI_DocHandler.NewButton(buttonText, onClick);
        button.AddToClassList(BenchButtonClass);
        if (size == ButtonSize.Small) button.AddToClassList(SmallBenchButtonClass);
        panel.Add(button);
        return button;
    }

    /// <summary>
    /// Adds a full-width, wrapping row to a panel so buttons inside it flow left-to-right (works inside ScrollViews too).
    /// </summary>
    public VisualElement CreateButtonRow(VisualElement panel, string header = null)
    {
        if (!string.IsNullOrEmpty(header))
        {
            Label headerLabel = new(header);
            headerLabel.AddToClassList(RowHeaderClass);
            panel.Add(headerLabel);
        }
        VisualElement row = new();
        row.AddToClassList(RowClass);
        panel.Add(row);
        return row;
    }

    /// <summary> Visually marks a button as the current selection (e.g. the chosen ability slot). </summary>
    public static void SetButtonHighlighted(Button button, bool highlighted) => button.EnableInClassList(SelectedButtonClass, highlighted);

    /// <summary> Marks the button as the one chosen among those beside it. </summary>
    public static void HighlightOnly(Button button)
    {
        foreach (VisualElement beside in button.parent.Children())
            if (beside is Button other) SetButtonHighlighted(other, other == button);
    }

    /// <summary>
    /// One toggle per choice in the list panel, of which at most one is on. onChanged gets the choice turned on, or
    /// the enum's None (its default) when the one that was on is turned off.
    /// </summary>
    public void AddChoiceToggles<T>(IEnumerable<T> choices, Action<T> onChanged) where T : Enum
    {
        List<Toggle> toggles = new();
        foreach (T choice in choices)
        {
            Toggle toggle = new() { text = choice.ToString() };
            toggle.AddToClassList(ChoiceToggleClass);
            ListPanel.Add(toggle);
            toggles.Add(toggle);
            // ValueChanged also fires when a controller submits the toggle; ClickEvent only fires for the pointer.
            toggle.RegisterValueChangedCallback(e =>
            {
                if (e.newValue)
                    foreach (Toggle other in toggles)
                        if (other != toggle) other.SetValueWithoutNotify(false);
                onChanged(e.newValue ? choice : default);
            });
        }
    }

    /// <param name="needsKnowledge">Only elements the player knows enough about (crafting); otherwise every element.</param>
    public void AddElementToggles(bool needsKnowledge, Action<Element> onChanged)
    {
        if (needsKnowledge && AlchemyInventory.Local == null)
        {
            Debug.LogError("No local player's AlchemyInventory, so the bench can't show any elements.");
            return;
        }
        List<Element> elements = Enum.GetValues(typeof(Element)).Cast<Element>()
            .Where(element => element != Element.None && (!needsKnowledge || AlchemyInventory.Local.GetElementalKnowledge(element) >= minKnowledgeForElementToggle))
            .ToList();
        AddChoiceToggles(elements, onChanged);
        if (elements.Count == 0)
            SetInstructionsText($"\nNo elements to choose yet: an element needs at least {minKnowledgeForElementToggle} knowledge.\n{AlchemyInventory.Local.GetElementalKnowlegdeString()}", true);
    }

    /// <summary>
    /// Clears and redraws the list panel without rebuilding the rest of the screen. If focus was inside the list,
    /// it moves to the new list's first entry and the list starts at the top; otherwise the list keeps its scroll.
    /// </summary>
    public void RebuildList(Action draw)
    {
        VisualElement focused = ListPanel.panel != null ? ListPanel.panel.focusController.focusedElement as VisualElement : null;
        bool focusInList = focused != null && ListPanel.Contains(focused);
        Vector2 offset = ListPanel.scrollOffset;

        ListPanel.Clear();
        draw?.Invoke();

        if (focusInList)
        {
            ListPanel.scrollOffset = Vector2.zero;
            VisualElement first = NavigableAt(ListPanel, 0);
            if (first != null) first.Focus();
        }
        else ListPanel.scrollOffset = offset;
    }

    private void ClearPanels(bool andCenter)
    {
        if (andCenter)
        {
            CenterPanel.Clear();
            drawnMenu = null;
        }
        ActionsPanel.Clear();
        ListPanel.Clear();
    }

    #endregion
}
