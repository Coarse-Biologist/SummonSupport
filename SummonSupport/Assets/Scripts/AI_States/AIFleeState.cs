using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A villager running from the village's enemies (see VillagerStats). It runs to its own cottage, or to the nearest one
/// whose door still holds, and hides inside. With no cottage left to shelter it, it runs away from the hostile it sees,
/// or, seeing none, to the village's centre, where its guards stand.
///
/// A hiding villager waits: AIPeacefulState keeps looking out for it. It comes out once the village is safe and no
/// hostile has been in sight for a while (VillagerStats.MayComeOut), or when its cottage's door gives way (HouseStats),
/// and goes back to the peaceful state once nothing threatens it.
/// </summary>
public class AIFleeState : AIState
{
    private const float ShelterReach = 1.5f; // how close to a cottage's entrance a villager gets in
    private const float FleeSpotSearch = 4f;

    private AIStateHandler stateHandler;
    private AIPeacefulState peaceState;
    private VillagerStats villager;

    void Start()
    {
        if (!NetworkSession.IsAuthority)
        {
            enabled = false;
            return;
        }
        stateHandler = GetComponent<AIStateHandler>();
        peaceState = GetComponent<AIPeacefulState>();
        villager = GetComponent<VillagerStats>();
    }

    public override AIState RunCurrentState()
    {
        if (villager == null) return peaceState;
        if (villager.Mood == VillagerMood.Hiding)
        {
            if (peaceState.SeesHostile) villager.PutOffComingOut();
            else if (villager.MayComeOut) villager.ComeOut();
            return this;
        }

        if (!peaceState.SeesHostile && !villager.Alarmed) return peaceState; // nothing threatens it: it calms down there
        villager.SetMood(VillagerMood.Fleeing);
        if (stateHandler.StuckInAbilityAnimation || !stateHandler.navAgent.enabled) return this;

        HouseStats shelter = villager.House != null && villager.House.Shelters ? villager.House
            : villager.Home != null ? villager.Home.NearestShelter(transform.position) : null;
        if (shelter != null) RunFor(shelter);
        else RunAway();
        return this;
    }

    // To the cottage's door, and in.
    private void RunFor(HouseStats shelter)
    {
        Vector3 offset = shelter.Entrance - transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude <= ShelterReach * ShelterReach)
        {
            stateHandler.navAgent.ResetPath();
            villager.Hide(shelter);
            return;
        }
        Run(shelter.Entrance);
    }

    // Away from the hostile in sight; seeing none, to the village's centre.
    private void RunAway()
    {
        Vector3 destination;
        if (peaceState.SeesHostile && stateHandler.target != null)
        {
            Vector3 away = transform.position - stateHandler.target.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            destination = transform.position + away.normalized * BalanceSettings_SO.Current.VillagerFleeDistance;
        }
        else if (villager.Home != null) destination = villager.Home.Center;
        else return;

        if (NavMesh.SamplePosition(destination, out NavMeshHit hit, FleeSpotSearch, NavMesh.AllAreas)) Run(hit.position);
    }

    private void Run(Vector3 destination)
    {
        stateHandler.navAgent.SetDestination(destination);
        stateHandler.anim.ChangeAnimation("Run", .2f);
    }
}
