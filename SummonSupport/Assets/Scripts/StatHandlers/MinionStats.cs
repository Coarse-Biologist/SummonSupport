using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using SummonSupportEvents;
using System;
using Unity.Netcode;

public class MinionStats : LivingBeing, I_Downable
{
    [SerializeField] public Dictionary<string, int> SlottedAbilities { private set; get; } = new Dictionary<string, int>(); //This will store the slot in which an ability is contained. the string is a placeholder until we decide the object type of an ability
    [SerializeField] public List<AlchemyLoot> Loot { private set; get; } = new List<AlchemyLoot>();
    /// <summary>How much crafting has grown the minion, relative to its prefab size.</summary>
    public float BodyScale { private set; get; } = 1f;
    private Vector3 prefabScale;

    /// <summary>The crafting potential its crafter paid for it, which recycling gives a share of back. Null for minions it was never recorded for.</summary>
    public Dictionary<CraftingPotential, int> PotentialPaid { private set; get; }

    /// <summary>From now on what is paid for the minion is recorded: nothing so far.</summary>
    public void StartPotentialRecord() => PotentialPaid = new Dictionary<CraftingPotential, int>
    {
        { CraftingPotential.OrganMass, 0 }, { CraftingPotential.CorePower, 0 }, { CraftingPotential.EtherDensity, 0 },
    };

    public void RecordPotentialPaid(Dictionary<CraftingPotential, int> price)
    {
        if (PotentialPaid == null) return;
        foreach (KeyValuePair<CraftingPotential, int> part in price) PotentialPaid[part.Key] += part.Value;
    }


    protected override void Start()
    {
        base.Start();
        RefreshForm(); // minions placed in a scene never go through crafting or loading
        StartCoroutine(LateStart());
    }
    protected override void Awake()
    {
        base.Awake();
        prefabScale = transform.localScale;
    }
    IEnumerator LateStart()
    {
        yield return null; // wartet 1 Frame – nach allen Start()-Methoden

        // Online, each player only controls (and sees the health bars of) the minions they crafted.
        if (!NetworkCreature.IsLocalPlayersMinion(this)) yield break;
        EventDeclarer.NewMinionAdded?.Invoke(this);
    }

    /// <summary>Max hitpoints + max power + strongest base affinity; see <see cref="IsGreaterForm"/>.</summary>
    public float GreaterFormScore
    {
        get
        {
            GetHighestAffinity(out float affinity);
            return MaxHP + MaxPower + Mathf.Max(0f, affinity);
        }
    }

    /// <summary>A Greater Minion: its <see cref="GreaterFormScore"/> reached the balance settings' threshold.</summary>
    public override bool IsGreaterForm => GreaterFormScore >= BalanceSettings_SO.Current.GreaterMinionThreshold;

    private float FormScale => IsGreaterForm ? BalanceSettings_SO.Current.GreaterMinionScale : 1f;

    /// <summary>Grows the minion by a factor, for example when it is crafted with organs.</summary>
    public void ScaleBody(float factor)
    {
        SetBodyScale(BodyScale * factor);
    }

    public void SetBodyScale(float scale)
    {
        if (scale <= 0) return;
        BodyScale = scale;
        transform.localScale = prefabScale * (scale * FormScale);
    }

    /// <summary>
    /// Re-applies what the minion's stats decide about its body: small or Greater size, and its model and elemental
    /// look. Call after its stats change (crafting, loading, replication); every machine gets the same result.
    /// False if the minion has no configured ElementalAppearance.
    /// </summary>
    public bool RefreshForm()
    {
        transform.localScale = prefabScale * (BodyScale * FormScale);
        return ElementalAppearance.TryRefresh(this);
    }

    /// <summary>Applies the maximums its crafter decided, without the checks that setting them locally runs.</summary>
    public void ApplyReplicatedMaximums(float maxHitpoints, float maxPower)
    {
        if (maxHitpoints > 0 && ResourceAttributesDict.TryGetValue(AttributeType.MaxHitpoints, out var maxHp))
        {
            maxHp.Set(maxHitpoints);
            NotifyResourceChanged(AttributeType.MaxHitpoints);
        }
        if (maxPower > 0 && ResourceAttributesDict.TryGetValue(AttributeType.MaxPower, out var maxPow))
        {
            maxPow.Set(maxPower);
            NotifyResourceChanged(AttributeType.MaxPower);
        }
    }

    public override void RestoreResources()
    {
        base.RestoreResources();
        // Online, the host's hitpoints and power are the real ones, so it has to fill them too.
        if (NetworkSession.IsOnline && TryGetComponent(out NetworkCreature networkCreature)) networkCreature.RequestRestoreResources();
    }

    private bool removed;

    /// <summary>
    /// Removes the minion for good, e.g. when it is recycled. Unlike <see cref="Die"/>, which only knocks it down so
    /// it can be resurrected, nothing of it is left. Online the host runs minions, so only the host can remove one;
    /// despawning it removes it on every machine.
    /// </summary>
    public void TrueDeath()
    {
        if (removed) return;
        if (NetworkSession.IsOnline && TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned)
        {
            if (!NetworkSession.IsAuthority) return; // online, only the host may despawn
            removed = true;
            abilityHandler.StopAllToggledAbilities();
            networkObject.Despawn(true);
            return;
        }
        removed = true;
        abilityHandler.StopAllToggledAbilities();
        Destroy(gameObject);
    }

    // Runs on every machine however the minion goes (removed, despawned by the host, or its scene unloading),
    // so it never stays in the crafter's minion list or minion count.
    private void OnDestroy()
    {
        if (AlchemyHandler.Instance != null) AlchemyHandler.Instance.RemoveActiveMinion(this);
        if (!Dead) EventDeclarer.MinionDied?.Invoke(gameObject); // a minion that died already said so in Die
    }

    public override void Die()
    {
        if (Dead) return;
        Dead = true;
        abilityHandler.StopAllToggledAbilities();
        EventDeclarer.MinionDied?.Invoke(gameObject);
        // No regeneration change needed: the dead don't regenerate (LivingBeing.RegenerateTick).
        if (ragdollScript != null) ragdollScript.CauseDestruction(true);
        Revivable.SetDown(this, true);
        FormulaHooks.MinionDown(this);
    }

    public void Resurrect()
    {
        if (!Dead) return;
        // Online, the host resurrects the minion and every machine sees it come back (see NetworkCreature).
        if (NetworkSession.IsOnline && !NetworkSession.IsAuthority && TryGetComponent(out NetworkCreature networkCreature) && networkCreature.IsSpawned)
        {
            networkCreature.RequestResurrect();
            return;
        }

        ApplyReplicatedResurrection();
        ChangeAttribute(AttributeType.CurrentHitpoints, 50f);
        FormulaHooks.MinionRevived(this);
    }

    /// <summary>Client side: shows a resurrection the host made. The host also sends the new hitpoints.</summary>
    public void ApplyReplicatedResurrection()
    {
        Revivable.SetDown(this, false);
        SetDead(false);
        if (ragdollScript != null) ragdollScript.ReverseDestruction();
        // Dying took the minion out of the party (MinionDied: its health bar went), so coming back brings it back.
        if (NetworkCreature.IsLocalPlayersMinion(this)) EventDeclarer.NewMinionAdded?.Invoke(this);
    }

}
