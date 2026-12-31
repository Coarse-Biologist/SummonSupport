using System;
using System.Collections.Generic;
using SummonSupportEvents;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

public class PlayerStats : LivingBeing, I_Downable
{
    public static PlayerStats Instance;
    /// <summary>This player's alchemy inventory. Only the local player's is live (see AlchemyInventory.Local).</summary>
    public AlchemyInventory Alchemy { get; private set; }

    /// <summary>This player's experience, level and skill points.</summary>
    public PlayerProgression Progression { get; private set; }

    /// <summary>The Formulas this player chose, and those that work for them.</summary>
    public PlayerFormulas Formulas { get; private set; }

    [field: SerializeField] public int TotalControlllableMinions { private set; get; } = 2;

    #region player speciic transforms;
    [field: SerializeField] public List<Transform> AbilityPotionTransformList { private set; get; }


    #endregion

    #region start game object life
    protected override void Awake()
    {
        base.Awake();
        Alchemy = GetComponent<AlchemyInventory>();
        if (Alchemy == null) Debug.LogError($"{name} has no AlchemyInventory component; add one to the player prefab.", this);
        Progression = GetComponent<PlayerProgression>();
        Formulas = GetComponent<PlayerFormulas>();
        if (Formulas == null) Debug.LogError($"{name} has no PlayerFormulas component; add one to the player prefab.", this);
        if (!NetworkSession.IsOnline) Instance = this;
    }
    #endregion

    public override void RestoreResources()
    {
        base.RestoreResources();
        // Online, the host's hitpoints and power are the real ones, so it has to fill them too.
        if (NetworkSession.IsOnline && TryGetComponent(out NetworkPlayer networkPlayer)) networkPlayer.RequestRestoreResources();
    }

    protected override float LimitAffinity(Element element, float affinity) => FormulaHooks.LimitAffinity(this, element, affinity);

    public void AddControllableMinions(int changeValue)
    {
        SetControllableMinions(TotalControlllableMinions + changeValue);
    }
    public void SetControllableMinions(int value)
    {
        TotalControlllableMinions = Math.Max(0, value);
    }


    #region death and resurrection handling
    // A player who falls is downed: any living player or a commanded minion can resurrect them
    // (Revivable). The death screen only comes once every player is down.
    public override void Die()
    {
        if (Dead) return;
        SetDead(true);
        abilityHandler.StopAllToggledAbilities();
        Revivable.SetDown(this, true);
        if (this == Instance && NetworkSession.IsOnline && FloatingInfoHandler.Instance != null)
            FloatingInfoHandler.Instance.DisplayGoldenLetters("You have fallen. An ally or a minion can resurrect you.", 4f);
        if (NetworkSession.IsAuthority) Invoke(nameof(DelayedDeath), 2f);
    }

    private void DelayedDeath()
    {
        if (!Dead) return;
        if (NetworkSession.IsOnline) NetworkPlayer.CheckAllPlayersDown();
        else EventDeclarer.PlayerDead?.Invoke(true);
    }

    /// <summary>Brings a downed player back. Online the host does it, and every machine sees it (see NetworkPlayer).</summary>
    public void Resurrect()
    {
        if (!Dead) return;
        if (!NetworkSession.IsAuthority)
        {
            if (TryGetComponent(out NetworkPlayer networkPlayer)) networkPlayer.RequestResurrect();
            return;
        }
        CancelInvoke(nameof(DelayedDeath));
        ApplyReplicatedResurrection();
        SetAttribute(AttributeType.CurrentHitpoints, Mathf.Max(1, GetAttribute(AttributeType.MaxHitpoints) / 2));
    }

    /// <summary>Client side: shows a resurrection the host made. The host also sends the new hitpoints.</summary>
    public void ApplyReplicatedResurrection()
    {
        SetDead(false);
        Revivable.SetDown(this, false);
    }

    #endregion

    public override string GetLivingBeingStats()
    {

        string statString = "";
        statString += $"Max hitpoints: {GetAttribute(AttributeType.MaxHitpoints)}\n";
        statString += $"Max Power: {GetAttribute(AttributeType.MaxPower)}\n";
        statString += $"Health regeneration: {TotalHealthRegeneration}\n";
        statString += $"Power regeneration: {TotalPowerRegeneration}\n";

        statString += GetComponent<AbilityHandler>().GetKnownAbilitiesString();
        statString += GetAffinitiesString();

        return statString;

    }


}
