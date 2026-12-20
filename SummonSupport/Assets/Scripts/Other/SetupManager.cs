using System.Linq;

using UnityEngine;

public class SetupManager : MonoBehaviour
{
    [field: Header("Setup particle effect color handler")]
    public static SetupManager Instance { get; private set; }

    [field: SerializeField] public GradientLibraryAsset colorGradientLibrary { get; private set; } = null;
    [field: SerializeField] public Material[] GlowMaterials { get; private set; } = null;



    [field: SerializeField] public GameObject PlayerPrefab { get; private set; }
    [field: SerializeField] public CharacterCreationProfile_SO CharacterCreationProfile { get; private set; }
    [field: Tooltip("Testing: while above 0, the player's knowledge of every element is at least this (new and loaded characters; it gets saved).")]
    [field: SerializeField] public int KnowledgeOverride { get; private set; } = 0;
    [field: Tooltip("Testing: while above 0, each of the player's crafting potentials is at least this (new and loaded characters; it gets saved).")]
    [field: SerializeField] public int CraftingPotentialOverride { get; private set; } = 0;

    [field: SerializeField] public bool DebugMode { get; private set; } = false;
    [field: SerializeField] public GameObject LocSphere { get; private set; }





    void Awake()
    {
        if (Instance != null) Destroy(this);
        else Instance = this;
        if (colorGradientLibrary != null && GlowMaterials.Count() == 4)
        {
            ColorChanger.Setup(colorGradientLibrary, GlowMaterials);
        }
        else throw new System.Exception("there were too few Glow shaders to initialize");


        Debug.Log($"[SetupManager] online={NetworkSession.IsOnline} playerInstance={(PlayerStats.Instance != null)}");
        if (!NetworkSession.IsOnline && PlayerStats.Instance == null && PlayerPrefab != null)
        {
            Debug.Log("[SetupManager] creating an offline local player.");
            GameObject player = SpawnPlayer(OfflineStartPose());
            if (player.TryGetComponent(out NetworkPlayer localPlayer)) StartCoroutine(AttachOfflinePlayer(localPlayer));
        }
        // Offline, load the character from the save chosen on the start screen, or make a new one. Online, NetworkPlayer does it.
        if (!NetworkSession.IsOnline) StartCoroutine(CharacterCreationPipeline.LoadOrCreateWhenReady(GameSession.TakeHostCharacter()));

    }
    public void DebugLocation(Vector3 loc, Color specialColorRequest, int duration = 2)
    {
        if (!DebugMode) return;
        if (loc == Vector3.negativeInfinity) return;
        GameObject instance = Instantiate(LocSphere, loc, Quaternion.identity);
        instance.GetComponent<MeshRenderer>().material.color = specialColorRequest;

        Destroy(instance, duration);
    }

    // Online, NetworkPlayer attaches the local player when it spawns. Offline nothing else does, so attach it
    // here, a frame later: the previous scene (e.g. the start screen's camera) is still around during Awake.
    private System.Collections.IEnumerator AttachOfflinePlayer(NetworkPlayer localPlayer)
    {
        yield return null;
        if (localPlayer != null && !NetworkSession.IsOnline) localPlayer.AttachLocalPlayer();
    }

    // A generated level's world says where (it is built by now: WorldGenerator runs first); other levels use their spawn point.
    private static Pose OfflineStartPose()
    {
        if (WorldGenerator.Instance != null && WorldGenerator.Instance.TryGetStartPose(0, out Pose pose)) return pose;
        PlayerSpawnPoint spawn = FindFirstObjectByType<PlayerSpawnPoint>();
        return spawn != null ? new Pose(spawn.transform.position, spawn.transform.rotation) : Pose.identity;
    }

    public GameObject SpawnPlayer(Pose pose)
    {
        if (PlayerPrefab == null) throw new System.Exception("Player prefab was not set in the SetupManager");
        if (PlayerStats.Instance != null) return PlayerStats.Instance.gameObject;
        else return Instantiate(PlayerPrefab, pose.position, pose.rotation);
    }



}
