using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using SummonSupportEvents;
using System;
using Unity.Netcode;

public class MinionStats : LivingBeing
{
    [SerializeField] public Dictionary<string, int> SlottedAbilities { private set; get; } = new Dictionary<string, int>(); //This will store the slot in which an ability is contained. the string is a placeholder until we decide the object type of an ability
    [SerializeField] public List<AlchemyLoot> Loot { private set; get; } = new List<AlchemyLoot>();
    [SerializeField] public MinionCommands CurrentCommand { private set; get; } = MinionCommands.None;
    /// <summary>How much crafting has grown the minion, relative to its prefab size.</summary>
    public float BodyScale { private set; get; } = 1f;
    private Vector3 prefabScale;

    //private I_HealthBar healthbarInterface;

    public override void HandleUIAttrDisplay(AttributeType attributeType, float newValue)
    {
        // The minion bars live in the local player's UI; there is none before the local player exists.
        if (PlayerStats.Instance != null && PlayerStats.Instance.UiHandler != null) PlayerStats.Instance.UiHandler.UpdateResourceBar(this, attributeType);
        switch (attributeType)
        {
            case AttributeType.MaxHitpoints:
                resourceBarInterface?.SetHealthBarMaxValue(GetAttribute(attributeType));
                break;

            case AttributeType.CurrentHitpoints:
                resourceBarInterface?.SetHealthBarValue(GetAttribute(attributeType));
                break;

            case AttributeType.MaxPower:
                resourceBarInterface?.SetPowerBarMaxValue(GetAttribute(attributeType));
                break;

            case AttributeType.CurrentPower:
                resourceBarInterface?.SetPowerBarValue(GetAttribute(attributeType));
                break;
            default:
                break;

        }
    }

    public void SetCommand(MinionCommands command)
    {
        CurrentCommand = command;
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
        if (!NetworkEnemy.IsLocalPlayersMinion(this)) yield break;
        EventDeclarer.newMinionAdded?.Invoke(this);
        PlayerUIHandler.Instance.AddMinionHP(this);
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
            HandleUIAttrDisplay(AttributeType.MaxHitpoints, maxHitpoints);
        }
        if (maxPower > 0 && ResourceAttributesDict.TryGetValue(AttributeType.MaxPower, out var maxPow))
        {
            maxPow.Set(maxPower);
            HandleUIAttrDisplay(AttributeType.MaxPower, maxPower);
        }
    }

    public override void RestoreResources()
    {
        base.RestoreResources();
        // Online, the host's hitpoints and power are the real ones, so it has to fill them too.
        if (NetworkSession.IsOnline && TryGetComponent(out NetworkEnemy networkEnemy)) networkEnemy.RequestRestoreResources();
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
        if (!Dead) EventDeclarer.minionDied?.Invoke(gameObject); // a minion that died already said so in Die
    }

    public override void Die()
    {
        if (Dead) return;
        Dead = true;
        abilityHandler.StopAllToggledAbilities();
        EventDeclarer.minionDied?.Invoke(gameObject);
        // No regeneration change needed: the dead don't regenerate (LivingBeing.RegenerateRoutine).
        if (ragdollScript != null) ragdollScript.CauseDestruction(true);
        ToggleDeath(true);
    }

    private bool deathShown;

    // Death and resurrection undo each other exactly, and showing the same one twice does nothing.
    private void ToggleDeath(bool dead)
    {
        if (deathShown == dead) return;
        deathShown = dead;

        if (dead)
        {
            if (!TryGetComponent(out I_InteractResurrect _)) gameObject.AddComponent<I_InteractResurrect>();
            if (TryGetComponent(out BoxCollider collider))
            {
                collider.isTrigger = true;
                collider.size *= 3f;
            }
            if (gameObject.TryGetComponent(out AIStateHandler stateHandler))
            {
                stateHandler.SetDead(true);
            }
        }
        else
        {
            if (gameObject.TryGetComponent(out I_InteractResurrect resurrectScript))
                Destroy(resurrectScript);
            if (TryGetComponent(out BoxCollider collider))
            {
                collider.isTrigger = false;
                collider.size /= 3f;

            }
            if (gameObject.TryGetComponent(out AIStateHandler stateHandler))
            {
                stateHandler.SetDead(false);

                //Debug.Log("Setting state handler death to false");
                //stateHandler.StartCoroutine(stateHandler.RunStateMachine());
            }
            // Dying took the minion's health bar away (minionDied), so coming back brings it back.
            if (NetworkEnemy.IsLocalPlayersMinion(this) && PlayerUIHandler.Instance != null) PlayerUIHandler.Instance.AddMinionHP(this);

        }
    }

    public void Resurrect()
    {
        if (!Dead) return;
        // Online, the host resurrects the minion and every machine sees it come back (see NetworkEnemy).
        if (NetworkSession.IsOnline && !NetworkSession.IsAuthority && TryGetComponent(out NetworkEnemy networkEnemy) && networkEnemy.IsSpawned)
        {
            networkEnemy.RequestResurrect();
            return;
        }

        //Debug.Log($"Resurrecting minion {Name}");
        ToggleDeath(false);
        SetDead(false);
        ChangeAttribute(AttributeType.CurrentHitpoints, 50f);
        if (ragdollScript != null) ragdollScript.ReverseDestruction();
    }

    /// <summary>Client side: shows a resurrection the host made. The host also sends the new hitpoints.</summary>
    public void ApplyReplicatedResurrection()
    {
        ToggleDeath(false);
        SetDead(false);
        if (ragdollScript != null) ragdollScript.ReverseDestruction();
    }

}


public enum MinionCommands
{
    None,
    GoTo,
    FocusTarget,
    Interact,
    Follow,
}
