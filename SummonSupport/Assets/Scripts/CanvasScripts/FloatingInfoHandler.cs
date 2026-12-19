using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

using SummonSupportEvents;
using UnityEngine.Rendering;

public class FloatingInfoHandler : MonoBehaviour
{
    public static FloatingInfoHandler Instance { get; private set; }
    private const float SpeechSecondsPerLetter = .1f, SpeechStaySeconds = 4f;
    private GameObject canvasInstance; // the interaction prompt (or the resurrection progress)
    // What each speaker is saying: its own bubble over it, apart from the prompt, so a prompt coming or going never cuts a line short.
    private readonly Dictionary<Transform, (GameObject bubble, Coroutine typing)> speeches = new();
    [SerializeField] GameObject interactCanvas;
    [SerializeField] GameObject playerDialogueCanvas;


    [field: SerializeField] GameObject xpTextGUI;

    public void Awake()
    {
        Instance = this;

    }

    private void OnEnable()
    {
        EventDeclarer.EnemyDefeated?.AddListener(DisplayXPGain);
        EventDeclarer.PlayerDialogue?.AddListener(ShowPlayerDialogue);
    }
    private void OnDisable()
    {
        EventDeclarer.EnemyDefeated?.RemoveListener(DisplayXPGain);
        EventDeclarer.PlayerDialogue?.RemoveListener(ShowPlayerDialogue);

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

    public void ShowPlayerDialogue(DialogueAndAudio_SO dialogue)
    {
        if (PlayerStats.Instance != null) ShowDialogue(PlayerStats.Instance.transform, dialogue.playerDialogue);
    }

    /// <summary>Whether a speaker's bubble is up: it is still saying its line, or the line has not yet gone.</summary>
    public bool IsSpeaking(Transform speaker) => speaker != null && speeches.ContainsKey(speaker);

    /// <summary>
    /// Shows what a speaker says in a bubble over it: typed out, then gone a few seconds later. A new line replaces the
    /// one it was saying.
    /// </summary>
    public void ShowDialogue(Transform speaker, string dialogue)
    {
        if (speaker == null || string.IsNullOrEmpty(dialogue)) return;
        GameObject bubble = null;
        if (speeches.TryGetValue(speaker, out var speech))
        {
            if (speech.typing != null) StopCoroutine(speech.typing);
            bubble = speech.bubble;
        }
        if (bubble == null) bubble = Instantiate(playerDialogueCanvas, speaker.position + new Vector3(0, .2f, 0), Quaternion.identity, speaker);
        speeches[speaker] = (bubble, StartCoroutine(Say(speaker, bubble, dialogue)));
    }

    private IEnumerator Say(Transform speaker, GameObject bubble, string words)
    {
        TextMeshProUGUI text = bubble.GetComponentInChildren<TextMeshProUGUI>();
        WaitForSeconds letter = new(SpeechSecondsPerLetter);
        for (int shown = 1; shown <= words.Length; shown++)
        {
            if (bubble == null) break; // the speaker is gone, and its bubble with it
            text.text = words.Substring(0, shown);
            yield return letter;
        }
        if (bubble != null) yield return new WaitForSeconds(SpeechStaySeconds);
        if (bubble != null) Destroy(bubble);
        speeches.Remove(speaker);
    }




}
