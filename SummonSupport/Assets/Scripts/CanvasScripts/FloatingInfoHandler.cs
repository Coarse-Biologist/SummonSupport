using UnityEngine;
using TMPro;

using SummonSupportEvents;

/// <summary>
/// What floats in the world: the golden letters (xp, loot, announcements). Interaction prompts are drawn by the
/// CreatureBarOverlay; what is said goes in the dialogue box (DialogueBox).
/// </summary>
public class FloatingInfoHandler : MonoBehaviour
{
    public static FloatingInfoHandler Instance { get; private set; }


    [field: SerializeField] GameObject xpTextGUI;

    public void Awake()
    {
        Instance = this;

    }

    private void OnEnable()
    {
        EventDeclarer.EnemyDefeated?.AddListener(DisplayXPGain);
    }
    private void OnDisable()
    {
        EventDeclarer.EnemyDefeated?.RemoveListener(DisplayXPGain);
    }

    public void DisplayXPGain(EnemyStats enemyStats)
    {
        DisplayGoldenLetters($"+{enemyStats.XP_OnDeath} xp");
    }
    public void DisplayXPGain(float xpReward)
    {
        DisplayGoldenLetters($"+{xpReward} xp");
    }
    public void DisplayGoldenLetters(string words, float duration = .8f)
    {
        Vector3 randomOffset = new Vector3(Random.Range(-1f, 1f), 1f, Random.Range(-1f, 1f));
        Transform playerTransform = PlayerStats.Instance.transform;
        Vector3 pos = playerTransform.position + randomOffset;
        GameObject xpCanvas = Instantiate(xpTextGUI, pos, Quaternion.identity);
        xpCanvas.transform.rotation = playerTransform.rotation;
        if (xpCanvas.TryGetComponent(out TextMeshProUGUI canvasGUI))
        {
            canvasGUI.text = $"{words}";
            canvasGUI.fontSize = .3f;
        }
        if (xpCanvas.TryGetComponent(out Rigidbody rb))
        {
            rb.AddForce(randomOffset, ForceMode.Impulse);
        }
        Destroy(xpCanvas, duration);
    }
}
