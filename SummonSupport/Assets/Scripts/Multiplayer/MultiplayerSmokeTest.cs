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
/// Every status line counts the villagers by mood and the cottages by damage; at the end the host or offline game
/// puts an enemy by a cottage once a storm comes (LureAnEnemyToACottage), and at the end wrecks a cottage (WreckACottage).
/// The VILLAGERS line also counts the villagers' bars shown near the local player and farther away, and their power
/// bars (BAR lines: enemies' too); the host or offline game brings a villager to its player (BringAVillagerClose).
/// A PROPS line counts the props built outside the walls, along each path and over each mountain.
///
/// -mpBoss (with a generated world): the host or offline game ends the first village's storms and opens its gate, and
/// every machine sends its player into the boss arena behind it. The host keeps the players alive, shoots at the boss
/// (for its dodges), and brings its hitpoints down through each stage (holding it low enough for a while to heal in a
/// pool), then defeats it and checks the arena's gate opens. Every machine logs BOSS lines: the fight's stage, the
/// boss bar it shows, the telegraphs it sees, the meteor its own player drops on the boss now and then, and (host) what the boss did: its stages, summons, dodges and pool heals.
/// With -mpTravel as well, the party then travels on through the arena's gate.
///
/// -mpNotes (with a generated world): the host or offline player reads the first village's note, which teaches a kind of
/// ability, then the first client (offline, the player) the boss arena's, which gives a skill point. Every machine logs NOTES lines:
/// what its party learned, its player's skill points and what its dialogue box says. A client started later, with a
/// longer -mpDelay, should have both lessons, once. Every status line also logs the frame times.
///
/// -mpTools (with a generated world): the host or offline player reads the first village's research notes, one in each
/// room and the boss arena, and makes the first tool at the bench; a client makes the next. Every machine logs TOOLS
/// lines (the party's tools and ideas, and what stands in the lab), with pictures of the bench and the lab next to the
/// log. A client started later should have the first tool when it arrives. Offline, then every tool is made, for a
/// picture of the full lab, and one is examined.
///
/// -mpPlay (with a generated world): every machine's player plays the first village's storms (MultiplayerSmokeTest.Play).
/// -mpSpecials (with a generated world): every special ability and the enemies' melee wind-up (MultiplayerSmokeTest.Specials).
/// -mpFormulas: every machine's player gets Formulas and answers its offers (MultiplayerSmokeTest.Formulas).
/// </summary>
public partial class MultiplayerSmokeTest : MonoBehaviour
{
    private static string role;
    private static string logPath;
    private static string scene = "Map1";
    private static float clientDelay = 8f;
    // Raise it to join the host and play-test by hand, or to watch a generated world's storms.
    private static float hold;
    private static ushort port;
    private static bool travel;
    private static float travelHold = 30f;
    private static string departureState;
    private static bool loadingScreenShot;
    private static bool bossFight;
    private static bool readNotes;
    private static bool makeTools;
    private static float worstFrame;
    private static bool bossScreenShot;
    private static int telegraphsSeen;
    private static readonly HashSet<TelegraphIndicator> telegraphsShowing = new();
    private static readonly Dictionary<string, int> telegraphsBy = new();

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
        bossFight = args.Contains("-mpBoss");
        readNotes = args.Contains("-mpNotes");
        makeTools = args.Contains("-mpTools");
        useFormulas = args.Contains("-mpFormulas");
        checkFormulaEffects = args.Contains("-mpFormulaEffects");
        checkSpecials = args.Contains("-mpSpecials");
        specialsPart = ArgValue(args, "-mpPart");
        dummyName = ArgValue(args, "-mpCreature");
        takePhotos = args.Contains("-mpPhotos");
        if (!ushort.TryParse(ArgValue(args, "-mpPort"), out port)) port = 7777;
        ReadPlayArguments(args);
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
        nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", port);
        nm.LogLevel = Unity.Netcode.LogLevel.Developer;
        nm.OnClientConnectedCallback += id => Log($"connected client={id} local={nm.LocalClientId}");
        nm.OnClientDisconnectCallback += id => Log($"disconnect client={id} local={nm.LocalClientId} reason={nm.DisconnectReason}");
        StartCoroutine(StatusLoop(nm));
        if (travel) StartCoroutine(FollowTheParty());
        if (readNotes) StartCoroutine(ReadNotes(nm));
        if (makeTools) StartCoroutine(MakeTools(nm));
        if (useFormulas) StartCoroutine(UseFormulas());
        if (bossFight)
        {
            StartCoroutine(EnterTheArena());
            StartCoroutine(CountTelegraphs());
            StartCoroutine(DropMeteors());
            Application.logMessageReceived += MirrorBossLog;
        }

        if (checkFormulaEffects)
        {
            SceneManager.LoadScene(scene);
            yield return CheckFormulaEffects();
        }
        else if (checkSpecials) yield return CheckSpecials(nm);
        else if (play)
        {
            yield return PlayTheVillage(nm);
            Report(nm);
        }
        else if (bossFight && role != "client")
        {
            if (role == "offline") SceneManager.LoadScene(scene);
            else
            {
                nm.StartHost();
                yield return new WaitForSeconds(3f);
                nm.SceneManager.LoadScene(scene, LoadSceneMode.Single);
            }
            Log($"{role} loaded {scene} to fight the boss");
            yield return FightTheBoss(nm);
            if (travel) yield return LeadTheParty(nm);
            yield return new WaitForSecondsRealtime(hold);
            Report(nm);
        }
        else if (bossFight)
        {
            yield return new WaitForSecondsRealtime(clientDelay);
            nm.StartClient();
            Log("client started");
            float waitForHost = 900f;
            while ((nm.IsConnectedClient || waitForHost > 880f) && waitForHost > 0f)
            {
                waitForHost -= 1f;
                yield return new WaitForSecondsRealtime(1f);
            }
            Report(nm);
        }
        else if (travel && role != "client")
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
            StartCoroutine(LureAnEnemyToACottage());
            StartCoroutine(BringAVillagerClose());
            yield return new WaitForSecondsRealtime(hold);
            yield return WreckACottage();
            Report(nm);
        }
        else if (role == "host")
        {
            nm.StartHost();
            Log("host started");
            yield return new WaitForSeconds(3f);
            nm.SceneManager.LoadScene(scene, LoadSceneMode.Single);
            Log($"host requested {scene}");
            StartCoroutine(LureAnEnemyToACottage());
            StartCoroutine(BringAVillagerClose());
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
            yield return WreckACottage();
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

    #region Tools
    private static IEnumerator MakeTools(NetworkManager nm)
    {
        while (PlayerStats.Instance == null || PartyLessons.Instance == null || FindFirstObjectByType<AlchemyLab>() == null) yield return new WaitForSecondsRealtime(0.5f);
        yield return new WaitForSecondsRealtime(6f);
        GameObject player = PlayerStats.Instance.gameObject;
        AlchemyBenchUI bench = FindFirstObjectByType<AlchemyLab>().GetComponentInChildren<AlchemyBenchUI>();
        Transform lab = bench.transform.parent;
        Log($"{ToolStatus()} on arrival");
        if (role != "client")
        {
            bench.Interact(player);
            yield return new WaitForSecondsRealtime(0.5f);
            Log($"TOOLS without an idea the bench offers: {string.Join(", ", ButtonTexts())}");
            bench.Back();
            foreach (NotePlace place in FindObjectsByType<LoreNote>(FindObjectsSortMode.None).Select(note => note.Place).Where(place => place.Research).ToList())
            {
                Read(place);
                yield return null;
                Log($"TOOLS read the research note of {place.Kind} {place.Index}: {ToolStatus()}");
            }
            yield return new WaitForSecondsRealtime(1f);
            yield return new WaitForSecondsRealtime(12f);
            ScreenShot("tool-note");
            yield return new WaitForSecondsRealtime(0.5f);
            while (UI_DocHandler.Instance.Dialogue.Speaker != null) UI_DocHandler.Instance.Dialogue.Hide(); // the other notes too
        }
        else yield return new WaitForSecondsRealtime(8f);

        player.GetComponent<PlayerMovement>().Teleport(bench.transform.position + Vector3.back * 2f, Quaternion.identity);
        yield return new WaitForSecondsRealtime(1f);
        AlchemyTool next = PartyLessons.ToolsToMake().FirstOrDefault();
        bench.Interact(player);
        yield return new WaitForSecondsRealtime(1f);
        ScreenShot("tool-bench");
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Click("Create new tools");
        yield return Click(GeneralFunctions.GetCleanEnumString(next));
        ScreenShot("tool-choose");
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Click("Create", 1.5f);
        Log($"TOOLS bench: {BenchText()}{(PartyLessons.HasMade(next) ? "" : " FAIL it was not made")}");
        ScreenShot("tool-made");
        yield return new WaitForSecondsRealtime(0.5f);
        while (bench.InUse) bench.Back();
        yield return new WaitForSecondsRealtime(1f);
        Log($"{ToolStatus()} after making {next}");
        if (role != "offline") yield break;

        foreach (AlchemyTool tool in AlchemyToolOrder.SimplestFirst) PartyLessons.Instance.GiveTool(tool);
        yield return new WaitForSecondsRealtime(3f);
        Log($"{ToolStatus()} after making every tool");
        // The lab as players see it, from the middle to each table.
        foreach ((string name, Vector3 from, Vector3 to) in new[] { ("all", new Vector3(5f, 0f, -5f), new Vector3(-1f, 0f, 1f)), ("north", new Vector3(0f, 0f, 1.5f), Vector3.forward), ("west", new Vector3(-1.5f, 0f, 0f), Vector3.left) })
        {
            player.GetComponent<PlayerMovement>().Teleport(lab.position + from, Quaternion.LookRotation(to));
            LookAlong(to);
            yield return new WaitForSecondsRealtime(1.5f);
            ScreenShot($"lab-{name}");
            yield return new WaitForSecondsRealtime(0.5f);
        }
        // From the floor in front of its table, facing it, each tool is the one the interact key examines.
        AlchemyToolProp[] props = lab.GetComponentsInChildren<AlchemyToolProp>();
        List<string> outOfReach = new();
        foreach (AlchemyToolProp each in props)
        {
            StandAt(each);
            yield return new WaitForSecondsRealtime(0.4f);
            object current = typeof(InteractHandler).GetField("current", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(player.GetComponentInChildren<InteractHandler>());
            if (!ReferenceEquals(current, each)) outOfReach.Add($"{each.Tool} (but {(current is Component other && other != null ? other.name : "nothing")}, from {player.transform.position - lab.position:F1})");
        }
        Log($"TOOLS to examine: {props.Length - outOfReach.Count} of {props.Length}{(outOfReach.Count > 0 ? $", FAIL not {string.Join(", ", outOfReach)}" : "")}");

        AlchemyToolProp prop = props.First(p => p.Tool == AlchemyTool.LightMicroscope);
        StandAt(prop);
        yield return new WaitForSecondsRealtime(2f);
        ScreenShot("tool-prompt");
        Log($"TOOLS in reach at {prop.Tool}: {InReach()}");
        yield return new WaitForSecondsRealtime(0.5f);
        prop.Interact(player);
        yield return new WaitForSecondsRealtime(4f);
        ScreenShot("tool-examined");
        Log($"TOOLS examined {prop.Tool}: saying={UI_DocHandler.Instance.Dialogue.IsSaying(prop)}");
        yield return new WaitForSecondsRealtime(0.5f);
        bool overTable = UnityEngine.AI.NavMesh.SamplePosition(new Vector3(prop.transform.position.x, lab.position.y, prop.transform.position.z), out _, 0.5f, UnityEngine.AI.NavMesh.AllAreas);
        Log($"TOOLS done, creatures {(overTable ? "FAIL walk through the tables" : "walk round the tables")}");

        void StandAt(AlchemyToolProp tool)
        {
            Vector3 at = tool.transform.position - lab.position;
            Vector3 stand = new(Mathf.Max(at.x, -3.6f), 0f, Mathf.Min(at.z, 3.9f)); // the tables' front edges, less the player's own width
            Vector3 towards = new(at.x - stand.x, 0f, at.z - stand.z);
            player.GetComponent<PlayerMovement>().Teleport(lab.position + stand, Quaternion.LookRotation(towards));
            LookAlong(towards);
        }
    }

    private static void LookAlong(Vector3 direction)
    {
        Unity.Cinemachine.CinemachineOrbitalFollow camera = FindFirstObjectByType<Unity.Cinemachine.CinemachineOrbitalFollow>();
        if (camera != null) camera.HorizontalAxis.Value = Quaternion.LookRotation(direction).eulerAngles.y;
    }

    private static string ToolStatus()
    {
        AlchemyLab lab = FindFirstObjectByType<AlchemyLab>();
        string standing = lab == null ? "no lab" : string.Join(",", lab.GetComponentsInChildren<AlchemyToolProp>().Select(prop => prop.Tool));
        return $"TOOLS made={PartyLessons.ToolsMadeCount} ideas=[{string.Join(",", PartyLessons.ToolsToMake())}] bonus={AlchemyHandler.ToolBonus:F2} inLab=[{standing}]";
    }
    #endregion

    // Host or offline: once a storm's enemies are about, puts one by a cottage, and logs what it goes for (the cottage,
    // or a villager there) and what the cottage lost.
    private static IEnumerator LureAnEnemyToACottage()
    {
        AIStateHandler enemy = null;
        HouseStats house = null;
        while (enemy == null || house == null)
        {
            yield return new WaitForSecondsRealtime(1f);
            enemy = FindObjectsByType<EnemyStats>(FindObjectsSortMode.None).Where(e => !e.Dead).Select(e => e.GetComponent<AIStateHandler>()).FirstOrDefault(h => h != null && h.enabled);
            house = HouseStats.All.FirstOrDefault(h => !h.Dead);
        }
        Vector3 beside = house.Entrance + (house.Entrance - house.transform.position).normalized * 3f;
        enemy.SetAsleep(true);
        enemy.transform.position = beside;
        enemy.SetAsleep(false);
        float before = house.GetAttribute(AttributeType.CurrentHitpoints);
        Log($"HOUSE put enemy {enemy.name} by {house.name}");
        for (int second = 0; second < 10; second++)
        {
            yield return new WaitForSecondsRealtime(1f);
            string target = enemy == null || enemy.target == null ? "none" : $"{enemy.target.GetType().Name}";
            Log($"HOUSE enemy by the cottage: target={target} dead={(enemy == null || enemy.livingBeing.Dead)} houseHitpointsLost={before - house.GetAttribute(AttributeType.CurrentHitpoints):F0}");
        }
    }

    // Host or offline: once the village is built, brings a calm villager next to the local player, whose bars should
    // then show (within the villager's Show Within Distance), and logs them on the next frames.
    private static IEnumerator BringAVillagerClose()
    {
        VillagerStats villager = null;
        while (villager == null || PlayerStats.Instance == null)
        {
            yield return new WaitForSecondsRealtime(1f);
            villager = VillagerStats.All.FirstOrDefault(v => !v.Dead && v.Mood == VillagerMood.Calm);
        }
        Log($"BAR before: {BarState(villager)}");
        villager.GetComponent<AIStateHandler>().Teleport(PlayerStats.Instance.transform.position + PlayerStats.Instance.transform.forward * 2f);
        yield return null;
        yield return null;
        Log($"BAR villager brought to the player: {BarState(villager)}");
        EnemyStats enemy = null;
        while (enemy == null)
        {
            yield return new WaitForSecondsRealtime(1f);
            enemy = FindObjectsByType<EnemyStats>(FindObjectsSortMode.None).FirstOrDefault(e => !e.Dead);
        }
        Log($"BAR an enemy: {BarState(enemy)}");
    }

    // The bars themselves: the root also shows for a prompt alone.
    private static bool BarShown(CreatureHealthBar bar) => bar != null && bar.Bar != null && bar.Bar.Root.resolvedStyle.display != DisplayStyle.None
        && bar.Bar.Root.Q(className: "creature-bar__body").resolvedStyle.display != DisplayStyle.None;

    private static bool PowerShown(CreatureHealthBar bar) =>
        BarShown(bar) && bar.Bar.Root.Q(className: "creature-bar__power").resolvedStyle.display != DisplayStyle.None;

    private static string BarState(LivingBeing being)
    {
        CreatureHealthBar bar = being.GetComponent<CreatureHealthBar>();
        float distance = PlayerStats.Instance != null ? Vector3.Distance(PlayerStats.Instance.transform.position, being.transform.position) : -1f;
        return $"{being.Name} distance={distance:F1} hidden={(bar != null && bar.Hidden)} barShown={BarShown(bar)} powerShown={PowerShown(bar)}";
    }

    // Every machine: the local player's view of the villagers' bars, near (within 5 m) and farther away.
    private static string VillagerBars(IReadOnlyList<VillagerStats> villagers)
    {
        if (PlayerStats.Instance == null) return "bars=no local player";
        Vector3 player = PlayerStats.Instance.transform.position;
        CreatureHealthBar[] near = villagers.Where(v => Vector3.Distance(v.transform.position, player) <= 5f).Select(v => v.GetComponent<CreatureHealthBar>()).ToArray();
        CreatureHealthBar[] far = villagers.Where(v => Vector3.Distance(v.transform.position, player) > 5f).Select(v => v.GetComponent<CreatureHealthBar>()).ToArray();
        return $"barsNear={near.Count(BarShown)}/{near.Length} barsFar={far.Count(BarShown)}/{far.Length} powerBars={near.Concat(far).Count(PowerShown)}";
    }

    // Host or offline, at the end: breaks a cottage's door, then brings the cottage down, and logs that whoever hid
    // inside ran out and that the ruin stays; clients see it through the HOUSES status line.
    private static IEnumerator WreckACottage()
    {
        HouseStats house = HouseStats.All.Where(h => !h.Dead).OrderByDescending(h => h.Occupants.Count).FirstOrDefault();
        if (house == null)
        {
            Log("HOUSE no standing cottage to wreck");
            yield break;
        }
        int inside = house.Occupants.Count;
        float max = house.GetAttribute(AttributeType.MaxHitpoints);
        house.SetAttribute(AttributeType.CurrentHitpoints, max * (1f - BalanceSettings_SO.Current.HouseDoorShare) - 1f);
        Log($"HOUSE broke the door of {house.name}: doorBroken={house.DoorBroken} shelters={house.Shelters} hidingBefore={inside} hidingNow={house.Occupants.Count}");
        yield return new WaitForSecondsRealtime(3f);
        house.SetAttribute(AttributeType.CurrentHitpoints, 0f);
        yield return new WaitForSecondsRealtime(3f);
        Log($"HOUSE after collapsing: dead={house.Dead} stillThere={(house != null && house.gameObject.activeInHierarchy)} villagersHiding={VillagerStats.All.Count(v => v.Mood == VillagerMood.Hiding)}");
    }

    #region Boss
    // Host or offline: opens the way to the arena, then takes the boss through each stage of its fight and defeats it.
    private static IEnumerator FightTheBoss(NetworkManager nm)
    {
        WorldGenerator world = null;
        while (world == null || world.Layout == null || PlayerStats.Instance == null)
        {
            yield return new WaitForSecondsRealtime(1f);
            world = FindFirstObjectByType<WorldGenerator>();
        }
        if (role == "host")
        {
            while (nm.ConnectedClientsIds.Count < 2) yield return new WaitForSecondsRealtime(1f);
            yield return new WaitForSecondsRealtime(12f);
        }
        // The host spawns the village's shared objects, the boss among them, once the world is built.
        for (float wait = 0f; BossStats.All.Count == 0 && wait < 30f; wait += 0.5f) yield return new WaitForSecondsRealtime(0.5f);
        BossStats boss = BossStats.All.FirstOrDefault();
        if (boss == null)
        {
            Log("FAIL BOSS no boss in the world");
            yield break;
        }
        Village home = FindObjectsByType<Village>(FindObjectsSortMode.None).FirstOrDefault(v => v.Boss == boss);
        Log($"BOSS {boss.Name} ({boss.Definition.Element}) in its arena at {boss.ArenaCenter:F1} radius={boss.ArenaRadius:F1} level hp={boss.MaxHP:F0} arenaGateLocked={(home != null && home.ArenaGate != null ? home.ArenaGate.Locked.ToString() : "none")} pools={TerrainPool.All.Count(p => boss.InArena(p.Center))}");

        // The players can take the boss's hits standing still (a test of the fight, not of its balance).
        foreach (PlayerStats player in FindObjectsByType<PlayerStats>(FindObjectsSortMode.None))
        {
            player.SetAttribute(AttributeType.MaxHitpoints, TestPlayerHitpoints);
            player.SetAttribute(AttributeType.CurrentHitpoints, TestPlayerHitpoints);
        }
        FindFirstObjectByType<VillageStorms>().EndStorms();
        yield return new WaitForSecondsRealtime(2f);
        GateDoor(world, onward: true, arena: false).Interact(PlayerStats.Instance.gameObject);
        Log("BOSS host opened the village's gate onward into the arena");

        float timeout = 30f;
        while (!boss.InFight && timeout > 0f)
        {
            timeout -= 0.5f;
            yield return KeepThePartyUp(0.5f);
        }
        if (!boss.InFight)
        {
            Log("FAIL BOSS the fight never started");
            yield break;
        }
        Log($"BOSS fight on: stage={boss.FightStage} hp={boss.MaxHP:F0} target={boss.GetComponent<AIStateHandler>().target?.name}");
        // Walkable from the village, up or down the ramp, once the gate is open (the NavMesh goes through doorways).
        VillageLayout layout = world.Layout.Villages[world.CurrentVillage];
        Vector3 inVillage = layout.GatePosition - WorldLayout.DirectionVector(layout.GateDirection) * 4f;
        UnityEngine.AI.NavMeshPath path = new();
        bool found = UnityEngine.AI.NavMesh.SamplePosition(inVillage, out UnityEngine.AI.NavMeshHit from, 3f, UnityEngine.AI.NavMesh.AllAreas)
                     && UnityEngine.AI.NavMesh.SamplePosition(boss.ArenaCenter, out UnityEngine.AI.NavMeshHit to, 3f, UnityEngine.AI.NavMesh.AllAreas)
                     && UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position, UnityEngine.AI.NavMesh.AllAreas, path);
        Log($"BOSS walking from the village to the arena's centre ({layout.ArenaHeight:+0;-0} m, ramp {layout.ArenaPassageLength:F0} m): path={(found ? path.status.ToString() : "none")} corners={path.corners.Length}");

        // Stage one: the boss fights as it likes for a while; then it is chilled twice and poisoned, which its bar shows.
        yield return KeepThePartyUp(12f);
        StatusEffectHandler effects = boss.GetComponent<StatusEffectHandler>();
        effects.AlterStatusEffectList(GameCatalog.StatusEffectOfType(StatusEffectType.Chilled), true);
        effects.AlterStatusEffectList(GameCatalog.StatusEffectOfType(StatusEffectType.Chilled), true);
        effects.AlterStatusEffectList(GameCatalog.StatusEffectOfType(StatusEffectType.Poisoned), true);
        yield return KeepThePartyUp(1f);
        Log($"BOSS status effects on: chilled={effects.GetStatusEffectValue(StatusEffectType.Chilled)} poisoned={effects.GetStatusEffectValue(StatusEffectType.Poisoned)} barIcons={PlayerUIHandler.Instance.BossStatusIconsShown}");
        ScreenCapture.CaptureScreenshot(Path.ChangeExtension(Path.GetFullPath(logPath), $"boss-status-{role}.png"));
        yield return KeepThePartyUp(Mathf.Max(BalanceSettings_SO.Current.StatusEffectDuration(StatusEffectType.Chilled), BalanceSettings_SO.Current.StatusEffectDuration(StatusEffectType.Poisoned)));
        Log($"BOSS status effects worn off: chilled={effects.GetStatusEffectValue(StatusEffectType.Chilled)} poisoned={effects.GetStatusEffectValue(StatusEffectType.Poisoned)} barIcons={PlayerUIHandler.Instance.BossStatusIconsShown}");
        // Into each later stage, shooting at it to see it dodge.
        foreach (float threshold in boss.StageThresholds().ToArray())
        {
            SetBossShare(boss, threshold - 0.04f);
            yield return KeepThePartyUp(1f);
            Log($"BOSS hp set below {threshold:P0}: stage={boss.FightStage} ({boss.CurrentStage?.StageName}) movement={boss.CurrentStage?.Movement} dodges={boss.CurrentStage?.Dodges} poolHeals={boss.CurrentStage?.HealsInPools}");
            for (int volley = 0; volley < 8; volley++)
            {
                ShootAt(boss);
                yield return KeepThePartyUp(1.5f);
            }
        }
        // Low enough to want a pool (its cooldown from any heal in the last stage forgotten): it walks to one and heals there.
        BalanceSettings_SO balance = BalanceSettings_SO.Current;
        AIPoolHealState heal = boss.GetComponent<AIPoolHealState>();
        heal.Forget();
        SetBossShare(boss, Mathf.Min(balance.BossPoolHealBelow, boss.StageThresholds().Last()) - 0.1f);
        float low = boss.GetPoolShare(AttributeType.CurrentHitpoints), highest = low;
        bool wentToPool = false;
        for (float wait = 0f; wait < balance.BossPoolHealGiveUp + 3f; wait += 0.5f)
        {
            yield return KeepThePartyUp(0.5f);
            wentToPool |= heal.Pool != null;
            highest = Mathf.Max(highest, boss.GetPoolShare(AttributeType.CurrentHitpoints));
        }
        Log($"BOSS pool heal: hp {low:P0} -> {highest:P0} at most, wentToPool={wentToPool} inFight={boss.InFight}");

        // Defeat: the arena's gate opens.
        boss.SetAttribute(AttributeType.CurrentHitpoints, 0f);
        yield return KeepThePartyUp(3f);
        Log($"BOSS the player was shoved more than 2 m and put back {shoves} times during the fight");
        Log($"BOSS RESULT defeated={boss == null || boss.Dead} stage={(boss != null ? boss.FightStage : BossStats.Defeated)} arenaGateLocked={(home != null && home.ArenaGate != null ? home.ArenaGate.Locked.ToString() : "none")} bossBeaten={home != null && home.BossBeaten}");
    }

    private const float TestPlayerHitpoints = 100000f;

    // Host: brings the boss's hitpoints to a share of its maximum, as the party's hits would.
    private static void SetBossShare(BossStats boss, float share) =>
        boss.SetAttribute(AttributeType.CurrentHitpoints, boss.GetAttribute(AttributeType.MaxHitpoints) * share);

    // Host: the players stay alive (a test, not a balance check) while time passes. The local player also stays where
    // it stepped into the arena: shoved by the boss or its summons, it is put back (the shoves counted), as a player
    // would walk back in; otherwise it can be pushed out of the arena and the fight resets.
    private static IEnumerator KeepThePartyUp(float seconds)
    {
        for (float waited = 0f; waited < seconds; waited += 0.25f)
        {
            foreach (PlayerStats player in FindObjectsByType<PlayerStats>(FindObjectsSortMode.None))
                if (!player.Dead) player.SetAttribute(AttributeType.CurrentHitpoints, player.GetAttribute(AttributeType.MaxHitpoints));
            PlayerStats local = PlayerStats.Instance;
            if (arenaSpot.HasValue && local != null && Vector3.Distance(Flat(local.transform.position), Flat(arenaSpot.Value)) > 2f)
            {
                shoves++;
                local.GetComponent<PlayerMovement>().Teleport(arenaSpot.Value, local.transform.rotation);
            }
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    private static Vector3? arenaSpot; // where the local player stepped into the arena
    private static int shoves;

    // Host: the local player turns to the boss and fires a projectile at it: its own first one that harms, or, as a new
    // player knows none, the game catalog's.
    private static void ShootAt(BossStats boss)
    {
        PlayerStats player = PlayerStats.Instance;
        ProjectileAbility projectile = player.abilityHandler.Abilities.Concat(GameCatalog.Current.CraftableAbilities()).OfType<ProjectileAbility>()
            .FirstOrDefault(p => p.Category == AbilityCategory.Projectile && p.AbilityTypeTag == AbilityTypeTag.DebuffsTarget);
        if (projectile == null) return;
        Vector3 toBoss = Flat(boss.transform.position - player.transform.position);
        if (toBoss.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(toBoss);
        player.abilityHandler.TriggerAbility(projectile);
    }

    private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

    // Every machine: once the village's gate onward is open, its player steps into the arena, a little in from the way in.
    private static IEnumerator EnterTheArena()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            WorldGenerator world = FindFirstObjectByType<WorldGenerator>();
            PlayerStats player = PlayerStats.Instance;
            if (world == null || world.Layout == null || player == null || world.Travelling) continue;
            DoorHandler gate = GateDoor(world, onward: true, arena: false);
            if (gate == null || !gate.Open) continue;
            VillageLayout village = world.Layout.Villages[world.CurrentVillage];
            Vector3 inward = (village.ArenaEntrance - village.ArenaCenter).normalized;
            Vector3 spot = village.ArenaCenter + inward * (village.ArenaRadius * 0.55f) + Vector3.Cross(Vector3.up, inward) * (NetworkManager.Singleton.LocalClientId * 2f);
            spot.y = GroundBelow(spot, village.ArenaHeight);
            arenaSpot = spot + Vector3.up * 0.5f;
            player.GetComponent<PlayerMovement>().Teleport(arenaSpot.Value, Quaternion.LookRotation(-inward));
            Log($"BOSS stepped into the arena of village {world.CurrentVillage + 1} at {spot:F1} (arena {village.ArenaHeight:+0;-0} m from the village, ramp {village.ArenaPassageLength:F0} m)");
            yield break;
        }
    }

    // The arena's ground under a point (the lowest surface there: nothing stands under the ground).
    private static float GroundBelow(Vector3 point, float arenaHeight)
    {
        float lowest = arenaHeight;
        bool found = false;
        foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 60f, Vector3.down, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (!found || hit.point.y < lowest)
            {
                lowest = hit.point.y;
                found = true;
            }
        return lowest;
    }

    // Every machine: while the boss fights, its player casts a meteor at it as if by its slot's key, so the target it
    // picks goes to the other machines. Logs what that player's machine sees of it: the circle, the rock and the harm.
    private static IEnumerator DropMeteors()
    {
        const int Slot = 1;
        while (true)
        {
            yield return new WaitForSecondsRealtime(4f);
            BossStats boss = BossStats.All.FirstOrDefault();
            PlayerStats player = PlayerStats.Instance;
            if (boss == null || !boss.InFight || boss.Dead || player == null || player.abilityHandler is not PlayerAbilityHandler hand) continue;
            Ability meteor = GameCatalog.Current.CraftableAbilities().FirstOrDefault(a => a.name == "Meteor_Heat");
            hand.TryLearnAbility(meteor);
            if (hand.GetSlotOf(meteor) != Slot) hand.SlotAbility(Slot, meteor);
            player.transform.rotation = Quaternion.LookRotation(Flat(boss.transform.position - player.transform.position));
            float hitpoints = boss.GetAttribute(AttributeType.CurrentHitpoints);
            Vector3 bossAt = boss.transform.position;
            hand.OnAbility2(default);
            TelegraphIndicator circle = TelegraphIndicator.Active.FirstOrDefault(t => t.Caster == player);
            string where = circle != null ? $"circle {Vector3.Distance(Flat(circle.transform.position), Flat(bossAt)):F1} m from the boss" : $"no circle (boss {Vector3.Distance(bossAt, player.transform.position):F0} m away)";
            yield return new WaitForSeconds(0.6f);
            int rocks = FindObjectsByType<FallingObject>(FindObjectsSortMode.None).Length;
            yield return new WaitForSeconds(0.6f);
            Log($"BOSS meteor by {role}: {where}, rocks falling {rocks}, boss hp {hitpoints:F0} -> {(boss != null ? boss.GetAttribute(AttributeType.CurrentHitpoints) : 0f):F0}");
        }
    }

    // Every machine: counts the telegraphs it is shown, and logs the first few of each caster.
    private static IEnumerator CountTelegraphs()
    {
        List<TelegraphIndicator> ended = new();
        while (true)
        {
            yield return null;
            foreach (TelegraphIndicator telegraph in TelegraphIndicator.Active)
                if (telegraphsShowing.Add(telegraph))
                {
                    telegraphsSeen++;
                    string seen = $"{telegraph.AbilityName} by {(telegraph.Caster != null ? telegraph.Caster.name + telegraph.Caster.GetInstanceID() : "")}";
                    telegraphsBy.TryGetValue(seen, out int count);
                    telegraphsBy[seen] = count + 1;
                    if (count < 3) Log($"BOSS telegraph shown: {telegraph.AbilityName} by {telegraph.Caster?.Name} at {telegraph.transform.position:F1}");
                }
            ended.Clear();
            foreach (TelegraphIndicator telegraph in telegraphsShowing)
                if (!TelegraphIndicator.Active.Contains(telegraph)) ended.Add(telegraph);
            foreach (TelegraphIndicator telegraph in ended) telegraphsShowing.Remove(telegraph);
        }
    }

    // Host or offline: what the boss decides is logged by its own scripts; the test's log gets those lines too.
    private static void MirrorBossLog(string message, string stackTrace, LogType type)
    {
        if (message.StartsWith("[Boss]") || message.StartsWith("[AI]") && (message.Contains("dodges") || message.Contains("heal"))) Log($"BOSSLOG {message}");
        else if (type == LogType.Exception || type == LogType.Error) Log($"ERROR {message}");
    }

    // Every machine: where the boss fight stands as this machine sees it, and what its boss bar shows.
    private static string BossStatus()
    {
        BossStats boss = BossStats.All.FirstOrDefault();
        if (boss == null) return "BOSS none";
        PlayerUIHandler ui = PlayerUIHandler.Instance;
        bool barShown = ui != null && ui.ShownBoss == boss;
        if (!bossScreenShot && barShown && boss.FightStage == boss.Definition.StageCount - 1 && TelegraphIndicator.Active.Count > 0)
        {
            // One picture per machine of the last stage: the bar and telegraphs, next to the log.
            bossScreenShot = true;
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(Path.GetFullPath(logPath), $"boss-{role}.png"));
        }
        int summons = FindObjectsByType<EnemyStats>(FindObjectsSortMode.None).Count(e => !(e is BossStats) && !e.Dead && Vector3.Distance(e.transform.position, boss.transform.position) < 40f);
        return $"BOSS {boss.Name} stage={boss.FightStage} hp={boss.GetPoolShare(AttributeType.CurrentHitpoints):P0} of {boss.MaxHP:F0} dead={boss.Dead} " +
               $"bar={barShown} barIcons={(barShown ? ui.BossStatusIconsShown : 0)} telegraphsNow={TelegraphIndicator.Active.Count} telegraphsSeen={telegraphsSeen} creaturesNear={summons} " +
               $"player hp={(PlayerStats.Instance != null ? PlayerStats.Instance.GetAttribute(AttributeType.CurrentHitpoints) : 0f):F0} dead={(PlayerStats.Instance != null && PlayerStats.Instance.Dead)} timeScale={Time.timeScale}";
    }
    #endregion

    #region Notes
    private static readonly NotePlace AbilityNote = NotePlace.Village(0);
    private static readonly NotePlace SkillPointNote = NotePlace.BossArena(0);

    private static IEnumerator ReadNotes(NetworkManager nm)
    {
        if (role != "client")
        {
            // A game whose arena note happens to give a skill point: the players' own, so each must get it exactly once.
            int seed = 1;
            while (NoteLesson.Draw(seed, SkillPointNote, _ => false).Improvement != PartyImprovement.SkillPoints) seed++;
            GameSession.Begin(GameSession.NoSlot, Difficulty.Novice, new SessionSaveData { noteSeed = seed });
        }
        while (PlayerStats.Instance == null || PartyLessons.Instance == null || FindFirstObjectByType<LoreNote>() == null) yield return new WaitForSecondsRealtime(0.5f);
        if (role == "host")
            while (nm.ConnectedClientsIds.Count < 2) yield return new WaitForSecondsRealtime(0.5f);
        yield return new WaitForSecondsRealtime(6f);
        Log($"before reading: {NotesStatus()}");
        if (role != "client")
        {
            Read(AbilityNote);
            Read(AbilityNote); // Interact repeats while it is held
            // An element's notes, which every player gets knowledge from.
            foreach (NotePlace place in FindObjectsByType<LoreNote>(FindObjectsSortMode.None).Select(note => note.Place).Where(place => place.Element != Element.None).ToList())
                if (place.Kind == NotePlaceKind.ElementVillage || place.Element == WorldGenerator.Instance.Layout.Villages[0].Paths[0].Element)
                {
                    Read(place);
                    Log($"NOTES read {place.Kind} {place.Element} {place.Number}");
                }
        }
        if (role == "host") yield break;
        yield return new WaitForSecondsRealtime(6f);
        Read(SkillPointNote);
        yield return new WaitForSecondsRealtime(12f);
        Read(AbilityNote);
        Read(SkillPointNote);
        yield return new WaitForSecondsRealtime(3f);
        Log($"after reading both again: {NotesStatus()}");
        if (role == "offline") yield return ShowEveryNote();
    }

    // Every note written for the villages and the elements' rooms, whole in the dialogue box: a picture of each, and whether it fits the screen.
    private static IEnumerator ShowEveryNote()
    {
        List<string> notes = Lore_SO.Current.Villages.SelectMany(village => village.Notes).ToList();
        notes.AddRange(Resources.FindObjectsOfTypeAll<Biome_SO>().OrderBy(biome => biome.Element).SelectMany(biome => biome.VillageNotes.Concat(biome.Notes)));
        VisualElement root = UI_DocHandler.Instance.ui.rootVisualElement;
        while (UI_DocHandler.Instance.Dialogue.Speaker != null) yield return new WaitForSecondsRealtime(0.5f);
        object reader = new();
        string longestLesson = LoreNote.LessonText(new NoteLesson { Place = NotePlace.Room(Element.Electricity), Improvement = PartyImprovement.EtherEfficiency });
        // Said twice, it is simply there rather than written out.
        void Show(string text)
        {
            UI_DocHandler.Instance.Dialogue.SayLatest(reader, "A handwritten note", text);
            UI_DocHandler.Instance.Dialogue.SayLatest(reader, "A handwritten note", text);
        }
        for (int i = 0; i < notes.Count; i++)
        {
            // Measured with the longest lesson a note can end in; the picture shows it as it is written.
            Show(notes[i] + " " + longestLesson);
            yield return new WaitForSecondsRealtime(0.2f);
            Rect box = root.Q<VisualElement>("DialogueBox").worldBound;
            bool fits = box.yMin >= 0f && box.yMax <= root.worldBound.yMax;
            Log($"NOTES picture {i}: with a lesson, box {box.yMin:F0} to {box.yMax:F0} of {root.worldBound.yMax:F0}{(fits ? "" : " FAIL it does not fit the screen")}");
            Show(notes[i]);
            yield return new WaitForSecondsRealtime(0.3f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(Path.GetFullPath(logPath), $"note-{i:00}.png"));
            yield return new WaitForSecondsRealtime(0.2f);
        }
    }

    private static void Read(NotePlace place)
    {
        LoreNote note = FindObjectsByType<LoreNote>(FindObjectsSortMode.None).FirstOrDefault(n => n.Place.Equals(place));
        if (note == null) Log($"FAIL NOTES no note for {place.Kind} {place.Index}");
        else note.Interact(PlayerStats.Instance.gameObject);
    }

    private static string NotesStatus()
    {
        PlayerStats player = PlayerStats.Instance;
        string points = player == null ? "no player" : $"{player.Progression.SkillPoints} (lessons received {player.Progression.SkillPointLessonsReceived})";
        string abilities = player == null ? "" : string.Join(",", player.abilityHandler.Abilities.Select(a => a.Name));
        Label box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.ui.rootVisualElement?.Q<Label>("DialogueLine") : null;
        bool saying = UI_DocHandler.Instance != null && UI_DocHandler.Instance.Dialogue?.Speaker != null;
        string knowledge = AlchemyInventory.Local == null ? "" : AlchemyInventory.Local.GetElementalKnowlegdeString().Trim().Replace("\n", " | ");
        return $"NOTES knowledge=[{knowledge}] learned=[{PartyLessons.Describe().Trim().Replace("\r", "").Replace("\n", " | ")}] skillPoints={points} abilities=[{abilities}] box='{(saying ? box?.text : "")}'";
    }
    #endregion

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
        if (onward)
        {
            // The way onward is through the arena: its gate opens once its boss is defeated.
            Village home = FindObjectsByType<Village>(FindObjectsSortMode.None).First(v => v.Index == world.CurrentVillage);
            if (home.Boss != null && !home.Boss.Dead)
            {
                home.Boss.SetAttribute(AttributeType.CurrentHitpoints, 0f);
                Log($"TRAVEL host defeated the boss of village {world.CurrentVillage + 1}");
                yield return new WaitForSecondsRealtime(1f);
            }
        }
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

    // The way onward (by default the arena's gate, which travel starts from; with arena false the village's own gate
    // into the arena) or the way back of the village the party is in, if it has one.
    private static DoorHandler GateDoor(WorldGenerator world, bool onward, bool arena = true)
    {
        VillageLayout village = world.Layout.Villages[world.CurrentVillage];
        if (onward && !arena)
        {
            DoorHandler gate = Nearest(FindObjectsByType<DoorHandler>(FindObjectsSortMode.None), village.GatePosition);
            return gate != null && Vector3.Distance(gate.transform.position, village.GatePosition) < 5f ? gate : null;
        }
        if (onward ? world.CurrentVillage + 1 >= world.Layout.Villages.Count : !village.HasWayBack) return null;
        Vector3 gateway = world.GatewayCenter(onward);
        DoorHandler door = Nearest(FindObjectsByType<DoorHandler>(FindObjectsSortMode.None), gateway);
        return door != null && Vector3.Distance(door.transform.position, gateway) < 5f ? door : null;
    }
    #endregion

    private static T Nearest<T>(T[] candidates, Vector3 position) where T : Component =>
        candidates.OrderBy(c => Vector3.Distance(c.transform.position, position)).FirstOrDefault();

    private void Update() => worstFrame = Mathf.Max(worstFrame, Time.unscaledDeltaTime);

    private IEnumerator StatusLoop(NetworkManager nm)
    {
        int lastFrame = Time.frameCount;
        float lastTime = Time.realtimeSinceStartup;
        bool worldLogged = false;
        bool propsLogged = false;
        while (true)
        {
            yield return new WaitForSeconds(2f);
            Log($"FRAMES average={(Time.realtimeSinceStartup - lastTime) * 1000f / Mathf.Max(1, Time.frameCount - lastFrame):F1}ms worst={worstFrame * 1000f:F0}ms");
            lastFrame = Time.frameCount;
            lastTime = Time.realtimeSinceStartup;
            worstFrame = 0f;
            if (readNotes) Log(NotesStatus());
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
            if (!propsLogged && VillagerStats.All.Count > 0)
            {
                // The props are built by then (the villagers come after the static world).
                propsLogged = true;
                Log($"LINES villagers say: {string.Join(" | ", VillagerStats.All.Select(v => WorldGenerator.Instance.VillagerLineText(v.Line) ?? "(nothing)").OrderBy(line => line, System.StringComparer.Ordinal))}");
                Transform[] holders = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.EndsWith(" props")).OrderBy(t => t.name).ToArray();
                Log($"PROPS outside the walls: total={holders.Sum(h => h.childCount)} [{string.Join(" ", holders.Select(h => $"{h.name.Replace(' ', '_')}={h.childCount}"))}]");
            }
            DoorHandler[] doors = FindObjectsByType<DoorHandler>(FindObjectsSortMode.None);
            LootChest[] chests = FindObjectsByType<LootChest>(FindObjectsSortMode.None);
            int creatures = FindObjectsByType<NetworkCreature>(FindObjectsSortMode.None).Count(c => c.GetComponent<EnemyStats>() != null);
            IReadOnlyList<GuardStats> guards = GuardStats.All;
            Log(ToolStatus());
            Log($"GUARDS count={guards.Count} awake={guards.Count(g => g.GetComponent<AIStateHandler>().enabled)} onDuty={guards.Count(g => g.OnDuty)} " +
                $"down={guards.Count(g => g.Dead)} following={guards.Count(g => g.FollowedPlayer != null)}");
            // What the enemies here are after: cottages and villagers are targets as players are.
            AIStateHandler[] hunters = FindObjectsByType<EnemyStats>(FindObjectsSortMode.None).Select(e => e.GetComponent<AIStateHandler>()).Where(h => h != null && h.enabled).ToArray();
            IReadOnlyList<VillagerStats> villagers = VillagerStats.All;
            Log($"VILLAGERS count={villagers.Count} awake={villagers.Count(v => v.GetComponent<AIStateHandler>().enabled)} calm={villagers.Count(v => !v.Dead && v.Mood == VillagerMood.Calm)} " +
                $"fleeing={villagers.Count(v => !v.Dead && v.Mood == VillagerMood.Fleeing)} hiding={villagers.Count(v => !v.Dead && v.Mood == VillagerMood.Hiding)} dead={villagers.Count(v => v.Dead)} " +
                $"withLore={villagers.Count(v => WorldGenerator.Instance.VillagerLineText(v.Line) != null)} huntedBy={hunters.Count(h => h.target is VillagerStats)} {VillagerBars(villagers)}");
            IReadOnlyList<HouseStats> houses = HouseStats.All;
            float lowest = houses.Count == 0 ? 0f : houses.Min(h => h.GetAttribute(AttributeType.CurrentHitpoints) / h.GetAttribute(AttributeType.MaxHitpoints));
            Log($"HOUSES count={houses.Count} spawned={houses.Count(h => h.GetComponent<NetworkObject>().IsSpawned)} doorBroken={houses.Count(h => h.DoorBroken)} ruined={houses.Count(h => h.Dead)} lowestHP={lowest:P0} huntedBy={hunters.Count(h => h.target is HouseStats)}");
            if (bossFight) Log(BossStatus());
            Log($"WORLDSTATE village={world.CurrentVillage + 1} travelling={world.Travelling} doors={doors.Length} spawned={doors.Count(d => d.IsSpawned)} locked={doors.Count(d => d.Locked)} open={doors.Count(d => d.Open)} " +
                $"chests={chests.Length} spawned={chests.Count(c => c.IsSpawned)} opened={chests.Count(c => c.Opened)} enemies={creatures} hp:xp=[{string.Join(" ", FindObjectsByType<EnemyStats>(FindObjectsSortMode.None).Select(e => $"{e.MaxHP:F0}:{e.XP_OnDeath:F0}").Distinct().OrderBy(pair => pair))}] countdown='{StormCountdownText()}'");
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
