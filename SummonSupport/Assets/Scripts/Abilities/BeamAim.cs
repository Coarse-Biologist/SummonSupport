using UnityEngine;

/// <summary>
/// Where a beam starts when its caster is linked to an ally (AbilityHandler.LinkTo): at the ally's ability spawn point,
/// turning by itself to the nearest being the beam is meant for. The beam is its child, so destroying it switches the
/// beam off.
/// </summary>
public class BeamAim : MonoBehaviour
{
    private const float SearchSeconds = 0.2f;

    private LivingBeing caster;
    private BeamAbility beam;
    private LivingBeing ally;
    private LivingBeing target;
    private float nextSearch;

    public static BeamAim Create(LivingBeing caster, BeamAbility beam, LivingBeing ally)
    {
        GameObject aimObject = new($"{beam.Name} Aim");
        Transform spawn = ally.abilityHandler.SpawnPoint;
        aimObject.transform.SetParent(spawn, false);
        BeamAim aim = aimObject.AddComponent<BeamAim>();
        aim.caster = caster;
        aim.beam = beam;
        aim.ally = ally;
        aim.Update();
        return aim;
    }

    private void Update()
    {
        if (Time.time >= nextSearch || target == null || target.Dead)
        {
            nextSearch = Time.time + SearchSeconds;
            target = Targeting.NearestIntended(caster, beam, ally, transform.position);
        }
        Vector3 direction = target != null ? AbilityVfx.CentreOf(target) - transform.position : ally.transform.forward;
        if (direction.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(direction);
    }
}
