using UnityEngine;
using TMPro;
using System.Collections;

using SummonSupportEvents;

/// <summary>
/// What floats in the world: the interaction prompt ("Z to ..."), the resurrection progress, and the golden letters
/// (xp, loot, announcements). What is said goes in the dialogue box (DialogueBox).
/// </summary>
public class FloatingInfoHandler : MonoBehaviour
{
    public static FloatingInfoHandler Instance { get; private set; }
    private GameObject canvasInstance; // the interaction prompt (or the resurrection progress)
    [SerializeField] GameObject interactCanvas;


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

    /// <summary>Whether an interaction prompt is up in the world.</summary>
    public bool InteractionOptionShown => canvasInstance != null && canvasInstance.activeSelf;

    public TextMeshProUGUI ShowInteractionOption(Vector3 spawnLoc, string interactMessage)
    {
        if (canvasInstance == null) canvasInstance = Instantiate(interactCanvas, spawnLoc, Quaternion.identity);
        else
        {
            canvasInstance.SetActive(true);
            canvasInstance.transform.position = spawnLoc;
        }
        TextMeshProUGUI textMeshProUGUI = canvasInstance.GetComponentInChildren<TextMeshProUGUI>();
        textMeshProUGUI.text = interactMessage;
        return textMeshProUGUI;
    }

    public void HideInteractionOption()
    {
        Destroy(canvasInstance);
    }


    public void DisplayIncrementalText(Transform spawnLoc, string temporaryText, float totalDuration = 4f)
    {
        StartCoroutine(SlowlyDisplayCanvasText(spawnLoc, temporaryText, totalDuration));
    }
    public IEnumerator SlowlyDisplayCanvasText(Transform spawnLoc, string temporaryText, float totalDuration = 4f)
    {

        int chars = temporaryText.Length;
        if (canvasInstance == null) canvasInstance = Instantiate(interactCanvas, spawnLoc.position + new Vector3(0, 2.5f, 0), Quaternion.identity, spawnLoc);
        else canvasInstance.SetActive(true);
        TextMeshProUGUI canvasGUI = canvasInstance.GetComponentInChildren<TextMeshProUGUI>();
        int textUpdateProgress = 0;
        while (temporaryText.Length > textUpdateProgress)
        {
            string currentText = temporaryText.Substring(0, textUpdateProgress + 1);
            canvasGUI.text = $"{currentText}";
            textUpdateProgress++;
            yield return new WaitForSeconds(totalDuration / chars);
        }

        HideInteractionOption();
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
