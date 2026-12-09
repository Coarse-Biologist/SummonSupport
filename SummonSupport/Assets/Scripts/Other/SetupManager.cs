using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using UnityEngine.Rendering.VirtualTexturing;

public class SetupManager : MonoBehaviour
{
    [field: Header("Setup particle effect color handler")]
    public static SetupManager Instance { get; private set; }
    [field: SerializeField] public ParticleSystem BleedEffect { get; private set; } = null;
    [field: SerializeField] public Light DefaultLight { get; private set; } = null;

    [field: SerializeField] public GradientLibraryAsset colorGradientLibrary { get; private set; } = null;
    [field: SerializeField] public Material[] GlowMaterials { get; private set; } = null;



    [field: Header("Setup ability library")]
    [field: SerializeField] public Ability_Library_Enemy Enemy_Ability_SO { get; private set; } = null;

    [field: SerializeField] public AbilityLibrary_SO ElementToAbilityLibrary_SO { get; private set; } = null;
    [field: SerializeField] public List<Ability> AllAbilities { get; private set; } = null;
    [field: SerializeField] public List<Ability> AllHealAbilities { get; private set; } = null;

    [field: SerializeField] public StatusEffectsLibrary StatusEffectsLibrary { get; private set; }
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
        if (colorGradientLibrary != null && BleedEffect != null && GlowMaterials.Count() == 4)
        {
            ColorChanger.Setup(BleedEffect, colorGradientLibrary, GlowMaterials);
        }
        else throw new System.Exception("there were too few Glow shaders to initialize");

        if (ElementToAbilityLibrary_SO != null)

            AbilityLibrary.SetAbilityLibrary(ElementToAbilityLibrary_SO);
        else throw new System.Exception("Ability library asset for enemies is not set in in the Setup manager.");


        if (Enemy_Ability_SO != null)
        {
            AbilityLibrary.SetAbilityLibrary(Enemy_Ability_SO);
        }
        else throw new System.Exception("The ability library scriptable object is not loaded into the SetupManager");

        if (StatusEffectsLibrary.entries.Count() != 0)
        {
            AbilityLibrary.SetStatusEffectLibrary(StatusEffectsLibrary);
        }
        else throw new System.Exception("The status effects scriptable objects are not loaded into the SetupManager");

        Debug.Log($"[SetupManager] online={NetworkSession.IsOnline} playerInstance={(PlayerStats.Instance != null)}");
        if (!NetworkSession.IsOnline && PlayerStats.Instance == null && PlayerPrefab != null)
        {
            Debug.Log("[SetupManager] creating an offline local player.");
            PlayerSpawnPoint spawn = FindFirstObjectByType<PlayerSpawnPoint>();
            GameObject player = SpawnPlayer(spawn != null ? spawn.transform.position : Vector3.zero, spawn != null ? spawn.transform.rotation : Quaternion.identity);
            if (player.TryGetComponent(out NetworkPlayer localPlayer)) StartCoroutine(AttachOfflinePlayer(localPlayer));
        }
        // Offline, load the character from the save chosen on the start screen, or make a new one. Online, NetworkPlayer does it.
        if (!NetworkSession.IsOnline) StartCoroutine(CharacterCreationPipeline.LoadOrCreateWhenReady(GameSession.TakeHostCharacter()));

    }
    public StatusEffectsLibrary GetStatusEffectLibrary()
    {
        return StatusEffectsLibrary;
    }
    public void DebugLocation(Vector3 loc, Color specialColorRequest, int duration = 2)
    {
        if (!DebugMode) return;
        if (loc == Vector3.negativeInfinity) return;
        //Debug.Log($"Debugging location. {Instance.transform.position}");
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

    public GameObject SpawnPlayer(Vector3 spawnLoc, Quaternion rotation)
    {
        if (PlayerPrefab == null) throw new System.Exception("Player prefab was not set in the SetupManager");
        if (PlayerStats.Instance != null) return PlayerStats.Instance.gameObject;
        else return Instantiate(PlayerPrefab, spawnLoc, rotation);
    }



}
