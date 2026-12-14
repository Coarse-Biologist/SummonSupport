using System.Collections;
using System.IO;
using System.Linq;
using SummonSupportEvents;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MultiplayerSmokeTest : MonoBehaviour
{
    private static string role;
    private static string logPath;
    private static float clientDelay = 8f;
    // How long the host stays up after spawning enemies: raise it to join the host and play-test by hand.
    private static float hostHold = 20f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        role = ArgValue(args, "-mpRole");
        if (string.IsNullOrEmpty(role)) return;

        logPath = ArgValue(args, "-mpLog") ?? "mp-smoke.log";
        string delay = ArgValue(args, "-mpDelay");
        if (!string.IsNullOrEmpty(delay)) float.TryParse(delay, out clientDelay);
        string hold = ArgValue(args, "-mpHold");
        if (!string.IsNullOrEmpty(hold)) float.TryParse(hold, out hostHold);

        DontDestroyOnLoad(new GameObject("MultiplayerSmokeTest").AddComponent<MultiplayerSmokeTest>().gameObject);
    }

    private IEnumerator Start()
    {
        float timeout = 10f;
        while (NetworkManager.Singleton == null && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        if (NetworkManager.Singleton == null)
        {
            Log("FAIL no NetworkManager");
            Application.Quit(1);
            yield break;
        }

        NetworkManager nm = NetworkManager.Singleton;
        nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7777);
        nm.LogLevel = Unity.Netcode.LogLevel.Developer;
        nm.OnClientConnectedCallback += id => Log($"connected client={id} local={nm.LocalClientId}");
        nm.OnClientDisconnectCallback += id => Log($"disconnect client={id} local={nm.LocalClientId} reason={nm.DisconnectReason}");
        StartCoroutine(StatusLoop(nm));

        if (role == "host")
        {
            nm.StartHost();
            Log("host started");
            yield return new WaitForSeconds(3f);
            nm.SceneManager.LoadScene("Map1", LoadSceneMode.Single);
            Log("host requested Map1");
            yield return new WaitForSeconds(8f);
            EventDeclarer.SpawnEnemies?.Invoke(null);
            Log("host triggered enemy spawn");
            // Realtime: the client pauses the game for everyone near the end.
            yield return new WaitForSecondsRealtime(hostHold);
            Report(nm);
        }
        else
        {
            yield return new WaitForSecondsRealtime(clientDelay);
            nm.StartClient();
            Log("client started");
            yield return new WaitForSecondsRealtime(10f);
            UseSharedSystems();
            yield return new WaitForSecondsRealtime(3f);
            PauseGameHandler.RequestPauseMenu(true);
            Log("client asked to pause");
            yield return new WaitForSecondsRealtime(3f);
            Report(nm);
        }

        Application.Quit(0);
    }

    // Client side: things whose result every machine must see (door, ability mod, crafted minion).
    private static void UseSharedSystems()
    {
        PlayerStats player = PlayerStats.Instance;
        DoorHandler door = FindFirstObjectByType<DoorHandler>();
        if (player != null && door != null)
        {
            door.Interact(player.gameObject);
            Log($"client toggled door {door.name}");
        }
        Ability ability = player != null && player.abilityHandler.Abilities.Count > 0 ? player.abilityHandler.Abilities[0] : null;
        if (ability != null && AbilityModHandler.Instance != null)
        {
            AbilityModHandler.Instance.RequestModAttribute(ability, AbilityModTypes.Damage, 10);
            Log($"client modded {ability.name}");
        }
        if (player != null && AlchemyHandler.Instance != null)
        {
            MinionProfileData profile = new() { maxHitpoints = 100, maxPower = 100, bodyScale = 1, name = "SmokeMinion" };
            AlchemyHandler.Instance.RestoreSavedMinion(new MinionData { profile = profile, location = player.transform.position + Vector3.forward * 2f, rotation = Quaternion.identity });
            Log("client asked for a minion");
        }
    }

    private IEnumerator StatusLoop(NetworkManager nm)
    {
        while (true)
        {
            yield return new WaitForSeconds(2f);
            Log($"status listening={nm.IsListening} client={nm.IsClient} server={nm.IsServer} connected={nm.IsConnectedClient} scene={SceneManager.GetActiveScene().name}");
        }
    }

    private void Report(NetworkManager nm)
    {
        Log($"scene={SceneManager.GetActiveScene().name} listening={nm.IsListening} localClient={nm.LocalClientId} isHost={nm.IsHost}");
        NetworkPlayer[] players = FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None);
        int owned = 0;
        foreach (NetworkPlayer player in players)
        {
            if (player.IsOwner) owned++;
            Log($"player owner={player.OwnerClientId} isOwner={player.IsOwner} pos={player.transform.position}");
        }
        NetworkCreature[] enemies = FindObjectsByType<NetworkCreature>(FindObjectsSortMode.None);
        int aiEnabled = 0;
        foreach (NetworkCreature enemy in enemies)
            foreach (MonoBehaviour behaviour in enemy.GetComponents<MonoBehaviour>())
                if (behaviour.enabled && behaviour.GetType().Name.StartsWith("AI")) aiEnabled++;
        Log($"enemies={enemies.Length} spawned={enemies.Count(e => e.IsSpawned)} aiComponentsEnabled={aiEnabled}");

        int doorsOpen = FindObjectsByType<DoorHandler>(FindObjectsSortMode.None).Count(d => d.Open);
        string mods = AbilityModHandler.Instance == null ? "no handler" : string.Join(",", AbilityModHandler.Instance.ModdedAbilities
            .Where(m => AbilityModHandler.Instance.GetModAttributeByType(m.Key, AbilityModTypes.Damage) != 0)
            .Select(m => $"{m.Key.name}:{AbilityModHandler.Instance.GetModAttributeByType(m.Key, AbilityModTypes.Damage)}"));
        int clientMinions = enemies.Count(e => e.GetComponent<MinionStats>() != null && e.CrafterClientId != NetworkManager.ServerClientId);
        Log($"SHARED doorsOpen={doorsOpen} damageMods=[{mods}] paused={PauseGameHandler.paused} clientMinions={clientMinions} activeQuests={QuestHandler.ActiveQuests.Count}");
        Log($"RESULT role={role} players={players.Length} localOwned={owned} enemies={enemies.Length} aiEnabled={aiEnabled}");
    }

    private static void Log(string message)
    {
        Debug.Log("[SMOKE " + role + "] " + message);
        File.AppendAllText(logPath, $"[{role}] {message}\n");
    }

    private static string ArgValue(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
