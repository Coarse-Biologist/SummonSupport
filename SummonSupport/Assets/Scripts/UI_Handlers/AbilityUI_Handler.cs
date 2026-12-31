using System.Collections;
using System.Collections.Generic;
using SummonSupportEvents;
using UnityEngine;
using UnityEngine.UIElements;


public class AbilityUI_Handler : MonoBehaviour
{
    public AbilityUI_Handler Instance { private set; get; }

    #region class variables
    [SerializeField]
    public UIDocument uiDoc;
    private VisualElement root;
    private Dictionary<int, ProgressBar> ProgressBarDict = new();
    private Dictionary<int, Ability> abilityIntProgressBarDict = new();



    #region all ProgressBars

    private ProgressBar ProgressBarL1;
    private ProgressBar ProgressBarL2;
    private ProgressBar ProgressBarL3;
    private ProgressBar ProgressBarL4;
    private ProgressBar ProgressBarL5;
    private ProgressBar ProgressBarL6;

    #endregion

    private bool isSetUp;

    #endregion

    #region SetUp
    public void Awake()
    {
        if (Instance != null)
        {
            Instance = this;
        }
    }
    // Not in Awake: another player's copy wakes before NetworkPlayer disables it, and would clear the local player's bar.
    void Start()
    {
        if (!EnsureSetUp()) Debug.LogWarning("AbilityUI_Handler has no UIDocument yet; the ability bar will be set up when one exists.");
    }

    // The player can be created before the level's UI document (e.g. spawned while a level is loading),
    // so the bar is set up on first use, from the level's UI document, instead of only in Awake.
    private bool EnsureSetUp()
    {
        if (isSetUp && uiDoc != null) return true;
        // A player that outlives a level (e.g. a restart online) has to bind to the new level's UI document.
        isSetUp = false;
        if (uiDoc == null && UI_DocHandler.Instance != null) uiDoc = UI_DocHandler.Instance.ui;
        if (uiDoc == null) return false;
        Setup();
        return isSetUp;
    }

    void OnEnable()
    {
        EventDeclarer.SlotChanged?.AddListener(SetAbilitySlot);
        EventDeclarer.SlotEmptied?.AddListener(EmptyAbilitySlot);
        EventDeclarer.AbilityUsed?.AddListener(AbilityUsed);

        EventDeclarer.NewAbilityUI?.AddListener(SetAbilitySlot);

        InputPrompts.Changed += ShowSlots;
        ShowSlots();
    }
    void OnDisable()
    {
        EventDeclarer.SlotChanged?.RemoveListener(SetAbilitySlot);
        EventDeclarer.SlotEmptied?.RemoveListener(EmptyAbilitySlot);
        EventDeclarer.AbilityUsed?.RemoveListener(AbilityUsed);

        EventDeclarer.NewAbilityUI?.RemoveListener(SetAbilitySlot);

        InputPrompts.Changed -= ShowSlots;
    }
    private void GetAllProgressBars()
    {
        root = uiDoc.rootVisualElement;

        VisualElement leftSlots = root.Q<VisualElement>("AbilitySlotsL");
        VisualElement rightSlots = root.Q<VisualElement>("AbilitySlotsR");


        ProgressBarL1 = leftSlots.Q<ProgressBar>("AbilitySlotL1");
        ProgressBarL2 = leftSlots.Q<ProgressBar>("AbilitySlotL2");
        ProgressBarL3 = leftSlots.Q<ProgressBar>("AbilitySlotL3");
        ProgressBarL4 = leftSlots.Q<ProgressBar>("AbilitySlotL4");
        ProgressBarL5 = leftSlots.Q<ProgressBar>("AbilitySlotL5");
        ProgressBarL6 = leftSlots.Q<ProgressBar>("AbilitySlotL6");
    }

    private void InitializeProgressBarDict()
    {
        ProgressBarDict.Add(0, ProgressBarL1);
        ProgressBarDict.Add(1, ProgressBarL2);
        ProgressBarDict.Add(2, ProgressBarL3);
        ProgressBarDict.Add(3, ProgressBarL4);
        ProgressBarDict.Add(4, ProgressBarL5);
        ProgressBarDict.Add(5, ProgressBarL6);

        abilityIntProgressBarDict.Add(0, null);
        abilityIntProgressBarDict.Add(1, null);
        abilityIntProgressBarDict.Add(2, null);
        abilityIntProgressBarDict.Add(3, null);
        abilityIntProgressBarDict.Add(4, null);
        abilityIntProgressBarDict.Add(5, null);

    }

    private void Setup()
    {
        ProgressBarDict.Clear();
        abilityIntProgressBarDict.Clear();
        GetAllProgressBars();
        InitializeProgressBarDict();
        isSetUp = true;
        ShowSlots();
    }
    #endregion

    #region Ability slot changed invoke response
    public void SetAbilitySlot(int slotIndex, Ability ability)
    {
        if (ability == null || !EnsureSetUp() || !abilityIntProgressBarDict.ContainsKey(slotIndex)) return;

        // An ability is only ever in one slot: it leaves the one it was in.
        for (int slot = 0; slot < PlayerAbilityHandler.SlotCount; slot++)
            if (abilityIntProgressBarDict[slot] == ability) abilityIntProgressBarDict[slot] = null;
        abilityIntProgressBarDict[slotIndex] = ability;
        ShowSlots();
    }

    private void EmptyAbilitySlot(int slotIndex)
    {
        if (!EnsureSetUp() || !abilityIntProgressBarDict.ContainsKey(slotIndex)) return;
        abilityIntProgressBarDict[slotIndex] = null;
        ShowSlots();
    }

    // Each slot's bar shows its ability and the control that uses it, on the device in use (InputPrompts).
    private void ShowSlots()
    {
        if (!isSetUp || uiDoc == null) return;
        foreach (KeyValuePair<int, ProgressBar> slotBar in ProgressBarDict)
        {
            Ability ability = abilityIntProgressBarDict[slotBar.Key];
            string control = InputPrompts.Fill(PlayerAbilityHandler.SlotPrompts[slotBar.Key]);
            slotBar.Value.title = ability != null ? $"{ability.Name} ({control})" : $"({control})";
            slotBar.Value.style.backgroundImage = ability != null ? new StyleBackground(ability.Icon) : StyleKeyword.Null;
        }
    }

    private void AbilityUsed(int index)
    {
        if (!EnsureSetUp() || !ProgressBarDict.TryGetValue(index, out ProgressBar abilityProgressBar)) return;
        abilityIntProgressBarDict.TryGetValue(index, out Ability ability);
        if (abilityProgressBar == null) return;
        if (ability == null) return;
        // The cooldown the local player's cast actually started (mods and lethargy included).
        float cooldown = PlayerStats.Instance != null && PlayerStats.Instance.abilityHandler != null
            ? PlayerStats.Instance.abilityHandler.GetCooldownDuration(ability)
            : ability.Cooldown;

        abilityProgressBar.highValue = cooldown;
        abilityProgressBar.value = cooldown;


        StartCoroutine(DrainCooldown(index, cooldown));
    }

    private IEnumerator DrainCooldown(int index, float duration)
    {
        ProgressBar progressBar = ProgressBarDict[index];
        float elapsed = 0f;

        while (elapsed < duration)
        {
            yield return null;
            elapsed += Time.deltaTime;
            progressBar.value = Mathf.Max(progressBar.highValue - elapsed, 0);
        }

        progressBar.value = 0;
    }


    #endregion

}
