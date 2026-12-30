using UnityEngine;

public class LootHandler : MonoBehaviour
{
    private NetworkPlayer networkPlayer;

    void Awake()
    {
        networkPlayer = GetComponent<NetworkPlayer>();
    }

    void OnTriggerEnter(Collider collision)
    {
        I_LootInterface lootInterfaceInstance = collision.gameObject.GetComponent<I_LootInterface>();
        if (lootInterfaceInstance == null) return;

        // Online, each machine only picks up loot for its own player; copies of other players walk through it.
        bool online = networkPlayer != null && networkPlayer.IsSpawned;
        if (online && !networkPlayer.IsOwner) return;

        // Dropped loot is taken off LootSpawnHandler's list. Online it is shared: ask the host, and it goes into everyone's inventory.
        LootSpawnHandler dropped = LootSpawnHandler.Instance;
        if (dropped == null || !dropped.TryGetLootId(collision.gameObject, out uint lootId)) lootInterfaceInstance.Loot();
        else if (online) networkPlayer.RequestLoot(lootId);
        else dropped.CollectLoot(lootId);
    }

}
