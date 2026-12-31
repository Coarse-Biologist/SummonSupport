using UnityEngine;

/// <summary>
/// A beam of lightning: it strikes whoever is in front of the caster and jumps on from being to being (see
/// ChainLightning). Range is how far the first arc reaches; the Number mod adds jumps.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Chain Beam Ability")]
public class ChainBeamAbility : BeamAbility
{
    [field: Header("Chain settings")]
    [field: SerializeField, Min(0), Tooltip("How many more beings it jumps to after the first.")]
    public int Jumps { get; private set; } = 4;
    [field: SerializeField, Min(0), Tooltip("Metres it can jump from one being to the next.")]
    public float JumpRange { get; private set; } = 7f;
    [field: SerializeField, Min(0), Tooltip("Metres beside the aim the first being may stand.")]
    public float AimRadius { get; private set; } = 2f;

    public override GameObject ToggleBeam(LivingBeing casterStats, Transform abilityDirection)
    {
        GameObject lightning = new($"{Name} Beam");
        lightning.transform.SetParent(abilityDirection, false);
        lightning.AddComponent<ChainLightning>().Begin(casterStats, this, Jumps + GetExtraBeamCount(casterStats));
        return lightning;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\nJumps to {Jumps} more enemies, up to {JumpRange} m each";
}
