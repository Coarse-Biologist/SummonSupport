using System.Collections.Generic;
using System.Linq;
using SummonSupportEvents;
using UnityEngine;

/// <summary>
/// Drops loot when an enemy is defeated, or an elemental room's chest is opened (LootChest).
///
/// Online, the host rolls the drops and every machine shows them (see NetworkCreature.ShareDefeatLoot and LootChest). Each drop
/// has an id that is the same on every machine. Any player can pick one up: their machine asks the host
/// (NetworkPlayer.RequestLoot), the host gives it to the first player who asks, and every machine then removes
/// it and adds it to its own player's inventory (<see cref="CollectLoot"/>).
/// Knowledge from a defeat is rolled by each player for themselves.
///
/// Loot near the local player flies to them (see the Pull region); alchemy tools stay where they stand.
/// </summary>
public class LootSpawnHandler : MonoBehaviour
{
    public static LootSpawnHandler Instance { get; private set; }

    [field: SerializeField] GameObject FaintEtherPrefab;
    [field: SerializeField] GameObject PowerfulEtherPrefab;
    [field: SerializeField] GameObject IntenseEtherPrefab;
    [field: SerializeField] GameObject[] OrganPrefabs = new GameObject[3];

    #region Cores
    [field: SerializeField] GameObject CorePrefab;


    #endregion
    // Drop chances, tiers and values are in the balance settings (BalanceSettings_SO).
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    // Loot prefabs by the index sent over the network: ethers, then organs, then the core.
    private GameObject[] lootPrefabs;
    private const int FirstOrganIndex = 3;
    private const float ToolDropDistance = 3f; // past the scattered loot (1.5 m) and its size
    private const float ToolDropSpacing = 1.5f;

    private uint nextLootId;
    private readonly Dictionary<uint, GameObject> lootById = new();
    private readonly Dictionary<GameObject, uint> idByLoot = new();

    // Loot on the ground that can be pulled, and loot on its way to the player.
    private readonly List<(Transform loot, float pullableFrom)> lyingLoot = new();
    private readonly List<(Transform loot, float speed)> flyingLoot = new();
    private float nextPullCheck;
    private const float PullCheckInterval = 0.1f;
    private const float PullAcceleration = 25f; // metres per second, per second

    void Awake()
    {
        if (Instance == null) Instance = this;

        List<GameObject> prefabs = new() { FaintEtherPrefab, PowerfulEtherPrefab, IntenseEtherPrefab };
        prefabs.AddRange(OrganPrefabs);
        prefabs.Add(CorePrefab);
        lootPrefabs = prefabs.ToArray();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable()
    {
        EventDeclarer.EnemyDefeated?.AddListener(DecideDropLoot);
    }
    void OnDisable()
    {
        EventDeclarer.EnemyDefeated?.RemoveListener(DecideDropLoot);
    }

    void Update()
    {
        PlayerStats player = PlayerStats.Instance;
        if (player == null) return;
        if (lyingLoot.Count > 0 && Time.time >= nextPullCheck)
        {
            nextPullCheck = Time.time + PullCheckInterval;
            if (!player.Dead) PullNearbyLoot(player.transform.position);
        }
        if (flyingLoot.Count > 0) MoveFlyingLoot(player);
    }

    #region Pull
    // One loop for all loot, rather than an Update or physics query each: distances are checked a few times a second, and only
    // loot on its way moves every frame. Online each machine pulls the loot it shows to its own player, without telling the
    // others; touching it asks the host for it as always (LootHandler).

    private void PullNearbyLoot(Vector3 playerPosition)
    {
        float radius = Balance.LootPullRadius;
        for (int i = lyingLoot.Count - 1; i >= 0; i--)
        {
            (Transform loot, float pullableFrom) = lyingLoot[i];
            if (loot != null) // null once picked up
            {
                if (Time.time < pullableFrom || (loot.position - playerPosition).sqrMagnitude > radius * radius) continue;
                StopPhysics(loot);
                flyingLoot.Add((loot, 0f));
            }
            RemoveUnordered(lyingLoot, i);
        }
    }

    // It flies through walls and creatures; its trigger stays, which is what the player picks it up by.
    private static void StopPhysics(Transform loot)
    {
        if (loot.TryGetComponent(out Rigidbody body)) body.isKinematic = true;
        foreach (Collider solid in loot.GetComponents<Collider>())
            if (!solid.isTrigger) solid.enabled = false;
    }

    private void MoveFlyingLoot(PlayerStats player)
    {
        Vector3 target = player.transform.position;
        Vector3 playerVelocity = Vector3.zero;
        if (player.TryGetComponent(out Rigidbody playerBody))
        {
            playerVelocity = playerBody.linearVelocity;
            playerBody.WakeUp(); // a player standing still falls asleep, and physics may then miss an ether (it has no Rigidbody) reaching them
        }
        for (int i = flyingLoot.Count - 1; i >= 0; i--)
        {
            (Transform loot, float speed) = flyingLoot[i];
            if (loot == null)
            {
                RemoveUnordered(flyingLoot, i);
                continue;
            }
            speed = Mathf.Min(speed + PullAcceleration * Time.deltaTime, Balance.LootPullSpeed);
            flyingLoot[i] = (loot, speed);
            // Whatever speed the player runs or dashes away with is added, so loot can't be outrun.
            float fleeing = Mathf.Max(0f, Vector3.Dot(playerVelocity, (target - loot.position).normalized));
            loot.position = Vector3.MoveTowards(loot.position, target, (speed + fleeing) * Time.deltaTime);
        }
    }

    // The last one takes its place, so the rest needn't move up.
    private static void RemoveUnordered<T>(List<T> list, int index)
    {
        list[index] = list[^1];
        list.RemoveAt(list.Count - 1);
    }
    #endregion

    private void DecideDropLoot(EnemyStats enemyStats)
    {
        // Enemies are only defeated on the host (or offline), so this is where drops are decided.
        if (!NetworkSession.IsAuthority) return;

        Element strongestElement = enemyStats.GetHighestAffinity(out float value);
        // A boss leaves a hoard (balance settings: Bosses); other enemies one drop.
        int rolls = enemyStats is BossStats ? BalanceSettings_SO.Current.BossLootDrops : 1;
        LootDropData[] drops = DropLoot(enemyStats.transform.position, strongestElement, value, enemyStats.MaxHP, enemyStats.MaxPower, rolls);

        if (NetworkSession.IsOnline && enemyStats.TryGetComponent(out NetworkCreature networkCreature))
            networkCreature.ShareDefeatLoot(strongestElement, value, drops);
    }

    /// <summary>
    /// Host side: rolls <paramref name="rolls"/> times what a creature of this element and strength drops, spawns it
    /// around <paramref name="position"/> and rolls this player's knowledge. Returns the drops, for the caller to share
    /// with the other machines (which then call <see cref="ApplyRemoteLoot"/>).
    /// </summary>
    public LootDropData[] DropLoot(Vector3 position, Element element, float affinity, float maxHP, float maxPower, int rolls)
    {
        List<LootDropData> drops = new();
        for (int i = 0; i < rolls; i++)
        {
            Vector2 scatter = rolls > 1 ? Random.insideUnitCircle * 1.5f : Vector2.zero;
            RollDrops(drops, position + new Vector3(scatter.x, 0f, scatter.y), element, affinity, maxHP, maxPower);
        }
        LootDropData[] dropArray = drops.ToArray();
        RollKnowledge(element, affinity);
        SpawnDrops(dropArray);
        return dropArray;
    }

    /// <summary>Client side: shows loot the host dropped (an enemy's or a chest's), and rolls this player's knowledge.</summary>
    public void ApplyRemoteLoot(Element element, float affinityValue, LootDropData[] drops)
    {
        RollKnowledge(element, affinityValue);
        SpawnDrops(drops);
    }

    /// <summary>
    /// Host side: stands up to <paramref name="count"/> alchemy tools on either side of <paramref name="position"/> (along
    /// <paramref name="sideways"/>), clear of the loot dropped there. They stay at that height, without physics: a village's
    /// ground is gone while the party is in another, and they would fall. They are picked at
    /// random from those the host's player doesn't know and that don't wait to be found already. Online, once that player
    /// knows them all, any tool can drop: others in the party may still lack it. Returns the drops, for the caller to share.
    /// </summary>
    public LootDropData[] DropTools(Vector3 position, Vector3 sideways, int count)
    {
        HashSet<AlchemyTool> lyingAbout = new();
        foreach (GameObject loot in lootById.Values)
            if (loot != null && loot.TryGetComponent(out LootableTool lying)) lyingAbout.Add(lying.tool);

        List<AlchemyTool> unknown = new();
        List<AlchemyTool> known = new();
        foreach (AlchemyTool tool in (AlchemyTool[])System.Enum.GetValues(typeof(AlchemyTool)))
            if (!lyingAbout.Contains(tool)) (AlchemyInventory.Local.KnownTools.Contains(tool) ? known : unknown).Add(tool);
        List<AlchemyTool> candidates = unknown.Count == 0 && NetworkSession.IsOnline ? known : unknown;

        List<LootDropData> drops = new();
        while (drops.Count < count && candidates.Count > 0)
        {
            int pick = Random.Range(0, candidates.Count);
            // One to the right, one to the left, then the next pair farther out.
            float side = (drops.Count % 2 == 0 ? 1f : -1f) * (ToolDropDistance + drops.Count / 2 * ToolDropSpacing);
            drops.Add(new LootDropData
            {
                lootId = ++nextLootId,
                position = position + sideways * side,
                isTool = true,
                tool = candidates[pick],
            });
            candidates.RemoveAt(pick);
        }
        LootDropData[] dropArray = drops.ToArray();
        SpawnDrops(dropArray);
        return dropArray;
    }

    private void RollKnowledge(Element strongestElement, float value)
    {
        if (strongestElement == Element.None) return; // an enemy without an element teaches nothing
        if (RollsKnowledge(value))
        {
            int knowledge = AlchemyInventory.Local.IncrementElementalKnowledge(strongestElement, Balance.KnowledgePerLuckyDefeat);
            FloatingInfoHandler.Instance.DisplayGoldenLetters($"+{knowledge} {strongestElement} knowledge!", 1.5f);
        }
    }

    private void RollDrops(List<LootDropData> drops, Vector3 position, Element strongestElement, float value, float maxHP, float maxPower)
    {
        LootRoll roll = RollLoot(value, maxHP, maxPower);

        if (roll.EtherIndex >= 0 && lootPrefabs[roll.EtherIndex] != null)
            drops.Add(NewDrop(roll.EtherIndex, position, strongestElement, AlchemyLoot.FaintEther, setMaterial: false));
        if (roll.Organ.HasValue)
            drops.Add(NewDrop(FirstOrganIndex + Random.Range(0, OrganPrefabs.Length), position, strongestElement, roll.Organ.Value, setMaterial: true)); // int Range excludes the maximum
        if (roll.Core.HasValue)
            drops.Add(NewDrop(lootPrefabs.Length - 1, position, strongestElement, roll.Core.Value, setMaterial: true));
    }

    #region Drop table
    // The rules of what a defeat drops, apart from where it lands; the balance report (BalanceReport) rolls them too.

    /// <summary>What one defeat drops. EtherIndex is the ether prefab (see <see cref="EtherMaterials"/>), or -1 for none.</summary>
    public struct LootRoll
    {
        public int EtherIndex;
        public AlchemyLoot? Organ;
        public AlchemyLoot? Core;
    }

    /// <summary>The material of each ether prefab, by the index <see cref="LootRoll.EtherIndex"/> uses.</summary>
    public static readonly AlchemyLoot[] EtherMaterials = { AlchemyLoot.FaintEther, AlchemyLoot.PureEther, AlchemyLoot.IntenseEther };

    /// <param name="affinity">The defeated creature's strongest affinity.</param>
    public static LootRoll RollLoot(float affinity, float maxHP, float maxPower)
    {
        float scale = Balance.LootChanceScale;
        LootRoll roll = new() { EtherIndex = -1 };
        // > rather than >=, like organs and cores: a creature without affinity drops no ether (it had a 1% chance of element-less ether).
        if (affinity * scale > Random.Range(0, 100)) roll.EtherIndex = GetEtherIndex(affinity);
        if (maxHP * scale > Random.Range(0, 100)) roll.Organ = GetOrganType(maxHP);
        if (maxPower * scale > Random.Range(0, 100)) roll.Core = GetCoreType(maxPower * scale + Random.Range(0, Balance.CoreRollRange));
        return roll;
    }

    /// <param name="affinity">The defeated creature's strongest affinity.</param>
    public static bool RollsKnowledge(float affinity) => affinity * Balance.LootChanceScale > Random.Range(0, 100);

    #endregion

    private LootDropData NewDrop(int prefabIndex, Vector3 position, Element element, AlchemyLoot material, bool setMaterial)
    {
        return new LootDropData
        {
            lootId = ++nextLootId,
            prefabIndex = prefabIndex,
            position = position,
            element = element,
            material = material,
            setMaterial = setMaterial
        };
    }

    /// <summary>
    /// Offline: drops exactly these parts, scattered around <paramref name="position"/> (e.g. the tutorial's remains,
    /// TutorialRemains), and adds the spawned loot to <paramref name="spawned"/>.
    /// </summary>
    public void DropParts(Vector3 position, Element element, IEnumerable<AlchemyLoot> parts, List<GameObject> spawned)
    {
        foreach (AlchemyLoot part in parts)
        {
            Vector2 scatter = Random.insideUnitCircle * 1.2f;
            Vector3 at = position + new Vector3(scatter.x, 0f, scatter.y);
            int ether = System.Array.IndexOf(EtherMaterials, part);
            LootDropData drop = ether >= 0 ? NewDrop(ether, at, element, part, setMaterial: false)
                : part.ToString().Contains("Organ") ? NewDrop(FirstOrganIndex + Random.Range(0, OrganPrefabs.Length), at, element, part, setMaterial: true)
                : NewDrop(lootPrefabs.Length - 1, at, element, part, setMaterial: true);
            GameObject loot = SpawnDrop(drop);
            if (loot != null) spawned.Add(loot);
        }
    }

    private void SpawnDrops(LootDropData[] drops)
    {
        foreach (LootDropData drop in drops) SpawnDrop(drop);
    }

    private GameObject SpawnDrop(LootDropData drop)
    {
        if (drop.isTool) return SpawnTool(drop);
        if (drop.prefabIndex < 0 || drop.prefabIndex >= lootPrefabs.Length || lootPrefabs[drop.prefabIndex] == null) return null;

        GameObject instance = Instantiate(lootPrefabs[drop.prefabIndex], drop.position, Quaternion.identity);
        lootById[drop.lootId] = instance;
        idByLoot[instance] = drop.lootId;
        lyingLoot.Add((instance.transform, Time.time + Balance.LootPullDelay));

        if (instance.TryGetComponent(out LootableAlchemyMaterial lootScript))
        {
            if (drop.setMaterial) lootScript.SetAlchemyMaterial(drop.material);
            else lootScript.SetElement(drop.element);
        }

        bool isCore = drop.prefabIndex == lootPrefabs.Length - 1;
        if (!isCore)
        {
            if (!drop.setMaterial && drop.element != Element.None && instance.TryGetComponent(out ParticleSystem ps))
                ColorChanger.ChangeParticleSystemColor(drop.element, ps);
            // An organ glows (its lights) in the colour of the creature's element; one without an element keeps its own.
            bool isOrgan = drop.prefabIndex >= FirstOrganIndex && drop.prefabIndex < FirstOrganIndex + OrganPrefabs.Length;
            if (isOrgan && drop.element != Element.None)
            {
                Color glow = ColorChanger.GetColorFromElementDict(drop.element);
                foreach (Light light in instance.GetComponentsInChildren<Light>()) light.color = glow;
            }
            return instance;
        }

        Renderer renderer = instance.GetComponentInChildren<Renderer>();
        if (renderer != null && drop.element != Element.None)
        {
            Material glowMaterial = ColorChanger.GetGlowStrengthByElement(drop.element);
            ColorChanger.ChangeMatByAffinity(renderer, glowMaterial);
        }
        return instance;
    }

    private GameObject SpawnTool(LootDropData drop)
    {
        LootableTool prefab = GameCatalog.Current.ToolPrefabFor(drop.tool);
        if (prefab == null) return null;
        LootableTool instance = Instantiate(prefab, drop.position, Quaternion.identity);
        instance.tool = drop.tool;
        lootById[drop.lootId] = instance.gameObject;
        idByLoot[instance.gameObject] = drop.lootId;
        return instance.gameObject;
    }

    /// <summary>The network id of a dropped loot object, if it was dropped by an enemy.</summary>
    public bool TryGetLootId(GameObject loot, out uint lootId)
    {
        return idByLoot.TryGetValue(loot, out lootId);
    }

    /// <summary>Host side: whether the loot is still on the ground, so the first player to ask gets it.</summary>
    public bool IsLootAvailable(uint lootId)
    {
        return lootById.ContainsKey(lootId);
    }

    /// <summary>
    /// Adds a dropped loot object to this machine's player's inventory, and takes it off the ground (an alchemy tool
    /// stays standing: LootableTool).
    /// Online, every machine calls this when any player picks the loot up.
    /// </summary>
    public void CollectLoot(uint lootId)
    {
        if (!lootById.TryGetValue(lootId, out GameObject loot)) return;
        lootById.Remove(lootId);
        if (loot == null) return;
        idByLoot.Remove(loot);

        if (loot.TryGetComponent(out I_LootInterface lootable)) lootable.Loot();
        else Destroy(loot);
    }

    private static int GetEtherIndex(float affinity)
    {
        if (affinity > Balance.IntenseEtherAboveAffinity) return 2; // IntenseEtherPrefab
        if (affinity > Balance.PureEtherAboveAffinity) return 1; // PowerfulEtherPrefab
        return 0; // FaintEtherPrefab
    }

    /// <summary>The organs a creature of this max HP drops, or none.</summary>
    private static AlchemyLoot? GetOrganType(float maxHP)
    {
        if (maxHP > Balance.HulkingOrgansAboveHP) return AlchemyLoot.HulkingOrgans;
        if (maxHP > Balance.FunctionalOrgansAboveHP) return AlchemyLoot.FunctionalOrgans;
        if (maxHP > Balance.WretchedOrgansAboveHP) return AlchemyLoot.WretchedOrgans;
        return null;
    }

    /// <summary>The core a core roll gives, or none.</summary>
    private static AlchemyLoot? GetCoreType(float coreRoll)
    {
        if (coreRoll >= Balance.HulkingCoreRoll) return AlchemyLoot.HulkingCore;
        if (coreRoll >= Balance.PowerfulCoreRoll) return AlchemyLoot.PowerfulCore;
        if (coreRoll >= Balance.SolidCoreRoll) return AlchemyLoot.SolidCore;
        if (coreRoll >= Balance.WeakCoreRoll) return AlchemyLoot.WeakCore;
        return null;
    }
}
