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
        { AbilityModTypes.Number, 400 } ,
        {AbilityModTypes.StatusEffect, 200}};

    public static readonly Dictionary<Type, List<AbilityModTypes>> ModOptions = new()
        {
            {typeof(ProjectileAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.MaxPierce, AbilityModTypes.MaxSplit, AbilityModTypes.MaxRicochet, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime } },
            {typeof(TargetMouseAbility),new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime } },
            {typeof(ConjureAbility), new List<AbilityModTypes>() { AbilityModTypes.MaxPierce, AbilityModTypes.MaxSplit, AbilityModTypes.Number, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration} },
            {typeof(AuraAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.MaxPierce, AbilityModTypes.MaxSplit, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime } },
            {typeof(TeleportAbility), new List<AbilityModTypes>() { AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Duration, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Number } },
            {typeof(MeleeAbility), new List<AbilityModTypes>() { AbilityModTypes.Number, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime } },
            {typeof(BeamAbility), new List<AbilityModTypes>() { AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime, AbilityModTypes.Duration, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Number } },
            {typeof(ChargeAbility), new List<AbilityModTypes>() { AbilityModTypes.MaxPierce, AbilityModTypes.Size, AbilityModTypes.Speed, AbilityModTypes.Duration, AbilityModTypes.Cost, AbilityModTypes.Cooldown, AbilityModTypes.Damage, AbilityModTypes.DamageOverTime, AbilityModTypes.Heal, AbilityModTypes.HealOverTime }},
        };
    void Awake()
    {
        if (Instance != null)
        {
            Destroy(this);
        }
        else Instance = this;
    }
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

    /// <summary>Makes the ability cause the status effect, on every machine.</summary>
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
        if (GameCatalog.AbilityById(abilityId) != null && GameCatalog.StatusEffectById(effectId) != null) StatusModRpc(abilityId, effectId);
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

    public Mod_Base GetAbilityMod(Ability ability)
    {
        //Debug.Log($"Checking {ability} for a mod");
        if (ModdedAbilities.TryGetValue(ability, out Mod_Base mod))
            return mod;
        else return null;
    }


    public Ability GetModTarget(Ability ability)
    {
        if (ability == null) return null;
        if (ability is ChargeAbility chargeAbility && chargeAbility.ActivateOnHit != null)
            return chargeAbility.ActivateOnHit;
        if (ability is TeleportAbility teleportAbility)
        {
            if (teleportAbility.ActivateOnArrive != null) return teleportAbility.ActivateOnArrive;
            if (teleportAbility.ActivateOnUse != null) return teleportAbility.ActivateOnUse;
        }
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
        if (modType == AbilityModTypes.StatusEffect) return;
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


    /// <summary>
    /// Local player: buys a mod for core power (see ModCosts) and has it made on every machine. A status effect mod
    /// takes <paramref name="statusEffect"/>; nothing is paid for a mod that cannot be made. Returns what happened.
    /// </summary>
    public string BuyMod(Ability ability, AbilityModTypes modType, StatusEffects statusEffect)
    {
        bool addsStatusEffect = modType == AbilityModTypes.StatusEffect || modType == AbilityModTypes.None;
        if (addsStatusEffect && statusEffect == null) return $"Select a status effect for {ability.Name}.";
        if (addsStatusEffect && HasStatusEffect(ability, statusEffect)) return $"{ability.Name} already causes {statusEffect.name}.";

        int price = GetModCost(addsStatusEffect ? AbilityModTypes.StatusEffect : modType);
        int corePower = AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);
        if (!AlchemyInventory.Local.TrySpend(CraftingPotential.CorePower, price)) return $"That costs {price} core power. You have {corePower}.";

        if (addsStatusEffect)
        {
            RequestAddStatusEffect(ability, statusEffect);
            return $"{ability.Name} now causes {statusEffect.name}, at the cost of {price} core power.";
        }
        RequestModAttribute(ability, modType, GetModIncrementValue(modType));
        return $"You have modified the {GeneralFunctions.GetCleanEnumString(modType)} of {ability.Name} by {GetModIncrementValue(modType)} at the cost of {price} core power.";
    }

    public static int GetModIncrementValue(AbilityModTypes modType)
    {
        if (ModIncrements.TryGetValue(modType, out int num))
        {
            return num;
        }
        else return 0;
    }



    public List<AbilityModTypes> GetModableAttributes(Ability ability)
    {
        if (ability == null) return new List<AbilityModTypes>();
        TryAddNewAbilityMod(ability);

        Type abilityType = ability.GetType();
        while (abilityType != null && abilityType != typeof(object))
        {
            if (ModOptions.TryGetValue(abilityType, out List<AbilityModTypes> modOptions))
                return new List<AbilityModTypes>(modOptions);
            abilityType = abilityType.BaseType;
        }
        return new List<AbilityModTypes>();
    }

}


