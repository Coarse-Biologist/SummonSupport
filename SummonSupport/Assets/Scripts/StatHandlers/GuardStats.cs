using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A village guard: a being on the players' side that defends its <see cref="Village"/>.
/// - Keeping watch, it stands at its post, wanders around it while the village is safe, and fights the hostiles that
///   come into the village (its edge plus GuardDefenceMargin). It never chases them down the paths.
/// - A player can ask it to come along (interact). It then follows that player, helps them, and takes their commands
///   like a minion, but only while its village is safe. When the village comes under attack it drops its orders and
///   runs back to defend it; once the village is safe again, it goes back to the player who asked.
/// - Asking again sends it back to its post. It stays in its village: when the party travels on, it goes home.
/// - Downed, it can be resurrected like a minion, and it gets back up on its own once its village has been safe for
///   GuardRecoverySeconds.
/// Its stats come from the balance settings (Village: guards) when its village posts it; its abilities are its prefab's.
///
/// Its AI is the creature AI (AIStateHandler and its states), run by the host (or single player). Clients learn who a
/// guard goes with and whether it is on duty through NetworkCreature, for the interaction prompt and the commands.
/// </summary>
[RequireComponent(typeof(AIStateHandler))]
public class GuardStats : LivingBeing, I_Downable, I_Interactable
{
    private const float AnswerCooldown = 0.75f; // holding the interact key asks once

    private static readonly List<GuardStats> all = new();
    /// <summary>Every guard on this machine.</summary>
    public static IReadOnlyList<GuardStats> All => all;

    /// <summary>Host or offline: the village it guards. Null for a guard placed by hand, which guards nothing in particular.</summary>
    public Village Home { get; private set; }
    /// <summary>Host or offline: where it keeps watch (for a guard placed by hand, where it was placed).</summary>
    public Vector3 Post { get; private set; }
    /// <summary>
    /// Host or offline: the player who asked it to come along, or null. Kept while the village is under attack, so the
    /// guard goes back to them afterwards (see <see cref="FollowedPlayer"/>).
    /// </summary>
    public PlayerStats Leader { get; private set; }

    private AIStateHandler stateHandler;
    private NetworkCreature networkCreature;
    private float nextAnswerTime;
    private bool promptShown; // the local player is in reach, so its prompt follows what it would answer
    private float recoverAt = -1f;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;
    private bool Shared => networkCreature != null && networkCreature.IsSpawned;

    /// <summary>Whether its village is under attack, so it defends the village and ignores the player it goes with.</summary>
    public bool OnDuty => NetworkSession.IsAuthority ? Home != null && Home.UnderAttack : Shared && networkCreature.GuardOnDuty;

    /// <summary>Host or offline: the player it follows right now: its leader, unless the village is under attack.</summary>
    public PlayerStats FollowedPlayer => Leader != null && !OnDuty ? Leader : null;

    /// <summary>Host or offline: whether it carries out commands. Only a guard following a player does.</summary>
    public bool TakesOrders => FollowedPlayer != null;

    /// <summary>Whether the local player asked it to come along (it may be on duty meanwhile).</summary>
    public bool AskedByLocalPlayer => NetworkSession.IsAuthority
        ? Leader != null && Leader == PlayerStats.Instance
        : Shared && networkCreature.GuardLeaderClientId == NetworkManager.Singleton.LocalClientId;

    /// <summary>Whether it follows the local player right now, and so takes the local player's commands.</summary>
    public bool FollowsLocalPlayer => AskedByLocalPlayer && !OnDuty && !Dead;

    protected override void Awake()
    {
        base.Awake();
        stateHandler = GetComponent<AIStateHandler>();
        networkCreature = GetComponent<NetworkCreature>();
        Post = transform.position; // a guard placed by hand keeps watch where it stands
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        all.Add(this);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        all.Remove(this);
    }

    protected override void Update()
    {
        base.Update();
        if (!NetworkSession.IsAuthority) return;
        // A leader who left the game is forgotten.
        if (!ReferenceEquals(Leader, null) && Leader == null) SetLeader(null);
        if (Dead && recoverAt >= 0f && Time.time >= recoverAt) Resurrect();
    }

    #region Village duty (host or offline)
    /// <summary>
    /// Before it is spawned: posts the guard in its village and gives it the balance settings' stats at the level of
    /// its village's guards.
    /// </summary>
    public void Configure(Village home, Vector3 post)
    {
        Home = home;
        Post = post;
        SetName("Guard");

        int level = Balance.GuardLevel(home.Index);
        SetAttribute(AttributeType.MaxHitpoints, EnemySpawnHandler.ScaledMaxHitpoints(Balance.GuardHitpoints, level));
        SetAttribute(AttributeType.MaxPower, EnemySpawnHandler.ScaledMaxPower(Balance.GuardPower, level));
        RestoreResources();
        float regenerationScale = 1f + Balance.RegenerationScalePerLevel * level;
        SetBaseRegeneration(AttributeType.CurrentHitpoints, Balance.GuardHealthRegeneration * regenerationScale);
        SetBaseRegeneration(AttributeType.CurrentPower, Balance.GuardPowerRegeneration * regenerationScale);
        foreach (PhysicalType physical in System.Enum.GetValues(typeof(PhysicalType)))
            SetPhysicalResist(physical, Balance.GuardPhysicalResistance);

        movementScript.SetMovementAttribute(MovementAttributes.MovementSpeed, Balance.GuardMoveSpeed);
        stateHandler.DetectionRadius = Balance.GuardDetectionRadius;
        stateHandler.InterestRadius = Balance.GuardDetectionRadius * 2;
    }

    /// <summary>
    /// Whether it may fight a hostile: a guard keeping watch only fights in and close around its village; a guard
    /// following a player fights anything, as minions do.
    /// </summary>
    public bool MayFight(LivingBeing hostile)
    {
        return FollowedPlayer != null || Home == null || Home.Contains(hostile.transform.position, Balance.GuardDefenceMargin);
    }

    /// <summary>
    /// A player asks the guard to come along, or, if it already goes with them, to go back to its post. Returns what
    /// the guard answers.
    /// </summary>
    public string Answer(PlayerStats asker)
    {
        if (Dead || asker == null) return null;
        if (Leader == asker)
        {
            SetLeader(null);
            return "Back to my post, then.";
        }
        if (OnDuty) return "No time!"; // it can't be asked along while its village is under attack
        SetLeader(asker);
        return "Lead the way.";
    }

    /// <summary>
    /// Its village came under attack (true) or is safe again (false). Under attack it drops its orders and defends the
    /// village; once it is safe, it follows its leader again and, if down, gets back up after a while.
    /// </summary>
    public void OnVillageAlarm(bool underAttack)
    {
        if (underAttack)
        {
            stateHandler.ClearOrder();
            recoverAt = -1f;
        }
        else if (Dead) ScheduleRecovery();
        ShareState();
        RefreshPrompt();
    }

    /// <summary>The party left its village: it stops going with anyone and is back at its post at once.</summary>
    public void ReturnToPost()
    {
        SetLeader(null);
        stateHandler.Teleport(Post);
    }

    private void SetLeader(PlayerStats leader)
    {
        Leader = leader;
        stateHandler.ClearOrder(); // the old leader's orders end
        ShareState();
        RefreshPrompt();
    }

    private void ScheduleRecovery()
    {
        if (Balance.GuardRecoverySeconds > 0f && (Home == null || !Home.UnderAttack)) recoverAt = Time.time + Balance.GuardRecoverySeconds;
    }

    // Online, clients see who it goes with and whether it is on duty.
    private void ShareState()
    {
        if (!Shared) return;
        ulong leaderClientId = Leader != null && Leader.TryGetComponent(out NetworkPlayer networkPlayer) && networkPlayer.IsSpawned
            ? networkPlayer.OwnerClientId
            : NetworkCreature.NoLeader;
        networkCreature.ShareGuardState(leaderClientId, OnDuty);
    }
    #endregion

    #region Going down and getting back up
    public override void Die()
    {
        if (Dead) return;
        Dead = true;
        abilityHandler.StopAllToggledAbilities();
        if (HasRagdoll) ragdollScript.CauseDestruction(true);
        else stateHandler.anim.ChangeAnimation("Death");
        Revivable.SetDown(this, true);
        if (NetworkSession.IsAuthority) ScheduleRecovery();
    }

    public void Resurrect()
    {
        if (!Dead) return;
        // Online, the host resurrects the guard and every machine sees it get up (see NetworkCreature).
        if (!NetworkSession.IsAuthority)
        {
            if (Shared) networkCreature.RequestResurrect();
            return;
        }
        recoverAt = -1f;
        ApplyReplicatedResurrection();
        SetAttribute(AttributeType.CurrentHitpoints, Mathf.Max(1f, GetAttribute(AttributeType.MaxHitpoints) * Balance.GuardRecoveryHitpoints));
    }

    public void ApplyReplicatedResurrection()
    {
        Revivable.SetDown(this, false);
        SetDead(false);
        if (HasRagdoll) ragdollScript.ReverseDestruction();
        else stateHandler.anim.ChangeAnimation("Idle");
    }
    #endregion

    #region Interaction (the local player's machine)
    // While its village is under attack it can't be asked along: it has no time.
    public void ShowInteractionOption()
    {
        promptShown = true;
        if (Dead) return;
        CreatureBarOverlay.ShowPrompt(transform, Vector3.zero, OnDuty && !AskedByLocalPlayer ? "No time!" : AskedByLocalPlayer ? "{Interact}: withdraw" : "{Interact}: summon");
    }

    public void HideInteractionOption()
    {
        promptShown = false;
        CreatureBarOverlay.HidePrompt(transform);
    }

    /// <summary>Every machine: who it goes with or whether it is on duty changed, so its prompt (if shown) may say otherwise.</summary>
    public void RefreshPrompt()
    {
        if (promptShown) ShowInteractionOption();
    }

    public void Interact(GameObject interactor)
    {
        if (Dead || Time.time < nextAnswerTime) return;
        if (interactor == null || !interactor.TryGetComponent(out PlayerStats asker) || asker != PlayerStats.Instance) return;
        nextAnswerTime = Time.time + AnswerCooldown;

        // Online, the host runs guards: the question goes there, and the answer comes back (Say).
        if (NetworkSession.IsClientOnly)
        {
            if (Shared) networkCreature.AskGuard();
            return;
        }
        Say(Answer(asker));
    }

    /// <summary>Shows the guard's answer in the dialogue box to the player who asked, and its prompt as it is now.</summary>
    public void Say(string words)
    {
        DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        if (string.IsNullOrEmpty(words) || box == null) return;
        box.Say(this, Name, words);
        ShowInteractionOption();
    }
    #endregion
}
