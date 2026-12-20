using System.Collections.Generic;
using SummonSupportEvents;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Host side: spawns each player's object once a gameplay scene has loaded for the session, and for players who join
/// later. Every scene the session loads through Netcode is a gameplay scene (the menu is returned to after the session
/// ends), so this works for any level the host starts. In a generated world, players who join after the party has
/// left the first village appear where the party is.
/// </summary>
public class NetworkPlayerSpawner : MonoBehaviour
{
    [SerializeField] private NetworkObject playerPrefab;

    private readonly Dictionary<ulong, NetworkObject> players = new();
    private NetworkManager networkManager;
    private bool gameplayLoaded;
    private NetworkSceneManager sceneManager;

    private void Start()
    {
        networkManager = GetComponent<NetworkManager>();
        networkManager.OnServerStarted += OnServerStarted;
        networkManager.OnServerStopped += OnServerStopped;
        EventDeclarer.EnemyDefeated?.AddListener(OnEnemyDefeated);
    }

    private void OnDestroy()
    {
        EventDeclarer.EnemyDefeated?.RemoveListener(OnEnemyDefeated);
        if (networkManager == null) return;
        networkManager.OnServerStarted -= OnServerStarted;
        networkManager.OnServerStopped -= OnServerStopped;
        Unsubscribe();
    }

    // This lives on the NetworkManager, which outlasts each session, and Netcode makes a new SceneManager for
    // every session: so subscribe again, and forget the last session's players, each time a session starts.
    private void OnServerStarted()
    {
        Unsubscribe();
        players.Clear();
        gameplayLoaded = false;
        networkManager.OnClientConnectedCallback += OnClientConnected;
        networkManager.OnClientDisconnectCallback += OnClientDisconnected;
        sceneManager = networkManager.SceneManager;
        sceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
    }

    private void OnServerStopped(bool wasHost)
    {
        Unsubscribe();
        players.Clear();
        gameplayLoaded = false;
    }

    private void Unsubscribe()
    {
        networkManager.OnClientConnectedCallback -= OnClientConnected;
        networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        if (sceneManager != null) sceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
        sceneManager = null;
    }

    private void OnEnemyDefeated(EnemyStats enemy)
    {
        if (networkManager == null || !networkManager.IsListening || !networkManager.IsServer) return;

        ulong killer = enemy.GetComponent<NetworkCreature>() is NetworkCreature networkCreature ? networkCreature.LastAttackerClientId : NetworkManager.ServerClientId;
        float baseXp = enemy.XP_OnDeath;

        foreach (ulong clientId in networkManager.ConnectedClientsIds)
        {
            int amount = Mathf.RoundToInt(clientId == killer ? baseXp * 1.5f : baseXp);
            NetworkObject playerObject = networkManager.SpawnManager.GetPlayerNetworkObject(clientId);
            if (playerObject == null) continue;

            playerObject.GetComponent<NetworkPlayer>().GrantXpRpc(amount);
        }
    }

    private void OnLoadEventCompleted(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
    {
        gameplayLoaded = loadSceneMode == LoadSceneMode.Single;
        if (!gameplayLoaded) return;

        foreach (ulong clientId in networkManager.ConnectedClientsIds)
            SpawnPlayer(clientId);
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!networkManager.IsServer || !gameplayLoaded) return;
        SpawnPlayer(clientId);
    }

    private void OnClientDisconnected(ulong clientId)
    {
        players.Remove(clientId);
        // If the one player still standing leaves, everyone left is down.
        if (networkManager.IsServer && clientId != NetworkManager.ServerClientId) NetworkPlayer.CheckAllPlayersDown(clientId);
    }

    /// <summary>
    /// Host side: restarts the level for the whole session. Every player is removed and the level reloaded, so each
    /// player is made again by the same path as joining (<see cref="SpawnPlayer"/>, then NetworkPlayer loads or creates
    /// their character from <see cref="GameSession"/>). Call GameSession.ReloadFromSlot first.
    /// </summary>
    public void RestartGameplay()
    {
        if (!networkManager.IsServer) return;

        gameplayLoaded = false; // nobody spawns into the level being unloaded
        foreach (NetworkClient client in networkManager.ConnectedClientsList)
            if (client.PlayerObject != null && client.PlayerObject.IsSpawned) client.PlayerObject.Despawn(true);
        players.Clear();

        string level = SceneManager.GetActiveScene().name;
        SceneEventProgressStatus status = networkManager.SceneManager.LoadScene(level, LoadSceneMode.Single);
        if (status != SceneEventProgressStatus.Started) Debug.LogError($"[Spawner] could not restart {level}: {status}");
    }

    private void SpawnPlayer(ulong clientId)
    {
        if (players.ContainsKey(clientId) || networkManager.SpawnManager.GetPlayerNetworkObject(clientId) != null)
        {
            Debug.Log($"[Spawner] client {clientId} already has a player; skipping.");
            return;
        }
        Debug.Log($"[Spawner] spawning player for client {clientId}.");

        PlayerSpawnPoint[] spawnPoints = FindObjectsByType<PlayerSpawnPoint>(FindObjectsSortMode.None);
        NetworkObject player = Instantiate(playerPrefab);
        // In a generated level the world says where: in the first village by its spawn point, past it where the party is.
        WorldGenerator world = WorldGenerator.Instance;
        if (world != null && world.TryGetStartPose(players.Count, out Pose startPose))
            player.transform.SetPositionAndRotation(startPose.position, startPose.rotation);
        else if (spawnPoints.Length > 0)
        {
            Transform point = spawnPoints[players.Count % spawnPoints.Length].transform;
            player.transform.SetPositionAndRotation(point.position, point.rotation);
        }
        else Debug.LogWarning("No PlayerSpawnPoint in the gameplay scene; spawning player at the prefab origin.");

        player.SpawnAsPlayerObject(clientId);
        players[clientId] = player;
    }
}
