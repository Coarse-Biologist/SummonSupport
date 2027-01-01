using UnityEngine;
using UnityEngine.InputSystem;
using SummonSupportEvents;
using Unity.Cinemachine;
using Unity.Netcode.Components;
using System;
using System.Collections.Generic;


public class PlayerMovement : MovementScript
{
    #region class Variables
    private Vector2 moveInput;
    public Camera mainCamera;
    private LivingBeing playerStats;
    [SerializeField] private PlayerInputActions inputActions;
    [field: SerializeField] public GameObject DashDust { private set; get; }

    private Rigidbody rb;
    private bool dashing = false;
    private bool canDash = true;
    private bool paused = false;
    public bool usingUI { private set; get; } = false;
    private AnimationControllerScript anim;

    private UnityEngine.BoxCollider playerCollider;
    private Vector3 colliderSize;

    private const float DashFieldOfViewKick = 7f;
    private const float DashFieldOfViewSettle = .35f;
    // While dashing the collider is this much narrower, so the player slips past others. Its height stays: a shorter
    // box would lift its bottom off the ground, the player would drop or ride over bumps that far, and the box would
    // come back that deep in the ground.
    private const float DashColliderWidthScale = .1f;





    #endregion

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.Locked;   // Locks the cursor to the center of the screen
        Cursor.visible = false;
        rb = GetComponent<Rigidbody>();

        playerCollider = GetComponent<BoxCollider>();
        colliderSize = playerCollider.size;

        mainCamera = Camera.main;
        inputActions = new PlayerInputActions();
        playerStats = GetComponent<LivingBeing>();
        anim = GetComponent<AnimationControllerScript>();
        if (anim == null) throw new System.Exception($"Animation controller is null. it was not found among children objects.");


    }

    #region Enable and Disable event subscriptions
    private void OnEnable()
    {
        EventDeclarer.UsingUI?.AddListener(SetUsingUI);

        EventDeclarer.UnpauseGame?.AddListener(UnpauseGame);
        EventDeclarer.PauseGame?.AddListener(PauseGame);

        inputActions ??= new PlayerInputActions();
        inputActions.Player.Enable();
        inputActions.Player.Move.performed += OnWASD;
        inputActions.Player.Move.canceled += OnWASD;
        inputActions.Player.Dash.performed += OnUseDash;
        inputActions.Player.CommandMinion.performed += SendMinionCommandContext;
        inputActions.Player.MinionFollowPlayer.performed += SendRequestToFollowPlayer;

        inputActions.Player.TogglePauseGame.performed += ToggleGamePause;

    }

    private void OnDisable()
    {
        EventDeclarer.UsingUI?.RemoveListener(SetUsingUI);

        EventDeclarer.UnpauseGame?.RemoveListener(UnpauseGame);
        EventDeclarer.PauseGame.RemoveListener(PauseGame);

        inputActions.Player.Move.performed -= OnWASD;
        inputActions.Player.Move.canceled -= OnWASD;
        inputActions.Player.Dash.performed -= OnUseDash;
        inputActions.Player.CommandMinion.performed -= SendMinionCommandContext;
        inputActions.Player.MinionFollowPlayer.performed -= SendRequestToFollowPlayer;

        inputActions.Player.TogglePauseGame.performed -= ToggleGamePause;

        inputActions.Player.Disable();
    }
    #endregion

    #region Dash logic
    private void OnUseDash(InputAction.CallbackContext context)
    {
        // A / Cross also presses menu buttons; it only dashes when no menu has the controller.
        if (playerStats.Dead || paused || Flying || MenuNavigation.HasMenuFocus()) return;
        if (Math.Abs(moveInput.x) <= .2 && Math.Abs(moveInput.y) <= .2) return;
        if (canDash)
        {
            canDash = false;
            dashing = true;
            playerCollider.size = new Vector3(colliderSize.x * DashColliderWidthScale, colliderSize.y, colliderSize.z * DashColliderWidthScale);
            // Slippery (water buff) makes dashes last longer.
            float dashDuration = playerStats.SE_Handler != null ? DashDuration * playerStats.SE_Handler.DashDurationFactor : DashDuration;
            Invoke("ReturnToNormalSpeed", dashDuration);
            Invoke("ReadyDash", DashCoolDown);
            if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.PunchFieldOfView(DashFieldOfViewKick, DashFieldOfViewSettle);
            // A sprinter's start, its burst held for the dash (and seen in full when the dash is shorter); then the
            // run on the base layer takes over at once.
            anim.HoldLayer("DashStart", AnimationControllerScript.MovementLayer);
            Invoke(nameof(EndDashAnimation), Mathf.Max(dashDuration, anim.ClipLength("DashStart")));
            if (PlayerAbilityHandler.DashAbility != null) playerStats.abilityHandler.TriggerAbility(PlayerAbilityHandler.DashAbility);
            else
            {
                Vector3 moveDirection = new Vector3(moveInput.x, 0, moveInput.y);
                // make dash dust instance face the opposite direction of player movement. 
                Quaternion dustRotation = Quaternion.LookRotation(-moveDirection, Vector3.right);
                SpawnDashDust(transform.position, dustRotation);
                if (TryGetComponent(out NetworkPlayer networkPlayer)) networkPlayer.ShareDashDust(transform.position, dustRotation);
            }
        }
    }

    /// <summary>
    /// Moves the player at once, without sliding there: a loaded save's position, or arriving in another village.
    /// Online, only the owner may move its player; it reaches everyone.
    /// </summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        Vector3 moved = position - transform.position;
        if (TryGetComponent(out NetworkTransform networkTransform) && networkTransform.IsSpawned)
            networkTransform.Teleport(position, rotation, transform.localScale);
        else transform.SetPositionAndRotation(position, rotation);
        if (rb == null) rb = GetComponent<Rigidbody>();
        rb.position = position;
        rb.linearVelocity = Vector3.zero;
        EndFlight();
        // The camera follows from where the player now is, instead of sweeping across the distance.
        CinemachineCore.OnTargetObjectWarped(transform, moved);
    }

    /// <summary>Shows the dust of a dash made without a dash ability. Also used for other players' dashes.</summary>
    public void SpawnDashDust(Vector3 position, Quaternion rotation)
    {
        if (DashDust == null) return;
        Destroy(Instantiate(DashDust, position, rotation), DashDuration);
    }


    #region Flying (FlyingDashAbility)
    private Vector3 flightVelocity; // along the ground
    private float flightHeight, flightSeconds, flightTime;

    /// <summary>Whether a flying dash carries the player right now.</summary>
    public bool Flying { get; private set; }

    /// <summary>
    /// Own player only: throws the player through the air in an arc, the way it is walking or else ahead, over the beings in
    /// between. It rises and falls faster than gravity would have it, which is only for the flight.
    /// </summary>
    public void Fly(float distance, float height, float seconds)
    {
        Vector3 way = moveInput.magnitude > .2f ? new Vector3(moveInput.x, 0f, moveInput.y).normalized : Vector3.forward;
        flightVelocity = transform.TransformDirection(way) * (distance / seconds);
        flightHeight = height;
        flightSeconds = seconds;
        flightTime = 0f;
        Flying = true;
        playerCollider.excludeLayers = Targeting.LivingBeingMask;
        if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.PunchFieldOfView(DashFieldOfViewKick, seconds);
        anim.HoldLayer("DashStart", AnimationControllerScript.MovementLayer);
    }

    private void HandleFlight()
    {
        if (flightTime >= flightSeconds)
        {
            EndFlight();
            return;
        }
        float climb = 4f * flightHeight / flightSeconds * (1f - 2f * flightTime / flightSeconds);
        rb.linearVelocity = flightVelocity + Vector3.up * climb;
        flightTime += Time.fixedDeltaTime;
    }

    private void EndFlight()
    {
        if (!Flying) return;
        Flying = false;
        playerCollider.excludeLayers = 0;
        EndDashAnimation();
    }
    #endregion

    private void EndDashAnimation() => anim.ClearLayer(AnimationControllerScript.MovementLayer);

    private void ReadyDash()
    {
        canDash = true;
    }
    private void ReturnToNormalSpeed()
    {
        dashing = false;
        playerCollider.size = colliderSize;

    }


    // The player animates with game time: frozen while paused, normal when playing. (The alchemy bench switches to
    // unscaled time itself, after pausing, so the crafting animation plays while the game is paused.)
    public void UnpauseGame()
    {
        anim.SetUpdateMode(AnimatorUpdateMode.Normal);
        paused = false;
    }
    public void PauseGame()
    {
        anim.SetUpdateMode(AnimatorUpdateMode.Normal);
        paused = true;
    }

    // Set from the state, not flipped, so a missed or repeated event can't leave it the wrong way round.
    public void SetUsingUI(bool isUsing)
    {
        usingUI = isUsing;
        // Online the game goes on meanwhile, so a player who was walking stops instead of sliding on.
        if (isUsing) rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
    }
    #endregion

    #region WASD logic
    private void OnWASD(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }

    private void HandleMove()
    {
        Vector3 velocity = rb.linearVelocity;

        if (Math.Abs(moveInput.x) > .01f || Math.Abs(moveInput.y) > .01f)
        {
            float calculatedSpeed = dashing
                ? MovementSpeed + DashBoost
                : MovementSpeed;

            Vector3 moveDirection = transform.TransformDirection(
                new Vector3(moveInput.x, 0, moveInput.y)
            ).normalized;

            anim.ChangeMovementAnimation(moveInput.x, moveInput.y);

            velocity.x = moveDirection.x * calculatedSpeed * MovementSpeed;
            velocity.z = moveDirection.z * calculatedSpeed * MovementSpeed;
        }
        else
        {
            velocity.x = 0f;
            velocity.z = 0f;

            anim.ChangeAnimation("Idle", .2f);
        }

        rb.linearVelocity = velocity;
    }



    #endregion

    #region Look Direction
    private void HandleLook()
    {
        // The camera found at Awake can be gone: the player may have been created before the level it plays in.
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;
        transform.rotation = Quaternion.Euler(0f, mainCamera.transform.eulerAngles.y, 0f);
    }

    #endregion

    private const float CommandRange = 20f;
    private readonly List<LivingBeing> commandCandidates = new();
    private void SendRequestToFollowPlayer(InputAction.CallbackContext context)
    {
        CommandMinion.CommandMinionToFollowPlayer(playerStats);
    }

    private void SendMinionCommandContext(InputAction.CallbackContext context)
    {
        if (playerStats.Dead || paused) return;
        Vector3 cameraForward = Camera.main.transform.forward;
        Vector3 adjustedForward = new Vector3(cameraForward.x, cameraForward.y + .15f, cameraForward.z);
        // The nearest hostile being in a 2 m wide line ahead, found the same way abilities find targets.
        Transform spawn = playerStats.abilityHandler.abilitySpawn.transform;
        TargetQuery query = TargetQuery.Line(new Aim(spawn.position, spawn.forward, spawn.position + spawn.forward * CommandRange), CommandRange, 2f, 0);
        query.Order = TargetOrder.Nearest;
        Targeting.Find(playerStats, null, query, commandCandidates);
        LivingBeing target = commandCandidates.Find(being => Relationships.Between(playerStats, being) == Relation.Hostile);
        commandCandidates.Clear();

        if (target != null)
            CommandMinion.CommandMinionToAttack(target);
        else if (FirstVisibleHit(new Ray(spawn.position, adjustedForward), 300, out RaycastHit hit))
        {
            CommandMinion.HandleCommand(hit);
        }
    }

    // What the ray meets first, triggers left out: quest areas and the reach of benches and doors are invisible, and
    // minions would be sent to their edge. But a fallen one's reach counts, so it is easy to send another to revive it.
    private static bool FirstVisibleHit(Ray ray, float range, out RaycastHit first)
    {
        first = default;
        float nearest = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(ray, range))
        {
            if (hit.distance >= nearest || (hit.collider.isTrigger && !hit.collider.TryGetComponent(out Revivable _))) continue;
            nearest = hit.distance;
            first = hit;
        }
        return first.collider != null;
    }

    private void FixedUpdate()
    {
        if (playerStats.Dead)
        {
            EndFlight();
            anim.ChangeAnimation("Death", 1f);
            return;
        }

        if (!paused)
        {
            if (Flying) HandleFlight();
            else HandleMove();

            HandleLook();
        }
    }

    private void ToggleGamePause(InputAction.CallbackContext context)
    {
        if (usingUI) return;
        // Online the pause menu is shared: this opens or closes it for everyone.
        PauseGameHandler.RequestPauseMenu(!paused);
    }

}
