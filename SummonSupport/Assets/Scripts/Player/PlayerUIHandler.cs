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
    }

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
