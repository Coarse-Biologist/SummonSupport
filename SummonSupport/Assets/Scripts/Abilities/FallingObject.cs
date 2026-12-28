using UnityEngine;

/// <summary>
/// Something that falls onto a spot (a meteor's rock), speeding up as it goes, with the ability kit's trail behind it.
/// Only a look, on every machine: what the landing does is the ability's (TelegraphAbility), timed to the same moment.
/// </summary>
public class FallingObject : MonoBehaviour
{
    private Ability ability;
    private GameObject prefab;
    private Vector3 from, to;
    private float startTime, seconds, scale;
    private bool falling;

    /// <summary>Drops the prefab from one point to another, starting after <paramref name="delay"/> seconds.</summary>
    /// <param name="seconds">How long the fall takes.</param>
    public static void Drop(Ability ability, GameObject prefab, Vector3 from, Vector3 to, float delay, float seconds, float scale)
    {
        FallingObject drop = new GameObject($"Falling {ability.Name}").AddComponent<FallingObject>();
        drop.ability = ability;
        drop.prefab = prefab;
        drop.from = from;
        drop.to = to;
        drop.startTime = Time.time + Mathf.Max(0f, delay);
        drop.seconds = Mathf.Max(0.05f, seconds);
        drop.scale = scale;
        drop.transform.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, from - to)); // its flames rise along its up axis, so back the way it came
    }

    private void Update()
    {
        float fallen = (Time.time - startTime) / seconds;
        if (fallen < 0f) return;
        if (fallen >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        if (!falling)
        {
            falling = true;
            Instantiate(prefab, transform.position, transform.rotation, transform).transform.localScale *= scale;
            AbilityVfx.AttachProjectile(ability, transform, scale);
        }
        // Already moving when it comes into view, fastest at the ground.
        transform.position = Vector3.LerpUnclamped(from, to, fallen * (0.4f + 0.6f * fallen));
    }
}
