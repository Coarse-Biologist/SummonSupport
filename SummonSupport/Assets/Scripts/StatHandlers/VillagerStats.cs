using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>What a villager is doing about the village's enemies.</summary>
public enum VillagerMood
{
    /// <summary>Going about its day around its cottage.</summary>
    Calm,
    /// <summary>Running for shelter, or away from enemies when no cottage shelters it.</summary>
    Fleeing,
    /// <summary>Hiding in a cottage: unseen, and out of every enemy's reach until the cottage's door breaks.</summary>
    Hiding,
}

/// <summary>
/// A villager: an inhabitant of a <see cref="Village"/>, living in one of its cottages (<see cref="HouseStats"/>).
/// - Calm, it goes about its day around its cottage, and players can talk to it (interact): it tells its lore, the
///   conversation of its character (an NPC_SO from its village's biomes, see Biome_SO.Villagers).
/// - It never fights. When the village comes under attack, or a hostile comes close, it runs for its cottage (or the
///   nearest one still standing) and hides inside, out of reach. Enemies can break the door down and wreck the
///   cottage; the villagers inside then run out, to another cottage or just away. Once the village is safe and no
///   hostile is in sight, they come out again (AIFleeState).
/// - It dies for good: it lies where it fell for VillagerCorpseSeconds and is then gone. Only a player with the skill
///   for it could resurrect it meanwhile, a skill still to come: see <see cref="CanBeResurrectedBy"/>.
/// - It stays in its village: when the party travels on, it goes home and the village sleeps.
/// Its stats come from the balance settings (Village: villagers) when its village houses it.
///
/// Its AI is the creature AI (AIStateHandler, AIPeacefulState, AIFleeState), run by the host (or single player).
/// Clients learn its mood (hiding hides it) and its character through NetworkCreature; conversations are local to the
/// player who talks.
/// </summary>
[RequireComponent(typeof(AIStateHandler))]
public class VillagerStats : LivingBeing, I_Downable, I_Interactable
{
    private const float TalkCooldown = 0.75f; // holding the interact key starts one conversation

    private static readonly List<VillagerStats> all = new();
    /// <summary>Every villager on this machine.</summary>
    public static IReadOnlyList<VillagerStats> All => all;

    /// <summary>Host or offline: the village it lives in.</summary>
    public Village Home { get; private set; }
    /// <summary>Host or offline: its own cottage.</summary>
    public HouseStats House { get; private set; }
    /// <summary>Host or offline: the cottage it hides in, or null.</summary>
    public HouseStats Shelter { get; private set; }
    /// <summary>What it is doing about the village's enemies (every machine).</summary>
    public VillagerMood Mood { get; private set; }
    /// <summary>The biome whose villagers its character is one of, and which one (Biome_SO.Villagers): shared with clients.</summary>
    public Element LoreElement { get; private set; }
    public int LoreIndex { get; private set; } = -1;
    /// <summary>The seed of its looks (VillagerAppearance): shared with clients.</summary>
    public int LookSeed { get; private set; }

    private AIStateHandler stateHandler;
    private NetworkCreature networkCreature;
    private NPC_Handler npcHandler;
    private NPC_UI_Handler conversation;
    private VillagerAppearance appearance;
    private CreatureHealthBar healthBar;
    private Renderer[] renderers;
    private Collider[] colliders;
    private bool[] shownRenderers, shownColliders;
    private Vector3 homeSpot;
    private float alarmedAt = float.MaxValue; // host: when it hears the village's alarm, each villager at its own moment
    private float comeOutAt;
    private float removeAt = -1f;
    private float nextTalkTime;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;
    private bool Shared => networkCreature != null && networkCreature.IsSpawned;

    /// <summary>Host or offline: where it goes about its day, in front of its cottage's door.</summary>
    public Vector3 HomeSpot => House != null ? House.Entrance : homeSpot;

    /// <summary>Host or offline: whether its village is under attack and the alarm has reached it.</summary>
    public bool Alarmed => Home != null && Home.UnderAttack && Time.time >= alarmedAt;

    /// <summary>Host or offline: whether a hiding villager may come out: the village is safe, and has been for a while.</summary>
    public bool MayComeOut => !Alarmed && Time.time >= comeOutAt;

    protected override bool UsesAbilities => false;

    protected override void Awake()
    {
        base.Awake();
        stateHandler = GetComponent<AIStateHandler>();
        networkCreature = GetComponent<NetworkCreature>();
        npcHandler = GetComponent<NPC_Handler>();
        conversation = GetComponent<NPC_UI_Handler>();
        appearance = GetComponent<VillagerAppearance>();
        healthBar = GetComponent<CreatureHealthBar>();
        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);
        shownRenderers = new bool[renderers.Length];
        shownColliders = new bool[colliders.Length];
        homeSpot = transform.position;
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
        if (NetworkSession.IsAuthority && Dead && removeAt >= 0f && Time.time >= removeAt) Remove();
    }

    #region Village life (host or offline)
    /// <summary>
    /// Before it is spawned: houses the villager in its village and cottage, as one of the characters of a biome
    /// (Biome_SO.Villagers[loreIndex]), with the balance settings' stats at the level of its village's villagers, and
    /// looks of its own.
    /// </summary>
    public void Configure(Village home, HouseStats house, Element loreElement, int loreIndex)
    {
        Home = home;
        House = house;
        SetCharacter(loreElement, loreIndex);
        SetLook(Random.Range(int.MinValue, int.MaxValue));

        int level = Balance.VillagerLevel(home.Index);
        SetAttribute(AttributeType.MaxHitpoints, EnemySpawnHandler.ScaledMaxHitpoints(Balance.VillagerHitpoints, level));
        RestoreResources();
        SetBaseRegeneration(AttributeType.CurrentHitpoints, Balance.VillagerHealthRegeneration * (1f + Balance.RegenerationScalePerLevel * level));
        SetBaseRegeneration(AttributeType.CurrentPower, 0f);

        movementScript.SetMovementAttribute(MovementAttributes.MovementSpeed, Balance.VillagerWalkSpeed);
        stateHandler.DetectionRadius = Balance.VillagerFearRadius;
        stateHandler.InterestRadius = Balance.VillagerFearRadius * 2;
    }

    /// <summary>
    /// Every machine: who the villager is, one of the characters of a biome (online the host shares it, see
    /// NetworkCreature). Its name and its conversation are that character's.
    /// </summary>
    public void SetCharacter(Element loreElement, int loreIndex)
    {
        LoreElement = loreElement;
        LoreIndex = loreIndex;
        Quest.NPC_SO character = WorldGenerator.Instance != null ? WorldGenerator.Instance.VillagerCharacter(loreElement, loreIndex) : null;
        if (npcHandler != null) npcHandler.SetCharacter(character);
        SetName(character != null && !string.IsNullOrEmpty(character.Name) ? character.Name : "Villager");
    }

    /// <summary>Every machine: how the villager looks, from a seed (online the host shares it, see NetworkCreature).</summary>
    public void SetLook(int seed)
    {
        LookSeed = seed;
        if (appearance != null) appearance.Apply(seed);
    }

    /// <summary>Its village came under attack (true) or is safe again (false). Each villager hears it at its own moment.</summary>
    public void OnVillageAlarm(bool underAttack)
    {
        if (underAttack) alarmedAt = Time.time + Random.Range(0f, Balance.VillagerHideDelay);
        else
        {
            alarmedAt = float.MaxValue;
            comeOutAt = Time.time + Balance.VillagerComeOutDelay();
        }
    }

    /// <summary>A hostile is in sight: it waits a while after it is gone before coming out.</summary>
    public void PutOffComingOut()
    {
        comeOutAt = Mathf.Max(comeOutAt, Time.time + Balance.VillagerComeOutDelay());
    }

    /// <summary>Goes about its day (calm) or runs (fleeing), at the walking or running speed.</summary>
    public void SetMood(VillagerMood mood)
    {
        if (mood == Mood) return;
        if (Mood == VillagerMood.Hiding) LeaveShelter();
        movementScript.SetMovementAttribute(MovementAttributes.MovementSpeed, mood == VillagerMood.Calm ? Balance.VillagerWalkSpeed : Balance.VillagerFleeSpeed);
        ApplyMood(mood);
        if (Shared) networkCreature.ShareVillagerMood(mood);
    }

    /// <summary>Goes into a cottage to hide: out of sight and out of every enemy's reach.</summary>
    public void Hide(HouseStats shelter)
    {
        if (Dead || shelter == null || !shelter.Shelters) return;
        Shelter = shelter;
        shelter.TakeIn(this);
        stateHandler.navAgent.enabled = false; // nobody bumps into a villager who is not there
        SetMood(VillagerMood.Hiding);
    }

    /// <summary>
    /// Comes out of the cottage it hides in, at its door: the village is safe, or the door gave way (it is still
    /// afraid then, and runs on).
    /// </summary>
    public void ComeOut()
    {
        if (Mood == VillagerMood.Hiding) SetMood(VillagerMood.Fleeing);
    }

    private void LeaveShelter()
    {
        HouseStats shelter = Shelter;
        Shelter = null;
        if (shelter == null) return;
        shelter.Release(this);
        stateHandler.navAgent.enabled = stateHandler.enabled; // asleep, it stays off (see AIStateHandler.SetAsleep)
        stateHandler.Teleport(shelter.Entrance);
    }

    /// <summary>The party left its village: it stops hiding or running and is back home at once.</summary>
    public void ReturnHome()
    {
        if (Dead) return;
        SetMood(VillagerMood.Calm);
        stateHandler.Teleport(HomeSpot);
    }
    #endregion

    #region Mood on every machine
    /// <summary>Shows the mood on this machine: a hiding villager is not seen, cannot be touched, and does not talk.</summary>
    public void ApplyMood(VillagerMood mood)
    {
        bool wasHiding = Mood == VillagerMood.Hiding;
        Mood = mood;
        bool hiding = mood == VillagerMood.Hiding;
        if (hiding != wasHiding) SetShown(!hiding);
        if (mood != VillagerMood.Calm && conversation != null && conversation.IsTalking) conversation.EndConversation(BusyLine);
    }

    // Hiding switches off what shows and what can be touched, and showing again brings back what was on.
    private void SetShown(bool shown)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            if (!shown) shownRenderers[i] = renderers[i].enabled;
            renderers[i].enabled = shown && shownRenderers[i];
        }
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] == null) continue;
            if (!shown) shownColliders[i] = colliders[i].enabled;
            colliders[i].enabled = shown && shownColliders[i];
        }
        if (healthBar != null) healthBar.enabled = shown;
        if (!shown && FloatingInfoHandler.Instance != null) HideInteractionOption();
    }
    #endregion

    #region Death, and the resurrection to come
    /// <summary>Dies for good: it lies where it fell for a while, then it is gone.</summary>
    public override void Die()
    {
        if (Dead) return;
        Dead = true;
        // Damage over time can kill a hiding villager: it is seen lying at its cottage's door.
        if (Mood == VillagerMood.Hiding)
        {
            if (NetworkSession.IsAuthority) SetMood(VillagerMood.Fleeing);
            else ApplyMood(VillagerMood.Fleeing);
        }
        if (conversation != null && conversation.IsTalking) conversation.EndConversation(null);
        if (HasRagdoll) ragdollScript.CauseDestruction(true);
        else stateHandler.anim.ChangeAnimation("Death");
        Revivable.SetDown(this, true);
        if (FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.DisplayGoldenLetters($"{Name} was killed.", 2f);

        if (NetworkSession.IsAuthority) removeAt = Time.time + Balance.VillagerCorpseSeconds;
    }

    /// <summary>
    /// The hook for the skill that will let players bring villagers back: until it exists, nobody can. When it does,
    /// return whether <paramref name="resurrector"/> (a player, or a minion of one) has learned it; the rest of
    /// resurrection (Revivable, I_Resurrector, the host's Resurrect below) already works for villagers.
    /// </summary>
    public bool CanBeResurrectedBy(LivingBeing resurrector) => false;

    public void Resurrect()
    {
        if (!Dead) return;
        // Online, the host resurrects the villager and every machine sees it get up (see NetworkCreature).
        if (!NetworkSession.IsAuthority)
        {
            if (Shared) networkCreature.RequestResurrect();
            return;
        }
        removeAt = -1f;
        ApplyReplicatedResurrection();
        SetAttribute(AttributeType.CurrentHitpoints, Mathf.Max(1f, GetAttribute(AttributeType.MaxHitpoints) * Balance.VillagerResurrectHitpoints));
    }

    public void ApplyReplicatedResurrection()
    {
        Revivable.SetDown(this, false);
        SetDead(false);
        if (HasRagdoll) ragdollScript.ReverseDestruction();
        else stateHandler.anim.ChangeAnimation("Idle");
    }

    // Host or offline: the body is gone; online, despawning it removes it on every machine.
    private void Remove()
    {
        removeAt = -1f;
        if (Home != null) Home.RemoveVillager(this);
        if (Shared) networkCreature.NetworkObject.Despawn(true);
        else Destroy(gameObject);
    }
    #endregion

    #region Talking (the local player's machine)
    private Quest.NPC_SO Character => npcHandler != null ? npcHandler.npcData : null;
    private string BusyLine => Character != null && !string.IsNullOrEmpty(Character.BusyLine) ? Character.BusyLine : "Not now! Run!";

    public void ShowInteractionOption()
    {
        if (Dead || Mood == VillagerMood.Hiding || FloatingInfoHandler.Instance == null) return;
        FloatingInfoHandler.Instance.ShowInteractionOption(transform.position, $"Z to talk to {Name}");
    }

    public void HideInteractionOption()
    {
        if (FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.HideInteractionOption();
    }

    /// <summary>
    /// The local player talks to the villager: a calm villager tells its lore (its character's conversation); a
    /// fleeing one has no time for it.
    /// </summary>
    public void Interact(GameObject interactor)
    {
        if (Dead || Mood == VillagerMood.Hiding || Time.time < nextTalkTime) return;
        if (interactor == null || !interactor.TryGetComponent(out PlayerStats talker) || talker != PlayerStats.Instance) return;
        if (conversation == null || conversation.IsTalking) return;
        nextTalkTime = Time.time + TalkCooldown;

        if (Mood == VillagerMood.Fleeing)
        {
            if (FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.ShowDialogue(transform, BusyLine);
            return;
        }
        HideInteractionOption();
        conversation.StartConversation();
    }
    #endregion
}
