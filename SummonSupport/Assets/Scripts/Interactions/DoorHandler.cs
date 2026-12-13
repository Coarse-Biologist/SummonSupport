using Quest;
using SummonSupportEvents;
using TMPro;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A door anyone can open or close. Online, the player's machine checks the lock (it has their real affinities),
/// then asks the host, which changes the shared state; every machine, including players who join later, follows it.
/// </summary>
public class DoorHandler : NetworkBehaviour, I_Interactable
{
    /// <summary>Whether the door is open on this machine.</summary>
    public bool Open { get; private set; } = false;
    // Online: whether the door is open for everyone. Only the host changes it.
    private readonly NetworkVariable<bool> sharedOpen = new();

    private int readyCooldownTime = 1;
    private float nextToggleTime; // this machine: stops a held Z from toggling (or asking the host) again straight away
    private float nextHostToggleTime; // host: the cooldown that counts online, so two players can't toggle at once
    private bool localPlayerInRange; // whether the local player is being shown this door's prompt

    [SerializeField] public bool Locked = false;

    [field: SerializeField] public Quest_SO QuestToUnlock { private set; get; } = null;

    [SerializeField] public Element elementalRequisite;
    [SerializeField] public int difficulty = 1;
    private Collider doorCollider;
    [field: SerializeField] public Transform DestinationDoor { get; protected set; }
    [field: SerializeField] public Transform canvasSpawnLoc { get; private set; }
    private Quaternion startRotation;
    private TextMeshProUGUI infoCanvasText;


    public void Awake()
    {
        startRotation = transform.rotation;
        doorCollider = GetComponent<Collider>();
        if (canvasSpawnLoc == null) canvasSpawnLoc = transform;
    }

    public override void OnNetworkSpawn()
    {
        sharedOpen.OnValueChanged += OnSharedOpenChanged;
        ApplyOpen(sharedOpen.Value, false); // a player who joins sees the doors as they are
    }

    public override void OnNetworkDespawn()
    {
        sharedOpen.OnValueChanged -= OnSharedOpenChanged;
    }

    private void OnSharedOpenChanged(bool previous, bool next) => ApplyOpen(next, false);

    void OnEnable()
    {
        EventDeclarer.QuestCompleted?.AddListener(CheckQuestRelatedDoor);
        // The quest may have been done before this door loaded (a loaded save, or a game joined part way).
        if (QuestToUnlock != null && QuestHandler.HasCompletedQuest(QuestToUnlock)) SetLocked(false);
    }

    void OnDisable()
    {
        EventDeclarer.QuestCompleted?.RemoveListener(CheckQuestRelatedDoor);

    }

    public void Interact(GameObject interactor)
    {
        if (Time.time < nextToggleTime || !interactor.TryGetComponent(out LivingBeing livingBeing)) return;
        if (Locked && !HasElementalRequisite(livingBeing)) return;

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

        if (!Open) infoCanvasText = FloatingInfoHandler.Instance.ShowInteractionOption(canvasSpawnLoc.position, "Z to Open");
        else infoCanvasText = FloatingInfoHandler.Instance.ShowInteractionOption(canvasSpawnLoc.position, "Z to Close");
    }

    public void HideInteractionOption()
    {
        localPlayerInRange = false;
        FloatingInfoHandler.Instance.HideInteractionOption();

    }
    private void SetLocked(bool isLocked)
    {
        Locked = isLocked;
    }
    private void CheckQuestRelatedDoor(Quest_SO quest)
    {
        if (quest == QuestToUnlock)
        {
            SetLocked(false);
        }
    }

    private bool HasElementalRequisite(LivingBeing livingBeing)
    {
        if (elementalRequisite == Element.None) return true;
        if (livingBeing.GetAffinityValue(elementalRequisite) > difficulty * 10) return true;
        else
        {
            //Logging.Info($"{livingBeing.name} did not have the required elemental affinity to open the door");
            FloatingInfoHandler.Instance.ShowInteractionOption(transform.position, "Failed to open");
            return false;
        }
    }
    void HandleOpen(bool teleportLocalPlayer)
    {
        SetPromptText("Z to Close");
        if (teleportLocalPlayer && DestinationDoor != null && PlayerStats.Instance != null)
            PlayerStats.Instance.gameObject.transform.position = DestinationDoor.position;

        transform.rotation = new Quaternion(0, 90, 0, 0);
        Open = true;
    }

    void HandleClose()
    {
        SetPromptText("Z to Open");

        //if (doorCollider != null)
        //    doorCollider.enabled = true;
        transform.rotation = startRotation;
        Open = false;
    }

    // Another player can move the door while the local player isn't near it, when there's no prompt of ours to update.
    private void SetPromptText(string text)
    {
        if (localPlayerInRange && infoCanvasText != null) infoCanvasText.text = text;
    }

}
