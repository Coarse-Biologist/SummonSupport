using SummonSupportEvents;
using UnityEngine;

public class PlayerAudioHandler : LivingBeingAudioHandler
{


    void OnEnable()
    {
        EventDeclarer.PlayerDialogue?.AddListener(PlayDialogueSound);
    }
    void OnDisable()
    {
        EventDeclarer.PlayerDialogue?.RemoveListener(PlayDialogueSound);
    }
    public void PlayDialogueSound(DialogueAndAudio_SO dialogue)
    {
        if (dialogue != null && dialogue != null)
        {
            CreatureAudioSource.PlayOneShot(dialogue.playerAudio, .3f);
        }
    }


}
