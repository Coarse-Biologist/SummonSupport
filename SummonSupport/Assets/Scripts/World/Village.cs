using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One village as it lives in the game, on the host (offline, on the one machine): its gates, its guards, its cottages
/// and villagers, the boss in the arena behind its gate, and whether it is under attack. WorldGenerator makes it on the party's first visit and keeps it for the rest of the game, also
/// while the village's ground is hidden or destroyed, so the village is found as it was left. It stands at the
/// village's centre, which is also the point its storms march on.
///
/// The village is under attack while one of its storms marches (VillageStorms) or while a hostile is inside it. Its
/// guards and villagers hear when that starts and when it ends (GuardStats.OnVillageAlarm, VillagerStats.OnVillageAlarm):
/// the guards defend it, the villagers hide in its cottages.
///
/// While the party is in another village this one sleeps: its guards go back to their posts, its villagers home, its
/// boss to its arena's centre, whole again, and they stop (SetAwake), as the village's NavMesh is gone meanwhile. The
/// creatures roaming its paths (from its storms and their return trips, see AddPathSpawn) are gone.
///
/// The gate onward leads into the boss arena; the arena's own gate, on its far side, opens once the boss is defeated,
/// and the party travels on from behind it.
/// </summary>
public class Village : MonoBehaviour
{
    private const float AlarmCheckInterval = 0.5f;

    public int Index { get; private set; }
    public float Radius { get; private set; }
    public Vector3 Center => transform.position;
    /// <summary>The gate into the boss arena, on the way to the next village. Opens when the storms are cleared.</summary>
    public DoorHandler GateOnward { get; private set; }
    /// <summary>The gate out of the boss arena, on to the next village; none in the last village. Opens when the boss is defeated.</summary>
    public DoorHandler ArenaGate { get; private set; }
    /// <summary>The boss in its arena; null once it is defeated and gone, or if the village has none.</summary>
    public BossStats Boss { get; private set; }
    /// <summary>Whether its boss has been defeated (or it has none), so the way on is open.</summary>
    public bool BossBeaten { get; private set; }
    /// <summary>The gate back to the previous village; none in the first.</summary>
    public DoorHandler GateBack { get; private set; }
    public IReadOnlyList<GuardStats> Guards => guards;
    public IReadOnlyList<HouseStats> Houses => houses;
    /// <summary>Its villagers, living or lying dead; the dead are gone after a while (VillagerStats).</summary>
    public IReadOnlyList<VillagerStats> Villagers => villagers;
    /// <summary>Whether one of its storms marches or a hostile is inside it.</summary>
    public bool UnderAttack { get; private set; }
    /// <summary>Whether the party is here, so the village's inhabitants are up and about.</summary>
    public bool IsAwake { get; private set; }

    private readonly List<GuardStats> guards = new();
    private readonly List<HouseStats> houses = new();
    private readonly List<VillagerStats> villagers = new();
    private readonly List<SpawnLocationInfo> pathSpawns = new();
    private bool stormMarching;
    private Func<float> alarmTick;
    // Shared by every village: only one is awake at a time, and searches run on the main thread. Grows when a search fills it.
    private static Collider[] overlapBuffer = new Collider[64];

    private void Awake()
    {
        alarmTick = AlarmTick;
    }

    private void OnDestroy()
    {
        TickManager.Cancel(alarmTick);
    }

    public void SetUp(VillageLayout layout, DoorHandler gateOnward, DoorHandler gateBack)
    {
        Index = layout.Index;
        Radius = layout.Radius;
        GateOnward = gateOnward;
        GateBack = gateBack;
    }

    /// <summary>The arena behind its gate: its boss and the gate out of it (null in the last village, where the way ends).</summary>
    public void SetUpArena(BossStats boss, DoorHandler arenaGate)
    {
        Boss = boss;
        ArenaGate = arenaGate;
        BossBeaten = boss == null;
        if (arenaGate != null) arenaGate.SetLocked(!BossBeaten);
    }

    /// <summary>Its boss was defeated: the arena's gate opens.</summary>
    public void BossDefeated()
    {
        BossBeaten = true;
        if (ArenaGate != null) ArenaGate.SetLocked(false);
    }

    public void AddGuard(GuardStats guard)
    {
        if (guard != null && !guards.Contains(guard)) guards.Add(guard);
    }

    public void AddHouse(HouseStats house)
    {
        if (house != null && !houses.Contains(house)) houses.Add(house);
    }

    public void AddVillager(VillagerStats villager)
    {
        if (villager != null && !villagers.Contains(villager)) villagers.Add(villager);
    }

    /// <summary>A spawn point on one of its paths: what it spawned is removed when the party leaves the village.</summary>
    public void AddPathSpawn(SpawnLocationInfo point)
    {
        if (point != null && !pathSpawns.Contains(point)) pathSpawns.Add(point);
    }

    /// <summary>A dead villager's body is gone.</summary>
    public void RemoveVillager(VillagerStats villager) => villagers.Remove(villager);

    /// <summary>The cottage nearest to a position that still shelters villagers (its door holds), or null if none does.</summary>
    public HouseStats NearestShelter(Vector3 position)
    {
        HouseStats nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (HouseStats house in houses)
        {
            if (house == null || !house.Shelters) continue;
            float distance = (house.Entrance - position).sqrMagnitude;
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = house;
        }
        return nearest;
    }

    /// <summary>Whether a position is inside the village, or at most <paramref name="margin"/> beyond its edge (heights aside).</summary>
    public bool Contains(Vector3 position, float margin = 0f)
    {
        Vector3 offset = position - Center;
        offset.y = 0f;
        float reach = Radius + margin;
        return offset.sqrMagnitude <= reach * reach;
    }

    /// <summary>VillageStorms: one of the village's storms started (true) or finished (false) marching.</summary>
    public void SetStormMarching(bool marching)
    {
        stormMarching = marching;
        CheckAlarm();
    }

    /// <summary>
    /// The party arrived (true) or left (false). Leaving, the guards stop going with anyone and are back at their posts
    /// at once, the villagers back home, and they all stop thinking and moving; arriving, they wake up there.
    /// </summary>
    public void SetAwake(bool awake)
    {
        if (awake == IsAwake) return;
        IsAwake = awake;
        foreach (GuardStats guard in guards)
        {
            if (guard == null) continue;
            if (!awake) guard.ReturnToPost();
            guard.GetComponent<AIStateHandler>().SetAsleep(!awake);
        }
        foreach (VillagerStats villager in villagers)
        {
            if (villager == null || villager.Dead) continue;
            if (!awake) villager.ReturnHome();
            villager.GetComponent<AIStateHandler>().SetAsleep(!awake);
        }
        if (Boss != null && !Boss.Dead)
        {
            if (!awake) Boss.ReturnToArena();
            Boss.GetComponent<AIStateHandler>().SetAsleep(!awake);
        }
        if (!awake)
            foreach (SpawnLocationInfo point in pathSpawns)
                if (point != null) point.RemoveCreatures(); // a storm point goes with its village's ground, once forgotten

        if (awake)
        {
            CheckAlarm();
            TickManager.Schedule(alarmTick, AlarmCheckInterval);
        }
        else TickManager.Cancel(alarmTick);
    }

    private float AlarmTick()
    {
        CheckAlarm();
        return AlarmCheckInterval;
    }

    private void CheckAlarm()
    {
        bool underAttack = stormMarching || HostileInside();
        if (underAttack == UnderAttack) return;
        UnderAttack = underAttack;
        foreach (GuardStats guard in guards)
            if (guard != null) guard.OnVillageAlarm(underAttack);
        foreach (VillagerStats villager in villagers)
            if (villager != null) villager.OnVillageAlarm(underAttack);
    }

    // A living being hostile to the village's people (one on the enemies' side) inside the village.
    private bool HostileInside()
    {
        int hits = Physics.OverlapSphereNonAlloc(Center, Radius, overlapBuffer, Targeting.LivingBeingMask, QueryTriggerInteraction.Ignore);
        while (hits == overlapBuffer.Length) // full: there may be more, so search again with room for them
        {
            overlapBuffer = new Collider[overlapBuffer.Length * 2];
            hits = Physics.OverlapSphereNonAlloc(Center, Radius, overlapBuffer, Targeting.LivingBeingMask, QueryTriggerInteraction.Ignore);
        }
        for (int i = 0; i < hits; i++)
        {
            if (overlapBuffer[i].TryGetComponent(out LivingBeing being) && !being.Dead
                && Relationships.Between(CharacterTag.Guard, being.CharacterTag) == Relation.Hostile && Contains(being.transform.position))
                return true;
        }
        return false;
    }
}
