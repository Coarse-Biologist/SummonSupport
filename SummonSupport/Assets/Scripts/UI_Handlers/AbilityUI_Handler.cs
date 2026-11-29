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
    private Dictionary<ProgressBar, string> ProgressBarButtonNameDict = new();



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

        EnsureSetUp();
    }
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
        EventDeclarer.AbilityUsed?.AddListener(AbilityUsed);

        EventDeclarer.NewAbilityUI?.AddListener(SetAbilitySlot);

    }
    void OnDisable()
    {
        EventDeclarer.SlotChanged?.RemoveListener(SetAbilitySlot);
        EventDeclarer.AbilityUsed?.RemoveListener(AbilityUsed);

        EventDeclarer.NewAbilityUI?.RemoveListener(SetAbilitySlot);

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

        ProgressBarButtonNameDict.Add(ProgressBarL1, "(1)");
        ProgressBarButtonNameDict.Add(ProgressBarL2, "(2)");
        ProgressBarButtonNameDict.Add(ProgressBarL3, "(3)");
        ProgressBarButtonNameDict.Add(ProgressBarL4, "(Q)");
        ProgressBarButtonNameDict.Add(ProgressBarL5, "(E)");
        ProgressBarButtonNameDict.Add(ProgressBarL6, "(F)");

    }

    private void Setup()
    {
        ProgressBarDict.Clear();
        abilityIntProgressBarDict.Clear();
        ProgressBarButtonNameDict.Clear();
        GetAllProgressBars();
        InitializeProgressBarDict();
        isSetUp = true;
    }
    #endregion

    #region Ability slot changed invoke response
    public void SetAbilitySlot(int slotIndex, Ability ability)
    {

        if (ability == null || !EnsureSetUp() || !abilityIntProgressBarDict.ContainsKey(slotIndex)) return;
        else
        {
            foreach (KeyValuePair<int, Ability> intAbilityKVP in abilityIntProgressBarDict)
            {
                int slot = intAbilityKVP.Key;
                if (intAbilityKVP.Value == ability) ProgressBarDict[slot].title = ProgressBarButtonNameDict[ProgressBarDict[slot]];
            }
            //else if (slotIndex <= abilityIntProgressBarDict.Keys.Count) // check if the index is usable

            //remove ability from previous location, if it has one. (avoid double slotting)
            abilityIntProgressBarDict[slotIndex] = ability; // set ability to the slot
            SetAbilityIcon(slotIndex, ability);

        }
    }

    private void SetAbilityIcon(int slotIndex, Ability ability)
    {
        if (ability == null)
            return;

        if (ProgressBarDict.TryGetValue(slotIndex, out ProgressBar bar))
        {
            bar.title = $"{ability.Name} {ProgressBarButtonNameDict[bar]}";
            bar.style.backgroundImage = new StyleBackground(ability.Icon);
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
        //Logging.Info($"Ability {ability.name} with cooldown {cooldown} has been used.");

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
