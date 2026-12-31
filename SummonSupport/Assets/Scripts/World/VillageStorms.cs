using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A village's storms: the creatures of one path at a time march down it on the village. When a storm is cleared,
/// a quiet countdown shows until the next one, which is bigger (BalanceSettings_SO.StormGrowth); with more players or a higher difficulty several paths can march at
/// once (BalanceSettings_SO.StormDirectionsAtOnce). While a storm marches the village is under attack (its guards
/// defend it). When the last storm is cleared the village's gates unlock: the way on, and in later villages the way back.
/// The host runs the storms; the countdown is shared, so every player sees it. Once every player has said they are ready (at an alchemy bench) the
/// countdown drops to a few seconds (BalanceSettings_SO.StormAllReadyCountdown). Shortly before a storm, and when everyone is
/// ready, the players, minions and guards get their power back (BalanceSettings_SO.StormPowerRestore).
/// </summary>
public class VillageStorms : NetworkBehaviour
{
    private static readonly string[] DirectionNames = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };

    [SerializeField] private EnemySpawnHandler spawner;
    [Tooltip("Plays on everyone whose power is restored before a storm: the effect of abilities that give power.")]
    [SerializeField] private GameObject powerRestoreEffect;

    /// <summary>The level's storms; null where there are none (the tutorial).</summary>
    public static VillageStorms Instance { get; private set; }

    /// <summary>Raised on every machine when a storm starts marching, and when it is cleared.</summary>
    public static event System.Action StormStarted;
    public static event System.Action StormEnded;
    private bool marching; // host or offline

    // When the next storm marches (server time; negative: no storm is coming), and from which directions (a bit each).
    private readonly NetworkVariable<double> sharedCountdownEnd = new(-1);
    private readonly NetworkVariable<int> sharedNextDirections = new();
    // How many players have said they are ready for it, of how many there are.
    private readonly NetworkVariable<Vector2Int> sharedReady = new();
    // The same, offline.
    private double countdownEnd = -1;
    private int nextDirections;
    private Vector2Int ready;
    // Host or offline: the players ready for the coming storm (offline, the one player is 0).
    private readonly HashSet<ulong> readyClients = new();
    private bool powerRestored; // host or offline: for the coming storm

    private int shownSeconds = -1; // the countdown on screen, so its text is only rebuilt once a second
    private Vector2Int shownReady;
    private Coroutine running; // host or offline: the storms of the village the party is in
    private List<Storm> current;
    private Village currentVillage;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    private double Now => IsSpawned ? NetworkManager.ServerTime.Time : Time.timeAsDouble;
    private double CountdownEnd => IsSpawned ? sharedCountdownEnd.Value : countdownEnd;
    private int NextDirections => IsSpawned ? sharedNextDirections.Value : nextDirections;
    private Vector2Int Ready => IsSpawned ? sharedReady.Value : ready;

    /// <summary>Whether a storm is coming, so players can say they are ready for it.</summary>
    public bool CountingDown => CountdownEnd >= 0;

    void Awake() => Instance = this;

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    /// <summary>A path's storm: where it gathers and the direction it comes from.</summary>
    public struct Storm
    {
        public SpawnLocationInfo Point;
        public int Direction;
    }

    /// <summary>Host or offline: starts the village's storms; its gates unlock when all are cleared.</summary>
    public void Begin(Village village, List<Storm> storms)
    {
        current = storms;
        currentVillage = village;
        running = StartCoroutine(RunStorms(village, storms));
    }

    /// <summary>
    /// Host or offline, for testing: ends the running storms at once, as if cleared. Their creatures are removed and
    /// the gates unlock.
    /// </summary>
    public void EndStorms()
    {
        if (running == null) return;
        StopCoroutine(running);
        spawner.StopSpawning();
        foreach (Storm storm in current) storm.Point.RemoveCreatures();
        SetCountdown(-1, 0);
        if (marching) SetMarching(currentVillage, false);
        OpenGates(currentVillage);
    }

    private IEnumerator RunStorms(Village village, List<Storm> storms)
    {
        List<Storm> waiting = new(storms);
        for (int i = waiting.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (waiting[i], waiting[j]) = (waiting[j], waiting[i]);
        }

        float delay = Balance.FirstStormDelay;
        int stormsBefore = 0;
        List<Storm> next = new();
        while (waiting.Count > 0)
        {
            int atOnce = Mathf.Min(waiting.Count, Balance.StormDirectionsAtOnce(PlayerCount, spawner.CurrentDifficulty));
            next.Clear();
            next.AddRange(waiting.GetRange(0, atOnce));
            waiting.RemoveRange(0, atOnce);

            int directions = 0;
            foreach (Storm storm in next) directions |= 1 << storm.Direction;
            SetCountdown(Now + delay, directions);
            yield return new WaitUntil(() => Now >= CountdownEnd); // All ready brings it forward

            SetCountdown(-1, 0);
            SetMarching(village, true);
            int fewer = Balance.StormEase(spawner.CurrentDifficulty, stormsBefore, village.Index);
            foreach (Storm storm in next)
            {
                storm.Point.ExtraPerWave = Balance.StormGrowth(stormsBefore, village.Index) - fewer;
                storm.Point.ExtraWaves = FormulaHooks.ExtraWaves(storm.Point.PreferedElement);
                storm.Point.Vanguard = Mathf.Max(0, Balance.StormVanguard - fewer);
                spawner.SpawnEnemies(storm.Point);
            }
            stormsBefore++;
            yield return new WaitUntil(() => next.TrueForAll(storm => storm.Point.Cleared));
            SetMarching(village, false);
            delay = Balance.StormCountdown;
        }

        OpenGates(village);
    }

    // Host or offline: a storm starts or is over, for the village and for everyone.
    private void SetMarching(Village village, bool march)
    {
        marching = march;
        village.SetStormMarching(march);
        if (IsSpawned) AnnounceStormRpc(march);
        else AnnounceStorm(march);
    }

    [Rpc(SendTo.Everyone)]
    private void AnnounceStormRpc(bool started) => AnnounceStorm(started);

    private static void AnnounceStorm(bool started)
    {
        if (started)
        {
            StormStarted?.Invoke();
            return;
        }
        StormEnded?.Invoke();
        FormulaOffers.Earn(FormulaSource.Storm);
    }

    private void OpenGates(Village village)
    {
        running = null;
        village.GateOnward.SetLocked(false);
        if (village.GateBack != null) village.GateBack.SetLocked(false);
        if (IsSpawned) AnnounceGatesOpenRpc();
        else AnnounceGatesOpen();
    }

    private static int PlayerCount => NetworkSession.IsOnline ? NetworkManager.Singleton.ConnectedClientsIds.Count : 1;

    // A new countdown (or none) starts with nobody ready.
    private void SetCountdown(double end, int directions)
    {
        readyClients.Clear();
        SetReady(0);
        powerRestored = false;
        countdownEnd = end;
        nextDirections = directions;
        if (!IsSpawned) return;
        sharedCountdownEnd.Value = end;
        sharedNextDirections.Value = directions;
    }

    /// <summary>The local player says they are ready for the coming storm ("All ready", at an alchemy bench).</summary>
    public void ReadyUp()
    {
        if (IsSpawned) ReadyRpc();
        else MarkReady(0);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ReadyRpc(RpcParams rpcParams = default) => MarkReady(rpcParams.Receive.SenderClientId);

    // Host or offline: once every player is ready, the storm comes in a few seconds.
    private void MarkReady(ulong clientId)
    {
        if (!CountingDown) return;
        readyClients.Add(clientId);
        CountReady();
    }

    private void CountReady()
    {
        int readyPlayers = 0;
        if (NetworkSession.IsOnline)
        {
            foreach (ulong connected in NetworkManager.Singleton.ConnectedClientsIds)
                if (readyClients.Contains(connected)) readyPlayers++;
        }
        else readyPlayers = readyClients.Count;
        SetReady(readyPlayers);
        if (readyPlayers == 0 || readyPlayers < PlayerCount) return;
        double soon = Now + Balance.StormAllReadyCountdown;
        if (soon >= CountdownEnd) return;
        countdownEnd = soon;
        if (IsSpawned) sharedCountdownEnd.Value = soon;
        RestorePower();
    }

    // Host or offline: everyone defending the village gets power back for the coming storm. The fallen don't.
    private void RestorePower()
    {
        powerRestored = true;
        if (Balance.StormPowerRestore <= 0f) return;
        foreach (LivingBeing defender in Defenders())
            CombatStatHandler.Restore(defender, AttributeType.CurrentPower, defender.GetAttribute(AttributeType.MaxPower) * Balance.StormPowerRestore);
        if (IsSpawned) ShowPowerRestoredRpc();
        else ShowPowerRestored();
    }

    [Rpc(SendTo.Everyone)]
    private void ShowPowerRestoredRpc() => ShowPowerRestored();

    private void ShowPowerRestored()
    {
        foreach (LivingBeing defender in Defenders())
        {
            AbilityVfx.PlayPrefab(powerRestoreEffect, defender.transform.position, Quaternion.identity, defender.transform);
            AbilityVfx.PowerRestored(defender.transform);
        }
    }

    // The living players, minions and guards.
    private static IEnumerable<LivingBeing> Defenders()
    {
        foreach (LivingBeing being in FindObjectsByType<LivingBeing>(FindObjectsSortMode.None))
            if (!being.Dead && being is (PlayerStats or MinionStats or GuardStats)) yield return being;
    }

    private void SetReady(int readyPlayers)
    {
        ready = new Vector2Int(readyPlayers, PlayerCount);
        if (IsSpawned && IsServer) sharedReady.Value = ready;
    }

    [Rpc(SendTo.Everyone)]
    private void AnnounceGatesOpenRpc() => AnnounceGatesOpen();

    private void AnnounceGatesOpen() => FloatingInfoHandler.Instance.DisplayGoldenLetters("The storms are over. The village gates are open.", 4f);

    void Update()
    {
        // Someone joined or left: a player who left is not waited for.
        if (NetworkSession.IsAuthority && CountingDown && Ready.y != PlayerCount) CountReady();
        if (NetworkSession.IsAuthority && CountingDown && !powerRestored && CountdownEnd - Now <= Balance.StormPowerRestoreCountdown) RestorePower();
        if (PlayerUIHandler.Instance == null) return;
        int seconds = CountdownEnd < 0 ? -1 : Mathf.Max(0, Mathf.CeilToInt((float)(CountdownEnd - Now)));
        if (seconds == shownSeconds && Ready == shownReady) return;
        shownSeconds = seconds;
        shownReady = Ready;
        string readyText = shownReady.x > 0 && shownReady.x < shownReady.y ? $" ({shownReady.x}/{shownReady.y} ready)" : "";
        PlayerUIHandler.Instance.ShowStormCountdown(seconds < 0 ? null : $"Storm from the {DirectionText(NextDirections)} in {seconds}{readyText}");
    }

    private static string DirectionText(int directions)
    {
        List<string> names = new();
        for (int d = 0; d < DirectionNames.Length; d++)
            if ((directions & (1 << d)) != 0) names.Add(DirectionNames[d]);
        return string.Join(" and ", names);
    }
}
