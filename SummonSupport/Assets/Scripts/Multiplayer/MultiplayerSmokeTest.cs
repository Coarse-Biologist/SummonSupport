using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SummonSupportEvents;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// Runs a host or a client from command-line arguments and logs what each machine sees:
/// -mpRole host|client|offline, -mpLog file, -mpDelay seconds before the client joins, -mpScene the level the host loads
/// (Map1 by default; offline loads it without Netcode, as single player does), -mpHold seconds the host or offline
/// game stays up after setting up, or the client after using shared systems.
///
/// -mpTravel (with a generated world): the host or offline game ends the first village's storms, opens its gate, and
/// every machine sends its player into the gateway, so the party travels to the second village; after -mpTravelHold
/// seconds there (for a late joiner: start another client with a longer -mpDelay) the host does the same through the
/// way back, and checks the first village is as it was left. Clients follow until the host leaves.
/// Before leaving, the host or offline player asks the nearest guard to come along and logs whether it follows once
/// the storms end, and that it stays home when the party travels.
/// </summary>
public class MultiplayerSmokeTest : MonoBehaviour
{
    private static string role;
    private static string logPath;
    private static string scene = "Map1";
    private static float clientDelay = 8f;
    // Raise it to join the host and play-test by hand, or to watch a generated world's storms.
    private static float hold;
    private static bool travel;
    private static float travelHold = 30f;
    private static string departureState;
    private static bool loadingScreenShot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        role = ArgValue(args, "-mpRole");
        if (string.IsNullOrEmpty(role)) return;

        logPath = ArgValue(args, "-mpLog") ?? "mp-smoke.log";
        string delay = ArgValue(args, "-mpDelay");
        if (!string.IsNullOrEmpty(delay)) float.TryParse(delay, out clientDelay);
        scene = ArgValue(args, "-mpScene") ?? scene;
        hold = role == "client" ? 3f : 20f;
        string holdArg = ArgValue(args, "-mpHold");
        if (!string.IsNullOrEmpty(holdArg)) float.TryParse(holdArg, out hold);
        travel = args.Contains("-mpTravel");
        string travelHoldArg = ArgValue(args, "-mpTravelHold");
        if (!string.IsNullOrEmpty(travelHoldArg)) float.TryParse(travelHoldArg, out travelHold);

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
        if (travel) StartCoroutine(FollowTheParty());

        if (travel && role != "client")
        {
            if (role == "offline") SceneManager.LoadScene(scene);
            else
            {
                nm.StartHost();
                yield return new WaitForSeconds(3f);
                nm.SceneManager.LoadScene(scene, LoadSceneMode.Single);
            }
            Log($"{role} loaded {scene} to travel");
            yield return LeadTheParty(nm);
            Report(nm);
        }
        else if (travel)
        {
            yield return new WaitForSecondsRealtime(clientDelay);
            nm.StartClient();
            Log("client started");
            yield return new WaitForSecondsRealtime(10f);
            for (float wait = 30f; PlayerStats.Instance == null && wait > 0f; wait -= 1f) yield return new WaitForSecondsRealtime(1f);
            WorldGenerator world = FindFirstObjectByType<WorldGenerator>();
            // In the first village, the client opens a door and a chest, to find them so when the party comes back.
            if (world != null && world.CurrentVillage == 0) UseSharedSystems();
            float waitForHost = 600f;
            while (nm.IsConnectedClient && waitForHost > 0f)
            {
                waitForHost -= 1f;
                yield return new WaitForSecondsRealtime(1f);
            }
            Report(nm);
        }
        else if (role == "offline")
        {
            SceneManager.LoadScene(scene);
            Log($"offline loaded {scene}");
            yield return new WaitForSecondsRealtime(hold);
            Report(nm);
        }
        else if (role == "host")
        {
            nm.StartHost();
            Log("host started");
            yield return new WaitForSeconds(3f);
            nm.SceneManager.LoadScene(scene, LoadSceneMode.Single);
            Log($"host requested {scene}");
            yield return new WaitForSeconds(8f);
            if (FindFirstObjectByType<WorldGenerator>() == null)
            {
                EventDeclarer.SpawnEnemies?.Invoke(null);
                Log("host triggered enemy spawn");
            }
            else
            {
                // A generated world's storms spawn the creatures; its doors are unlocked so the client can try one.
                foreach (DoorHandler door in FindObjectsByType<DoorHandler>(FindObjectsSortMode.None)) door.SetLocked(false);
                Log("host unlocked the world's doors");
            }
            // Realtime: the client pauses the game for everyone near the end.
            yield return new WaitForSecondsRealtime(hold);
            Report(nm);
        }
        else
        {
            yield return new WaitForSecondsRealtime(clientDelay);
            nm.StartClient();
            Log("client started");
            yield return new WaitForSecondsRealtime(10f);
            UseSharedSystems();
            yield return new WaitForSecondsRealtime(hold);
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
        DoorHandler door = player == null ? null : Nearest(FindObjectsByType<DoorHandler>(FindObjectsSortMode.None), player.transform.position);
        if (door != null)
        {
            door.Interact(player.gameObject);
            Log($"client toggled door {door.name} at {door.transform.position}");
        }
        LootChest chest = player == null ? null : Nearest(FindObjectsByType<LootChest>(FindObjectsSortMode.None), player.transform.position);
        if (chest != null)
        {
            chest.Interact(player.gameObject);
            Log($"client opened chest at {chest.transform.position}");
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

    #region Travel
    // Host or offline: sends the party to the second village and back, as players would through the gates.
    private static IEnumerator LeadTheParty(NetworkManager nm)
    {
        WorldGenerator world = null;
        while (world == null || world.Layout == null || PlayerStats.Instance == null)
        {
            yield return new WaitForSecondsRealtime(1f);
            world = FindFirstObjectByType<WorldGenerator>();
        }
        // Online, the first client gets to the world and opens its door and chest first.
        if (role == "host")
        {
            while (nm.ConnectedClientsIds.Count < 2) yield return new WaitForSecondsRealtime(1f);
            yield return new WaitForSecondsRealtime(20f);
        }
        else
        {
            // Offline, the one player opens a chest and a door here.
            yield return new WaitForSecondsRealtime(3f);
            UseSharedSystems();
        }
        GuardStats guard = Nearest(GuardStats.All.ToArray(), PlayerStats.Instance.transform.position);
        if (guard != null)
        {
            guard.Interact(PlayerStats.Instance.gameObject);
            Log($"GUARD asked {guard.name}: leader={(guard.Leader != null)} onDuty={guard.OnDuty}");
        }
        FindFirstObjectByType<VillageStorms>().EndStorms();
        yield return new WaitForSecondsRealtime(8f);
        if (guard != null)
            Log($"GUARD after the storms: onDuty={guard.OnDuty} follows={(guard.FollowedPlayer != null)} distanceToPlayer={Vector3.Distance(guard.transform.position, PlayerStats.Instance.transform.position):F1} dead={guard.Dead}");
        yield return OpenGateAndWait(world, onward: true, 1);
        if (guard != null)
            Log($"GUARD after travelling: leader={(guard.Leader != null)} distanceToPost={Vector3.Distance(guard.transform.position, guard.Post):F1} distanceToPlayer={Vector3.Distance(guard.transform.position, PlayerStats.Instance.transform.position):F1}");
        Log($"TRAVEL host in village 2; staying {travelHold}s");
        yield return new WaitForSecondsRealtime(travelHold);
        yield return OpenGateAndWait(world, onward: false, 0);
        yield return new WaitForSecondsRealtime(5f);
        string after = VillageState(0);
        Log($"TRAVEL back in village 1: {after}");
        Log($"TRAVEL RESULT village1 kept as left={(departureState == after ? "yes" : "NO")} (when left: {departureState})");
    }

    private static IEnumerator OpenGateAndWait(WorldGenerator world, bool onward, int destination)
    {
        FindFirstObjectByType<VillageStorms>().EndStorms();
        yield return new WaitForSecondsRealtime(2f);
        DoorHandler gate = GateDoor(world, onward);
        gate.Interact(PlayerStats.Instance.gameObject);
        Log($"TRAVEL host opened the {(onward ? "gate onward" : "way back")} of village {world.CurrentVillage + 1}");
        yield return new WaitForSecondsRealtime(0.5f);
        if (destination == 1)
        {
            departureState = VillageState(0);
            Log($"TRAVEL leaving village 1: {departureState}");
        }
        float timeout = 120f;
        while ((world.CurrentVillage != destination || world.Travelling) && timeout > 0f)
        {
            timeout -= 0.5f;
            yield return new WaitForSecondsRealtime(0.5f);
        }
        if (timeout <= 0f) Log($"FAIL the party never reached village {destination + 1}");
    }

    // The room chests and doors of the village as this machine sees them, to compare before leaving and after returning.
    private static string VillageState(int index)
    {
        WorldGenerator world = FindFirstObjectByType<WorldGenerator>();
        VillageLayout village = world.Layout.Villages[index];
        LootChest[] chests = FindObjectsByType<LootChest>(FindObjectsSortMode.None);
        DoorHandler[] doors = FindObjectsByType<DoorHandler>(FindObjectsSortMode.None);
        float reach = world.Layout.Villages.Count > 1 ? Vector3.Distance(world.Layout.Villages[0].Center, world.Layout.Villages[1].Center) * 0.5f : 1e6f;
        bool Here(Component c) => Vector3.Distance(c.transform.position, village.Center) < reach;
        return $"chests={chests.Count(Here)} opened={chests.Count(c => Here(c) && c.Opened)} doors={doors.Count(Here)} open={doors.Count(d => Here(d) && d.Open)} locked={doors.Count(d => Here(d) && d.Locked)}";
    }

    // Every machine: when a gate of the village opens after the party arrived, its player steps into the gateway.
    private static IEnumerator FollowTheParty()
    {
        int village = -1;
        bool[] openOnArrival = new bool[2];
        bool[] sent = new bool[2];
        while (true)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            WorldGenerator world = FindFirstObjectByType<WorldGenerator>();
            PlayerStats player = PlayerStats.Instance;
            if (world != null && world.Travelling && !loadingScreenShot)
            {
                // One picture of the loading screen per machine, next to the log.
                loadingScreenShot = true;
                ScreenCapture.CaptureScreenshot(Path.ChangeExtension(Path.GetFullPath(logPath), $"loading-{role}.png"));
            }
            if (world == null || world.Layout == null || player == null || world.Travelling) continue;
            if (world.CurrentVillage != village)
            {
                village = world.CurrentVillage;
                for (int i = 0; i < 2; i++)
                {
                    DoorHandler door = GateDoor(world, i == 0);
                    openOnArrival[i] = door != null && door.Open;
                    sent[i] = false;
                }
                long memory = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
                string built = string.Join(",", world.transform.Cast<Transform>().Where(t => t.name.StartsWith("Village ")).Select(t => $"{t.name.Split(' ')[1]}{(t.gameObject.activeSelf ? "*" : "")}"));
                MinionStats[] minions = FindObjectsByType<MinionStats>(FindObjectsSortMode.None);
                int minionsNear = minions.Count(m => Vector3.Distance(m.transform.position, player.transform.position) < 20f);
                Log($"TRAVEL arrived in village {village + 1} pos={player.transform.position:F1} built=[{built}] allocatedMB={memory} minionsNear={minionsNear}/{minions.Length} {VillageState(village)}");
                continue;
            }
            for (int i = 0; i < 2; i++)
            {
                DoorHandler door = GateDoor(world, i == 0);
                if (sent[i] || door == null || !door.Open || openOnArrival[i]) continue;
                sent[i] = true;
                player.GetComponent<PlayerMovement>().Teleport(world.GatewayCenter(i == 0), player.transform.rotation);
                Log($"TRAVEL stepped into the {(i == 0 ? "gate onward" : "way back")} of village {village + 1}");
            }
        }
    }

    // The gate onward or the way back of the village the party is in, if it has one.
    private static DoorHandler GateDoor(WorldGenerator world, bool onward)
    {
        VillageLayout village = world.Layout.Villages[world.CurrentVillage];
        if (onward ? world.CurrentVillage + 1 >= world.Layout.Villages.Count : !village.HasWayBack) return null;
        Vector3 gateway = world.GatewayCenter(onward);
        DoorHandler door = Nearest(FindObjectsByType<DoorHandler>(FindObjectsSortMode.None), gateway);
        return door != null && Vector3.Distance(door.transform.position, gateway) < 5f ? door : null;
    }
    #endregion

    private static T Nearest<T>(T[] candidates, Vector3 position) where T : Component =>
        candidates.OrderBy(c => Vector3.Distance(c.transform.position, position)).FirstOrDefault();

    private IEnumerator StatusLoop(NetworkManager nm)
    {
        bool worldLogged = false;
        while (true)
        {
            yield return new WaitForSeconds(2f);
            Log($"status listening={nm.IsListening} client={nm.IsClient} server={nm.IsServer} connected={nm.IsConnectedClient} scene={SceneManager.GetActiveScene().name}");
            WorldGenerator world = FindFirstObjectByType<WorldGenerator>();
            if (world == null || world.Layout == null) continue;
            if (!worldLogged)
            {
                worldLogged = true;
                VillageLayout village = world.Layout.Villages[0];
                string paths = string.Join(" ", village.Paths.Select(p => $"{p.Element}@{p.Direction}:w{p.Width:F2}:end{p.Points[^1]:F1}"));
                Log($"WORLD seed={world.Layout.Seed} gate={village.GateDirection} paths=[{paths}] villages={world.Layout.Villages.Count}");
            }
            DoorHandler[] doors = FindObjectsByType<DoorHandler>(FindObjectsSortMode.None);
            LootChest[] chests = FindObjectsByType<LootChest>(FindObjectsSortMode.None);
            int creatures = FindObjectsByType<NetworkCreature>(FindObjectsSortMode.None).Count(c => c.GetComponent<EnemyStats>() != null);
            IReadOnlyList<GuardStats> guards = GuardStats.All;
            Log($"GUARDS count={guards.Count} awake={guards.Count(g => g.GetComponent<AIStateHandler>().enabled)} onDuty={guards.Count(g => g.OnDuty)} " +
                $"down={guards.Count(g => g.Dead)} following={guards.Count(g => g.FollowedPlayer != null)}");
            Log($"WORLDSTATE village={world.CurrentVillage + 1} travelling={world.Travelling} doors={doors.Length} spawned={doors.Count(d => d.IsSpawned)} locked={doors.Count(d => d.Locked)} open={doors.Count(d => d.Open)} " +
                $"chests={chests.Length} spawned={chests.Count(c => c.IsSpawned)} opened={chests.Count(c => c.Opened)} enemies={creatures} countdown='{StormCountdownText()}'");
        }
    }

    // What the HUD's storm countdown shows on this machine, or nothing when it is hidden.
    private static string StormCountdownText()
    {
        foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
        {
            Label label = document.rootVisualElement?.Q<Label>("StormCountdownLabel");
            if (label != null && label.style.display.value == DisplayStyle.Flex) return label.text;
        }
        return "";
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
