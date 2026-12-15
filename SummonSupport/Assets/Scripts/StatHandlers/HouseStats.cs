using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A villager's cottage: a building on the villagers' side that enemies can wreck, and where villagers hide from them
/// (see VillagerStats). It is a LivingBeing, so enemies pick it as a target, hit it with their abilities and see it
/// fall like any other being; it has no abilities and never moves.
///
/// Its hitpoints are its door's and its own together (balance settings, Village: villagers):
/// - the door gives way first, once the cottage has lost the door's share (BalanceSettings_SO.HouseDoorShare). The
///   villagers hiding inside run out, and nobody hides in it any more;
/// - at 0 hitpoints the cottage collapses into a ruin, which stays (and blocks the way, as the cottage did).
/// Enemies are drawn to a cottage with villagers in it (ShelterTargetWeight) more than to an empty one.
///
/// The host (or single player) runs it. Clients get its hitpoints, and so whether the door is broken, through
/// NetworkCreature, and see it collapse when the host shares its death (LivingBeing.RemainsWhenDead).
/// </summary>
public class HouseStats : LivingBeing
{
    // The collapsed cottage's hitbox, as a share of the standing one's height.
    private const float RuinHeight = 0.3f;

    private static readonly List<HouseStats> all = new();
    /// <summary>Every cottage on this machine.</summary>
    public static IReadOnlyList<HouseStats> All => all;

    [Tooltip("The door, hidden once it is broken.")]
    [SerializeField] private GameObject door;
    [Tooltip("The standing cottage, hidden once it collapses.")]
    [SerializeField] private GameObject intact;
    [Tooltip("The ruin, shown once the cottage collapses.")]
    [SerializeField] private GameObject ruin;
    [Tooltip("In front of the door: where villagers go in and come out.")]
    [SerializeField] private Transform entrance;

    /// <summary>Host or offline: the village the cottage stands in.</summary>
    public Village Home { get; private set; }
    /// <summary>Where villagers go in and come out, in front of the door.</summary>
    public Vector3 Entrance => entrance != null ? entrance.position : transform.position;
    /// <summary>Host or offline: the villagers hiding inside.</summary>
    public IReadOnlyList<VillagerStats> Occupants => occupants;

    private readonly List<VillagerStats> occupants = new();
    private BoxCollider body;
    private Vector3 standingSize, standingCenter;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    /// <summary>Whether its door is broken (or the whole cottage is down), so it shelters nobody.</summary>
    public bool DoorBroken => Dead || GetAttribute(AttributeType.CurrentHitpoints) <= GetAttribute(AttributeType.MaxHitpoints) * (1f - Balance.HouseDoorShare);

    /// <summary>Whether villagers can hide in it: its door still holds.</summary>
    public bool Shelters => !DoorBroken;

    /// <summary>Host or offline: how likely an enemy is to pick it as its target, against a player at the same distance.</summary>
    public float TargetWeight => occupants.Count > 0 ? Balance.ShelterTargetWeight : Balance.EmptyHouseTargetWeight;

    protected override bool UsesAbilities => false;
    public override bool RemainsWhenDead => true;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<BoxCollider>();
        if (body != null)
        {
            standingSize = body.size;
            standingCenter = body.center;
        }
        ResourceChanged += OnResourceChanged;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        all.Add(this);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        all.Remove(this);
    }

    /// <summary>
    /// Host or offline, before it is spawned: puts the cottage in its village, with the balance settings' hitpoints at
    /// the level of its village's cottages.
    /// </summary>
    public void Configure(Village home)
    {
        Home = home;
        SetName("Cottage");
        int level = Balance.HouseLevel(home.Index);
        SetAttribute(AttributeType.MaxHitpoints, EnemySpawnHandler.ScaledMaxHitpoints(Balance.HouseHitpoints + Balance.HouseDoorHitpoints, level));
        RestoreResources();
        SetBaseRegeneration(AttributeType.CurrentHitpoints, 0f);
        SetBaseRegeneration(AttributeType.CurrentPower, 0f);
        foreach (PhysicalType physical in System.Enum.GetValues(typeof(PhysicalType)))
            SetPhysicalResist(physical, Balance.HousePhysicalResistance);
    }

    #region Sheltering (host or offline)
    /// <summary>A villager went in to hide.</summary>
    public void TakeIn(VillagerStats villager)
    {
        if (!occupants.Contains(villager)) occupants.Add(villager);
    }

    /// <summary>A villager came out (or died).</summary>
    public void Release(VillagerStats villager)
    {
        occupants.Remove(villager);
    }

    // The door gave way or the cottage collapsed: everyone hiding inside runs out.
    private void TurnOutOccupants()
    {
        for (int i = occupants.Count - 1; i >= 0; i--)
            if (occupants[i] != null) occupants[i].ComeOut();
        occupants.Clear();
    }
    #endregion

    #region Damage and collapse
    // Every machine: the hitpoints say whether the door still stands. The host also turns the villagers out when it breaks.
    private void OnResourceChanged(LivingBeing being, AttributeType attribute)
    {
        if (attribute != AttributeType.CurrentHitpoints && attribute != AttributeType.MaxHitpoints) return;
        RefreshLook();
        if (NetworkSession.IsAuthority && DoorBroken && occupants.Count > 0) TurnOutOccupants();
    }

    /// <summary>The cottage collapses into a ruin, which stays where it stood.</summary>
    public override void Die()
    {
        if (Dead) return;
        Dead = true;
        if (body != null)
        {
            body.size = new Vector3(standingSize.x, standingSize.y * RuinHeight, standingSize.z);
            body.center = standingCenter - new Vector3(0f, standingSize.y * (1f - RuinHeight) * 0.5f, 0f);
        }
        RefreshLook();
        if (NetworkSession.IsAuthority) TurnOutOccupants();
    }

    private void RefreshLook()
    {
        if (door != null) door.SetActive(!DoorBroken);
        if (intact != null) intact.SetActive(!Dead);
        if (ruin != null) ruin.SetActive(Dead);
    }
    #endregion
}
