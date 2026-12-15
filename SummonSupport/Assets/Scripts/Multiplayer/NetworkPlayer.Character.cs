using Unity.Collections;
using Unity.Netcode;

/// <summary>
/// The player's character name and level online. The owner decides them (a new character, see CharacterCreationPipeline,
/// or a loaded save, and level-ups) and shares them, so every machine shows the name, the host saves guests under it,
/// and the host can scale what it spawns to the party's level (see <see cref="AveragePartyLevel"/>).
/// </summary>
public partial class NetworkPlayer
{
    private readonly NetworkVariable<FixedString64Bytes> characterName = new(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<int> characterLevel = new(
        1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private string lastSharedName;

    private void StartCharacterName()
    {
        characterName.OnValueChanged += OnCharacterNameChanged;
        characterLevel.OnValueChanged += OnCharacterLevelChanged;
        if (!IsOwner)
        {
            ApplyCharacterName(characterName.Value);
            GetComponent<PlayerProgression>().SetLevel(characterLevel.Value);
        }
    }

    private void StopCharacterName()
    {
        characterName.OnValueChanged -= OnCharacterNameChanged;
        characterLevel.OnValueChanged -= OnCharacterLevelChanged;
    }

    // Owner side, every frame: share the name and level whenever they change.
    private void UpdateCharacterName()
    {
        PlayerStats stats = GetComponent<PlayerStats>();
        if (characterLevel.Value != stats.Progression.CurrentLevel) characterLevel.Value = stats.Progression.CurrentLevel;

        string name = stats.Name ?? "";
        if (name == lastSharedName) return;
        lastSharedName = name;

        FixedString64Bytes shared = default;
        shared.CopyFromTruncated(name);
        characterName.Value = shared;
    }

    private void OnCharacterNameChanged(FixedString64Bytes previous, FixedString64Bytes next)
    {
        if (!IsOwner) ApplyCharacterName(next);
    }

    private void OnCharacterLevelChanged(int previous, int next)
    {
        if (!IsOwner) GetComponent<PlayerProgression>().SetLevel(next);
    }

    private void ApplyCharacterName(FixedString64Bytes name)
    {
        if (name.Length > 0) GetComponent<PlayerStats>().SetName(name.ToString());
    }

    /// <summary>
    /// The average level of the players in the game, rounded (at least 1): every connected player online,
    /// the local player offline.
    /// </summary>
    public static int AveragePartyLevel()
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.IsListening)
            return PlayerStats.Instance != null ? UnityEngine.Mathf.Max(1, PlayerStats.Instance.Progression.CurrentLevel) : 1;

        int total = 0, players = 0;
        foreach (NetworkClient client in networkManager.ConnectedClientsList)
        {
            if (client.PlayerObject == null || !client.PlayerObject.TryGetComponent(out PlayerStats stats)) continue;
            total += stats.Progression.CurrentLevel;
            players++;
        }
        return players > 0 ? UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(total / (float)players)) : 1;
    }
}
