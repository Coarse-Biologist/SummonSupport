using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;


using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Collider))]
public class Projectile : MonoBehaviour
{
    [field: SerializeField]
    public Collider physicsCollider { private set; get; } = null;
    List<GameObject> ignoreGameObjects = new List<GameObject>();
    // Beings this projectile (and the one it split from) already hit, so a being with several colliders is hit once.
    private HashSet<LivingBeing> hitBeings = new();
    public GameObject SpawnEffectOnHit { get; set; }
    private GameObject particleTrailSystem;

    public ProjectileAbility ability;
    public int piercedAlready { private set; get; } = 0;
    public int ricochedAlready { private set; get; } = 0;
    public bool splitAlready = false;

    int split = 0;
    int pierce = 0;
    int ricochet = 0;
    LivingBeing userLivingBeing = null;
    private bool active = false;
    private ResolvedAbility mods;
    private bool kitTrailAttached = false;

    Rigidbody rb;
    float speed;



    /// <param name="castMods">The ability's mods for the caster, resolved once for the cast (see ResolvedAbility).</param>
    public void SetActive(ProjectileAbility ab, LivingBeing lb, ResolvedAbility castMods)
    {
        ability = ab;

        userLivingBeing = lb;
        mods = castMods;
        split = mods.MaxSplit;
        pierce = mods.MaxPierce;
        ricochet = mods.MaxRicochet;

        ignoreGameObjects.Add(lb.gameObject);
        active = true;

    }


    public void SetProjectilePhysics(Vector3 newDirection)
    {

        rb = GetComponent<Rigidbody>();
        speed = ability.Speed + mods.Speed;

        IgnoreCasterCollider();

        rb.linearVelocity = newDirection * speed;

        float angle = Mathf.Atan2(newDirection.x, newDirection.z) * Mathf.Rad2Deg;

        transform.rotation = Quaternion.Euler(new Vector3(0, angle + 90, 0));

    }

    private void IgnoreCasterCollider()
    {
        Physics.IgnoreCollision(rb.GetComponent<Collider>(), userLivingBeing.GetComponent<Collider>(), true);
    }
    public void SetEffects(GameObject effectOnHit)
    {
        SpawnEffectOnHit = effectOnHit;
    }
    public void HandleRicochet()
    {
        //Debug.Log("Rico shetting");
        if (ricochedAlready >= ricochet)
        {
            //Debug.Log($"destroying because: ricocheted already = {ricochedAlready}. max ricochet = {ricochet}");
            Destroy(gameObject);

        }
        else if (Physics.Raycast(transform.position, rb.linearVelocity.normalized, out RaycastHit hit, 1f))
        {
            //Debug.Log("ray cast hits in handle ricochet func");
            Vector3 normal = hit.normal;
            Vector3 incomingV = rb.linearVelocity;
            Vector3 reflectDir = Vector3.Reflect(incomingV.normalized, normal);
            rb.linearVelocity = reflectDir * speed;
            SpawnEffect(transform.position);
            ReorientSpin();
            ricochedAlready++;
        }

    }
    private void ReorientSpin()
    {
        if (particleTrailSystem != null) Destroy(particleTrailSystem);

        SetParticleTrailEffects(rb.linearVelocity);
    }

    private void SpawnEffect(Transform targetTransform = null)
    {
        if (targetTransform == null) targetTransform = transform;
        bool onSelf = targetTransform == transform;

        // Pooled; follows the target like the old parented instance did.
        AbilityVfx.PlayPrefab(ability.OnHitEffect, targetTransform.position, Quaternion.identity, onSelf ? null : targetTransform);

        if (!onSelf && targetTransform.TryGetComponent(out LivingBeing hitBeing))
            AbilityVfx.HitBeing(ability, hitBeing, userLivingBeing);
        else
            AbilityVfx.Impact(ability, transform.position, userLivingBeing);
    }
    private void SpawnEffect(Vector3 loc)
    {
        AbilityVfx.PlayPrefab(ability.OnHitEffect, loc, Quaternion.identity);
        AbilityVfx.Impact(ability, loc, userLivingBeing);
    }
    public GameObject SetParticleTrailEffects(Vector3 direction) // -user.transform.right
    {
        if (!kitTrailAttached)
        {
            kitTrailAttached = true;
            int kitSizeMod = Mathf.Max(0, mods.SizeBonus);
            AbilityVfx.AttachProjectile(ability, transform, 1f + kitSizeMod / 2f);
        }

        GameObject particleSystem = null;
        if (ability.ProjectileParticleSystem != null)
        {
            particleSystem = Instantiate(ability.ProjectileParticleSystem, gameObject.transform.position, Quaternion.identity, gameObject.transform);
            Quaternion rotation = Quaternion.LookRotation(-direction);
            particleSystem.transform.rotation = rotation;
            int sizeMod = mods.SizeBonus;
            if (sizeMod > 0)
            {
                particleSystem.transform.localScale *= 1 + sizeMod / 2f;
            }

        }
        particleTrailSystem = particleSystem;
        return particleSystem;
    }

    void OnTriggerEnter(Collider other)
    {
        if (active)
        {
            if (other.gameObject.TryGetComponent(out NavMeshObstacle obstacle))
            {
                //Debug.Log("Box collider entered");
                HandleRicochet();
                SpawnEffect(transform);
            }
            else if (other.gameObject.TryGetComponent(out Projectile otherProjectileScript) || ignoreGameObjects.Contains(other.gameObject))
                return;

            else if (!other.TryGetComponent(out LivingBeing _))
            {
                // Trigger zones that aren't beings (other abilities' areas, interaction zones) don't stop a projectile.
                if (other.isTrigger) return;
                AbilityVfx.Impact(ability, transform.position, userLivingBeing);
                Destroy(gameObject);
                return;
            }

            // Beings the ability can't affect (allies, the dead) are flown through, and each being is hit once.
            else if (!Targeting.TryResolveHit(other, userLivingBeing, ability, out LivingBeing otherLivingBeing) || !hitBeings.Add(otherLivingBeing))
                return;
            else
            {
                //if (ability.TargetEffects.StatusEffects.Count > 0) throw new Exception($"{ability.name} has status effect {ability.TargetEffects.StatusEffects[0]}");
                SpawnEffect(otherLivingBeing.transform);
                CombatStatHandler.HandleEffectPackage(ability, userLivingBeing, otherLivingBeing, ability.TargetEffects);
                HandleOnHitBehaviour(otherLivingBeing);
            }
        }

    }
    // What happens after hitting a being: split into new projectiles (which replace this one), pierce on, ricochet,
    // or end here.
    void HandleOnHitBehaviour(LivingBeing other, Collision col = null)
    {
        if (!splitAlready && (ability.PiercingMode == OnHitBehaviour.Split || split > 0))
        {
            SplitProjectile(other, split);
            Destroy(gameObject);
            return;
        }
        if (piercedAlready < ability.MaxPierce + pierce)
        {
            piercedAlready++;
            return;
        }
        if ((ability.PiercingMode == OnHitBehaviour.Ricochet || ricochet > 0) && ricochedAlready < ricochet)
        {
            HandleRicochet();
            return;
        }
        Destroy(gameObject, .1f);
    }




    private const float SplitSpreadDegrees = 30f;

    void SplitProjectile(LivingBeing other, int splits)
    {
        splitAlready = true;
        int maxSplit = ability.MaxSplit + splits + 1;
        // Splits fan out around the way this projectile is flying, on the ground plane. (transform.forward is turned
        // 90 degrees from the flight direction, see SetProjectilePhysics.)
        Vector3 flightDirection = Vector3.ProjectOnPlane(rb != null ? rb.linearVelocity : Vector3.zero, Vector3.up);
        flightDirection = flightDirection.sqrMagnitude > 0.0001f ? flightDirection.normalized : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

        //int left = -1;
        for (int i = 0; i < maxSplit; i += 1) // i starts at -1, code block is completed as long as i is less than or equal to one. upon completion it goes up by 2. the code block will therefore happen once?
        {

            Quaternion rotation;
            rotation = Quaternion.Euler(0, GeneralFunctions.FanAngle(i, maxSplit, SplitSpreadDegrees), 0);

            Vector3 direction = rotation * flightDirection;
            // Split projectiles stay local: every machine splits its own copy of the projectile when it hits.
            GameObject newProjectile = Instantiate(ability.Projectile, transform.position, Quaternion.identity);
            Projectile projectileScript = newProjectile.GetComponent<Projectile>();

            if (ability.ElementTypes.Count != 0)
            {
                Material glowMaterial = ColorChanger.GetGlowStrengthByElement(ability.ElementTypes[0]);
                ColorChanger.ChangeMatByAffinity(newProjectile.GetComponent<Renderer>(), glowMaterial);
            }
            projectileScript.ignoreGameObjects = new List<GameObject>(ignoreGameObjects) { other.gameObject };
            projectileScript.hitBeings = new HashSet<LivingBeing>(hitBeings);

            projectileScript.splitAlready = this.splitAlready;
            projectileScript.SetActive(ability, userLivingBeing, mods);
            projectileScript.SetProjectilePhysics(direction);
            projectileScript.SetParticleTrailEffects(direction);
            Destroy(newProjectile, ability.Lifetime);

        }
    }

}




