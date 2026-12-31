using UnityEngine;

/// <summary>
/// A PhoenixAbility burning on a minion, on every machine that replays the cast. If the minion falls it bursts, and the
/// host has it rise again; if the flame burns down first, the minion is strengthened. Either way the flame is spent.
/// </summary>
public class PhoenixFlame : MonoBehaviour
{
    private const float HostGrace = 3f; // a client waits this long for the host to show the minion rising

    private PhoenixAbility ability;
    private LivingBeing caster;
    private MinionStats minion;
    private VfxInstance flames;
    private float endsAt, risesAt;
    private bool fell;

    /// <summary>Sets the minion alight. If it already burns, its time starts anew.</summary>
    public static void Light(PhoenixAbility ability, LivingBeing caster, MinionStats minion, float seconds)
    {
        if (!minion.TryGetComponent(out PhoenixFlame flame)) flame = minion.gameObject.AddComponent<PhoenixFlame>();
        flame.PutOut();
        flame.ability = ability;
        flame.caster = caster;
        flame.minion = minion;
        flame.fell = false;
        flame.endsAt = Time.time + seconds;
        flame.flames = AbilityVfx.Boost(ability, VfxKind.Burn, minion.transform, seconds);
    }

    private void Update()
    {
        if (!fell)
        {
            if (minion.Dead) Fall();
            else if (Time.time >= endsAt)
            {
                ability.Strengthen(minion, ability.BoostDuration);
                Destroy(this);
            }
            return;
        }

        if (minion.Dead && NetworkSession.IsAuthority && Time.time >= risesAt)
        {
            minion.Resurrect();
            minion.SetAttribute(AttributeType.CurrentHitpoints, minion.GetAttribute(AttributeType.MaxHitpoints) * ability.RiseHealth);
        }
        if (!minion.Dead) // also if someone was quicker
        {
            AbilityVfx.Impact(ability, AbilityVfx.CentreOf(minion), minion, 2f);
            AbilityVfx.Heal(ability, minion.transform);
            Destroy(this);
        }
        else if (Time.time >= risesAt + HostGrace) Destroy(this);
    }

    private void Fall()
    {
        fell = true;
        risesAt = Time.time + ability.RiseDelay;
        if (Burning) flames.ExpiresAt = risesAt;
        ability.Burst(caster, minion);
    }

    // Effects are pooled: once these flames are over, the instance may be someone else's.
    private bool Burning => flames != null && flames.Active && flames.Kind == VfxKind.Burn && flames.Follow == transform;

    private void PutOut()
    {
        if (Burning) flames.ExpiresAt = Time.time;
    }

    private void OnDestroy() => PutOut();
}
