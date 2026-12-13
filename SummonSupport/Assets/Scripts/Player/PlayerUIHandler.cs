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
    private VisualTreeAsset UIPrefabAssets;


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
    private int activeQuestIndex = 0;
    private Label questInfoLabel;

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
        EventDeclarer.renameMinion?.AddListener(SetMinionName);
        EventDeclarer.newMinionAdded?.AddListener(AddMinionHP);
        EventDeclarer.minionRecycled?.AddListener(RemoveMinionHP);
        EventDeclarer.minionDied?.AddListener(RemoveMinionHP);
        EventDeclarer.QuestStarted?.AddListener(AddActiveQuest);
        EventDeclarer.QuestCompleted?.AddListener(RemoveActiveQuest);
        playerStats.ResourceChanged += OnPlayerResourceChanged;
        progression.XpChanged += ShowPlayerXP;
        foreach (LivingBeing minion in HPDict.Keys) minion.ResourceChanged += OnMinionResourceChanged;
    }

    void OnDisable()
    {
        EventDeclarer.renameMinion?.RemoveListener(SetMinionName);
        EventDeclarer.newMinionAdded?.RemoveListener(AddMinionHP);
        EventDeclarer.minionRecycled?.RemoveListener(RemoveMinionHP);
        EventDeclarer.minionDied?.RemoveListener(RemoveMinionHP);
        EventDeclarer.QuestStarted?.RemoveListener(AddActiveQuest);
        EventDeclarer.QuestCompleted?.RemoveListener(RemoveActiveQuest);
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
        UIPrefabAssets = UI_DocHandler.Instance.UIPrefabAssets;
        root = uiDoc.rootVisualElement;
        playerUI = root.Q<VisualElement>("MainUI");

        resourceBarsContainer = playerUI.Q<VisualElement>("ResourceBars");
        playerHealthBar = resourceBarsContainer.Q<ProgressBar>("HealthBar");
        playerPowerBar = resourceBarsContainer.Q<ProgressBar>("PowerBar");
        playerXP_Bar = resourceBarsContainer.Q<ProgressBar>("XP_Bar");

        questInfoContainer = playerUI.Q<VisualElement>("QuestInfoContainer");
        questInfoLabel = questInfoContainer.Q<Label>("QuestInfoLabel");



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
        //Debug.Log($"adding health bar for {livingBeing}");
        TemplateContainer prefabContainer = UIPrefabAssets.Instantiate();

        ProgressBar minionHP = prefabContainer.Q<ProgressBar>("HealthbarPrefab");

        if (HPDict.TryAdd(livingBeing, minionHP))
        {
            livingBeing.ResourceChanged += OnMinionResourceChanged;
            if (minionHP == null) minionHP = new ProgressBar();
            ShowMinionHitpoints(minionHP, livingBeing);
            if (minionHPBars == null) Debug.Log("Error: minion HP visual element doesnt exist");
            minionHPBars.Add(minionHP);
            minionHP.RegisterCallback<ClickEvent>(evt => OnMinionSelect(minionHP));
        }
        CommandMinion.SetMinionHPColor(playerStats.GetHighestAffinity(out float dontCare, 1));
        //else Debug.Log("The minion HP progress bar is already present ");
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
    private LivingBeing GetLivingBeingFromHPBar(ProgressBar minionHP)
    {
        LivingBeing minion = null;
        foreach (KeyValuePair<LivingBeing, ProgressBar> kvp in HPDict)
            if (HPDict[kvp.Key] == minionHP)
            {
                minion = kvp.Key;
                return minion;
            }
        return minion;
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
    private void OnMinionSelect(ProgressBar minionHP)
    {
        LivingBeing minionStats = GetLivingBeingFromHPBar(minionHP);
        if (minionStats == null) return;

        bool selected = CommandMinion.ToggleSelectedMinion(minionStats);
        SetHPGlow(minionHP, selected);
    }

    private void SetHPGlow(ProgressBar minionHP, bool glow)
    {
        Color color = glow ? Color.yellow : Color.clear;
        minionHP.style.borderBottomColor = color;
        minionHP.style.borderRightColor = color;
        minionHP.style.borderLeftColor = color;
        minionHP.style.borderTopColor = color;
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
