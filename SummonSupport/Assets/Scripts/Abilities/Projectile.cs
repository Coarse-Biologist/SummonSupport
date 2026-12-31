using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Pool;

/// <summary>
/// A flying projectile. Projectiles are local on every machine (each one shoots and splits its own copy), so they are
/// recycled through a plain object pool per prefab: take one with <see cref="Spawn"/>, and it puts itself away when its
/// lifetime runs out or it ends on a hit.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Projectile : MonoBehaviour
{
    [field: SerializeField]
    private readonly List<GameObject> ignoreGameObjects = new();
    // Beings this projectile (and the one it split from) already hit, so a being with several colliders is hit once.
    private readonly HashSet<LivingBeing> hitBeings = new();
    public GameObject SpawnEffectOnHit { get; set; }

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

    // The ability's own trail prefab, kept as a child and reused while the same prefab is wanted.
    private GameObject particleTrailSystem;
    private GameObject trailPrefab;
    private Vector3 trailBaseScale;
    private ParticleSystem[] trailSystems;

    #region Pooling

    private static readonly Dictionary<GameObject, ObjectPool<Projectile>> pools = new();
    private static Transform poolRoot;
    private static readonly List<Projectile> flying = new();

    /// <summary>Every projectile in flight on this machine (creatures that dodge watch them, see AIChaseState).</summary>
    public static IReadOnlyList<Projectile> Flying => flying;
    /// <summary>Who shot it.</summary>
    public LivingBeing Caster => userLivingBeing;
    public Vector3 Velocity => rb != null ? rb.linearVelocity : Vector3.zero;

    private ObjectPool<Projectile> pool;
    private bool inUse;
    private Func<float> expireTick;
    private Vector3 prefabScale;
    private Renderer meshRenderer;
    private Material[] prefabMaterials;
    private Collider ownCollider;
    private Collider ignoredCasterCollider;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pools.Clear();
        poolRoot = null;
        flying.Clear();
    }

    private bool initialized;

    void Awake()
    {
        Initialize();
    }

    // Destroyed while in flight (e.g. its pool cleared with the scene): no longer flying.
    void OnDestroy() => flying.Remove(this);

    // Caches what the prefab looks like. Run by Awake, or by the pool for an instance made while inactive.
    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        rb = GetComponent<Rigidbody>();
        ownCollider = GetComponent<Collider>();
        meshRenderer = GetComponent<Renderer>();
        if (meshRenderer != null) prefabMaterials = meshRenderer.sharedMaterials;
        prefabScale = transform.localScale;
        expireTick = Expire;
    }

    /// <summary>
    /// Takes a projectile of <paramref name="prefab"/> from its pool (making one if none is free), placed at
    /// <paramref name="position"/> with the prefab's scale and materials, and puts it away after <paramref name="lifetime"/>
    /// seconds unless it ends sooner. Set it up with SetActive, SetProjectilePhysics and SetParticleTrailEffects.
    /// </summary>
    public static Projectile Spawn(GameObject prefab, Vector3 position, float lifetime)
    {
        if (!pools.TryGetValue(prefab, out ObjectPool<Projectile> prefabPool))
        {
            prefabPool = new ObjectPool<Projectile>(
                createFunc: () => Create(prefab),
                actionOnRelease: p => p.gameObject.SetActive(false),
                actionOnDestroy: p => { if (p != null) Destroy(p.gameObject); },
                collectionCheck: false,
                defaultCapacity: 16,
                maxSize: 256);
            pools[prefab] = prefabPool;
        }

        Projectile projectile = prefabPool.Get();
        while (projectile == null) projectile = prefabPool.Get(); // skips any destroyed from outside; makes a new one when empty

        Transform t = projectile.transform;
        t.SetPositionAndRotation(position, Quaternion.identity);
        t.localScale = projectile.prefabScale;
        if (projectile.meshRenderer != null) projectile.meshRenderer.sharedMaterials = projectile.prefabMaterials;
        projectile.inUse = true;
        projectile.gameObject.SetActive(true);
        if (projectile.rb != null)
        {
            projectile.rb.linearVelocity = Vector3.zero;
            projectile.rb.angularVelocity = Vector3.zero;
        }
        TickManager.Schedule(projectile.expireTick, lifetime);
        return projectile;
    }

    private static Projectile Create(GameObject prefab)
    {
        if (poolRoot == null)
        {
            GameObject root = new("[Projectiles]");
            DontDestroyOnLoad(root);
            poolRoot = root.transform;
        }
        GameObject instance = Instantiate(prefab, poolRoot);
        instance.SetActive(false);
        Projectile projectile = instance.GetComponent<Projectile>();
        projectile.Initialize();
        projectile.pool = pools[prefab];
        return projectile;
    }

    /// <summary>Puts the projectile away after <paramref name="delay"/> seconds (or at its lifetime's end, if sooner).</summary>
    private void ReleaseAfter(float delay)
    {
        TickManager.Schedule(expireTick, delay);
    }

    private float Expire()
    {
        Release();
        return -1f;
    }

    /// <summary>Ends the projectile: it is reset and returned to its pool (or destroyed if it never came from one).</summary>
    private void Release()
    {
        if (!inUse && pool != null) return;
        inUse = false;
        TickManager.Cancel(expireTick);

        if (ignoredCasterCollider != null && ownCollider != null)
            Physics.IgnoreCollision(ownCollider, ignoredCasterCollider, false);
        ignoredCasterCollider = null;
        AbilityVfx.Unfollow(transform);

        if (active) flying.Remove(this);
        active = false;
        ability = null;
        userLivingBeing = null;
        SpawnEffectOnHit = null;
        ignoreGameObjects.Clear();
        hitBeings.Clear();
        piercedAlready = 0;
        ricochedAlready = 0;
        splitAlready = false;
        split = pierce = ricochet = 0;
        kitTrailAttached = false;

        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }

    #endregion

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
        if (!active) flying.Add(this);
        active = true;
    }


    /// <summary>The projectile flies through this being (the one it starts from, when that isn't its caster).</summary>
    public void Ignore(LivingBeing being) => ignoreGameObjects.Add(being.gameObject);

    public void SetProjectilePhysics(Vector3 newDirection)
    {
        speed = ability.Speed + mods.Speed;

        IgnoreCasterCollider();

        rb.linearVelocity = newDirection * speed;

        float angle = Mathf.Atan2(newDirection.x, newDirection.z) * Mathf.Rad2Deg;

        transform.rotation = Quaternion.Euler(new Vector3(0, angle + 90, 0));
    }

    private void IgnoreCasterCollider()
    {
        Collider casterCollider = userLivingBeing.GetComponent<Collider>();
        if (casterCollider == null || ownCollider == null) return;
        Physics.IgnoreCollision(ownCollider, casterCollider, true);
        ignoredCasterCollider = casterCollider; // undone when the projectile is put away
    }
    public void SetEffects(GameObject effectOnHit)
    {
        SpawnEffectOnHit = effectOnHit;
    }
    public void HandleRicochet()
    {
        if (ricochedAlready >= ricochet)
        {
            Release();
        }
        else if (Physics.Raycast(transform.position, rb.linearVelocity.normalized, out RaycastHit hit, 1f))
        {
            Vector3 normal = hit.normal;
            Vector3 incomingV = rb.linearVelocity;
            Vector3 reflectDir = Vector3.Reflect(incomingV.normalized, normal);
            rb.linearVelocity = reflectDir * speed;
            SpawnEffect(transform.position);
            SetParticleTrailEffects(rb.linearVelocity); // the trail turns to the new direction
            ricochedAlready++;
        }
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

    /// <summary>
    /// Starts the projectile's trails facing away from <paramref name="direction"/>: the kit trail once per flight, and the
    /// ability's own trail prefab, which is kept on the projectile and restarted rather than made again.
    /// </summary>
    public void SetParticleTrailEffects(Vector3 direction) // -user.transform.right
    {
        if (!kitTrailAttached)
        {
            kitTrailAttached = true;
            int kitSizeMod = Mathf.Max(0, mods.SizeBonus);
            AbilityVfx.AttachProjectile(ability, transform, 1f + kitSizeMod / 2f);
        }

        GameObject wantedTrail = ability.ProjectileParticleSystem;
        if (wantedTrail == null)
        {
            if (particleTrailSystem != null) particleTrailSystem.SetActive(false);
            return;
        }

        if (particleTrailSystem == null || trailPrefab != wantedTrail)
        {
            if (particleTrailSystem != null) Destroy(particleTrailSystem);
            particleTrailSystem = Instantiate(wantedTrail, transform.position, Quaternion.identity, transform);
            trailPrefab = wantedTrail;
            trailBaseScale = particleTrailSystem.transform.localScale;
            trailSystems = particleTrailSystem.GetComponentsInChildren<ParticleSystem>(true);
        }

        Transform trail = particleTrailSystem.transform;
        trail.SetPositionAndRotation(transform.position, Quaternion.LookRotation(-direction));
        int sizeMod = mods.SizeBonus;
        trail.localScale = sizeMod > 0 ? trailBaseScale * (1 + sizeMod / 2f) : trailBaseScale;
        particleTrailSystem.SetActive(true);
        foreach (ParticleSystem system in trailSystems)
        {
            system.Clear(false);
            system.Play(false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (active)
        {
            if (other.gameObject.TryGetComponent(out NavMeshObstacle obstacle))
            {
                SpawnEffect(transform); // before the ricochet, which may end the projectile and put it away
                HandleRicochet();
            }
            else if (other.gameObject.TryGetComponent(out Projectile otherProjectileScript) || ignoreGameObjects.Contains(other.gameObject))
                return;

            else if (!other.TryGetComponent(out LivingBeing _))
            {
                // Trigger zones that aren't beings (other abilities' areas, interaction zones) don't stop a projectile.
                if (other.isTrigger) return;
                AbilityVfx.Impact(ability, transform.position, userLivingBeing);
                Release();
                return;
            }

            // Beings the ability can't affect (allies, the dead) are flown through, and each being is hit once.
            else if (!Targeting.TryResolveHit(other, userLivingBeing, ability, out LivingBeing otherLivingBeing) || !hitBeings.Add(otherLivingBeing))
                return;
            // Searing (heat buff) melts hostile projectiles: this one ends here, without effect.
            else if (otherLivingBeing.SE_Handler != null && otherLivingBeing.SE_Handler.MeltsProjectile(userLivingBeing))
            {
                AbilityVfx.Impact(ability, transform.position, userLivingBeing);
                Release();
            }
            else
            {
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
            Release();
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
        ReleaseAfter(.1f);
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

        for (int i = 0; i < maxSplit; i++)
        {
            Quaternion rotation = Quaternion.Euler(0, GeneralFunctions.FanAngle(i, maxSplit, SplitSpreadDegrees), 0);
            Vector3 direction = rotation * flightDirection;
            // Split projectiles stay local: every machine splits its own copy of the projectile when it hits.
            Projectile projectileScript = Spawn(ability.Projectile, transform.position, ability.Lifetime);

            if (ability.ElementTypes.Count != 0)
            {
                Material glowMaterial = ColorChanger.GetGlowStrengthByElement(ability.ElementTypes[0]);
                ColorChanger.ChangeMatByAffinity(projectileScript.meshRenderer, glowMaterial);
            }
            projectileScript.ignoreGameObjects.AddRange(ignoreGameObjects);
            projectileScript.ignoreGameObjects.Add(other.gameObject);
            projectileScript.hitBeings.UnionWith(hitBeings);

            projectileScript.splitAlready = splitAlready;
            projectileScript.SetActive(ability, userLivingBeing, mods);
            projectileScript.SetProjectilePhysics(direction);
            projectileScript.SetParticleTrailEffects(direction);
        }
    }
}
