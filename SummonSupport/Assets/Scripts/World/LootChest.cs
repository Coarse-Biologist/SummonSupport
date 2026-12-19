using System;
using System.Collections.Generic;
using System.Linq;
using SummonSupportEvents;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// The chest in an elemental room. It opens once, for everyone. The host drops loot of the room's element around it
/// (LootSpawnHandler.DropLoot), shared with every machine like an enemy's; and every player present gets their own
/// random rewards: bench upgrades, ability mods on their own abilities, and alchemy tools (the amounts are in the
/// balance settings). Opening it also brings creatures onto the room's path for the way back (its return trip).
/// </summary>
public class LootChest : NetworkBehaviour, I_Interactable
{
    [SerializeField] private Transform lid;
    [SerializeField] private Vector3 lidOpenRotation = new(-100f, 0f, 0f);

    // Online: the host's state, shared with every machine and with players who join later.
    private readonly NetworkVariable<bool> sharedOpened = new();
    private readonly NetworkVariable<Element> sharedElement = new();

    private Element element;
    private SpawnLocationInfo returnTrip; // host or offline: the creatures that come onto the room's path once it is opened
    private bool opened;
    public bool Opened => opened;
    private bool localPlayerInRange; // whether the local player is being shown this chest's prompt

    // The bench upgrades a chest can give (those PlayerProgression.GainLevelRewards applies).
    private static readonly LevelRewards[] Upgrades =
    {
        LevelRewards.SkillPoint, LevelRewards.MaximumHealth, LevelRewards.MaximumPower, LevelRewards.HealthRegeneration,
        LevelRewards.PowerRegeneration, LevelRewards.TotalControlllableMinions, LevelRewards.ElementalAffinity, LevelRewards.PhysicalResistance,
    };

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    /// <summary>
    /// The element of the chest's room, and what comes onto the room's path for the way back once the chest is opened
    /// (null: nothing). The host calls it before spawning the chest.
    /// </summary>
    public void Configure(Element roomElement, SpawnLocationInfo pathReturnTrip)
    {
        element = roomElement;
        returnTrip = pathReturnTrip;
    }

    public override void OnNetworkSpawn()
    {
        sharedOpened.OnValueChanged += OnSharedOpenedChanged;
        if (IsServer) sharedElement.Value = element;
        else element = sharedElement.Value;
        // A player who joins after the chest was opened sees it open, but its rewards went to those who were there.
        if (sharedOpened.Value) ShowOpen();
    }

    public override void OnNetworkDespawn() => sharedOpened.OnValueChanged -= OnSharedOpenedChanged;

    private void OnSharedOpenedChanged(bool previous, bool next)
    {
        if (next && !previous) Open();
    }

    public void Interact(GameObject interactor)
    {
        if (opened) return;
        if (IsSpawned) OpenRpc();
        else
        {
            DropLoot();
            StartReturnTrip();
            Open();
        }
    }

    [Rpc(SendTo.Server)]
    private void OpenRpc()
    {
        if (sharedOpened.Value) return;
        LootDropData[] drops = DropLoot();
        ShareLootRpc(drops);
        sharedOpened.Value = true;
        StartReturnTrip();
    }

    // Host or offline: the room has been opened and its chest taken, so the way back is no longer empty.
    private void StartReturnTrip()
    {
        if (returnTrip != null) EventDeclarer.SpawnEnemies?.Invoke(returnTrip);
    }

    // Host or offline: the room's loot, around the chest.
    private LootDropData[] DropLoot() =>
        LootSpawnHandler.Instance.DropLoot(transform.position + transform.forward * 1.5f, element,
            Balance.RoomLootAffinity, Balance.RoomLootStrength, Balance.RoomLootStrength, Balance.RoomLootDrops);

    [Rpc(SendTo.NotServer)]
    private void ShareLootRpc(LootDropData[] drops) =>
        LootSpawnHandler.Instance.ApplyRemoteLoot(element, Balance.RoomLootAffinity, drops);

    /// <summary>Every machine, once: the lid opens and this machine's player gets their rewards.</summary>
    private void Open()
    {
        if (opened) return;
        ShowOpen();
        GrantRewards();
    }

    private void ShowOpen()
    {
        opened = true;
        if (lid != null) lid.localRotation *= Quaternion.Euler(lidOpenRotation);
        if (localPlayerInRange) FloatingInfoHandler.Instance.HideInteractionOption();
    }

    private void GrantRewards()
    {
        PlayerStats player = PlayerStats.Instance;
        if (player == null) return;
        List<string> gained = new();

        for (int i = 0; i < Balance.RoomUpgrades; i++)
        {
            LevelRewards upgrade = Upgrades[UnityEngine.Random.Range(0, Upgrades.Length)];
            PhysicalType physical = (PhysicalType)UnityEngine.Random.Range(1, Enum.GetValues(typeof(PhysicalType)).Length);
            player.Progression.GainLevelRewards(new Dictionary<LevelRewards, int> { { upgrade, 1 } }, element, physical);
            gained.Add(upgrade switch
            {
                LevelRewards.ElementalAffinity => $"{element} affinity",
                LevelRewards.PhysicalResistance => $"{physical} resistance",
                _ => GeneralFunctions.GetCleanEnumString(upgrade),
            });
        }

        for (int i = 0; i < Balance.RoomAbilityMods; i++)
            if (TryGrantAbilityMod(player, out string mod)) gained.Add(mod);

        for (int i = 0; i < Balance.RoomTools; i++)
            if (TryGrantTool(out AlchemyTool tool)) gained.Add(GeneralFunctions.GetCleanEnumString(tool));

        if (gained.Count > 0) FloatingInfoHandler.Instance.DisplayGoldenLetters($"+ {string.Join(", ", gained)}", 3f);
    }

    // A random mod on a random ability of the player's that can take one, as the bench would make it.
    private static bool TryGrantAbilityMod(PlayerStats player, out string description)
    {
        description = null;
        AbilityModHandler modHandler = AbilityModHandler.Instance;
        List<Ability> abilities = player.abilityHandler.Abilities;
        if (modHandler == null || abilities.Count == 0) return false;

        Ability ability = abilities[UnityEngine.Random.Range(0, abilities.Count)];
        List<AbilityModTypes> modTypes = modHandler.GetModableAttributes(ability);
        if (modTypes.Count == 0) return false;

        AbilityModTypes modType = modTypes[UnityEngine.Random.Range(0, modTypes.Count)];
        modHandler.RequestModAttribute(ability, modType, AbilityModHandler.GetModIncrementValue(modType));
        description = $"{ability.Name} {GeneralFunctions.GetCleanEnumString(modType)}";
        return true;
    }

    private static bool TryGrantTool(out AlchemyTool tool)
    {
        List<AlchemyTool> unknown = new();
        foreach (AlchemyTool candidate in (AlchemyTool[])Enum.GetValues(typeof(AlchemyTool)))
            if (!AlchemyInventory.Local.KnownTools.Contains(candidate)) unknown.Add(candidate);
        tool = unknown.Count > 0 ? unknown[UnityEngine.Random.Range(0, unknown.Count)] : default;
        if (unknown.Count == 0) return false;
        AlchemyInventory.Local.GainTool(tool);
        return true;
    }

    public void ShowInteractionOption()
    {
        localPlayerInRange = true;
        if (!opened) FloatingInfoHandler.Instance.ShowInteractionOption(transform.position + Vector3.up, "Z to Open");
    }

    public void HideInteractionOption()
    {
        localPlayerInRange = false;
        FloatingInfoHandler.Instance.HideInteractionOption();
    }
}
