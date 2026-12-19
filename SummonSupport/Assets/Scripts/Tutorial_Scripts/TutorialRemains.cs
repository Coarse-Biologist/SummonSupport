using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The dead creature the tutorial's player finds: Z beside it gathers its remains, which fall around it as parts to
/// pick up and bring to the bench. It gives exactly <see cref="parts"/>, enough to craft a first minion (a minion needs
/// 10 Organ Mass and 10 Core Power at the bench).
/// Needs a trigger collider, the reach of the interaction.
/// </summary>
public class TutorialRemains : MonoBehaviour, I_Interactable
{
    [Tooltip("What gathering the remains gives, each a part to pick up.")]
    [SerializeField] private List<AlchemyLoot> parts = new() { AlchemyLoot.HulkingOrgans, AlchemyLoot.WretchedOrgans, AlchemyLoot.HulkingCore, AlchemyLoot.PowerfulCore };
    [Tooltip("The element the parts carry (None: no element).")]
    [SerializeField] private Element element = Element.None;
    [SerializeField] private string interactionText = "Z: Gather remains";
    [Tooltip("Where the parts fall, around this (empty: the remains' own position).")]
    [SerializeField] private Transform dropPoint;

    private readonly List<GameObject> dropped = new();

    /// <summary>Whether the remains have been gathered.</summary>
    public bool Gathered { get; private set; }

    /// <summary>How many of the parts are still lying on the ground.</summary>
    public int PartsLeft
    {
        get
        {
            int left = 0;
            foreach (GameObject part in dropped)
                if (part != null) left++;
            return left;
        }
    }

    // The prompt is drawn like a guard's or villager's, over the remains (CreatureBarOverlay.ShowPrompt).
    public void ShowInteractionOption()
    {
        if (!Gathered) CreatureBarOverlay.ShowPrompt(transform, Vector3.up * 1.5f, interactionText);
    }

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    private void OnDisable() => HideInteractionOption();

    public void Interact(GameObject interactor)
    {
        if (Gathered || LootSpawnHandler.Instance == null) return;
        if (interactor == null || !interactor.TryGetComponent(out PlayerStats player) || player != PlayerStats.Instance) return;
        Gathered = true;
        HideInteractionOption();
        Vector3 at = dropPoint != null ? dropPoint.position : transform.position;
        LootSpawnHandler.Instance.DropParts(at, element, parts, dropped);
    }
}
