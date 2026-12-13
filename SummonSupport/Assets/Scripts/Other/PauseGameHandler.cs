using System.Collections;
using System.Collections.Generic;
using SummonSupportEvents;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

public class PauseGameHandler : NetworkBehaviour
{
    // Online the pause menu is shared: the host keeps whether it is open for everyone, and who opened it.
    // pausedBy comes first so it has arrived when the change to paused is handled.
    private readonly NetworkVariable<FixedString64Bytes> sharedPausedBy = new();
    private readonly NetworkVariable<bool> sharedPaused = new();
    private bool menuBuilt;

    public static PauseGameHandler Instance { private set; get; }
    public static bool paused { private set; get; } = false;
    public static bool RecentlyPaused { private set; get; } = false;
    public static WaitForSeconds RecentlyPausedDuration { private set; get; } = new WaitForSeconds(.1f);


    private static UIDocument ui;

    private static VisualTreeAsset UIPrefabAssets { get; set; }

    private static VisualElement root;
    private static VisualElement PauseMenu;
    private static Button ResumeButton;
    private static Button SettingsButton;
    private static Button QuestsButton;
    private static Button RestartButton;
    private static Button InventoryButton;
    private static Button StatsButton;
    private static Button HostOptionsButton;
    private static Button QuitButton;

    private static VisualElement QuestInfoContainer;
    // The info panel the menu's screens (the views below) show themselves in.
    private static PauseMenuPanel panel;
    void OnEnable()
    {
        //Debug.Log("Enabling pause game handler ");
        EventDeclarer.PauseGame?.AddListener(Pause);
        EventDeclarer.UnpauseGame?.AddListener(Resume);

        EventDeclarer.ShowPauseScreen?.AddListener(ShowPauseScreen);
        EventDeclarer.HidePauseScreen?.AddListener(HidePauseScreen);

        EventDeclarer.PlayerDead?.AddListener(DeathPause);
        EventDeclarer.PlayerLevelUp?.AddListener(LevelUpPause);

    }
    void OnDisable()
    {
        EventDeclarer.PauseGame?.RemoveListener(Pause);
        EventDeclarer.UnpauseGame?.RemoveListener(Resume);

        EventDeclarer.ShowPauseScreen?.RemoveListener(ShowPauseScreen);
        EventDeclarer.HidePauseScreen?.RemoveListener(HidePauseScreen);

        EventDeclarer.PlayerDead?.RemoveListener(DeathPause);
        EventDeclarer.PlayerLevelUp?.RemoveListener(LevelUpPause);


    }


    void Start()
    {
        //Debug.Log("Enabling pause game handler ");

        if (Instance == null) Instance = this;
        else Destroy(this);
        // These are static, so a level that was left while paused (quit to menu, restart) would start paused.
        paused = false;
        RecentlyPaused = false;

        ui = UI_DocHandler.Instance.ui;
        UIPrefabAssets = UI_DocHandler.Instance.UIPrefabAssets;
        root = ui.rootVisualElement;

        #region get buttons from UI editor
        PauseMenu = root.Q<VisualElement>("PauseMenu");
        ResumeButton = PauseMenu.Q<Button>("Resume");
        QuestsButton = PauseMenu.Q<Button>("Quests");

        InventoryButton = PauseMenu.Q<Button>("Inventory");
        RestartButton = PauseMenu.Q<Button>("Restart");
        QuitButton = PauseMenu.Q<Button>("Quit");
        StatsButton = PauseMenu.Q<Button>("ShowStats");
        SettingsButton = PauseMenu.Q<Button>("Settings");
        HostOptionsButton = PauseMenu.Q<Button>("HostOptions");
        VisualElement mainUI = root.Q<VisualElement>("MainUI");
        QuestInfoContainer = mainUI.Q<VisualElement>("QuestInfoContainer");
        #endregion

        // Each screen of the menu is its own view, shown in the shared info panel.
        panel = new PauseMenuPanel(mainUI, UIPrefabAssets);
        QuestsButton.clicked += new QuestsView(panel).ShowNext;
        StatsButton.clicked += new StatsView(panel).ShowNext;
        InventoryButton.clicked += new InventoryView(panel).ShowNext;
        SettingsButton.clicked += new SettingsView(panel).Show;
        if (HostOptionsButton != null) HostOptionsButton.clicked += new HostOptionsView(panel).Show;

        ResumeButton.clicked += () => RequestPauseMenu(false);
        RestartButton.clicked += Restart;
        QuitButton.clicked += QuitToMainMenu;

        menuBuilt = true;
        if (IsSpawned && sharedPaused.Value) ApplyPauseMenu(true, sharedPausedBy.Value.ToString()); // joined while the game is paused
    }

    void Update()
    {
        // B / Circle (or Escape) closes the pause menu, like Resume. Not on the death screen, which has no Resume.
        if (PauseMenu == null || !PauseMenu.enabledSelf || ResumeButton.style.display.value == DisplayStyle.None) return;
        if (MenuNavigation.CancelPressedThisFrame()) RequestPauseMenu(false);
    }

    #region Pause and Resume Methods
    /// <summary>
    /// Opens or closes the pause menu. Online the pause menu is shared, so the request goes
    /// through the host and the menu opens or closes for every player.
    /// </summary>
    public static void RequestPauseMenu(bool open)
    {
        if (Instance != null && Instance.IsSpawned) Instance.RequestPauseRpc(open);
        else ApplyPauseMenu(open, null);
    }

    [Rpc(SendTo.Server)]
    private void RequestPauseRpc(bool open, RpcParams rpcParams = default)
    {
        NetworkObject requester = NetworkManager.SpawnManager.GetPlayerNetworkObject(rpcParams.Receive.SenderClientId);
        FixedString64Bytes pausedBy = default;
        if (requester != null && requester.TryGetComponent(out PlayerStats stats)) pausedBy.CopyFromTruncated(stats.Name ?? "");
        sharedPausedBy.Value = pausedBy;
        sharedPaused.Value = open;
    }

    public override void OnNetworkSpawn()
    {
        sharedPaused.OnValueChanged += OnSharedPauseChanged;
        // Joined while the game is paused. Before Start the menu doesn't exist yet; Start opens it then.
        if (menuBuilt && sharedPaused.Value) ApplyPauseMenu(true, sharedPausedBy.Value.ToString());
    }

    public override void OnNetworkDespawn()
    {
        sharedPaused.OnValueChanged -= OnSharedPauseChanged;
    }

    private void OnSharedPauseChanged(bool previous, bool next) => ApplyPauseMenu(next, sharedPausedBy.Value.ToString());

    /// <summary>Opens or closes the pause menu on this machine. pausedBy names who paused, for online sessions.</summary>
    public static void ApplyPauseMenu(bool open, string pausedBy)
    {
        // A player at an alchemy bench already has their own pause and cursor; leave them in it.
        if (PlayerStats.Instance != null && PlayerStats.Instance.TryGetComponent(out PlayerMovement movement) && movement.usingUI) return;
        if (open)
        {
            EventDeclarer.PauseGame?.Invoke();
            EventDeclarer.ShowPauseScreen?.Invoke();
            if (NetworkSession.IsOnline && !string.IsNullOrEmpty(pausedBy)) panel.Info.text = $"Game paused by {pausedBy}";
        }
        else
        {
            EventDeclarer.UnpauseGame?.Invoke();
            EventDeclarer.HidePauseScreen?.Invoke();
        }
    }

    static public void ShowPauseScreen()
    {
        UnityEngine.Cursor.lockState = CursorLockMode.None;   // Locks the cursor to the center of the screen
        UnityEngine.Cursor.visible = true;
        QuestInfoContainer.style.display = DisplayStyle.None;
        panel.Clear();

        PauseMenu.style.opacity = 0f;
        PauseMenu.style.display = DisplayStyle.Flex;
        PauseMenu.SetEnabled(true);


        ResumeButton.style.display = DisplayStyle.Flex;
        ResumeButton.style.width = StyleKeyword.Auto;
        // Closing the menu hides the info panel (HidePauseScreen), so show it again here.
        panel.Container.style.display = DisplayStyle.Flex;
        panel.Info.style.display = DisplayStyle.Flex;
        InventoryButton.style.display = DisplayStyle.Flex;
        QuitButton.style.display = DisplayStyle.Flex;
        ShowHostOnlyButtons();

        EaseInOpacity(PauseMenu, 350);
        EaseInOpacity(panel.Container, 350);
        MenuNavigation.FocusFirst(PauseMenu);
    }
    // Online, only the host restarts the game or changes host options.
    private static void ShowHostOnlyButtons()
    {
        RestartButton.style.display = NetworkSession.IsClientOnly ? DisplayStyle.None : DisplayStyle.Flex;
        if (HostOptionsButton != null) HostOptionsButton.style.display = NetworkSession.IsHost ? DisplayStyle.Flex : DisplayStyle.None;
    }
    static public void Pause()
    {
        paused = true;
        RecentlyPaused = true;

        PauseTime();


    }
    public static void PauseTime()
    {
        Time.timeScale = 0f;
    }
    public static void ResumeTime()
    {
        Time.timeScale = 1f;
    }
    /// <summary>Fades an element of the menu in, with the menu's pop.</summary>
    public static void EaseInOpacity(VisualElement element, int duration)
    {
        element.experimental.animation.Start(0f, 1f, duration, (e, v) => e.style.opacity = v)
            .Ease(Easing.OutCubic);

        PauseMenu.experimental.animation
        .Start(
            new Vector3(0.8f, 0.8f, 1f),
            Vector3.one,
            300,
            (e, v) => e.style.scale = new Scale(v)
        )
        .Ease(Easing.OutBack);
    }
    private static void EaseOutOpacity(VisualElement element, int duration)
    {
        element.experimental.animation.Start(1f, 0f, duration, (e, v) => e.style.opacity = v)
            .Ease(Easing.OutCubic)
            .OnCompleted(() => PauseMenu.style.display = DisplayStyle.None);

    }
    public static void HidePauseScreen()
    {
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;   // Locks the cursor to the center of the screen
        UnityEngine.Cursor.visible = false;
        panel.Container.style.display = DisplayStyle.None;
        QuestInfoContainer.style.display = DisplayStyle.Flex;

        PauseMenu.SetEnabled(false);

        EaseOutOpacity(PauseMenu, 350);
        EaseOutOpacity(panel.Container, 350);
    }

    private static void Resume()
    {
        paused = false;

        Instance.StartCoroutine(Instance.NotRecentlyPaused());
        ResumeTime();
    }


    public IEnumerator NotRecentlyPaused()
    {
        yield return RecentlyPausedDuration;
        RecentlyPaused = false;
    }
    #region level up pause
    private static void LevelUpPause(List<string> ImprovedAttributesList)
    {
        string message = $"Level {PlayerStats.Instance.Progression.CurrentLevel}! \n";
        foreach (string rewardDescription in ImprovedAttributesList)
            message += $"{rewardDescription} \n";

        // Time is shared online: one player levelling up must not stop the game on their machine only,
        // so online the level up is announced without pausing.
        if (NetworkSession.IsOnline)
        {
            if (FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.DisplayGoldenLetters(message, 4f);
            return;
        }

        ShowPauseScreen();
        PauseTime();
        panel.Info.text = message;
    }
    #endregion

    #region death pause
    private static void DeathPause(bool dead)
    {
        UnityEngine.Cursor.lockState = CursorLockMode.None;   // Locks the cursor to the center of the screen
        UnityEngine.Cursor.visible = true;

        PauseMenu.SetEnabled(true);
        PauseMenu.style.display = DisplayStyle.Flex;
        PauseMenu.style.opacity = 0f;

        QuitButton.style.display = DisplayStyle.Flex;
        ShowHostOnlyButtons();
        ResumeButton.style.display = DisplayStyle.None;
        InventoryButton.style.display = DisplayStyle.None;
        //InfoScrollElement.style.display = DisplayStyle.Flex;

        panel.Info.text = $"You have fallen asleep in death \n{QuestHandler.GetQuestCompletionStats()}\n";
        EaseInOpacity(PauseMenu, 350);
        MenuNavigation.FocusFirst(PauseMenu);

        Time.timeScale = 0f;
    }

    #endregion
    #endregion

    #region restart
    private static void Restart()
    {
        if (NetworkSession.IsClientOnly) return;
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;   // Locks the cursor to the center of the screen
        UnityEngine.Cursor.visible = false;
        Time.timeScale = 1f;
        // Restarting goes back to the slot's last save (or a fresh start if the game was never saved).
        GameSession.ReloadFromSlot();
        if (NetworkSession.IsHost)
        {
            // Unpause everyone, then reload the level with every player made again from the save (see NetworkPlayerSpawner).
            RequestPauseMenu(false);
            Unity.Netcode.NetworkManager.Singleton.GetComponent<NetworkPlayerSpawner>().RestartGameplay();
            return;
        }
        SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex);
    }
    #endregion

    #region quit to main menu
    private static void QuitToMainMenu()
    {
        // A client sends its character to the host first, so the host saves it as the client leaves.
        if (NetworkSession.IsClientOnly && NetworkPlayer.Local != null) NetworkPlayer.Local.PushCharacter();
        // Leaving ends this machine's part in an online session; when the host leaves, everyone returns to the start screen.
        if (NetworkSession.IsOnline && RelayConnectionManager.Instance != null) RelayConnectionManager.Instance.Disconnect();
        GameSession.End();
        SceneManager.LoadSceneAsync("StartScreen");
        Time.timeScale = 1f;

    }
    #endregion


}

//Easing.OutCubic     // default-feeling UI motion
//Easing.OutQuad      // snappy
//Easing.InOutCubic   // smooth panels
//Easing.OutBack      // overshoot (Hades-style)
//Easing.OutElastic   // attention grabber
