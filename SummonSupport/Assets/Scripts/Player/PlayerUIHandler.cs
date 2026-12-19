using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using SummonSupportEvents;
using System;
using Quest;

public class PlayerUIHandler : MonoBehaviour
{
    public static PlayerUIHandler Instance { get; private set; }

    [SerializeField] public GameObject DirectionArrow = null;
    [field: SerializeField] public bool ShowDirection { private set; get; } = false;

    private UIDocument uiDoc;
    private const string HealthBarClass = "healthbar";
    /// <summary>The HUD bars of the player's minions, and the one selected for orders (ResourceBarStyle.uss).</summary>
    private const string MinionHealthBarClass = "minion-healthbar";
    private const string SelectedMinionClass = "minion-healthbar--selected";


    PlayerStats playerStats;
    PlayerProgression progression;
    private VisualElement root;
    private VisualElement minionHPBars;
    private VisualElement playerUI;
    private VisualElement resourceBarsContainer;
    private ProgressBar playerHealthBar;
    private ProgressBar playerPowerBar;
    private ProgressBar playerXP_Bar;
    private VisualElement questInfoContainer;
    private Label questInfoLabel;
    private Label stormCountdownLabel;
    private VisualElement loadingScreen;
    private Label loadingTitle;
    private ProgressBar loadingProgress;

    private List<Quest_SO> ActiveQuests = new();



    [SerializeField] public List<GameObject> minions;// = new List<GameObject>();
    private Dictionary<LivingBeing, ProgressBar> HPDict = new Dictionary<LivingBeing, ProgressBar>();
    void Awake()
    {
        playerStats = GetComponent<PlayerStats>();
        progression = GetComponent<PlayerProgression>();
        if (NetworkSession.IsOnline) return;
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    public static void SetLocal(PlayerUIHandler handler)
    {
        Instance = handler;
    }

    void OnEnable()
    {
        EventDeclarer.RenameMinion?.AddListener(SetMinionName);
        EventDeclarer.NewMinionAdded?.AddListener(AddMinionHP);
        EventDeclarer.MinionRecycled?.AddListener(RemoveMinionHP);
        EventDeclarer.MinionDied?.AddListener(RemoveMinionHP);
        EventDeclarer.QuestStarted?.AddListener(AddActiveQuest);
        EventDeclarer.QuestCompleted?.AddListener(RemoveActiveQuest);
        EventDeclarer.UsingUI?.AddListener(HideResourceBars);
        playerStats.ResourceChanged += OnPlayerResourceChanged;
        progression.XpChanged += ShowPlayerXP;
        foreach (LivingBeing minion in HPDict.Keys) minion.ResourceChanged += OnMinionResourceChanged;
        BossStats.FightChanged += OnBossFightChanged;
        if (shownBoss != null)
        {
            shownBoss.ResourceChanged += OnBossResourceChanged;
            shownBossEffects.StatusEffectChanged += OnBossStatusEffectChanged;
        }
    }

    void OnDisable()
    {
        EventDeclarer.RenameMinion?.RemoveListener(SetMinionName);
        EventDeclarer.NewMinionAdded?.RemoveListener(AddMinionHP);
        EventDeclarer.MinionRecycled?.RemoveListener(RemoveMinionHP);
        EventDeclarer.MinionDied?.RemoveListener(RemoveMinionHP);
        EventDeclarer.QuestStarted?.RemoveListener(AddActiveQuest);
        EventDeclarer.QuestCompleted?.RemoveListener(RemoveActiveQuest);
        EventDeclarer.UsingUI?.RemoveListener(HideResourceBars);
        playerStats.ResourceChanged -= OnPlayerResourceChanged;
        progression.XpChanged -= ShowPlayerXP;
        foreach (LivingBeing minion in HPDict.Keys) minion.ResourceChanged -= OnMinionResourceChanged;
        BossStats.FightChanged -= OnBossFightChanged;
        if (shownBoss != null) StopWatchingBoss();
    }

    void Start()
    {
        SetUpUI();
        OnPlayerResourceChanged(playerStats, AttributeType.MaxHitpoints);
        OnPlayerResourceChanged(playerStats, AttributeType.CurrentHitpoints);
        OnPlayerResourceChanged(playerStats, AttributeType.MaxPower);
        OnPlayerResourceChanged(playerStats, AttributeType.CurrentPower);
        ShowPlayerXP();
        InvokeRepeating("QuestLocCheckLoop", 10, 5f);

    }

    private void SetUpUI()
    {
        uiDoc = UI_DocHandler.Instance.ui;
        root = uiDoc.rootVisualElement;
        playerUI = root.Q<VisualElement>("MainUI");

        resourceBarsContainer = playerUI.Q<VisualElement>("ResourceBars");
        playerHealthBar = resourceBarsContainer.Q<ProgressBar>("HealthBar");
        playerPowerBar = resourceBarsContainer.Q<ProgressBar>("PowerBar");
        playerXP_Bar = resourceBarsContainer.Q<ProgressBar>("XP_Bar");

        questInfoContainer = playerUI.Q<VisualElement>("QuestInfoContainer");
        questInfoLabel = questInfoContainer.Q<Label>("QuestInfoLabel");
        stormCountdownLabel = playerUI.Q<Label>("StormCountdownLabel");
        loadingScreen = root.Q<VisualElement>("LoadingScreen");
        loadingTitle = loadingScreen?.Q<Label>("LoadingTitle");
        loadingProgress = loadingScreen?.Q<ProgressBar>("LoadingProgress");



        minionHPBars = playerUI.Q<VisualElement>("MinionBarSlots");
        var craftingUI = root.Q<VisualElement>("CraftingUI");
        if (craftingUI != null)
            craftingUI.style.display = DisplayStyle.None;


        playerUI.style.opacity = 100f;
        craftingUI.style.opacity = 100f;

        // Quests can arrive before this label exists (online, a joining player is sent them as their player spawns).
        if (QuestHandler.ActiveQuests.Count > 0) ShowQuestInfo(QuestHandler.ActiveQuests[0]);

        SetUpBossBar();
    }

    #region Boss bar
    private const float BossTrailSpeed = 0.35f; // share of the bar per second the lost hitpoints' trail catches up
    private static readonly Color BossMarkerColor = new(1f, 0.93f, 0.75f, 0.9f);
    private static readonly Color PassedMarkerColor = new(1f, 0.93f, 0.75f, 0.25f);
    private const float BossStatusIconSize = 30f;
    private VisualElement bossBar, bossBarFill, bossBarTrail, bossBarMarkers, bossStatusEffects;
    private Label bossNameLabel, bossEpithetLabel, bossStageLabel, bossValueLabel;
    private BossStats shownBoss;
    private StatusEffectHandler shownBossEffects;
    private float bossShare = 1f, bossTrailShare = 1f;
    private readonly List<(VisualElement marker, float share)> bossMarkers = new();
    // One icon per kind of status effect on the boss, with its stacks.
    private readonly Dictionary<StatusEffectType, (VisualElement icon, Label stacks)> bossStatusIcons = new();

    // A boss whose fight is already on (a player joining mid-fight) shows at once.
    private void SetUpBossBar()
    {
        bossBar = playerUI.Q<VisualElement>("BossBar");
        if (bossBar == null) return;
        bossBarFill = bossBar.Q<VisualElement>("BossBarFill");
        bossBarTrail = bossBar.Q<VisualElement>("BossBarTrail");
        bossBarMarkers = bossBar.Q<VisualElement>("BossBarMarkers");
        bossNameLabel = bossBar.Q<Label>("BossName");
        bossEpithetLabel = bossBar.Q<Label>("BossEpithet");
        bossStageLabel = bossBar.Q<Label>("BossStage");
        bossValueLabel = bossBar.Q<Label>("BossBarValue");
        bossStatusEffects = bossBar.Q<VisualElement>("BossStatusEffects");
        foreach (BossStats boss in BossStats.All)
            if (boss.InFight) OnBossFightChanged(boss);
    }

    /// <summary>The boss being fought, whose bar is on screen; null when none is.</summary>
    public BossStats ShownBoss => shownBoss;

    /// <summary>The text under the boss bar: its stage, or that it is defeated.</summary>
    public string BossStageText => shownBoss != null ? bossStageLabel.text : null;

    // Every player sees the bar of the boss being fought, from the moment its fight starts until it ends or the boss is gone.
    private void OnBossFightChanged(BossStats boss)
    {
        if (bossBar == null || boss == null) return;
        bool gone = !boss.isActiveAndEnabled;
        if (!gone && boss.InFight)
        {
            if (shownBoss != boss) ShowBossBar(boss);
            ShowBossStage();
        }
        else if (boss == shownBoss)
        {
            if (!gone && boss.FightStage == BossStats.Defeated) bossStageLabel.text = "Defeated"; // until it is gone
            else HideBossBar();
        }
    }

    private void ShowBossBar(BossStats boss)
    {
        if (shownBoss != null) StopWatchingBoss();
        shownBoss = boss;
        boss.ResourceChanged += OnBossResourceChanged;
        shownBossEffects = boss.GetComponent<StatusEffectHandler>(); // its own: the being's SE_Handler is only set in its Start
        shownBossEffects.StatusEffectChanged += OnBossStatusEffectChanged;
        bossStatusEffects.Clear();
        bossStatusIcons.Clear();
        bossNameLabel.text = boss.Name;
        bossEpithetLabel.text = boss.Definition.Epithet;
        bossEpithetLabel.style.display = string.IsNullOrEmpty(boss.Definition.Epithet) ? DisplayStyle.None : DisplayStyle.Flex;
        Color fill = AbilityVfx.PaletteOf(boss.Definition.Element).Mid * 0.85f;
        fill.a = 1f;
        bossBarFill.style.backgroundColor = fill;

        // A marker where each later stage starts.
        bossBarMarkers.Clear();
        bossMarkers.Clear();
        foreach (float share in boss.StageThresholds())
        {
            VisualElement marker = new() { pickingMode = PickingMode.Ignore };
            marker.style.position = Position.Absolute;
            marker.style.left = Length.Percent(share * 100f);
            marker.style.top = 0;
            marker.style.bottom = 0;
            marker.style.width = 3;
            marker.style.marginLeft = -1;
            bossBarMarkers.Add(marker);
            bossMarkers.Add((marker, share));
        }
        bossShare = bossTrailShare = boss.GetPoolShare(AttributeType.CurrentHitpoints);
        ShowBossHitpoints();
        bossBar.style.display = DisplayStyle.Flex;
    }

    private void HideBossBar()
    {
        if (shownBoss != null) StopWatchingBoss();
        shownBoss = null;
        bossBar.style.display = DisplayStyle.None;
    }

    private void StopWatchingBoss()
    {
        shownBoss.ResourceChanged -= OnBossResourceChanged;
        shownBossEffects.StatusEffectChanged -= OnBossStatusEffectChanged;
    }

    // The boss's status effects show under its bar while they last, each kind once with its stacks.
    private void OnBossStatusEffectChanged(StatusEffects status, bool started)
    {
        if (status.Icon == null) return;
        int stacks = shownBossEffects.GetStatusEffectValue(status.EffectType);
        if (!bossStatusIcons.TryGetValue(status.EffectType, out var shown))
        {
            if (stacks <= 0) return;
            VisualElement icon = new() { pickingMode = PickingMode.Ignore };
            icon.style.width = BossStatusIconSize;
            icon.style.height = BossStatusIconSize;
            icon.style.marginLeft = 2;
            icon.style.marginRight = 2;
            Label count = new() { pickingMode = PickingMode.Ignore };
            count.style.position = Position.Absolute;
            count.style.right = 0;
            count.style.bottom = -2;
            count.style.fontSize = 14;
            count.style.color = new Color(1f, 0.95f, 0.85f);
            count.style.unityTextOutlineWidth = 1;
            count.style.unityTextOutlineColor = Color.black;
            icon.Add(count);
            bossStatusEffects.Add(icon);
            shown = (icon, count);
            bossStatusIcons.Add(status.EffectType, shown);
        }
        shown.icon.style.backgroundImage = new StyleBackground(status.Icon);
        shown.icon.style.display = stacks > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        shown.stacks.text = stacks > 1 ? stacks.ToString() : "";
    }

    /// <summary>How many kinds of status effect the boss bar shows now.</summary>
    public int BossStatusIconsShown
    {
        get
        {
            int count = 0;
            foreach (var (icon, _) in bossStatusIcons.Values)
                if (icon.style.display.value == DisplayStyle.Flex) count++;
            return count;
        }
    }

    private void ShowBossStage()
    {
        int stage = shownBoss.FightStage, stages = shownBoss.Definition.StageCount;
        string name = shownBoss.CurrentStage?.StageName;
        bossStageLabel.text = string.IsNullOrEmpty(name) ? $"Stage {stage + 1} of {stages}" : $"Stage {stage + 1} of {stages}: {name}";
    }

    private void OnBossResourceChanged(LivingBeing being, AttributeType attribute)
    {
        if (attribute == AttributeType.CurrentHitpoints || attribute == AttributeType.MaxHitpoints) ShowBossHitpoints();
    }

    private void ShowBossHitpoints()
    {
        if (shownBoss == null) return;
        bossShare = shownBoss.GetPoolShare(AttributeType.CurrentHitpoints);
        if (bossShare > bossTrailShare) bossTrailShare = bossShare; // healing shows at once; losses trail behind
        bossBarFill.style.width = Length.Percent(bossShare * 100f);
        bossBarTrail.style.width = Length.Percent(bossTrailShare * 100f);
        bossValueLabel.text = $"{Mathf.CeilToInt(shownBoss.GetAttribute(AttributeType.CurrentHitpoints))} / {Mathf.CeilToInt(shownBoss.GetAttribute(AttributeType.MaxHitpoints))}";
        foreach ((VisualElement marker, float share) in bossMarkers)
            marker.style.backgroundColor = bossShare < share ? PassedMarkerColor : BossMarkerColor;
    }

    // The lost hitpoints' trail catches up with the bar.
    void Update()
    {
        if (shownBoss == null || bossTrailShare <= bossShare) return;
        bossTrailShare = Mathf.Max(bossShare, bossTrailShare - BossTrailSpeed * Time.deltaTime);
        bossBarTrail.style.width = Length.Percent(bossTrailShare * 100f);
    }
    #endregion

    public void AddMinionHP(LivingBeing livingBeing)
    {
        if (!HPDict.ContainsKey(livingBeing))
        {
            ProgressBar minionHP = new();
            minionHP.AddToClassList(HealthBarClass);
            minionHP.AddToClassList(MinionHealthBarClass);
            HPDict.Add(livingBeing, minionHP);
            livingBeing.ResourceChanged += OnMinionResourceChanged;
            ShowMinionHitpoints(minionHP, livingBeing);
            if (minionHPBars == null) Debug.Log("Error: minion HP visual element doesnt exist");
            minionHPBars.Add(minionHP);
            // Clicking a minion's bar selects it for orders, or deselects it.
            minionHP.RegisterCallback<ClickEvent>(_ => minionHP.EnableInClassList(SelectedMinionClass, CommandMinion.ToggleSelectedMinion(livingBeing)));
        }
        CommandMinion.SetMinionHPColor(playerStats.GetHighestAffinity(out float dontCare, 1));
    }
    /// <summary> The HP, power and XP bars are hidden while the player uses a bench, whose screens take their place. </summary>
    private void HideResourceBars(bool usingUI)
    {
        resourceBarsContainer.style.visibility = usingUI ? Visibility.Hidden : Visibility.Visible;
    }

    private void SetMinionName(LivingBeing minionStats)
    {
        if (HPDict.TryGetValue(minionStats, out ProgressBar minionHP))
            ShowMinionHitpoints(minionHP, minionStats);

    }


    public void RemoveMinionHP(GameObject minion)
    {
        if (minion.TryGetComponent(out LivingBeing livingBeing))
        {
            CommandMinion.ForgetSelectedMinion(livingBeing);
            ProgressBar minionHP = GetLivingBeingHPBar(livingBeing);
            if (minionHP != null)
            {
                livingBeing.ResourceChanged -= OnMinionResourceChanged;
                HPDict.Remove(livingBeing);
                minionHPBars.Remove(minionHP);
            }
        }

    }
    private ProgressBar GetLivingBeingHPBar(LivingBeing minion)
    {
        if (HPDict.TryGetValue(minion, out ProgressBar bar))
            return bar;
        else
        {
            return null;
        }
    }

    private void OnMinionResourceChanged(LivingBeing minion, AttributeType attributeType)
    {
        if (attributeType != AttributeType.CurrentHitpoints && attributeType != AttributeType.MaxHitpoints) return;
        if (HPDict.TryGetValue(minion, out ProgressBar hpBar)) ShowMinionHitpoints(hpBar, minion);
    }

    // The bar's maximum is the minion's maximum hitpoints (temporary changes included), set every time, so it
    // matches the bar above the minion's head however its hitpoints or maximum changed since the bar was made.
    private static void ShowMinionHitpoints(ProgressBar hpBar, LivingBeing minion)
    {
        float hp = minion.GetAttribute(AttributeType.CurrentHitpoints);
        hpBar.highValue = Mathf.Max(1f, minion.GetAttribute(AttributeType.MaxHitpoints));
        hpBar.value = hp;
        hpBar.title = $"{minion.Name} HP: {hp}";
    }

    private void OnPlayerResourceChanged(LivingBeing player, AttributeType attributeType)
    {
        if (playerHealthBar == null) return; // the UI is set up in Start
        float value = player.GetAttribute(attributeType);
        switch (attributeType)
        {
            case AttributeType.CurrentHitpoints: playerHealthBar.value = value; break;
            case AttributeType.MaxHitpoints: playerHealthBar.highValue = value; break;
            case AttributeType.CurrentPower: playerPowerBar.value = value; break;
            case AttributeType.MaxPower: playerPowerBar.highValue = value; break;
        }
    }

    private void ShowPlayerXP()
    {
        if (playerXP_Bar == null) return;
        playerXP_Bar.value = progression.CurrentXP;
        playerXP_Bar.highValue = progression.MaxXP;
    }

    public void ShowQuestInfo(Quest_SO quest)
    {
        if (questInfoLabel != null)
        {
            questInfoLabel.text = $"{QuestHandler.GetQuestInfo(quest)}";
        }
    }
    /// <summary>The quiet line at the top of the screen counting down to the next storm; null hides it.</summary>
    #region Where the next storm comes from
    private const string StormGlowClass = "storm-glow";
    private const float StormGlowEdgeInset = 0.08f; // share of the screen kept between an off-screen glow and the edge

    private readonly List<VisualElement> stormGlows = new();
    private readonly List<Vector3> stormEntrances = new();
    private readonly List<Color> stormColors = new();
    private StormGlowLook stormGlowLook;
    private bool stormGlowsChanged;

    /// <summary>
    /// A faint glow on the HUD at each of these places (where the next storm's paths meet the village), in their
    /// path's element colour; while one is off screen its glow sits at the screen's edge, towards it. None hides them.
    /// How it looks is the map generator's (WorldGenerator.StormGlow).
    /// </summary>
    public void ShowStormEntrances(IReadOnlyList<(Vector3 position, Color color)> entrances, StormGlowLook look)
    {
        stormGlowLook = look ?? new StormGlowLook();
        stormEntrances.Clear();
        stormColors.Clear();
        foreach ((Vector3 position, Color color) in entrances)
        {
            stormEntrances.Add(position);
            stormColors.Add(color);
        }
        stormGlowsChanged = true;
    }

    void LateUpdate()
    {
        if (playerUI == null || root.panel == null) return; // the HUD is set up in Start
        if (stormGlowsChanged) UpdateStormGlows();
        if (stormEntrances.Count == 0) return;
        Camera camera = Camera.main;
        if (camera == null) return;
        float pulse = Mathf.Clamp01(stormGlowLook.Strength + stormGlowLook.Pulse * Mathf.Sin(Time.unscaledTime * stormGlowLook.PulseSpeed * 2f * Mathf.PI));
        for (int i = 0; i < stormEntrances.Count; i++)
        {
            Vector2 screen = StormGlowScreenPoint(camera, stormEntrances[i]);
            Vector2 panel = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            VisualElement glow = stormGlows[i];
            glow.style.translate = new Translate(panel.x - stormGlowLook.Size / 2f, panel.y - stormGlowLook.Size / 2f);
            glow.style.opacity = pulse;
        }
    }

    private void UpdateStormGlows()
    {
        stormGlowsChanged = false;
        while (stormGlows.Count < stormEntrances.Count)
        {
            VisualElement glow = new() { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            glow.AddToClassList(StormGlowClass);
            playerUI.Insert(0, glow); // behind the rest of the HUD
            stormGlows.Add(glow);
        }
        for (int i = 0; i < stormGlows.Count; i++)
        {
            bool shown = i < stormEntrances.Count;
            stormGlows[i].style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) continue;
            stormGlows[i].style.unityBackgroundImageTintColor = stormColors[i];
            stormGlows[i].style.width = stormGlowLook.Size;
            stormGlows[i].style.height = stormGlowLook.Size;
        }
    }

    // On screen: where the place is. Off screen or behind the camera: on the inset edge, in its direction from the centre.
    private static Vector2 StormGlowScreenPoint(Camera camera, Vector3 world)
    {
        Vector3 screen = camera.WorldToScreenPoint(world);
        Vector2 center = new(Screen.width / 2f, Screen.height / 2f);
        Vector2 offset = new Vector2(screen.x, screen.y) - center;
        if (screen.z < 0f) offset = -offset;
        Vector2 half = new(center.x * (1f - StormGlowEdgeInset), center.y * (1f - StormGlowEdgeInset));
        bool onScreen = screen.z > 0f && Mathf.Abs(offset.x) <= half.x && Mathf.Abs(offset.y) <= half.y;
        if (onScreen) return center + offset;
        if (offset.sqrMagnitude < 0.0001f) offset = Vector2.down;
        float toEdge = Mathf.Min(offset.x != 0f ? half.x / Mathf.Abs(offset.x) : float.MaxValue, offset.y != 0f ? half.y / Mathf.Abs(offset.y) : float.MaxValue);
        return center + offset * toEdge;
    }
    #endregion

    public void ShowStormCountdown(string text)
    {
        if (stormCountdownLabel == null) return;
        stormCountdownLabel.text = text ?? "";
        stormCountdownLabel.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
    }

    /// <summary>The full-screen loading screen, while the party travels to another village; progress from 0 to 1.</summary>
    public void ShowLoadingScreen(string title, float progress)
    {
        if (loadingScreen == null) return;
        loadingTitle.text = title;
        loadingProgress.value = progress * 100f;
        loadingScreen.style.display = DisplayStyle.Flex;
    }

    public void HideLoadingScreen()
    {
        if (loadingScreen != null) loadingScreen.style.display = DisplayStyle.None;
    }

    private void AddActiveQuest(Quest_SO quest) => ActiveQuests.Add(quest);
    private void RemoveActiveQuest(Quest_SO quest) => ActiveQuests.Remove(quest);


    public void ShowCompletedQuestInfo(Quest_SO quest)
    {
        if (questInfoLabel != null)
        {
            questInfoLabel.text = $"{quest.QuestName} Completed!\n {quest.CompletionString}";
        }
    }

    public void QuestLocCheckLoop()
    {
        if (QuestHandler.HasActiveLocationQuest(out Transform goalTransform))
            ShowQuestArrow(goalTransform);
    }
    public void ShowQuestArrow(Transform goalTransform)
    {
        if (!ShowDirection) return;
        GameObject arrow = null;
        if (DirectionArrow != null)
        {
            arrow = Instantiate(DirectionArrow, new Vector3(transform.position.x, transform.position.y + 1.4f, transform.position.z), Quaternion.identity, transform);
            if (arrow.TryGetComponent(out RotateToFace script))
            {
                script.Initialize(goalTransform);
            }
            else Destroy(arrow);
        }
    }
}
