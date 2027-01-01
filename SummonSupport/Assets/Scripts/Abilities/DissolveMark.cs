using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The acid of a DissolveAbility on an enemy, on every machine: it fizzes for a while, and if the enemy falls meanwhile it is
/// dissolved. The host then drops twice its loot (LootSpawnHandler asks <see cref="IsOn"/>).
/// </summary>
public class DissolveMark : MonoBehaviour
{
    private static readonly List<DissolveMark> marks = new();

    private DissolveAbility ability;
    private LivingBeing target;

    /// <summary>Marks the target. A mark already on it is replaced.</summary>
    public static void Put(DissolveAbility ability, LivingBeing target, float seconds)
    {
        foreach (DissolveMark old in marks)
            if (old.target == target) Destroy(old.gameObject);

        DissolveMark mark = new GameObject($"{ability.Name} ({target.Name})").AddComponent<DissolveMark>();
        mark.ability = ability;
        mark.target = target;
        marks.Add(mark);
        AbilityVfx.Boost(ability, VfxKind.Burn, target.transform, seconds);
        Destroy(mark.gameObject, seconds);
    }

    public static bool IsOn(LivingBeing being)
    {
        foreach (DissolveMark mark in marks)
            if (mark.target == being) return true;
        return false;
    }

    private void Update()
    {
        if (target != null && !target.Dead) return;
        if (target != null)
        {
            AbilityVfx.Area(ability, target.transform.position, 2f);
            AbilityVfx.Impact(ability, AbilityVfx.CentreOf(target), null, 3f);
        }
        Destroy(gameObject);
    }

    private void OnDestroy() => marks.Remove(this);
}
