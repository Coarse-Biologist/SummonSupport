using System;
using System.Collections;
using Unity.Mathematics;
using UnityEngine;

public class ChargeAbilityMono : MonoBehaviour
{
    private ChargeAbility chargeAbility;

    private Coroutine chargeCoroutine;
    private Rigidbody rb;
    private Transform originTransform;
    private Vector3 startLoc;
    private AbilityHandler abilityHandler;
    private LivingBeing caster;
    private Action<Vector3> arrived;
    private WaitForSeconds chargeTickRate = new WaitForSeconds(.1f);
    private GameObject trailEffect;
    [field: SerializeField] public float SpeedBoost { private set; get; } = 10;
    private float range = 0;
    private int alreadypierced = 0;
    private int maxPierce = 0;
    private bool fullBodyChargeAnimation = false;
    private const float ChargeFieldOfViewKick = 10f;
    private const float ChargeFieldOfViewSettle = .6f;

    /// <param name="onArrived">Null, or what waits for the charge to end (see CastContext.Arrived).</param>
    public void Charge(LivingBeing casterStats, ChargeAbility assignedAbility, Action<Vector3> onArrived = null)
    {
        arrived = onArrived;
        Debug.Log($"caster = {casterStats}. Assigned ability = {assignedAbility}");
        GameObject user = transform.parent.gameObject;
        chargeAbility = assignedAbility;
        abilityHandler = casterStats.abilityHandler;
        caster = casterStats;
        abilityHandler.Charging = true;
        ToggleStuckInAbilityAnimation(user, true);

        SetRunAnimation();
        range = chargeAbility.Range;
        SetAndApplyMods();



        originTransform = user.transform;
        rb = user.GetComponentInParent<Rigidbody>();
        chargeCoroutine = StartCoroutine(ChargeWhileLogical());
    }
    private void SetAndApplyMods()
    {
        Ability onHitAbility = chargeAbility.ActivateOnHit;
        ResolvedAbility onHitMods = ResolvedAbility.For(onHitAbility, caster);
        maxPierce = Mathf.Max(0, onHitMods.MaxPierce);
        range += onHitMods.SizeBonus;
        SpeedBoost += ResolvedAbility.For(chargeAbility, caster).SpeedBonus;

        if (caster.gameObject.TryGetComponent(out MovementScript movementScript))
        {
            SpeedBoost += movementScript.MovementSpeed;
        }
    }

    // Beings with charge animations wind up into a shoulder-first rush (ChargeStart runs into the ChargeLoop) and
    // skid to a stop at the end; others just run.
    private void SetRunAnimation()
    {
        AnimationControllerScript anim = abilityHandler.anim;
        if (anim == null) return;
        fullBodyChargeAnimation = anim.HasLayerState("ChargeStart", AnimationControllerScript.MovementLayer);
        if (fullBodyChargeAnimation)
            anim.HoldLayer("ChargeStart", AnimationControllerScript.MovementLayer);
        else if (caster.CharacterTag == CharacterTag.Player)
            anim.ChangeAnimation("Sprint", .1f);
        else anim.ChangeAnimation("Run", .1f);

        if (caster == PlayerStats.Instance && CameraShakeManager.Instance != null)
            CameraShakeManager.Instance.PunchFieldOfView(ChargeFieldOfViewKick, ChargeFieldOfViewSettle);
    }

    private IEnumerator ChargeWhileLogical()
    {
        if (chargeAbility.chargeTrail != null)
        {
            trailEffect = Instantiate(chargeAbility.chargeTrail, transform.position, originTransform.rotation, transform);
        }

        bool stillCharging = true;
        startLoc = transform.position;
        // A charge that gets blocked, or a copy of the caster on another machine that is moved by the network
        // and stops short, would otherwise never end and leave the caster stuck charging.
        float endTime = Time.time + range / Mathf.Max(1f, SpeedBoost) * 1.5f + .5f;
        while (stillCharging)
        {
            // Copies of the caster on other machines are kinematic and moved by NetworkTransform.
            if (!rb.isKinematic) rb.linearVelocity = originTransform.forward * SpeedBoost;
            if ((gameObject.transform.position - startLoc).magnitude > range || Time.time > endTime)
            {
                EndCharge();
            }
            yield return chargeTickRate;
        }
    }

    // Intended: the on-hit ability goes off on whatever the charge runs into (not only beings), and the charge
    // keeps going through, so pierce barely limits it. Don't narrow this to TryResolveHit without asking.
    void OnTriggerEnter(Collider collision)
    {
        Ability abilityToCast = chargeAbility.ActivateOnHit;
        if (abilityToCast == null)
        {
            EndCharge();
            return;
        }
        bool success = abilityToCast.Activate(new CastContext(caster));
        if (success)
        {
            if (chargeAbility.OnHitEffect != null)
            {
                AbilityVfx.PlayPrefab(chargeAbility.OnHitEffect, collision.transform.position, Quaternion.identity, collision.transform);
                alreadypierced++;
            }
            if (collision.transform.TryGetComponent(out LivingBeing chargedInto))
                AbilityVfx.HitBeing(chargeAbility, chargedInto, caster);
            if (alreadypierced > maxPierce)
                EndCharge();
        }
    }

    private void EndCharge()
    {
        if (trailEffect != null) Destroy(trailEffect);
        if (chargeCoroutine != null) StopCoroutine(chargeCoroutine);
        abilityHandler.Charging = false;
        if (fullBodyChargeAnimation && abilityHandler.anim != null)
            abilityHandler.anim.PlayLayerOnce("ChargeEnd", AnimationControllerScript.MovementLayer);
        ToggleStuckInAbilityAnimation(transform.parent.gameObject, false);
        Destroy(gameObject);

        // Raised once, however many colliders end the charge in the same step.
        Action<Vector3> onArrived = arrived;
        arrived = null;
        onArrived?.Invoke(caster.transform.position + caster.transform.forward * 10f);
    }



    private void ToggleStuckInAbilityAnimation(GameObject user, bool stuck)
    {
        Debug.Log($"user = {user} caster = {caster}");
        if (caster.CharacterTag != CharacterTag.Player)
        {
            AIStateHandler stateHandler = user.GetComponent<AIStateHandler>();
            stateHandler.SetStuckInAbilityAnimation(stuck);
        }

        else if (user.TryGetComponent(out PlayerMovement playerMovementScript))
        {
            if (stuck)
                playerMovementScript.PauseGame();
            else playerMovementScript.UnpauseGame();
        }

        else Debug.Log($"No CcState script or playermovement script found on the sought gameObject: {user}");
    }
}
