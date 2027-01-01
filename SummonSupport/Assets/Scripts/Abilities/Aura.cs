using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Splines;


public class Aura : MonoBehaviour, IEffectHolder
{
    public const string AuraGroupSuffix = " Aura Group";

    LivingBeing caster;
    Ability ability;


    List<LivingBeing> ignoreTargets = new();
    // The beings this aura applied its effects to and that are still inside it. Their lasting effects from this aura
    // (burns, slows...) last while they stay and end when they leave or the aura is gone (see IEffectHolder).
    private readonly HashSet<LivingBeing> heldTargets = new();
    [SerializeField] public float ActivationTime { get; private set; } = .5f;
    [field: SerializeField] public float SizeScalar = .1f;
    private bool Active = false;
    private Collider capsuleCollider;

    private LivingBeing target;
    private ParticleSystem ps;
    private float radius = 0;
    private float speed = 1;
    private float duration;
    private int maxSplit = 0;
    private int splitAlready = 0;



    void Start()
    {
        if (gameObject.TryGetComponent(out ParticleSystem systemParticular))
            ps = systemParticular;
    }

    /// <summary>
    /// An empty object that holds the auras of one cast (so splits and the hierarchy keep them together), removed
    /// once its last aura is gone.
    /// </summary>
    /// <param name="followCaster">True for auras that move with their caster (an aura ability); false for objects
    /// placed in the world (conjured traps, walls), whose group stays where it is.</param>
    public static Transform CreateAuraGroup(LivingBeing caster, Ability ability, bool followCaster)
    {
        if (caster == null || ability == null) return null;

        string abilityName = string.IsNullOrEmpty(ability.Name) ? ability.name : ability.Name;
        if (abilityName.EndsWith(" Aura"))
            abilityName = abilityName.Substring(0, abilityName.Length - 5);

        GameObject group = new($"{abilityName}{AuraGroupSuffix}");
        if (followCaster) group.transform.SetParent(caster.transform, false);
        else group.transform.position = caster.transform.position;
        return group.transform;
    }

    private void OnDestroy()
    {
        Transform parent = transform.parent;
        if (parent != null && parent.name.EndsWith(AuraGroupSuffix) && parent.childCount <= 1)
            Destroy(parent.gameObject, .1f);
    }

    /// <param name="applySelfEffects">False for extra auras of the same cast, so the caster gets its own effects once.</param>
    public void HandleInstantiation(LivingBeing caster, LivingBeing target, Ability ability, bool applySelfEffects = true)
    {

        SetAuraStats(caster, target, ability);

        HandleConjureAbilitySpecifics();

        if (ability is AuraAbility auraAbility)
            radius = auraAbility.Radius;

        AddMods();

        StartSplitSeek();

        AlterApparentRadius();

        AbilityVfx.Area(ability, transform.position, Mathf.Max(1f, radius));

        // Split auras pick their target first and should only apply effects when they reach it.
        if (splitAlready <= 0)
            CheckTargetsAtSpawnTime();

        // Splits are part of the same cast, so only the first aura gives the caster its own effects. They are the cast's,
        // not the area's, so they last the ability's duration wherever the caster goes.
        if (applySelfEffects && splitAlready <= 0)
            CombatStatHandler.HandleEffectPackage(ability, caster, caster, ability.SelfEffects);


        Destroy(gameObject, duration);

    }
    private void AlterApparentRadius()
    {
        gameObject.transform.localScale *= 1 + radius * SizeScalar;
        if (gameObject.TryGetComponent(out CapsuleCollider collider))
        {
            collider.radius *= 1 + radius * .5f;
        }
        LivingBeing wearer = GetComponentInParent<LivingBeing>();
        if (wearer != null) FitTo(wearer);
    }

    // The ring of an aura a being wears runs around its body, and the aura's reach always goes farther than the ring.
    private void FitTo(LivingBeing wearer)
    {
        const float ReachBeyondBody = 1f; // metres, at least
        if (!wearer.TryGetComponent(out Collider body) || !TryGetComponent(out ParticleSystem particles)) return;
        // A box's own sides: its bounds change as it turns.
        Vector3 size = body is BoxCollider box ? Vector3.Scale(box.size, box.transform.lossyScale) : body.bounds.size;
        float bodyRadius = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.z)) * .5f;

        ParticleSystem.ShapeModule ring = particles.shape;
        float larger = bodyRadius / (ring.radius * ring.scale.x * transform.localScale.x); // these auras' particles don't scale with the wearer
        // A longer ring needs more to fill it: partly more particles, partly larger ones.
        float fuller = Mathf.Sqrt(Mathf.Max(1f, larger));
        ring.radius *= larger;
        ring.donutRadius *= fuller;
        ParticleSystem.MainModule main = particles.main;
        main.startSizeMultiplier *= fuller;
        main.maxParticles = Mathf.CeilToInt(main.maxParticles * fuller);
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTimeMultiplier *= fuller;

        if (TryGetComponent(out CapsuleCollider reach))
            reach.radius = Mathf.Max(reach.radius, (bodyRadius + ReachBeyondBody) / Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z)));
    }
    private void HandleConjureAbilitySpecifics()
    {
        if (ability is ConjureAbility conjureAbility)
        {
            radius = conjureAbility.Radius;
            speed = conjureAbility.Speed;
        }
    }
    public void SetAuraStats(LivingBeing caster, LivingBeing target, Ability ability)
    {
        duration = ability.Duration;
        this.caster = caster;
        this.ability = ability;
        this.target = target;

        Activate();

    }
    public void CheckTargetsAtSpawnTime()
    {
        Vector3 position = transform.position;
        Collider[] hits = Physics.OverlapCapsule(position + Vector3.up, position - Vector3.up, radius);
        foreach (Collider hitObject in hits)
        {
            if (!Targeting.TryResolveHit(hitObject, caster, ability, out LivingBeing livingBeing, allowSelf: true)) continue;
            if (ignoreTargets.Contains(livingBeing) || heldTargets.Contains(livingBeing)) continue;
            HandleTriggerEntered(livingBeing);
        }
    }

    private void AddMods()
    {
        ResolvedAbility mods = ResolvedAbility.For(ability, caster);
        duration = mods.DurationOf(duration);
        radius += mods.Size;
        speed += mods.Speed;
        maxSplit = Mathf.Max(0, mods.MaxSplit);
    }

    private void StartSplitSeek()
    {
        if (splitAlready <= 0) return;
        if (ability is ChasingAuraAbility hunter) hunter.SendAfter(this, target, ResolvedAbility.For(ability, caster));
        // Other splits with no valid target stay where they spawned.
        else if (target != null) StartCoroutine(SeekTarget(target));
    }

    private void Activate()
    {
        Active = true;

    }

    void OnTriggerEnter(Collider other)
    {
        if (Active)
        {
            if (Targeting.TryResolveHit(other, caster, ability, out LivingBeing otherLivingBeing, allowSelf: true))
            {
                // Beings already hit at spawn time are inside, so their trigger entry right after must not hit them again.
                if (!ignoreTargets.Contains(otherLivingBeing) && !heldTargets.Contains(otherLivingBeing))
                    HandleTriggerEntered(otherLivingBeing);
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.gameObject.TryGetComponent(out LivingBeing otherLivingBeing))
            heldTargets.Remove(otherLivingBeing);
    }

    public bool IsHolding(LivingBeing being)
    {
        return being != null && heldTargets.Contains(being);
    }
    private void SpawnOnHitEffect(LivingBeing targetLivingBeing, GameObject SpawnEffectOnHit)
    {
        AbilityVfx.PlayPrefab(SpawnEffectOnHit, targetLivingBeing.transform.position, Quaternion.identity, targetLivingBeing.transform);
    }



    // Only for beings the ability can affect (see Targeting.TryResolveHit).
    private void HandleTriggerEntered(LivingBeing otherLivingBeing)
    {
        if (ability.OnHitEffect != null)
        {
            SpawnOnHitEffect(otherLivingBeing, ability.OnHitEffect);
        }
        AbilityVfx.HitBeing(ability, otherLivingBeing, caster, ticking: true);
        heldTargets.Add(otherLivingBeing);
        CombatStatHandler.HandleEffectPackage(ability, caster, otherLivingBeing, ability.TargetEffects, this);

        if (splitAlready < maxSplit)
        {
            SplitAura(otherLivingBeing);
        }
    }
    private LivingBeing FindSplitTarget(LivingBeing justHit, int splitIndex)
    {
        if (caster == null || ability == null) return null;

        float searchRadius = 10f;
        if (ability is ConjureAbility conjureAbility && conjureAbility.SearchRadius > 0)
            searchRadius = conjureAbility.SearchRadius;
        else if (ability is AuraAbility auraAbility && auraAbility.SplitSearchRadius > 0)
            searchRadius = auraAbility.SplitSearchRadius;

        // Nearest first.
        List<LivingBeing> candidates = new();
        Targeting.Find(caster, ability, TargetQuery.Sphere(transform.position, searchRadius), candidates);
        candidates.RemoveAll(candidate => candidate == justHit || ignoreTargets.Contains(candidate));
        if (candidates.Count == 0) return null;

        // Spread successive splits across nearby targets instead of stacking them on one being.
        return candidates[(Mathf.Max(1, splitIndex) - 1) % candidates.Count];
    }

    private void SplitAura(LivingBeing livingBeing)
    {
        GameObject newObject = null;
        Transform auraParent = transform.parent;
        if (ability is ConjureAbility conjureAbility)
            newObject = Instantiate(conjureAbility.ObjectToSpawn, transform.position, transform.rotation, auraParent);
        else if (ability is AuraAbility auraAbility)
            newObject = Instantiate(auraAbility.AuraObject, transform.position, transform.rotation, auraParent);

        if (newObject == null) return;

        splitAlready += 1;
        LivingBeing splitTarget = FindSplitTarget(livingBeing, splitAlready);

        if (newObject.TryGetComponent(out Aura newAura))
        {
            // Set split state before spawning so spawn-time target checks cannot cascade.
            newAura.splitAlready = splitAlready;
            newAura.ignoreTargets.AddRange(ignoreTargets);
            newAura.ignoreTargets.Add(livingBeing);
            newAura.HandleInstantiation(caster, splitTarget, ability);
        }
        else Destroy(newObject);
    }

    /// <summary>
    /// Sends the aura after a being its ability affects, at its feet, until the aura runs out. When that one dies it goes
    /// for the nearest other one within <paramref name="searchRadius"/>.
    /// </summary>
    public void Chase(LivingBeing first, float metersPerSecond, float searchRadius) => StartCoroutine(ChaseTargets(first, metersPerSecond, searchRadius));

    private IEnumerator ChaseTargets(LivingBeing quarry, float metersPerSecond, float searchRadius)
    {
        const float SearchSeconds = .25f;
        List<LivingBeing> found = new();
        float nextSearch = 0f;
        while (true)
        {
            if (quarry == null || quarry.Dead)
            {
                quarry = null;
                if (Time.time >= nextSearch)
                {
                    nextSearch = Time.time + SearchSeconds;
                    Targeting.Find(caster, ability, TargetQuery.Sphere(transform.position, searchRadius), found);
                    quarry = found.Find(being => !ignoreTargets.Contains(being)); // a split does nothing to whom it split off from
                }
            }
            if (quarry != null) transform.position = Vector3.MoveTowards(transform.position, quarry.transform.position, metersPerSecond * Time.deltaTime);
            yield return null;
        }
    }

    private IEnumerator SeekTarget(LivingBeing target)
    {
        bool usesRigidbody = TryGetComponent(out Rigidbody rb);

        while (target != null)
        {
            Vector3 directionToTarget = target.transform.position - transform.position;

            if (directionToTarget.sqrMagnitude <= radius * radius)
                yield break;

            Vector3 direction = directionToTarget.normalized;
            if (usesRigidbody)
                rb.linearVelocity = direction * speed;
            else
                transform.position += direction * speed * Time.deltaTime;

            transform.LookAt(target.transform.position);

            yield return null;
        }
    }

}

