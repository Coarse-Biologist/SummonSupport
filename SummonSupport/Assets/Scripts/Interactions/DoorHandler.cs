using Quest;
using SummonSupportEvents;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A door anyone can open or close. Online, the player's machine checks the lock (it has their real affinities),
/// then asks the host, which changes the shared state; every machine, including players who join later, follows it.
///
/// A locked door opens for a player with enough affinity in its element (BalanceSettings_SO.ElementalDoorAffinity).
/// A locked door without an element stays shut until it is unlocked: by its quest, or by the host (a village's gate
/// once its storms are cleared). Online, whether it is locked and its element are shared from the host.
/// </summary>
public class DoorHandler : NetworkBehaviour, I_Interactable
{
    /// <summary>Whether the door is open on this machine.</summary>
    public bool Open { get; private set; } = false;
    // Online: whether the door is open for everyone. Only the host changes it.
    private readonly NetworkVariable<bool> sharedOpen = new();
    // Online: the lock as the host has it, so doors set up at runtime are locked alike on every machine.
    private readonly NetworkVariable<bool> sharedLocked = new();
    private readonly NetworkVariable<Element> sharedRequisite = new();

    private int readyCooldownTime = 1;
    private float nextToggleTime; // this machine: stops a held Interact from toggling (or asking the host) again straight away
    private float nextHostToggleTime; // host: the cooldown that counts online, so two players can't toggle at once
    private bool localPlayerInRange; // whether the local player is being shown this door's prompt

    [SerializeField] public bool Locked = false;

    [field: SerializeField] public Quest_SO QuestToUnlock { private set; get; } = null;

    [SerializeField] public Element elementalRequisite;
    [field: SerializeField] public Transform DestinationDoor { get; protected set; }
    [field: SerializeField] public Transform canvasSpawnLoc { get; private set; }
    private Quaternion startRotation;

    private static int AffinityToOpen => BalanceSettings_SO.Current.ElementalDoorAffinity;

    public void Awake()
    {
        startRotation = transform.localRotation;
        if (canvasSpawnLoc == null) canvasSpawnLoc = transform;
    }

    /// <summary>Sets the lock of a door made at runtime. The host calls it before spawning the door.</summary>
    public void Configure(bool locked, Element requisite)
    {
        Locked = locked;
        elementalRequisite = requisite;
    }

    public override void OnNetworkSpawn()
    {
        sharedOpen.OnValueChanged += OnSharedOpenChanged;
        sharedLocked.OnValueChanged += OnSharedLockedChanged;
        if (IsServer)
        {
            sharedLocked.Value = Locked;
            sharedRequisite.Value = elementalRequisite;
        }
        else
        {
            Locked = sharedLocked.Value;
            elementalRequisite = sharedRequisite.Value;
        }
        ApplyOpen(sharedOpen.Value, false); // a player who joins sees the doors as they are
    }

    public override void OnNetworkDespawn()
    {
        sharedOpen.OnValueChanged -= OnSharedOpenChanged;
        sharedLocked.OnValueChanged -= OnSharedLockedChanged;
    }

    private void OnSharedOpenChanged(bool previous, bool next) => ApplyOpen(next, false);
    private void OnSharedLockedChanged(bool previous, bool next) => Locked = next;

    void OnEnable()
    {
        EventDeclarer.QuestCompleted?.AddListener(CheckQuestRelatedDoor);
        // The quest may have been done before this door loaded (a loaded save, or a game joined part way).
        if (QuestToUnlock != null && QuestHandler.HasCompletedQuest(QuestToUnlock)) SetLocked(false);
    }

    void OnDisable()
    {
        EventDeclarer.QuestCompleted?.RemoveListener(CheckQuestRelatedDoor);
        CreatureBarOverlay.HidePrompt(canvasSpawnLoc);
    }

    public void Interact(GameObject interactor)
    {
        if (Time.time < nextToggleTime || !interactor.TryGetComponent(out LivingBeing livingBeing)) return;
        if (Locked && !CanUnlock(livingBeing))
        {
            nextToggleTime = Time.time + readyCooldownTime;
            SetPromptText(elementalRequisite != Element.None ? $"Needs {AffinityToOpen} {elementalRequisite}" : "Locked");
            return;
        }

        if (IsSpawned)
        {
            nextToggleTime = Time.time + readyCooldownTime;
            ToggleRpc();
        }
        else ApplyOpen(!Open, true);
    }

    [Rpc(SendTo.Server)]
    private void ToggleRpc(RpcParams rpcParams = default)
    {
        // The host's cooldown, so two players can't toggle it at once.
        if (Time.time < nextHostToggleTime) return;
        nextHostToggleTime = Time.time + readyCooldownTime;
        sharedOpen.Value = !sharedOpen.Value;
        if (sharedOpen.Value && DestinationDoor != null) GoThroughRpc(RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    // Only the player who opened the door goes through to DestinationDoor.
    [Rpc(SendTo.SpecifiedInParams)]
    private void GoThroughRpc(RpcParams rpcParams)
    {
        if (PlayerStats.Instance != null) PlayerStats.Instance.transform.position = DestinationDoor.position;
    }

    /// <summary>Opens or closes the door on this machine. Offline, the player who opened it goes through to DestinationDoor.</summary>
    private void ApplyOpen(bool open, bool teleportLocalPlayer)
    {
        nextToggleTime = Time.time + readyCooldownTime;
        if (open == Open) return;
        if (open) HandleOpen(teleportLocalPlayer);
        else HandleClose();
    }

    public void ShowInteractionOption()
    {
        localPlayerInRange = true;
        SetPromptText(PromptText());
    }

    public void HideInteractionOption()
    {
        localPlayerInRange = false;
        CreatureBarOverlay.HidePrompt(canvasSpawnLoc);
    }

    /// <summary>Locks or unlocks the door. Online, only the host's call counts; it reaches every machine.</summary>
    public void SetLocked(bool isLocked)
    {
        Locked = isLocked;
        if (IsSpawned && IsServer) sharedLocked.Value = isLocked;
    }

    private void CheckQuestRelatedDoor(Quest_SO quest)
    {
        if (quest == QuestToUnlock)
        {
            SetLocked(false);
        }
    }

    private bool CanUnlock(LivingBeing livingBeing) =>
        elementalRequisite != Element.None && livingBeing.GetAffinityValue(elementalRequisite) >= AffinityToOpen;

    private string PromptText()
    {
        if (Open) return "{Interact}: Close";
        if (!Locked) return "{Interact}: Open";
        return elementalRequisite != Element.None ? $"{{Interact}}: Open ({AffinityToOpen} {elementalRequisite})" : "Locked";
    }

    void HandleOpen(bool teleportLocalPlayer)
    {
        if (teleportLocalPlayer && DestinationDoor != null && PlayerStats.Instance != null)
            PlayerStats.Instance.gameObject.transform.position = DestinationDoor.position;

        // Swings a quarter turn on its hinge, however the door was placed and wherever what it is in was moved since.
        transform.localRotation = startRotation * Quaternion.Euler(0f, 90f, 0f);
        Open = true;
        SetPromptText(PromptText());
    }

    void HandleClose()
    {
        transform.localRotation = startRotation;
        Open = false;
        SetPromptText(PromptText());
    }

    // Another player can move the door while the local player isn't near it, when there's no prompt of ours to update.
    private void SetPromptText(string text)
    {
        if (localPlayerInRange) CreatureBarOverlay.ShowPrompt(canvasSpawnLoc, Vector3.zero, text);
    }

}
