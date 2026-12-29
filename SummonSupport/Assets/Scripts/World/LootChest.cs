using System;
using System.Collections.Generic;
using System.Linq;
using SummonSupportEvents;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// The chest in an elemental room. It opens once, for everyone. The host drops loot of the room's element and alchemy
/// tools around it (LootSpawnHandler.DropLoot, DropTools), shared with every machine like an enemy's: whoever touches
/// one, everyone gets it. And every player present gets their own random rewards: bench upgrades and ability mods on
/// their own abilities (the amounts are in the balance settings). Opening it also brings creatures onto the room's path
/// for the way back (its return trip).
/// </summary>
public class LootChest : NetworkBehaviour, I_Interactable
{
    [Tooltip("Shows the chest closed until its state Open is played.")]
    [SerializeField] private Animator animator;
    private static readonly int OpenState = Animator.StringToHash("Open");

    // Online: the host's state, shared with every machine and with players who join later.
    private readonly NetworkVariable<bool> sharedOpened = new();
    private readonly NetworkVariable<Element> sharedElement = new();

    private Element element;
    private SpawnLocationInfo returnTrip; // host or offline: the creatures that come onto the room's path once it is opened
    private bool opened;
    public bool Opened => opened;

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
        if (sharedOpened.Value) ShowOpen(alreadyOpen: true);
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

    // Host or offline: the room's loot and tools, in front of the chest.
    private LootDropData[] DropLoot()
    {
        Vector3 position = transform.position + transform.forward * 1.5f;
        LootDropData[] loot = LootSpawnHandler.Instance.DropLoot(position, element,
            Balance.RoomLootAffinity, Balance.RoomLootStrength, Balance.RoomLootStrength, Balance.RoomLootDrops);
        return loot.Concat(LootSpawnHandler.Instance.DropTools(position, transform.right, Balance.RoomTools)).ToArray();
    }

    [Rpc(SendTo.NotServer)]
    private void ShareLootRpc(LootDropData[] drops) =>
        LootSpawnHandler.Instance.ApplyRemoteLoot(element, Balance.RoomLootAffinity, drops);

    /// <summary>Every machine, once: the lid opens and this machine's player gets their rewards.</summary>
    private void Open()
    {
        if (opened) return;
        ShowOpen(alreadyOpen: false);
        GrantRewards();
    }

    private void ShowOpen(bool alreadyOpen)
    {
        opened = true;
        animator.Play(OpenState, 0, alreadyOpen ? 1f : 0f);
        HideInteractionOption();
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

    public void ShowInteractionOption()
    {
        if (!opened) CreatureBarOverlay.ShowPrompt(transform, Vector3.up, "{Interact}: Open");
    }

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    private void OnDisable() => HideInteractionOption();
}
