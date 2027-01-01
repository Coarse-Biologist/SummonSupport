using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>One modded attribute of one ability, as sent to a client that joins.</summary>
public struct AbilityAttributeModData : INetworkSerializeByMemcpy
{
    public int abilityId;
    public AbilityModTypes modType;
    public float value;
}

/// <summary>One status effect added to one ability by a mod, as sent to a client that joins.</summary>
public struct AbilityStatusModData : INetworkSerializeByMemcpy
{
    public int abilityId;
    public int effectId;
}

/// <summary>
/// The ability mods made at the alchemy bench. Mods belong to everyone in the game: online, a change is sent to the
/// host, which applies it on every machine, and a player who joins is sent every mod made so far.
/// Lives on the alchemy bench's NetworkObject, which the host owns.
/// </summary>
public class AbilityModHandler : NetworkBehaviour
{
    public static AbilityModHandler Instance { private set; get; }
    public Dictionary<Ability, Mod_Base> ModdedAbilities { private set; get; } = new();


    public static readonly Dictionary<AbilityModTypes, int> ModIncrements = new()

    {
        { AbilityModTypes.Cost, -1 },
        { AbilityModTypes.Cooldown, -1 },
        { AbilityModTypes.Damage, 10 },
        { AbilityModTypes.DamageOverTime, 1 },
        { AbilityModTypes.Heal, 5 },
        { AbilityModTypes.HealOverTime, 1 },
        { AbilityModTypes.Duration, 1 },
        { AbilityModTypes.Size, 1 },
        { AbilityModTypes.Speed, 1 },

        { AbilityModTypes.MaxPierce, 1 },
        { AbilityModTypes.MaxSplit, 1 },
        { AbilityModTypes.MaxRicochet, 1 },
        { AbilityModTypes.Number, 1 } };


    public static readonly Dictionary<AbilityModTypes, int> ModCosts = new()
    {
        { AbilityModTypes.Cost, 10 },
        { AbilityModTypes.Cooldown, 100 },
        { AbilityModTypes.Damage, 50 },
        { AbilityModTypes.DamageOverTime, 40 },
        { AbilityModTypes.Heal, 60 },
        { AbilityModTypes.HealOverTime, 50 },
        { AbilityModTypes.Duration, 80 },
        { AbilityModTypes.Size, 100 },
        { AbilityModTypes.Speed, 150 },
// projectile perks
        { AbilityModTypes.MaxPierce, 150 },
        { AbilityModTypes.MaxSplit, 150 },
        { AbilityModTypes.MaxRicochet, 150 },
        { AbilityModTypes.Number, 400 } };

    public static readonly Dictionary<Type, List<AbilityModTypes>> ModOptions = new()
        {
            {typeof(ProjectileAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.MaxPierce, AbilityModTypes.MaxSplit, AbilityModTypes.MaxRicochet, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime } },
            {typeof(TargetMouseAbility),new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime } },
            {typeof(ConjureAbility), new List<AbilityModTypes>() { AbilityModTypes.MaxSplit, AbilityModTypes.Number, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration} },
            {typeof(TelegraphAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration} },
            {typeof(AuraAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.MaxSplit, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime } },
            {typeof(TeleportAbility), new List<AbilityModTypes>() { AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Duration, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Number } },
            {typeof(MeleeAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime } },
            {typeof(BeamAbility), new List<AbilityModTypes>() { AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Duration, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Number } },
            {typeof(ChargeAbility), new List<AbilityModTypes>() { AbilityModTypes.MaxPierce, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime }},
            // Special abilities; the others take the mods of the kind they build on.
            {typeof(SwapAbility), new List<AbilityModTypes>() { AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Duration } },
            {typeof(TetherAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Duration } },
            {typeof(MindLinkAbility), new List<AbilityModTypes>() { AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Duration } },
            {typeof(EmpowerMinionsAbility), new List<AbilityModTypes>() { AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Duration } },
            {typeof(PhoenixAbility), new List<AbilityModTypes>() { AbilityModTypes.Size, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Duration } },
            {typeof(AllyAurasAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Size, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime } },
            {typeof(DissolveAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage } },
            {typeof(FlyingDashAbility), new List<AbilityModTypes>() { AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Cost, AbilityModTypes.Cooldown } },
            {typeof(BacteriumAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage } },
            {typeof(ParryAbility), new List<AbilityModTypes>() { AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Duration } },
        };
    void Awake()
    {
        if (Instance != null)
        {
            Destroy(this);
        }
        else Instance = this;
    }
    /// <summary>Core power an attribute mod costs. A status effect's is in the balance settings (StatusEffectModCost).</summary>
    public static int GetModCost(AbilityModTypes modType)
    {
        if (ModCosts.TryGetValue(modType, out int cost))
        {
            return cost;
        }
        else throw new System.Exception($"The mod whose price you are searching {modType} is not in the Ability Mod cost dictionary!");
    }

    #region Making mods, for everyone

    /// <summary>Adds <paramref name="changeValue"/> to one of the ability's attributes, on every machine.</summary>
    public void RequestModAttribute(Ability ability, AbilityModTypes modType, float changeValue)
    {
        if (!NetworkSession.IsOnline)
        {
            ModAttributeByType(ability, modType, changeValue);
            return;
        }
        int abilityId = GameCatalog.IdOf(ability);
        if (abilityId < 0)
        {
            Debug.LogWarning($"Mod for {ability.name} could not be shared; it has no catalog id (SummonSupport > Refresh Game Catalog).");
            return;
        }
        SubmitAttributeModRpc(abilityId, modType, changeValue);
    }

    /// <summary>Makes the ability cause the status effect, on every machine. Only one its category suits (GameCatalog.Takes).</summary>
    public void RequestAddStatusEffect(Ability ability, StatusEffects effect)
    {
        if (!NetworkSession.IsOnline)
        {
            AddStatusEffectToAbility(ability, effect);
            return;
        }
        int abilityId = GameCatalog.IdOf(ability);
        int effectId = GameCatalog.IdOf(effect);
        if (abilityId < 0 || effectId < 0)
        {
            Debug.LogWarning($"Status effect mod for {ability.name} could not be shared; the ability or the effect has no catalog id.");
            return;
        }
        SubmitStatusModRpc(abilityId, effectId);
    }

    [Rpc(SendTo.Server)]
    private void SubmitAttributeModRpc(int abilityId, AbilityModTypes modType, float changeValue)
    {
        if (GameCatalog.AbilityById(abilityId) != null) AttributeModRpc(abilityId, modType, changeValue);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void AttributeModRpc(int abilityId, AbilityModTypes modType, float changeValue)
    {
        if (GameCatalog.AbilityById(abilityId) is Ability ability) ModAttributeByType(ability, modType, changeValue);
    }

    [Rpc(SendTo.Server)]
    private void SubmitStatusModRpc(int abilityId, int effectId)
    {
        if (GameCatalog.AbilityById(abilityId) is Ability ability && GameCatalog.StatusEffectById(effectId) is StatusEffects effect
            && GameCatalog.Takes(ability, effect.Category))
            StatusModRpc(abilityId, effectId);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void StatusModRpc(int abilityId, int effectId)
    {
        if (GameCatalog.AbilityById(abilityId) is Ability ability && GameCatalog.StatusEffectById(effectId) is StatusEffects effect)
            AddStatusEffectToAbility(ability, effect);
    }

    // A joining player takes the mods made before they joined.
    public override void OnNetworkSpawn()
    {
        if (!IsServer) RequestAllModsRpc();
    }

    [Rpc(SendTo.Server)]
    private void RequestAllModsRpc(RpcParams rpcParams = default)
    {
        List<AbilityAttributeModData> attributes = new();
        List<AbilityStatusModData> statuses = new();
        foreach (KeyValuePair<Ability, Mod_Base> modded in ModdedAbilities)
        {
            int abilityId = GameCatalog.IdOf(modded.Key);
            if (abilityId < 0) continue;
            foreach (var attribute in modded.Value.Base_Mods)
            {
                float value = attribute.Value.Get();
                if (value != 0) attributes.Add(new AbilityAttributeModData { abilityId = abilityId, modType = attribute.Key, value = value });
            }
            foreach (StatusEffects effect in modded.Value.GetStatusEffects())
            {
                int effectId = GameCatalog.IdOf(effect);
                if (effectId >= 0) statuses.Add(new AbilityStatusModData { abilityId = abilityId, effectId = effectId });
            }
        }
        AllModsRpc(attributes.ToArray(), statuses.ToArray(), RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    // Replaces this machine's mods with the host's.
    [Rpc(SendTo.SpecifiedInParams)]
    private void AllModsRpc(AbilityAttributeModData[] attributeMods, AbilityStatusModData[] statusMods, RpcParams rpcParams)
    {
        ModdedAbilities.Clear();
        foreach (AbilityAttributeModData mod in attributeMods)
            if (GameCatalog.AbilityById(mod.abilityId) is Ability ability) ModAttributeByType(ability, mod.modType, mod.value);
        foreach (AbilityStatusModData mod in statusMods)
            if (GameCatalog.AbilityById(mod.abilityId) is Ability ability && GameCatalog.StatusEffectById(mod.effectId) is StatusEffects effect)
                AddStatusEffectToAbility(ability, effect);
    }

    #endregion




    public Ability GetModTarget(Ability ability)
    {
        if (ability == null) return null;
        if (ability is ChargeAbility chargeAbility && chargeAbility.ActivateOnHit != null)
            return chargeAbility.ActivateOnHit;
        // Not ActivateOnUse: what a teleport leaves behind (a trap for enemies) is not for whom the teleport is for (an ally).
        if (ability is TeleportAbility teleportAbility && teleportAbility.ActivateOnArrive != null)
            return teleportAbility.ActivateOnArrive;
        // An aura that comes with something shares its mods, so that they reach both.
        if (ability is ConjureAbility conjureAbility && conjureAbility.AuraAround != null)
            return conjureAbility.AuraAround;
        if (ability is AllyAurasAbility allyAuras && allyAuras.AllyAura != null)
            return allyAuras.AllyAura;
        return ability;
    }

    public Mod_Base TryAddNewAbilityMod(Ability ability)
    {
        Ability abilityToAdd = GetModTarget(ability);
        if (abilityToAdd == null) return null;

        Mod_Base mod;
        if (!ModdedAbilities.TryGetValue(abilityToAdd, out Mod_Base existingMod))
        {
            mod = new Mod_Base();
            ModdedAbilities.Add(abilityToAdd, mod);
            Debug.Log($"Adding {abilityToAdd.Name} to the modded abilities list with the mod {mod}. mod ={ModdedAbilities[abilityToAdd]}");
            return mod;
        }
        else return existingMod;
    }



    private void ModAttributeByType(Ability ability, AbilityModTypes modType, float changeValue)
    {
        Mod_Base mod = TryAddNewAbilityMod(ability);
        mod.Mod_Attribute(modType, changeValue);
        Ability modTarget = GetModTarget(ability);
        Debug.Log($"ability = {ability.Name}. mod target = {modTarget.Name}. mod type = {modType}. change value = {changeValue}");
        Debug.Log($"modded abilities dict now contains {mod.GetModdedAttribute(modType)} for {modType}!");
    }



    public int GetModAttributeByType(Ability ability, AbilityModTypes modType)
    {
        Ability modTarget = GetModTarget(ability);
        if (modTarget == null || !ModdedAbilities.TryGetValue(modTarget, out Mod_Base existingMod)) return 0;
        else return existingMod.GetModdedAttribute(modType);
    }

    public List<StatusEffects> GetModStatusEffects(Ability ability)
    {
        Ability modTarget = GetModTarget(ability);
        if (modTarget == null || !ModdedAbilities.TryGetValue(modTarget, out Mod_Base existingMod))
        {
            return new();
        }
        else
        {
            return existingMod.GetStatusEffects();
        }
    }
    /// <summary>Adds a status effect to the ability. False if it already has it, or it cannot be modded.</summary>
    private bool AddStatusEffectToAbility(Ability ability, StatusEffects effectType)
    {
        Mod_Base mod = TryAddNewAbilityMod(ability);
        return mod != null && mod.Mod_AddStatusEffect(effectType);
    }

    public bool HasStatusEffect(Ability ability, StatusEffects effectType)
    {
        return effectType != null && GetModStatusEffects(ability).Contains(effectType);
    }


    /// <summary>Local player: buys an attribute mod for core power (see ModCosts) and has it made on every machine. Returns whether it did, and what happened.</summary>
    public bool BuyMod(Ability ability, AbilityModTypes modType, out string result)
    {
        int price = GetModCost(modType);
        if (!TryPay(price, out result)) return false;
        RequestModAttribute(ability, modType, GetModIncrementValue(modType));
        string name = GeneralFunctions.GetCleanEnumString(modType);
        result = modType is AbilityModTypes.Cost or AbilityModTypes.Cooldown or AbilityModTypes.Duration
            ? $"You have improved the {name} of {ability.Name} at the cost of {price} core power. Each further time does a little less."
            : $"You have modified the {name} of {ability.Name} by {GetModIncrementValue(modType)} at the cost of {price} core power.";
        return true;
    }

    /// <summary>
    /// Local player: buys the status effect for the ability, at its category's price (balance settings), and has it
    /// added on every machine. Nothing is paid for one the ability already causes or whose category it does not take.
    /// Returns whether it did, and what happened.
    /// </summary>
    public bool BuyStatusEffect(Ability ability, StatusEffects effect, out string result)
    {
        result = effect == null ? $"Select a status effect for {ability.Name}."
            : !GameCatalog.Takes(ability, effect.Category) ? $"{ability.Name} cannot take a {GeneralFunctions.GetCleanEnumString(effect.Category).ToLower()}."
            : HasStatusEffect(ability, effect) ? $"{ability.Name} already causes {effect.Name}. Nothing was spent."
            : null;
        if (result != null) return false;
        int price = BalanceSettings_SO.Current.StatusEffectModCost(effect.Category);
        if (!TryPay(price, out result)) return false;
        RequestAddStatusEffect(ability, effect);
        result = $"{ability.Name} now causes {effect.Name}, at the cost of {price} core power.";
        return true;
    }

    private static bool TryPay(int price, out string refusal)
    {
        refusal = null;
        if (AlchemyInventory.Local.TrySpend(CraftingPotential.CorePower, price)) return true;
        refusal = $"Nothing modified. That costs {price} core power. You have {AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower)}.";
        return false;
    }

    public static int GetModIncrementValue(AbilityModTypes modType)
    {
        if (ModIncrements.TryGetValue(modType, out int num))
        {
            return num;
        }
        else return 0;
    }



    /// <summary>The attributes mods can improve on the ability, by its type. Support abilities that affect allies never take damage: it would hurt them. Attacks take healing only if they heal their caster: it would heal the enemies.</summary>
    public List<AbilityModTypes> GetModableAttributes(Ability ability)
    {
        if (ability == null) return new List<AbilityModTypes>();
        TryAddNewAbilityMod(ability);

        Type abilityType = ability.GetType();
        while (abilityType != null && abilityType != typeof(object))
        {
            if (ModOptions.TryGetValue(abilityType, out List<AbilityModTypes> modOptions))
            {
                List<AbilityModTypes> options = new(modOptions);
                options.RemoveAll(ability.UpgradesNotOffered.Contains);
                Ability modTarget = GetModTarget(ability);
                if (modTarget.AbilityTypeTag == AbilityTypeTag.BuffsTarget && (modTarget.TargetFilter & TargetFilter.Allies) != 0)
                    options.RemoveAll(modType => modType is AbilityModTypes.Damage or AbilityModTypes.DamageOverTime);
                if (modTarget.AbilityTypeTag == AbilityTypeTag.DebuffsTarget && modTarget.SelfEffects.Heal.Value <= 0 && modTarget.SelfEffects.HealOverTime.Value <= 0)
                    options.RemoveAll(modType => modType is AbilityModTypes.Heal or AbilityModTypes.HealOverTime);
                return options;
            }
            abilityType = abilityType.BaseType;
        }
        return new List<AbilityModTypes>();
    }

}


