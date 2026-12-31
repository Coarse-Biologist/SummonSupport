using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Beam Ability")]
public class BeamAbility : Ability
{
    public override AbilityCategory Category => AbilityCategory.Beam;

    [Header("Beam settings")]
    [field: SerializeField] public GameObject BeamParticleSystem { get; protected set; }
    //[field: SerializeField] public GameObject SpawnEffectOnHit { get; protected set; }
    [field: SerializeField] public float TickRate { get; private set; } = .5f;

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        ToggleBeam(casterStats, casterStats.abilityHandler.abilitySpawn.transform);
        return true;
    }

    /// <summary>Switches the beam on. Returns the object whose destruction switches it off.</summary>
    public virtual GameObject ToggleBeam(LivingBeing casterStats, Transform abilityDirection)
    {
        int beamCount = 1 + GetExtraBeamCount(casterStats);
        GameObject beamGroup = new($"{Name} Beam");
        beamGroup.transform.SetParent(abilityDirection, false);
        beamGroup.transform.position = abilityDirection.position;

        Dictionary<LivingBeing, float> stackTimes = new(); // the beams of a cast add status effects as one (see Beam)
        for (int i = 0; i < beamCount; i++)
        {
            GameObject beam = SpawnBeam(abilityDirection);
            beam.name = $"{beamGroup.name} {i + 1}";
            beam.transform.SetParent(beamGroup.transform, true);
            beam.transform.localPosition = new Vector3(i * .35f, 0f, 0f);
            ConfigureBeam(beam.GetComponent<Beam>(), casterStats, abilityDirection, stackTimes);
        }

        return beamGroup;
    }

    protected int GetExtraBeamCount(LivingBeing casterStats)
    {
        return casterStats == null ? 0 : ResolvedAbility.For(this, casterStats).ExtraCount;
    }

    private void ConfigureBeam(Beam beamScript, LivingBeing casterStats, Transform abilityDirection, Dictionary<LivingBeing, float> stackTimes)
    {
        if (beamScript == null)
        {
            Debug.LogError($"{Name} tried to spawn a beam without a Beam component.");
            return;
        }
        beamScript.SetAbilitySettings(casterStats, this, abilityDirection, stackTimes);
    }

    private GameObject SpawnBeam(Transform abilityDirection)
    {
        return Instantiate(BeamParticleSystem, abilityDirection.position, abilityDirection.rotation, abilityDirection);
    }
}
