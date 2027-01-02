using UnityEngine.InputSystem;
using System.Collections.Generic;
using UnityEngine;
using SummonSupportEvents;

public class PlayerAbilityHandler : AbilityHandler
{
    PlayerInputActions inputActions;
    public static Ability DashAbility { private set; get; }
    private LivingBeing playerStats;
    public const int SlotCount = 6;
    /// <summary>The input action that uses each slot, by slot number, as texts name it (see InputPrompts).</summary>
    public static readonly string[] SlotPrompts =
    {
        $"{{{nameof(PlayerInputActions.PlayerActions.Ability1)}}}",
        $"{{{nameof(PlayerInputActions.PlayerActions.Ability2)}}}",
        $"{{{nameof(PlayerInputActions.PlayerActions.Ability3)}}}",
        $"{{{nameof(PlayerInputActions.PlayerActions.AbilityQ)}}}",
        $"{{{nameof(PlayerInputActions.PlayerActions.AbilityE)}}}",
        $"{{{nameof(PlayerInputActions.PlayerActions.AbilityF)}}}",
    };

    /// <summary>Raised when what is in this player's slots changed (e.g. so its potion belt can follow).</summary>
    public event System.Action SlotsChanged;

    new void Start()
    {
        base.Start();
        SetAllAbilitySlots();
        UpdateAbilities();
        playerStats = GetComponent<PlayerStats>();
        SlotsChanged?.Invoke();
    }


    new void Awake()
    {
        base.Awake();
        inputActions ??= new PlayerInputActions();

    }

    void OnEnable()
    {
        inputActions ??= new PlayerInputActions();
        EventDeclarer.PlayerLearnedAbility?.AddListener(LearnAbility);


        inputActions.Enable();

        inputActions.Player.Ability1.performed += OnAbility1;
        inputActions.Player.Ability2.performed += OnAbility2;
        inputActions.Player.Ability3.performed += OnAbility3;
        inputActions.Player.AbilityQ.performed += OnAbilityQ;
        inputActions.Player.AbilityE.performed += OnAbilityE;
        inputActions.Player.AbilityF.performed += OnAbilityF;
        inputActions.Player.TogglePauseGame.performed += OnTogglePauseGame;

        EventDeclarer.SlotChanged?.AddListener(SlotAbility);

    }

    void OnDisable()
    {
        EventDeclarer.PlayerLearnedAbility?.RemoveListener(LearnAbility);

        inputActions.Player.Ability1.performed -= OnAbility1;
        inputActions.Player.Ability2.performed -= OnAbility2;
        inputActions.Player.Ability3.performed -= OnAbility3;
        inputActions.Player.AbilityQ.performed -= OnAbilityQ;
        inputActions.Player.AbilityE.performed -= OnAbilityE;
        inputActions.Player.AbilityF.performed -= OnAbilityF;
        inputActions.Player.TogglePauseGame.performed -= OnTogglePauseGame;
        EventDeclarer.SlotChanged?.RemoveListener(SlotAbility);


        inputActions.Disable();
    }

    public static void SetDashAbility(DashAbility ability)
    {
        Debug.Log("Setting dash ability");
        DashAbility = ability;
    }
    /// <summary>Shows every slotted ability in its slot on the ability bar.</summary>
    public void UpdateAbilities()
    {
        foreach (SS_Structs.SlottedAbilities slotted in SlottedAbilities)
        {
            if (slotted.ability == null) continue;
            EventDeclarer.NewAbilityUI?.Invoke(slotted.slot, slotted.ability);
        }
    }

    /// <summary>
    /// Puts an ability in a slot (by slot number). If the ability was in another slot, that slot is emptied,
    /// so an ability is never slotted twice.
    /// </summary>
    public void SlotAbility(int slot, Ability ability)
    {
        if (ability == null || slot < 0 || slot >= SlotCount)
        {
            Debug.LogWarning($"Cannot slot ability ({ability}) in slot ({slot}); the player has slots 0 to {SlotCount - 1}.");
            return;
        }

        bool abilitySlotReplaced = false;
        for (int i = 0; i < SlottedAbilities.Count; i++)
        {
            SS_Structs.SlottedAbilities entry = SlottedAbilities[i];
            if (entry.slot == slot)
            {
                SlottedAbilities[i] = new() { slot = slot, ability = ability };
                abilitySlotReplaced = true;
            }
            else if (entry.ability == ability)
            {
                SlottedAbilities[i] = new() { slot = entry.slot, ability = null };
            }
        }
        if (!abilitySlotReplaced) SlottedAbilities.Add(new() { slot = slot, ability = ability });

        abilitiesOnCooldown.TryAdd(ability, false);
        SwitchOffUnslottedBeams();
        SlotsChanged?.Invoke();
    }

    /// <summary>Empties a slot, which keeps its entry, here and on the ability bar.</summary>
    public override bool UnslotAbility(int slot)
    {
        int index = SlottedAbilities.FindIndex(entry => entry.slot == slot && entry.ability != null);
        if (index < 0) return false;
        SlottedAbilities[index] = new() { slot = slot, ability = null };
        SwitchOffUnslottedBeams();
        EventDeclarer.SlotEmptied?.Invoke(slot);
        SlotsChanged?.Invoke();
        return true;
    }

    // Every slot gets an entry; a slot nothing was put in starts with the known ability of the same number.
    private void SetAllAbilitySlots()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (SlottedAbilities.Exists(s => s.slot == i)) continue;
            Ability ability = i < Abilities.Count && GetSlotOf(Abilities[i]) < 0 ? Abilities[i] : null;
            SlottedAbilities.Add(new() { slot = i, ability = ability });
        }
    }
    private bool CheckAbilityUsePossible(Ability selectedAbility)
    {
        if (playerStats == null) playerStats = GetComponent<PlayerStats>();
        if (playerStats == null) return false;
        if (selectedAbility == null) return false;
        if (IsOnCoolDown(selectedAbility)) return false;
        if (PauseGameHandler.RecentlyPaused) return false;
        if (playerStats.Dead) return false;
        if (!HasPowerFor(selectedAbility)) return false;
        return true;
    }
    private void OnTogglePauseGame(InputAction.CallbackContext context)
    {
        //EventDeclarer.PauseGame?.Invoke();
    }

    #region ability used
    public void OnAbility1(InputAction.CallbackContext context) => OnSlot(0);
    public void OnAbility2(InputAction.CallbackContext context) => OnSlot(1);
    public void OnAbility3(InputAction.CallbackContext context) => OnSlot(2);
    public void OnAbilityQ(InputAction.CallbackContext context) => OnSlot(3);
    public void OnAbilityE(InputAction.CallbackContext context) => OnSlot(4);
    public void OnAbilityF(InputAction.CallbackContext context) => OnSlot(5);

    // Every slot key works the same: the slot's ability is used if it can be.
    private void OnSlot(int slot)
    {
        Ability ability = GetAbilityInSlot(slot);
        if (!CheckAbilityUsePossible(ability)) return;
        OnAbility(ability, slot);
    }


    private void OnAbility(Ability ability, int index)
    {
        // Only a cast that happened starts the cooldown shown on the ability bar.
        if (CastAbility(ability, GetCenterOfScreen(100f), transform.rotation))
            EventDeclarer.AbilityUsed?.Invoke(index);
    }

    #endregion


    public Vector3 GetCenterOfScreen(float distance)
    {
        Vector3 screenCenter = new Vector3(
                Screen.width * 0.5f,
                Screen.height * 0.5f,
                distance
            );

        return Camera.main.ScreenToWorldPoint(screenCenter);
    }
    protected override bool IsOnCoolDown(Ability ability)
    {
        if (ability is BeamAbility beamAbility)
        {
            if (toggledAbilitiesDict.ContainsKey(beamAbility))
                return false;
        }
        bool onCooldown = abilitiesOnCooldown[ability];
        return onCooldown;
    }
}
