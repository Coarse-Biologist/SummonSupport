#region Imports

using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using System;
using System.Linq;
using SummonSupportEvents;
using static StatusEffectsLibrary;
using SS_Structs;



#endregion

public class AlchemyBenchUI : MonoBehaviour, I_Interactable
{
    public static AlchemyBenchUI Instance { get; private set; }
    #region Class Variables

    #region Constants

    #region UI assets
    private VisualTreeAsset UIPrefabAssets;
    [SerializeField] Sprite alchemyBackground;
    [Tooltip("Elemental knowledge needed before an element can be selected for crafting minions.")]
    [SerializeField] private int minKnowledgeForElementToggle = 10;

    #endregion

    private UIDocument ui;
    private VisualElement root;
    private VisualElement interactWindow;
    private VisualElement craftingUI;
    private VisualElement centerPanel;
    private VisualElement topRightPanel;
    private VisualElement bottomRightPanel;
    private ScrollView bottomLeftPanel;
    #region Ability crafting / slotting
    private Ability selectedAbility;
    private DropdownField dropdownField;

    private List<string> SlotNames = new List<string>() { "1", "2", "3", "Q", "E", "F" };
    private int abilitySlot;
    private PlayerAbilityHandler playerAbilityHandler;

    #endregion

    //private Label instructions;
    private Label moreInfoContainer;

    private AlchemyHandler alchemyHandler;

    #endregion

    #region Runtime Variables
    private Dictionary<CraftingPotential, int> selectedCraftingPotential = new()
    {
        {CraftingPotential.OrganMass, 0 },
        {CraftingPotential.CorePower, 0 },
        {CraftingPotential.EtherDensity, 0 },
    };

    //private Dictionary<AlchemyLoot, int> selectedIngredients = new();
    private Element selectedElement = Element.None;
    private MinionStats minionToUpgrade;
    private MinionStats minionToRecycle;

    #region ability modding
    private AbilityModHandler ModHandler;

    private AbilityModTypes selectedModType = AbilityModTypes.None;
    private StatusEffects selectedStatusEffect = null;


    #region player upgrades

    public static Dictionary<LevelRewards, int> selectedPlayerUpgrades = new()
        {
        {LevelRewards.MaximumHealth, 0},
        {LevelRewards.MaximumPower, 0},
        {LevelRewards.HealthRegeneration, 0},
        {LevelRewards.PowerRegeneration, 0},
        {LevelRewards.ElementalAffinity, 0},
        {LevelRewards.TotalControlllableMinions, 0},
        };
    private int selectedUpgradeCost = 0;

    #endregion

    #endregion

    private bool elementsGenerated = false;

    // For B / Circle: back from a sub-screen to the bench's main screen, and from there away from the bench.
    private bool inUse = false;
    private bool onDefaultScreen = false;

    #endregion

    #endregion

    #region Setup



    void Awake()
    {
        Instance = this;
        alchemyHandler = GetComponent<AlchemyHandler>();
    }

    void Start()
    {
        ui = UI_DocHandler.Instance.ui;
        UIPrefabAssets = UI_DocHandler.Instance.UIPrefabAssets;

        root = ui.rootVisualElement;
        interactWindow = root.Q<VisualElement>("Interact");
        craftingUI = root.Q<VisualElement>("CraftingUI");
        centerPanel = craftingUI.Q<VisualElement>("CenterPanel");
        topRightPanel = craftingUI.Q<VisualElement>("TopRightPanel");
        bottomLeftPanel = craftingUI.Q<ScrollView>("BottomLeftPanel");
        //craftAbilityButton = mainCraftingOptions.Q<VisualElement>("ConcoctButton");

        //instructions = craftingUI.Q<Label>("Instructions");
        bottomRightPanel = craftingUI.Q<VisualElement>("BottomRightPanel");
        moreInfoContainer = bottomRightPanel.Q<Label>("CraftingResults");
        interactWindow.style.display = DisplayStyle.None;
        craftingUI.style.display = DisplayStyle.None;

        ModHandler = AbilityModHandler.Instance;

        if (ModHandler == null)
        {
            Debug.Log("No modhandler found");
        }


        //ShowBackground();
    }

    void Update()
    {
        if (!inUse || !MenuNavigation.CancelPressedThisFrame()) return;
        if (onDefaultScreen) QuitAlchemyUI();
        else ShowDefaultScreen();
    }
    #endregion

    #region Trigger effects

    public void ShowInteractionOption()
    {
        FloatingInfoHandler.Instance.ShowInteractionOption(new Vector3(transform.position.x, transform.position.y + 2, transform.position.z), "Z to use alchemy bench");
    }

    public void HideInteractionOption()
    {
        FloatingInfoHandler.Instance.HideInteractionOption();
    }

    #endregion

    #region Begin and end workbench use
    private void TogglePlayerUsingUI(bool isUsing, AnimationControllerScript anim = null)
    {
        EventDeclarer.UsingUI?.Invoke(isUsing);

        if (isUsing)
        {
            EventDeclarer.PauseGame?.Invoke();

            if (anim != null)
            {
                anim.SetUpdateMode(AnimatorUpdateMode.UnscaledTime);
                //Debug.Log("Changing animation? but probably time scale is 0");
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
    private void UseAlchemyObjectInteraction(bool On)
    {
        if (TryGetComponent(out AlchemyObjectInteraction itemInteraction))
        {
            if (On)
                itemInteraction.Interact(gameObject);
            else itemInteraction.HideInteractionOption();
        }

    }
    public void Interact(GameObject Player)//WithWorkBench()
    {

        UseAlchemyObjectInteraction(true);

        UnityEngine.Cursor.lockState = CursorLockMode.None;   // Locks the cursor to the center of the screen
        UnityEngine.Cursor.visible = true;

        if (Player.TryGetComponent(out PlayerAbilityHandler abilityHandler))
            playerAbilityHandler = abilityHandler;
        else return;
        Time.timeScale = 0f;
        inUse = true;

        HideInteractionOption();
        TogglePlayerUsingUI(true, Player.GetComponent<AnimationControllerScript>());
        ShowUI(craftingUI);
        ShowDefaultScreen();


    }
    private void ShowDefaultScreen()
    {

        ClearAllPanels(true);
        ResetVars();
        SetInstructionsText("Manage minions or abilities here at your alchemy station");
        Button playerManagementButton = CreateButton("Player", centerPanel);
        Button abilityManagementOptions = CreateButton("Abilities", centerPanel);
        Button minionManagementOptions = CreateButton("Minions", centerPanel);
        Button quitButton = CreateButton("Quit", centerPanel);

        playerManagementButton.clicked += () => ShowPlayerManagementOptions();
        abilityManagementOptions.clicked += () => ShowAbilityManagementOptions();
        minionManagementOptions.clicked += () => ShowMinionManagementOptions();
        quitButton.clicked += () => QuitAlchemyUI();
        onDefaultScreen = true;
    }
    #region player upgrade handling
    private void ShowPlayerManagementOptions()
    {
        ClearAllPanels(true);
        ResetVars();

        SetInstructionsText($"Use skill-points to purchase upgrades. \nYou have {PlayerStats.Instance.SkillPoints} skill-points.");
        Button backButton = CreateButton("Back", centerPanel);

        Button confirmButton = CreateButton("Confirm", topRightPanel);
        Button clearButton = CreateButton("Clear Selection", topRightPanel);

        backButton.clicked += () => ShowDefaultScreen();
        confirmButton.clicked += () => HandleplayerUpgradeAttempt();
        clearButton.clicked += () => ClearSelectedPlayerUpgrades();


        ShowPlayerUpgradeOptions();

    }

    private void ShowPlayerUpgradeOptions()
    {
        foreach (LevelRewards reward in LevelUpHandler.RewardsCostDict.Keys)
        {

            Button button = CreateButton(LevelUpHandler.RewardsDescriptionDict[reward], bottomLeftPanel);
            if (button.text.Contains("Affinity"))
                button.clicked += () => ShowElementToggles(bottomLeftPanel);

            button.clicked += () => TryAddSelectedPlayerUpgrade(reward);
            button.clicked += () => SetPlayerUpgradeInfo();
        }
    }
    private void HandleplayerUpgradeAttempt()
    {
        PlayerStats.Instance.ExpendSkillPoints(selectedUpgradeCost);
        SetInstructionsText($"Upgrade successful! \nYou have {PlayerStats.Instance.SkillPoints} skill-points.");
        PlayerStats.Instance.GainLevelRewards(selectedPlayerUpgrades, selectedElement);
        ClearSelectedPlayerUpgrades();
    }

    private void TryAddSelectedPlayerUpgrade(LevelRewards reward)
    {
        int price = LevelUpHandler.RewardsCostDict[reward];

        if (selectedUpgradeCost + price <= PlayerStats.Instance.SkillPoints)
        {
            selectedUpgradeCost += price;
            selectedPlayerUpgrades[reward] += 1;
        }
        else Debug.Log($"Insufficient skill-points for the upgrade {reward}");
    }

    private void ClearSelectedPlayerUpgrades()
    {
        selectedUpgradeCost = 0;
        foreach (LevelRewards key in selectedPlayerUpgrades.Keys.ToList())
        {
            selectedPlayerUpgrades[key] = 0;
        }
    }

    private void SetPlayerUpgradeInfo()
    {
        //Debug.Log($"trying to add text info");

        string text = $"Select upgrades. Remaining Skill-Points: {PlayerStats.Instance.SkillPoints - selectedUpgradeCost}. Currently selected upgrades:";
        foreach (var rewardKvp in selectedPlayerUpgrades)
        {
            if (rewardKvp.Value != 0)
            {
                text += $"\n{LevelUpHandler.RewardsDescriptionDict[rewardKvp.Key]} x {rewardKvp.Value}";
            }
        }

        SetInstructionsText(text);
    }


    #endregion

    private void ShowMinionManagementOptions()
    {
        ClearAllPanels(true);
        ResetVars();

        SetInstructionsText("Craft, upgrade or recycle minions for parts.");

        Button craftMinionsButton = CreateButton("Craft", centerPanel);
        Button minionManagementOptions = CreateButton("Upgrade", centerPanel);

        Button recycleButton = CreateButton("Recycle", centerPanel);
        Button backButton = CreateButton("Back", centerPanel);


        craftMinionsButton.clicked += () => ShowCraftingOptions();
        minionManagementOptions.clicked += () => HandleUpgradeDisplay();
        recycleButton.clicked += () => ShowRecycleOptions();
        backButton.clicked += () => ShowDefaultScreen();


    }

    private void ShowAbilityManagementOptions()
    {
        ClearAllPanels(true);
        ResetVars();

        SetInstructionsText("Would you like to concoct new abilities, combine two into one, modify them, or control their use slots?");

        Button craftButton = CreateButton("Concoct", centerPanel);
        CreateButton("Combine", centerPanel, ShowAbilityCombineOptions);
        Button abilityModButton = CreateButton("Modify", centerPanel);
        Button abilitySlotButton = CreateButton("Set Slot", centerPanel);
        Button backButton = CreateButton("Back", centerPanel);

        craftButton.clicked += () => ShowAbilityCraftingOptions();
        abilitySlotButton.clicked += () => SlotAbilities();
        abilityModButton.clicked += () => ShowAbilityModOptions();
        backButton.clicked += () => ShowDefaultScreen();
    }
    private void QuitAlchemyUI()
    {
        inUse = false;
        ClearAllPanels();
        ResetVars();
        HideUI(craftingUI);
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;   // Locks the cursor to the center of the screen
        UnityEngine.Cursor.visible = false;
        UseAlchemyObjectInteraction(false);

        TogglePlayerUsingUI(false);
    }

    #endregion

    #region Show Info in instructions panel
    private void ShowUpgradeInfo()
    {
        SetInstructionsText("Which Minion would you like to upgrade?");
        string ingredientInfo = "\nAllocated Crafting Potential: ";

        foreach (KeyValuePair<CraftingPotential, int> kvp in selectedCraftingPotential)
        {
            if (kvp.Value > 0)
                ingredientInfo += $"\n{kvp.Key}: {kvp.Value}. ";
        }
        SetInstructionsText(ingredientInfo, true);

    }


    private void ShowCraftingInfo()
    {
        string craftingInfo = "";
        SetInstructionsText("Organs contribute to health, Core Power to mana and ability slots, and Ether to their elemental strength.");
        if (!CheckUsingCoresandOrgans()) SetInstructionsText($"\nYou must at least use cores and organs in order to craft a minion.", true);

        bool someIngredientsPresent = false;

        foreach (KeyValuePair<CraftingPotential, int> kvp in selectedCraftingPotential)
        {
            if (kvp.Value > 0)
            {
                craftingInfo += $"{GeneralFunctions.GetCleanEnumString(kvp.Key)}: {kvp.Value}. ";
                someIngredientsPresent = true;
            }
        }
        if (someIngredientsPresent) craftingInfo += "\nSelected Ingredients: ";
        SetInstructionsText(craftingInfo, true);


    }


    #endregion

    #region Upgrading Minions
    private void HandleUpgradeDisplay()
    {
        ClearAllPanels();
        ResetVars();
        ShowUpgradableMinions();
        ShowUpgradeInfo();
        Button confirmButton = CreateButton("Confirm", topRightPanel);
        Button clearButton = CreateButton("Clear Selection", topRightPanel);
        confirmButton.clicked += () => HandleUpgradeMinion(minionToUpgrade);
        clearButton.clicked += () => ClearCraftingSelection();
        clearButton.clicked += () => HandleUpgradeDisplay();
    }
    private void HandleUpgradeMinion(MinionStats minionToUpgrade)
    {
        if (minionToUpgrade == null) return;
        int maxEtherUse = 0;

        maxEtherUse += 200 - minionToUpgrade.GetBaseAffinity(selectedElement);

        selectedCraftingPotential[CraftingPotential.EtherDensity] = Math.Min(maxEtherUse, selectedCraftingPotential[CraftingPotential.EtherDensity]);

        alchemyHandler.UpgradeMinion(minionToUpgrade, selectedCraftingPotential, selectedElement);
        ClearCraftingSelection();
        HandleUpgradeDisplay();
    }
    private void ShowUpgradableMinions()
    {
        foreach (MinionStats minion in alchemyHandler.activeMinions)
        {
            Button minionButton = CreateButton($"Upgrade {minion.Name}", bottomLeftPanel);
            minionButton.clicked += () => SetMinionToUpgrade(minion);
        }
    }
    private void SetMinionToUpgrade(MinionStats minion)
    {
        minionToUpgrade = minion;
        SetInstructionsText($"Select ingredients and element with which to upgrade {minion.Name}.");
        SpawnCraftingPotentialButtons();
        ShowElementToggles(bottomLeftPanel);
    }
    #endregion

    #region Modify Abilities

    private void ShowAbilityModOptions()
    {
        ClearAllPanels();
        ResetVars();

        Button confirmButton = CreateButton("Confirm", topRightPanel);
        Button clearButton = CreateButton("Clear Selection", topRightPanel);

        clearButton.clicked += () => SetSelectedAbility(null);
        confirmButton.clicked += () => AttemptModification(selectedModType);
        confirmButton.clicked += () => DisplayAbilityModOptions(selectedAbility);

        //SetInstructionsText("Select an ability to modify.");
        DisplayAllModableAbilities();
    }

    private void DisplayAllModableAbilities()
    {
        ShowUI(bottomLeftPanel);
        foreach (Ability ability in playerAbilityHandler.Abilities)
        {
            if (ability is CombinedAbility) continue; // a combo is modded through its parts
            ///Ability potentiallySelectedAbility = ability;
            Button button = CreateButton($"{ability.Name}", bottomLeftPanel);
            button.clicked += () => SetSelectedAbility(ability);
            button.clicked += () => DisplayAbilityModOptions(ability);
        }
        foreach (LivingBeing minion in alchemyHandler.activeMinions)
        {
            if (minion.TryGetComponent(out CreatureAbilityHandler creatureAbilityHandler))
                foreach (Ability ability in creatureAbilityHandler.Abilities)
                {
                    if (ability is CombinedAbility) continue;
                    Ability potentiallySelectedAbility = ability;
                    Button button = CreateButton($"{ability.Name}", bottomLeftPanel);
                    button.clicked += () => SetSelectedAbility(potentiallySelectedAbility);
                    button.clicked += () => DisplayAbilityModOptions(potentiallySelectedAbility);

                }
        }
    }
    private void DisplayAbilityModOptions(Ability ability)
    {
        if (selectedAbility == null) return;
        ClearPanel(bottomLeftPanel);
        SetInstructionsText($"Select an attribute for the ability which you would like to upgrade.");
        if (selectedAbility != null && selectedModType != AbilityModTypes.None)
            SetInstructionsText($"Confirm to add a mod ({GeneralFunctions.GetCleanEnumString(selectedModType)}) {selectedAbility.Name}");

        foreach (AbilityModTypes modableAttribute in ModHandler.GetModableAttributes(ability))
        {
            Button button = CreateButton(GeneralFunctions.GetCleanEnumString(modableAttribute), bottomLeftPanel);
            button.clicked += () => SetSelectedModAttribute(modableAttribute);
            button.clicked += () => SetInstructionsText($"Would you like to improve the {selectedModType} to {selectedAbility.Name}?");

        }
        Button statusEffectButton = CreateButton(GeneralFunctions.GetCleanEnumString(AbilityModTypes.StatusEffect), bottomLeftPanel);
        statusEffectButton.clicked += () => ShowStatusEffectOptionScreen();

    }
    private void ShowStatusEffectOptionScreen()
    {
        ClearPanel(bottomLeftPanel);
        StatusEffectType releventStatusEffect = StatusEffectsLibrary.GetStatusEffect(selectedAbility);
        if (releventStatusEffect == StatusEffectType.None)
        {
            SetInstructionsText($"{selectedAbility.Name} has no element, so it has no status effect to add.");
            return;
        }

        Button button = CreateButton(GeneralFunctions.GetCleanEnumString(releventStatusEffect), bottomLeftPanel);
        button.clicked += () => SetSelectedModAttribute(AbilityModTypes.StatusEffect, releventStatusEffect);

    }
    private void SetSelectedModAttribute(AbilityModTypes modType, StatusEffectType status = StatusEffectType.None)
    {
        selectedStatusEffect = null;

        selectedModType = modType;
        if (status != StatusEffectType.None)
        {
            Element element = selectedAbility.ElementTypes.Count > 0 ? selectedAbility.ElementTypes[0] : Element.None;
            selectedStatusEffect = AbilityLibrary.GetStatusEffects(element, status);
            if (selectedStatusEffect == null) return;
            //Debug.Log($"Selected status effect is being set to {selectedStatusEffect} for ability self");
            SetInstructionsText($"The {GeneralFunctions.GetCleanEnumString(modType)} of {selectedAbility.Name} can be improved for {AbilityModHandler.GetModCost(modType)} core power. You currently have {AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower)}");

        }

    }

    private void AttemptModification(AbilityModTypes modAttribute)
    {
        if (selectedAbility == null) return;
        if (ModHandler == null) return;
        if (selectedModType == AbilityModTypes.None && selectedStatusEffect == null) return;
        // Debug.Log($"selected mod = {selectedModType}. selected status effect = {selectedStatusEffect}");

        // A status effect is its own kind of mod: it is checked, then paid for, then added, so nothing is paid for a mod that cannot be made.
        if (selectedModType == AbilityModTypes.StatusEffect || selectedModType == AbilityModTypes.None)
        {
            if (selectedStatusEffect == null) return;
            if (ModHandler.HasStatusEffect(selectedAbility, selectedStatusEffect))
            {
                SetInstructionsText($"{selectedAbility.Name} already causes {selectedStatusEffect.name}.");
                return;
            }
            int statusPrice = AbilityModHandler.GetModCost(AbilityModTypes.StatusEffect);
            if (!TryPayCorePower(statusPrice)) return;
            NetworkAbilityMods.AddStatusEffect(selectedAbility, selectedStatusEffect);
            SetInstructionsText($"{selectedAbility.Name} now causes {selectedStatusEffect.name}, at the cost of {statusPrice} core power.");
            return;
        }

        int price = AbilityModHandler.GetModCost(selectedModType);
        if (!TryPayCorePower(price)) return;
        NetworkAbilityMods.ModAttribute(selectedAbility, selectedModType, AbilityModHandler.GetModIncrementValue(selectedModType));
        SetInstructionsText($"You have modified the {GeneralFunctions.GetCleanEnumString(selectedModType)} of {selectedAbility.Name} by {AbilityModHandler.GetModIncrementValue(selectedModType)} at the cost of {price} core power.");
    }

    private bool TryPayCorePower(int price)
    {
        if (AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower) < price)
        {
            SetInstructionsText($"That costs {price} core power. You have {AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower)}.");
            return false;
        }
        AlchemyInventory.Local.ExpendCraftingPotential(CraftingPotential.CorePower, price);
        return true;
    }

    #endregion

    #region Crafting
    private bool CheckUsingCoresandOrgans()
    {
        return selectedCraftingPotential[CraftingPotential.OrganMass] > 0 && selectedCraftingPotential[CraftingPotential.CorePower] > 0;
    }

    private void Craft()
    {
        if (CheckUsingCoresandOrgans())
        {
            SetInstructionsText(alchemyHandler.HandleCraftingResults(selectedCraftingPotential, selectedElement));
            ClearCraftingSelection();
            ShowCraftingOptions();
        }

    }
    private void ShowCraftingOptions()
    {
        ClearAllPanels();
        ResetVars();
        if (AlchemyHandler.Instance.activeMinions.Count() >= PlayerStats.Instance.TotalControlllableMinions)
        {
            SetInstructionsText("You already have your maximum number of minions. Upgrade your current minions, recycle and replace them, or acquire more minion slots.");
        }
        else
        {
            ShowCraftingInfo();
            SpawnCraftingPotentialButtons();
            //SpawnIngredientButtons();
            ShowElementToggles(bottomLeftPanel);
            Button confirmButton = CreateButton("Confirm", topRightPanel);

            Button clearButton = CreateButton("Clear Selection", topRightPanel);
            // Redraw the whole screen: redrawing only the potential buttons cleared the element toggles in the same panel.
            clearButton.clicked += () => ClearCraftingSelection();
            clearButton.clicked += () => ShowCraftingOptions();

            confirmButton.clicked += () => Craft();
            //confirmButton.RegisterCallback<ClickEvent>(e => ShowCraftingInfo());
        }
    }
    #region Work In Progress with crafting potential
    private void SpawnCraftingPotentialButtons() // #TODO // make this flow with the other stuff
    {
        bottomLeftPanel.Clear();
        if (AlchemyInventory.Local == null) throw new Exception("There is no local player's alchemy inventory to craft with.");

        foreach (SS_Structs.CraftingPotentialDict entry in AlchemyInventory.Local.CraftingPotentials)
        {
            CraftingPotential potential = entry.craftingPotential;
            Button craftingPotentialButton = CreateButton($"{GeneralFunctions.GetCleanEnumString(potential)} : {entry.value}", bottomLeftPanel);
            craftingPotentialButton.clicked += () => UpdateSelectedCraftingPotentialInfo(craftingPotentialButton, potential);
            //craftingPotentialButton.RegisterCallback<ClickEvent>(e => OnCraftingPotentialAdded(craftingPotentialButton, kvp.Key));

        }
    }
    private void UpdateSelectedCraftingPotentialInfo(Button button, CraftingPotential potential)
    {
        if (selectedCraftingPotential[potential] + 10 > AlchemyInventory.Local.GetCraftingPotential(potential)) return; // do nothing if adding 10 would be more than is available

        selectedCraftingPotential[potential] += 10;

        int newAvailableCP = AlchemyInventory.Local.GetCraftingPotential(potential) - selectedCraftingPotential[potential]; // calc new available
        AlterButtonText(button, $"{GeneralFunctions.GetCleanEnumString(potential)} : {selectedCraftingPotential[potential]} / {AlchemyInventory.Local.GetCraftingPotential(potential)} "); //display new available

        string craftinPotentialInfo = "Currently selected crafting potential:";
        foreach (KeyValuePair<CraftingPotential, int> kvp in selectedCraftingPotential)
        {
            craftinPotentialInfo += $"\n{GeneralFunctions.GetCleanEnumString(kvp.Key)} : {kvp.Value}";
        }

        SetInstructionsText(craftinPotentialInfo);
    }

    private void AlterButtonText(Button button, string newString)
    {
        button.text = newString;
    }
    #endregion



    private void ShowElementToggles(VisualElement panel)
    {
        ShowUI(panel);
        if (!elementsGenerated)
        {

            elementsGenerated = true;
            if (AlchemyInventory.Local == null)
            {
                Debug.LogError("No local player's AlchemyInventory, so the bench can't show any elements.");
                return;
            }
            List<Element> elementsList = Enum.GetValues(typeof(Element)).Cast<Element>().ToList();
            int shown = 0;
            foreach (Element element in elementsList)
            {
                if (element != Element.None && AlchemyInventory.Local.GetElementalKnowledge(element) >= minKnowledgeForElementToggle)
                {

                    shown++;
                    TemplateContainer prefabContainer = UIPrefabAssets.Instantiate();

                    Toggle elementToggle = prefabContainer.Q<Toggle>("TogglePrefab");
                    elementToggle.AddToClassList("ElementToggle");
                    elementToggle.focusable = true; // the prefab turns it off, which leaves a controller unable to reach it
                    elementToggle.text = element.ToString();
                    // A percentage height inside the scroll view is measured against content that sizes itself to its
                    // children, so it collapsed the toggles to almost nothing. Size them by their text, with a floor.
                    elementToggle.style.width = Length.Percent(20);
                    elementToggle.style.minWidth = 120;
                    elementToggle.style.height = StyleKeyword.Auto;
                    elementToggle.style.minHeight = 40;
                    //elementToggle.style.backgroundColor = Color.green;

                    panel.Add(elementToggle);
                    // ValueChanged also fires when a controller submits the toggle; ClickEvent only fires for the pointer.
                    elementToggle.RegisterValueChangedCallback(e => ToggleSelectedElement(element));
                }
            }
            if (shown == 0)
            {
                string elementalKnowedledgeHint = $"\nNo elements to choose yet: an element needs at least {minKnowledgeForElementToggle} knowledge.\n{AlchemyInventory.Local.GetElementalKnowlegdeString()}";
                SetInstructionsText(elementalKnowedledgeHint, true);
            }
        }
    }

    private void ClearCraftingSelection()
    {
        selectedElement = Element.None;
        selectedCraftingPotential[CraftingPotential.OrganMass] = 0;
        selectedCraftingPotential[CraftingPotential.CorePower] = 0;
        selectedCraftingPotential[CraftingPotential.EtherDensity] = 0;


    }
    private void ToggleSelectedElement(Element element)
    {
        if (selectedElement != element) selectedElement = element;
        else selectedElement = Element.None;
    }


    #endregion

    #region Recycling
    private void ShowRecycleOptions()
    {
        ClearAllPanels();
        ResetVars();

        SetInstructionsText("Which Minion would you like to recycle for components?");
        ShowRecyclableMinions();
    }
    private void ShowRecyclableMinions()
    {
        Button confirmButton = CreateButton("Confirm", topRightPanel);

        Button clearButton = CreateButton("Clear Selection", topRightPanel);
        confirmButton.clicked += () => AlchemyHandler.HandleMinionRecycling(minionToRecycle);
        clearButton.clicked += () => SetMinionToRecycle(null);
        foreach (MinionStats minion in alchemyHandler.activeMinions)
        {
            Debug.Log("Minion should be shown in alchemy inventory panel");
            Button minionButton = CreateButton($"Recycle {minion.Name}", bottomLeftPanel);
            minionButton.clicked += () => SetMinionToRecycle(minion);
        }
    }

    private void SetMinionToRecycle(MinionStats minion)
    {
        minionToRecycle = minion;
    }

    #endregion

    #region AbilityCrafting
    private void ShowAbilityCraftingOptions()
    {

        ClearAllPanels();
        ResetVars();

        SetInstructionsText("Select an ability to learn for which you have sufficient cores.");
        SpawnCraftableAbilityButtons();

        Button confirmButton = CreateButton("Confirm", topRightPanel);

        Button clearButton = CreateButton("Clear Selection", topRightPanel);
        clearButton.clicked += () => SetInstructionsText("Select an ability to learn for which you have sufficient cores.");
        clearButton.clicked += () => SetSelectedAbility(null);


        confirmButton.clicked += () => LearnAbilityIfSufficientResources();
    }


    private void LearnAbilityIfSufficientResources()
    {
        if (selectedAbility == null) return;

        int price = Ability.GetCoreCraftingCost(selectedAbility);
        if (AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower) >= price)
        {
            AlchemyInventory.Local.ExpendCraftingPotential(CraftingPotential.CorePower, price);

            SetInstructionsText($"You have concocted the ability {selectedAbility.name} with {price} core power!");
            // Minions don't learn here: on the Slot screen a minion can use any ability of an element it has enough
            // affinity in (CreatureAbilityHandler.CanSlot).
            EventDeclarer.PlayerLearnedAbility?.Invoke(selectedAbility);
        }
        else SetInstructionsText($"You do not have sufficient core resources to concoct {selectedAbility.Name}.");


    }
    private void SpawnCraftableAbilityButtons()
    {
        SpawnCraftablePlayerAbilities();

        //SetInstructionsText($"Confirm to learn the selected ability if you have sufficient core power. Currently you have {AlchemyInventory.GetCorePowerResource(selectedIngredients)} core power activated."))
    }
    private void SpawnCraftablePlayerAbilities()
    {
        TemplateContainer prefabContainer = UIPrefabAssets.Instantiate();
        foreach (Ability a in SetupManager.Instance.AllHealAbilities)
        {
            Button abilityButton = CreateButton($"{a.Name}", bottomLeftPanel);
            //Debug.Log("made it this far2");

            abilityButton.clicked += () => SetSelectedAbility(a);
            abilityButton.clicked += () => ShowAbilityCraftingInfo();
        }
        foreach (Ability ability in AbilityLibrary.abilityLibrary.GetElementalAbilitiesBelowLevel(PlayerStats.Instance.CurrentLevel, AlchemyInventory.Local.GetHighKnowledges()))
        {
            Button abilityButton = CreateButton($"{ability.Name}", bottomLeftPanel);
            //Debug.Log("made it this far2");

            abilityButton.clicked += () => SetSelectedAbility(ability);
            abilityButton.clicked += () => ShowAbilityCraftingInfo();

        }
    }
    private void ShowAbilityCraftingInfo()
    {

        if (selectedAbility == null)
            SetInstructionsText($"Select an ability which you would like to concoct. You have {AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower)} core power.");
        else if (selectedAbility != null)
        {
            SetInstructionsText($"{selectedAbility.DisplayAbilityInfo()} \n Confirm to concoct {selectedAbility.Name} for {Ability.GetCoreCraftingCost(selectedAbility)} core power.");
        }
        SetInstructionsText($"You have {AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower)} core power.", true);

    }

    private void SetSelectedAbility(Ability ability)
    {
        selectedAbility = ability;
    }

    #endregion

    #region Combining abilities
    private Ability comboFirst;
    private Ability comboSecond;
    private ComboOrder comboOrder;
    private bool comboOrderChosen;

    /// <summary>
    /// The Combine screen: pick two of the player's known abilities and, when one of them moves the caster, whether
    /// it moves before or after the other fires. Confirming pays (learn cost A + learn cost B) x CombinedCostScalar
    /// Core Power and teaches the player the combined ability, which then goes in a slot like any other.
    /// </summary>
    private void ShowAbilityCombineOptions()
    {
        ClearAllPanels();
        ResetVars();
        comboFirst = null;
        comboSecond = null;
        comboOrderChosen = false;
        RefreshCombineScreen();
    }

    private void RefreshCombineScreen()
    {
        ClearAllPanels();
        ShowUI(bottomLeftPanel);
        ShowUI(topRightPanel);

        List<Ability> combinable = playerAbilityHandler.Abilities
            .Where(ability => ability != null && ability is not CombinedAbility && ability is not BeamAbility && AbilityRegistry.IndexOf(ability) >= 0)
            .ToList();

        SpawnComboPartRow("First ability", combinable, comboFirst, ability =>
        {
            comboFirst = ability == comboFirst ? null : ability;
            if (comboSecond == comboFirst) comboSecond = null;
            comboOrderChosen = false;
        });
        SpawnComboPartRow("Second ability", combinable.Where(ability => ability != comboFirst), comboSecond, ability =>
        {
            comboSecond = ability == comboSecond ? null : ability;
            comboOrderChosen = false;
        });

        if (comboFirst != null && comboSecond != null && !comboOrderChosen) comboOrder = CombinedAbility.DefaultOrder(comboFirst, comboSecond);
        CombinedAbility combo = CombinedAbility.Get(comboFirst, comboSecond, comboOrder, out string reason);

        if (combo != null && combo.HasReposition)
        {
            VisualElement orderRow = CreateButtonRow(bottomLeftPanel, "Order");
            foreach (ComboOrder order in new[] { ComboOrder.MoveThenCast, ComboOrder.CastThenMove })
            {
                ComboOrder option = order;
                string label = option == ComboOrder.MoveThenCast ? "Move, then cast" : "Cast, then move";
                Button orderButton = CreateButton(label, orderRow, () =>
                {
                    comboOrder = option;
                    comboOrderChosen = true;
                    RefreshCombineScreen();
                });
                SetButtonHighlighted(orderButton, option == comboOrder);
            }
        }

        CreateButton("Confirm", topRightPanel, ConfirmCombine);
        CreateButton("Clear Selection", topRightPanel, ShowAbilityCombineOptions);
        CreateButton("Back", topRightPanel, ShowAbilityManagementOptions);

        int corePower = AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);
        if (comboFirst == null || comboSecond == null)
        {
            SetInstructionsText($"Select two of your abilities to combine into one. You have {corePower} core power.");
            return;
        }
        if (combo == null)
        {
            SetInstructionsText(reason);
            return;
        }

        int price = CombinedAbility.GetConcoctPrice(comboFirst, comboSecond);
        string preview = combo.DisplayAbilityInfo();
        preview += $"\n\nYour cast cost: {playerAbilityHandler.GetModifiedCost(combo):0.#} power. Cooldown: {playerAbilityHandler.GetCooldownDuration(combo):0.#} seconds.";
        preview += playerAbilityHandler.Abilities.Contains(combo)
            ? "\nYou already know this combination."
            : $"\nConfirm to combine for {price} core power. You have {corePower}.";
        SetInstructionsText(preview);
    }

    private void SpawnComboPartRow(string title, IEnumerable<Ability> abilities, Ability selected, Action<Ability> onSelect)
    {
        VisualElement row = CreateButtonRow(bottomLeftPanel, title);
        foreach (Ability ability in abilities)
        {
            Ability option = ability;
            Button button = CreateButton(option.Name, row, () =>
            {
                onSelect(option);
                RefreshCombineScreen();
            });
            SetButtonHighlighted(button, option == selected);
        }
    }

    private void ConfirmCombine()
    {
        CombinedAbility combo = CombinedAbility.Get(comboFirst, comboSecond, comboOrder, out string reason);
        if (combo == null)
        {
            SetInstructionsText(reason);
            return;
        }
        if (playerAbilityHandler.Abilities.Contains(combo))
        {
            SetInstructionsText($"You already know {combo.Name}.");
            return;
        }

        int price = CombinedAbility.GetConcoctPrice(comboFirst, comboSecond);
        int corePower = AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);
        if (corePower < price)
        {
            SetInstructionsText($"Combining {comboFirst.Name} and {comboSecond.Name} costs {price} core power; you have {corePower}.");
            return;
        }

        AlchemyInventory.Local.ExpendCraftingPotential(CraftingPotential.CorePower, price);
        EventDeclarer.PlayerLearnedAbility?.Invoke(combo);
        comboFirst = null;
        comboSecond = null;
        comboOrderChosen = false;
        RefreshCombineScreen();
        SetInstructionsText($"You have combined them into {combo.Name} for {price} core power! Place it in a slot under Set Slot.");
    }
    #endregion

    #region Ability slot control
    private const int PlayerSlotCount = 6;
    private LivingBeing slottingBeing;
    private readonly List<Button> slotButtons = new();

    private void SlotAbilities()
    {
        ShowUI(topRightPanel);
        ClearAllPanels();
        ResetVars();

        SetInstructionsText("Select whose abilities you would like to slot.");
        VisualElement beingRow = CreateButtonRow(bottomLeftPanel);
        CreateButton("Player Abilities", beingRow, () => SlotLivingBeingAbilities(PlayerStats.Instance));

        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
        {
            string label = minion.abilityHandler is CreatureAbilityHandler creatureHandler
                ? $"{minion.Name} ({creatureHandler.MaxAbilitySlots} slots)"
                : minion.Name;
            CreateButton(label, beingRow, () => SlotLivingBeingAbilities(minion));
        }

        CreateButton("Back", topRightPanel, ShowDefaultScreen);
    }

    private void SlotLivingBeingAbilities(LivingBeing livingBeing, string resultMessage = null)
    {
        ShowUI(topRightPanel);
        ClearAllPanels();
        ResetVars();
        slottingBeing = livingBeing;
        abilitySlot = -1;

        bool isPlayer = livingBeing.CharacterTag == CharacterTag.Player;
        CreatureAbilityHandler creatureHandler = livingBeing.abilityHandler as CreatureAbilityHandler;

        SpawnAbilitySlotButtons(livingBeing);
        SpawnKnownAbilityButtons(livingBeing);

        CreateButton("Confirm", topRightPanel, () => HandleAbilityandSlotSelected(abilitySlot, selectedAbility, livingBeing));
        if (!isPlayer && creatureHandler != null)
            CreateButton("Empty Slot", topRightPanel, () => HandleEmptySlot(creatureHandler));
        CreateButton("Clear Selection", topRightPanel, () =>
        {
            SetSelectedAbility(null);
            SetSelectedSlot(-1);
        });
        CreateButton("Back", topRightPanel, SlotAbilities);

        SetInstructionsText(resultMessage ?? GetSlotOverviewText(livingBeing));
    }

    private string GetSlotOverviewText(LivingBeing livingBeing)
    {
        if (livingBeing.abilityHandler is CreatureAbilityHandler creatureHandler && livingBeing.CharacterTag != CharacterTag.Player)
        {
            int power = (int)livingBeing.GetBaseAttribute(AttributeType.MaxPower);
            return $"{livingBeing.Name} has {power} power and {creatureHandler.MaxAbilitySlots} ability slots " +
                   $"(one per {CreatureAbilityHandler.PowerPerAbilitySlot} power, next slot in {creatureHandler.PowerUntilNextSlot} power).\n" +
                   "Select a slot and an ability, then confirm.";
        }
        return "Select a slot and an ability, then confirm.";
    }

    private void HandleAbilityandSlotSelected(int slot, Ability ability, LivingBeing livingBeing)
    {
        if (ability == null)
        {
            SetInstructionsText("Select an ability first.");
            return;
        }

        if (livingBeing.CharacterTag == CharacterTag.Player)
        {
            if (ability is DashAbility dashAbility)
            {
                PlayerAbilityHandler.SetDashAbility(dashAbility);
                SlotLivingBeingAbilities(livingBeing, $"{ability.Name} will be used when dashing.");
                return;
            }
            if (slot < 0)
            {
                SetInstructionsText("Select a slot first.");
                return;
            }
            EventDeclarer.SlotChanged?.Invoke(slot, ability);
            SlotLivingBeingAbilities(livingBeing, $"{ability.Name} slotted in slot {GetSlotName(livingBeing, slot)}.");
        }
        else if (livingBeing.abilityHandler is CreatureAbilityHandler creatureHandler)
        {
            if (slot < 0)
            {
                SetInstructionsText("Select a slot first.");
                return;
            }
            string message = creatureHandler.SlotAbility(ability, slot, out string reason)
                ? $"{livingBeing.Name} will now use {ability.Name} in slot {GetSlotName(livingBeing, slot)}."
                : reason;
            SlotLivingBeingAbilities(livingBeing, message);
        }
    }

    private void HandleEmptySlot(CreatureAbilityHandler creatureHandler)
    {
        if (abilitySlot < 0)
        {
            SetInstructionsText("Select the slot you would like to empty.");
            return;
        }
        string slotName = GetSlotName(slottingBeing, abilitySlot);
        string message = creatureHandler.UnslotAbility(abilitySlot)
            ? $"Slot {slotName} emptied."
            : $"Slot {slotName} is already empty.";
        SlotLivingBeingAbilities(slottingBeing, message);
    }

    private int GetSlotCount(LivingBeing livingBeing)
    {
        if (livingBeing.CharacterTag == CharacterTag.Player) return PlayerSlotCount;
        if (livingBeing.abilityHandler is CreatureAbilityHandler creatureHandler) return creatureHandler.MaxAbilitySlots;
        return 0;
    }

    /// <summary> Player slots use their key binding (1, 2, 3, Q, E, F); minion slots are numbered 1..x. </summary>
    private string GetSlotName(LivingBeing livingBeing, int slot)
    {
        if (livingBeing != null && livingBeing.CharacterTag == CharacterTag.Player && slot >= 0 && slot < SlotNames.Count)
            return SlotNames[slot];
        return (slot + 1).ToString();
    }

    private static Ability GetAbilityInSlot(LivingBeing livingBeing, int slot)
    {
        return livingBeing.abilityHandler.GetAbilityInSlot(slot);
    }

    private void SpawnAbilitySlotButtons(LivingBeing livingBeing)
    {
        slotButtons.Clear();
        VisualElement slotRow = CreateButtonRow(bottomLeftPanel, "Slots");

        int slotCount = GetSlotCount(livingBeing);
        for (int i = 0; i < slotCount; i++)
        {
            int slotNum = i;
            Ability slotted = GetAbilityInSlot(livingBeing, slotNum);
            string label = $"{GetSlotName(livingBeing, slotNum)}: {(slotted != null ? slotted.Name : "Empty")}";
            slotButtons.Add(CreateButton(label, slotRow, () => SetSelectedSlot(slotNum), ButtonSize.Small));
        }
    }

    /// <summary>
    /// The abilities that can go in the being's slots: the player's known abilities, or for a minion what it knows,
    /// what the player knows and every ability of an element it has enough affinity in (CreatureAbilityHandler.GetSlotCandidates).
    /// </summary>
    private void SpawnKnownAbilityButtons(LivingBeing livingBeing)
    {
        if (playerAbilityHandler == null)
            throw new Exception("The players ability handler variable has not been set properly in the alchmey UI bench, or it does not exist");

        List<Ability> knownAbilities;
        string rowTitle;
        if (livingBeing.CharacterTag == CharacterTag.Player)
        {
            knownAbilities = playerAbilityHandler.Abilities;
            rowTitle = "Known Abilities";
        }
        else if (livingBeing.abilityHandler is CreatureAbilityHandler creatureHandler)
        {
            knownAbilities = creatureHandler.GetSlotCandidates(playerAbilityHandler.Abilities);
            rowTitle = "Usable Abilities";
        }
        else
        {
            knownAbilities = livingBeing.abilityHandler.Abilities;
            rowTitle = "Known Abilities";
        }

        VisualElement abilityRow = CreateButtonRow(bottomLeftPanel, rowTitle);
        foreach (Ability ability in knownAbilities)
        {
            if (ability == null) continue;
            Button abilityButton = CreateButton(ability.Name, abilityRow, () =>
            {
                SetSelectedAbility(ability);
                SetAbilitySlottingInstructions(ability);
            });
            abilityButton.RegisterCallback<PointerEnterEvent>(e => SetInstructionsText(ability.DisplayAbilityInfo()));
        }
    }

    private void SetAbilitySlottingInstructions(Ability ability)
    {
        if (slottingBeing != null && slottingBeing.CharacterTag != CharacterTag.Player
            && slottingBeing.abilityHandler is CreatureAbilityHandler creatureHandler && !creatureHandler.CanSlot(ability, out string reason))
            SetInstructionsText(reason);
        else if (ability is DashAbility && slottingBeing != null && slottingBeing.CharacterTag == CharacterTag.Player)
            SetInstructionsText($"Confirm if you would like {ability.Name} to be used upon dashing.");
        else if (abilitySlot >= 0)
            SetInstructionsText($"Confirm to place {ability.Name} in slot {GetSlotName(slottingBeing, abilitySlot)}.");
        else
            SetInstructionsText($"Select the slot in which you would like to store the ability {ability.Name}.");
    }

    private void SetSelectedSlot(int slotIndex)
    {
        abilitySlot = slotIndex;
        for (int i = 0; i < slotButtons.Count; i++)
            SetButtonHighlighted(slotButtons[i], i == slotIndex);

        if (slotIndex < 0)
        {
            SetInstructionsText(GetSlotOverviewText(slottingBeing));
            return;
        }
        string abilityText = selectedAbility != null ? selectedAbility.Name : "none (select an ability)";
        SetInstructionsText($"Slot selected: {GetSlotName(slottingBeing, slotIndex)}. Ability selected for the slot: {abilityText}");
    }
    #endregion

    #region General UI functions
    /// <summary> Relative button widths, as a percentage of the parent panel's width. </summary>
    public enum ButtonSize
    {
        Small,  // ~4 per row: slot pickers, compact entries
        Medium, // ~2 per row: most list entries
        Wide,   // one per row: long labels
    }

    private const float MinButtonFontSize = 12f;
    private const float MaxButtonFontSize = 22f;
    private const float ButtonFontToPanelWidthRatio = 0.045f;

    private static float GetButtonWidthPercent(ButtonSize size) => size switch
    {
        ButtonSize.Small => 22f,
        ButtonSize.Wide => 92f,
        _ => 45f,
    };

    /// <summary>
    /// Spawns a button from the UI prefab into a panel. Width is a percentage of the panel, height follows the text,
    /// and the font size scales with the panel's width (clamped), so buttons stay proportional to their container.
    /// </summary>
    public Button CreateButton(string buttonText, VisualElement panel, Action onClick = null, ButtonSize size = ButtonSize.Medium)
    {
        TemplateContainer prefabContainer = UIPrefabAssets.Instantiate();
        Button button = prefabContainer.Q<Button>("ButtonPrefab");
        button.text = buttonText;

        IStyle style = button.style;
        style.width = Length.Percent(GetButtonWidthPercent(size));
        style.maxWidth = Length.Percent(100);
        style.height = StyleKeyword.Auto;
        style.minHeight = 24;
        style.flexShrink = 1;
        style.flexGrow = 0;
        // A row panel (e.g. TopRightPanel, 30% of the screen tall) stretches its children to its full height by default.
        if (IsRowLayout(panel)) style.alignSelf = Align.FlexStart;
        style.marginTop = 2;
        style.marginBottom = 2;
        style.marginLeft = Length.Percent(1);
        style.marginRight = Length.Percent(1);
        style.paddingTop = 2;
        style.paddingBottom = 2;
        style.paddingLeft = 4;
        style.paddingRight = 4;
        style.whiteSpace = WhiteSpace.Normal;
        style.overflow = Overflow.Hidden;
        style.textOverflow = TextOverflow.Ellipsis;

        if (onClick != null) button.clicked += onClick;

        panel.Add(button);
        button.RegisterCallback<GeometryChangedEvent>(_ => ScaleButtonFont(button));
        return button;
    }

    private static bool IsRowLayout(VisualElement panel)
    {
        VisualElement container = panel.contentContainer ?? panel;
        StyleEnum<FlexDirection> inline = container.style.flexDirection;
        FlexDirection direction = inline.keyword == StyleKeyword.Undefined ? inline.value : container.resolvedStyle.flexDirection;
        return direction == FlexDirection.Row || direction == FlexDirection.RowReverse;
    }

    private static void ScaleButtonFont(Button button)
    {
        VisualElement parent = button.parent;
        if (parent == null) return;
        float panelWidth = parent.resolvedStyle.width;
        if (float.IsNaN(panelWidth) || panelWidth <= 0) return;

        float fontSize = Mathf.Clamp(panelWidth * ButtonFontToPanelWidthRatio, MinButtonFontSize, MaxButtonFontSize);
        if (!Mathf.Approximately(button.resolvedStyle.fontSize, fontSize))
            button.style.fontSize = fontSize;
    }

    /// <summary>
    /// Adds a full-width, wrapping row to a panel so buttons inside it flow left-to-right (works inside ScrollViews too).
    /// </summary>
    private VisualElement CreateButtonRow(VisualElement panel, string header = null)
    {
        if (!string.IsNullOrEmpty(header))
        {
            Label headerLabel = new Label(header);
            headerLabel.style.width = Length.Percent(100);
            headerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            headerLabel.style.marginTop = 4;
            panel.Add(headerLabel);
        }
        VisualElement row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.flexWrap = Wrap.Wrap;
        row.style.width = Length.Percent(100);
        row.style.flexShrink = 0;
        panel.Add(row);
        return row;
    }

    /// <summary> Visually marks a button as the current selection (e.g. the chosen ability slot). </summary>
    private static void SetButtonHighlighted(Button button, bool highlighted)
    {
        IStyle style = button.style;
        if (highlighted)
        {
            Color border = Color.white;
            style.backgroundColor = new Color(0.85f, 0.65f, 0.1f);
            style.borderTopColor = border;
            style.borderBottomColor = border;
            style.borderLeftColor = border;
            style.borderRightColor = border;
        }
        else
        {
            style.backgroundColor = StyleKeyword.Null;
            style.borderTopColor = StyleKeyword.Null;
            style.borderBottomColor = StyleKeyword.Null;
            style.borderLeftColor = StyleKeyword.Null;
            style.borderRightColor = StyleKeyword.Null;
        }
    }

    #region Flex /Hide UI

    private void ResetVars()
    {
        SetSelectedAbility(null);
        elementsGenerated = false;
        selectedElement = Element.None;
        selectedModType = AbilityModTypes.None;
        selectedCraftingPotential[CraftingPotential.OrganMass] = 0;
        selectedCraftingPotential[CraftingPotential.CorePower] = 0;
        selectedCraftingPotential[CraftingPotential.EtherDensity] = 0;
    }



    private void ClearAllPanels(bool andTopLeft = false)
    {
        if (andTopLeft)
        {
            centerPanel.Clear();
            onDefaultScreen = false;
        }
        topRightPanel.Clear();
        bottomLeftPanel.Clear();
        foreach (var child in bottomRightPanel.Children().ToList())
        {
            if (child is not Label)
                child.RemoveFromHierarchy();
        }

    }

    private void SetInstructionsText(string words, bool add = false)
    {
        moreInfoContainer.style.display = DisplayStyle.Flex;

        if (add) moreInfoContainer.text += words;
        else
            moreInfoContainer.text = words;
    }


    private void HideUI(VisualElement element)
    {
        element.style.display = DisplayStyle.None;
    }
    private void ShowUI(VisualElement element)
    {
        element.style.display = DisplayStyle.Flex;
    }

    private void ClearPanel(VisualElement panel)
    {
        List<VisualElement> toRemove = new List<VisualElement>();

        foreach (var child in panel.Children())
        {

            toRemove.Add(child);

        }
        foreach (var child in toRemove)
        {
            panel.Remove(child);
        }
    }
    //TODO: clear panel / visual element 

    #endregion
    #endregion
}


