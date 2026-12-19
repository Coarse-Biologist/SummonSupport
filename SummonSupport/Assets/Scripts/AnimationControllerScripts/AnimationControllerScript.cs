using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class AnimationControllerScript : NetworkBehaviour, IElementalModelListener
{
    /// <summary>Upper-body layer: casts, throws, buffs, beams. Legs keep the movement animation.</summary>
    public const int AbilityLayer = 1;
    /// <summary>Full-body layer over everything: dashes and charges.</summary>
    public const int MovementLayer = 2;
    private const float LayerBlendIn = .06f;
    private const float LayerBlendOut = .15f;

    public Animator anim { get; private set; }
    [field: SerializeField] string AnimatorStringLine;
    public string currentMovementAnimation;
    private readonly Dictionary<int, Coroutine> layerRoutines = new();
    private readonly Dictionary<string, float> clipLengths = new();
    private RuntimeAnimatorController clipLengthsFor;

    private readonly NetworkVariable<FixedString64Bytes> networkMovement = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    // One per layer, so a dash and a cast started together both reach the other machines.
    private readonly NetworkVariable<LayerAnimation> networkLayer = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<LayerAnimation> networkMovementLayer = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    public struct LayerAnimation : IEquatable<LayerAnimation>, INetworkSerializeByMemcpy
    {
        public FixedString64Bytes clip;
        public int layer;
        public float duration;
        public bool hold;
        public int seq;

        public bool Equals(LayerAnimation other) => seq == other.seq && clip == other.clip && layer == other.layer;
    }

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        if (anim == null) throw new System.Exception($"Animation controller is null. it was not found among children objects.");
    }

    public override void OnNetworkSpawn()
    {
        networkMovement.OnValueChanged += OnRemoteMovement;
        networkLayer.OnValueChanged += OnRemoteLayer;
        networkMovementLayer.OnValueChanged += OnRemoteLayer;
        if (!IsOwner && networkMovement.Value.Length > 0) PlayMovementLocal(networkMovement.Value.ToString());
    }

    public override void OnNetworkDespawn()
    {
        networkMovement.OnValueChanged -= OnRemoteMovement;
        networkLayer.OnValueChanged -= OnRemoteLayer;
        networkMovementLayer.OnValueChanged -= OnRemoteLayer;
    }

    public void OnElementalModelChanged(ElementalModel current, bool isBaseModel)
    {
        if (current == null || current.Animator == null) return;
        anim = current.Animator;
        if (!string.IsNullOrEmpty(currentMovementAnimation)) anim.Play(currentMovementAnimation);
    }

    public void SetUpdateMode(AnimatorUpdateMode mode)
    {
        anim.updateMode = mode;
    }

    public void ChangeAnimation(string animationName, float crossFadeDuration = .2f)
    {
        if (anim != null)
            if (currentMovementAnimation != animationName)
            {
                currentMovementAnimation = animationName;
                anim.CrossFade(animationName, crossFadeDuration);
                if (IsSpawned && IsOwner) networkMovement.Value = animationName;
            }
    }

    public void ChangeMovementAnimation(float moveInputX, float moveInputY)
    {
        // Pick the nearest of the eight run directions. Comparing exact values only worked for keys: a stick
        // pushed forward reads e.g. (0.03, 0.98), which flickered between the two forward-diagonal runs.
        if (moveInputX * moveInputX + moveInputY * moveInputY < 0.0001f) return;
        int direction = Mathf.RoundToInt(Mathf.Atan2(moveInputY, moveInputX) * Mathf.Rad2Deg / 45f); // 0 = right, 2 = forward, -2 = back
        switch (direction)
        {
            case 2: ChangeAnimation("RunForward"); break;
            case -2: ChangeAnimation("RunBackward"); break;
            case 4:
            case -4: ChangeAnimation("StrafeLeft"); break;
            case 0: ChangeAnimation("StrafeRight"); break;
            case -1: ChangeAnimation("RunBackwardRight"); break;
            case -3: ChangeAnimation("RunBackwardLeft"); break;
            case 3: ChangeAnimation("RunRight"); break; // forward-left
            case 1: ChangeAnimation("RunLeft"); break; // forward-right
        }
    }

    /// <summary>
    /// Plays a state on an upper layer: the layer blends in, plays for animationDuration seconds, then blends out
    /// (or, with holdPose, stays on until something else plays on or clears that layer). Beings whose animator has
    /// no such layer or state are left alone. Copies of a being on other machines follow the owner's call.
    /// </summary>
    public void ChangeLayerAnimation(string animationName, int layerIndex, float animationDuration = 1f, bool holdPose = false)
    {
        if (!HasLayerState(animationName, layerIndex)) return;
        if (IsSpawned && !IsOwner) return;
        PlayLayerLocal(animationName, layerIndex, animationDuration, holdPose);
        ShareLayer(new LayerAnimation { clip = animationName, layer = layerIndex, duration = animationDuration, hold = holdPose });
    }

    /// <summary>
    /// Takes a layer off at once: its weight drops to 0 with no blend, so the base layer's animation (e.g. Run) shows
    /// straight away. Copies of a being on other machines follow the owner's call.
    /// </summary>
    public void ClearLayer(int layerIndex)
    {
        if (IsSpawned && !IsOwner) return;
        SeLayerWeight(layerIndex, 0f);
        ShareLayer(new LayerAnimation { layer = layerIndex }); // no clip: the layer is cleared
    }

    // Owner side: what plays on a layer reaches the other machines (OnRemoteLayer).
    private void ShareLayer(LayerAnimation layerAnimation)
    {
        if (!IsSpawned) return;
        NetworkVariable<LayerAnimation> shared = layerAnimation.layer >= MovementLayer ? networkMovementLayer : networkLayer;
        layerAnimation.seq = shared.Value.seq + 1;
        shared.Value = layerAnimation;
    }

    /// <summary>Plays a state on a layer once, for the length of its clip, then blends the layer out.</summary>
    public void PlayLayerOnce(string animationName, int layerIndex)
    {
        ChangeLayerAnimation(animationName, layerIndex, ClipLength(animationName));
    }

    /// <summary>Plays a state on a layer and keeps the layer on (a looping state, or a pose to hold).</summary>
    public void HoldLayer(string animationName, int layerIndex)
    {
        ChangeLayerAnimation(animationName, layerIndex, LayerBlendIn, true);
    }

    /// <summary>
    /// Plays an ability state that runs into Reload on the ability layer. Reload puts the cast potion back on the belt
    /// (FootStepSoundInvoker.TriggerPotionReturnToBelt) and its last event (ResetAnimLayerWeight) clears the layer,
    /// so the layer is held until then instead of being blended out when the ability's own clip ends.
    /// </summary>
    public void PlayAbilityThenReload(string animationName)
    {
        HoldLayer(animationName, AbilityLayer);
    }

    /// <summary>Length in seconds of the controller's clip with this name (the new states are named after their clips).</summary>
    public float ClipLength(string clipName)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return 0f;
        if (clipLengthsFor != anim.runtimeAnimatorController)
        {
            clipLengths.Clear();
            clipLengthsFor = anim.runtimeAnimatorController;
            foreach (AnimationClip clip in clipLengthsFor.animationClips)
                if (clip != null) clipLengths.TryAdd(clip.name, clip.length);
        }
        return clipLengths.TryGetValue(clipName, out float length) ? length : 0f;
    }

    /// <summary>Whether the base layer has a state of this name (a creature's controller may lack one, e.g. Walk).</summary>
    public bool HasState(string animationName) => anim != null && anim.HasState(0, Animator.StringToHash(animationName));

    /// <summary>Walking pace: the Walk state where the creature has one, else Run.</summary>
    public void ChangeToWalk(float crossFadeDuration = .2f) => ChangeAnimation(HasState("Walk") ? "Walk" : "Run", crossFadeDuration);

    private static readonly string[] MeleeStates = { "Melee", "Melee2", "Melee3" };
    private readonly System.Collections.Generic.List<string> meleeChoices = new();

    /// <summary>
    /// A melee swing: one of the Melee states the creature has (Melee, Melee2, Melee3), at random and, where it has
    /// more than one, never the swing it is already playing, so swings in a row vary.
    /// </summary>
    public void ChangeToMelee(float crossFadeDuration = .2f)
    {
        meleeChoices.Clear();
        foreach (string state in MeleeStates)
            if (HasState(state)) meleeChoices.Add(state);
        if (meleeChoices.Count > 1) meleeChoices.Remove(currentMovementAnimation);
        ChangeAnimation(meleeChoices.Count > 0 ? meleeChoices[UnityEngine.Random.Range(0, meleeChoices.Count)] : "Melee", crossFadeDuration);
    }

    public bool HasLayerState(string animationName, int layerIndex)
    {
        return anim != null && layerIndex > 0 && layerIndex < anim.layerCount && anim.HasState(layerIndex, Animator.StringToHash(animationName));
    }

    public void SeLayerWeight(int layerIndex, float weight)
    {
        if (anim == null || layerIndex >= anim.layerCount) return;
        StopLayerRoutine(layerIndex);
        anim.SetLayerWeight(layerIndex, weight);
    }

    private void OnRemoteMovement(FixedString64Bytes previous, FixedString64Bytes next)
    {
        if (IsOwner) return;
        PlayMovementLocal(next.ToString());
    }

    private void OnRemoteLayer(LayerAnimation previous, LayerAnimation next)
    {
        if (IsOwner) return;
        if (next.clip.Length == 0)
        {
            SeLayerWeight(next.layer, 0f);
            return;
        }
        if (!HasLayerState(next.clip.ToString(), next.layer)) return;
        PlayLayerLocal(next.clip.ToString(), next.layer, next.duration, next.hold);
    }

    private void PlayMovementLocal(string animationName)
    {
        if (anim == null || currentMovementAnimation == animationName) return;
        currentMovementAnimation = animationName;
        anim.CrossFade(animationName, .2f);
    }

    private void PlayLayerLocal(string animationName, int layerIndex, float animationDuration, bool holdPose)
    {
        // A new animation on a layer replaces the old one, so the old one's timer must not lower the weight under it.
        StopLayerRoutine(layerIndex);
        layerRoutines[layerIndex] = StartCoroutine(ChangeLayerRoutine(layerIndex, animationName, animationDuration, holdPose));
    }

    private void StopLayerRoutine(int layerIndex)
    {
        if (layerRoutines.TryGetValue(layerIndex, out Coroutine running) && running != null) StopCoroutine(running);
        layerRoutines.Remove(layerIndex);
    }

    private IEnumerator ChangeLayerRoutine(int layerIndex, string animationName, float duration, bool holdPose)
    {
        float weight = anim.GetLayerWeight(layerIndex);
        // Already showing something on this layer: blend from that pose instead of snapping.
        if (weight > .01f) anim.CrossFadeInFixedTime(animationName, LayerBlendIn, layerIndex, 0f);
        else anim.Play(animationName, layerIndex, 0f);

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            weight = Mathf.MoveTowards(weight, 1f, Time.deltaTime / LayerBlendIn);
            anim.SetLayerWeight(layerIndex, weight);
            yield return null;
        }
        anim.SetLayerWeight(layerIndex, 1f);

        if (holdPose)
        {
            layerRoutines.Remove(layerIndex);
            yield break;
        }
        yield return BlendLayerOut(layerIndex);
    }

    private IEnumerator BlendLayerOut(int layerIndex)
    {
        float weight = anim.GetLayerWeight(layerIndex);
        while (weight > 0f)
        {
            weight = Mathf.MoveTowards(weight, 0f, Time.deltaTime / LayerBlendOut);
            anim.SetLayerWeight(layerIndex, weight);
            yield return null;
        }
        layerRoutines.Remove(layerIndex);
    }
}
