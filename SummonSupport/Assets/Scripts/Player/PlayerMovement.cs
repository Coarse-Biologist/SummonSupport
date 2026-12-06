using UnityEngine;
using UnityEngine.InputSystem;
using SummonSupportEvents;
using System;
using System.Collections.Generic;


public class PlayerMovement : MovementScript
{
    #region class Variables
    private Vector2 moveInput;
    public Camera mainCamera;
    private LivingBeing playerStats;
    [SerializeField] private PlayerInputActions inputActions;
    private Vector2 lookInput;
    private Vector3 worldPosition;
    Vector3 moveDirection;
    [field: SerializeField] public GameObject DashDust { private set; get; }

    private Rigidbody rb;
    private bool dashing = false;
    private bool canDash = true;
    GameObject DashDustInstance = null;
    private bool paused = false;
    public bool usingUI { private set; get; } = false;
    private AnimationControllerScript anim;

    private UnityEngine.CapsuleCollider playerCollider;
    private float colliderRadius;

    private const float DashFieldOfViewKick = 7f;
    private const float DashFieldOfViewSettle = .35f;





    #endregion

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.Locked;   // Locks the cursor to the center of the screen
        Cursor.visible = false;
        rb = GetComponent<Rigidbody>();

        playerCollider = GetComponent<CapsuleCollider>();
        colliderRadius = playerCollider.radius;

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
        EventDeclarer.SpeedAttributeChanged?.AddListener(SetMovementAttribute);
        inputActions.Player.Enable();
        inputActions.Player.Move.performed += OnWASD;
        inputActions.Player.Move.canceled += OnWASD;
        inputActions.Player.Dash.performed += OnUseDash;
        inputActions.Player.LookDirection.performed += OnLook;
        inputActions.Player.CommandMinion.performed += SendMinionCommandContext;
        inputActions.Player.TogglePauseGame.performed += ToggleGamePause;

    }

    private void OnDisable()
    {
        EventDeclarer.UsingUI?.RemoveListener(SetUsingUI);

        EventDeclarer.UnpauseGame?.RemoveListener(UnpauseGame);
        EventDeclarer.PauseGame.RemoveListener(PauseGame);


        EventDeclarer.SpeedAttributeChanged?.RemoveListener(SetMovementAttribute);
        inputActions.Player.Move.performed -= OnWASD;
        inputActions.Player.Move.canceled -= OnWASD;
        inputActions.Player.Dash.performed -= OnUseDash;
        inputActions.Player.LookDirection.performed -= OnLook;
        inputActions.Player.CommandMinion.performed -= SendMinionCommandContext;
        inputActions.Player.TogglePauseGame.performed -= ToggleGamePause;

        inputActions.Player.Disable();
    }
    #endregion

    #region Dash logic
    private void OnUseDash(InputAction.CallbackContext context)
    {
        // A / Cross also presses menu buttons; it only dashes when no menu has the controller.
        if (playerStats.Dead || paused || MenuNavigation.HasMenuFocus()) return;
        if (Math.Abs(moveInput.x) <= .2 && Math.Abs(moveInput.y) <= .2) return;
        //if (Math.Abs(input.x) <= .2 || Math.Abs(input.y) <= .2) return;
        if (canDash)
        {
            canDash = false;
            dashing = true;
            playerCollider.radius = .01f; // make collider slippery thin
            Invoke("ReturnToNormalSpeed", DashDuration);
            Invoke("ReadyDash", DashCoolDown);
            if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.PunchFieldOfView(DashFieldOfViewKick, DashFieldOfViewSettle);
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

    /// <summary>Shows the dust of a dash made without a dash ability. Also used for other players' dashes.</summary>
    public void SpawnDashDust(Vector3 position, Quaternion rotation)
    {
        if (DashDust == null) return;
        DashDustInstance = Instantiate(DashDust, position, rotation);
        Destroy(DashDustInstance, DashDuration);
    }


    private void ReadyDash()
    {
        canDash = true;
    }
    private void ReturnToNormalSpeed()
    {
        dashing = false;
        playerCollider.radius = colliderRadius;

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
    }
    #endregion

    #region WASD logic
    private void OnWASD(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }
    private void HandleMove1()
    {

        if (Math.Abs(moveInput.x) > .01 || Math.Abs(moveInput.y) > .01)
        {
            float calculatedSpeed;
            if (dashing)
                calculatedSpeed = MovementSpeed + DashBoost;
            else
                calculatedSpeed = MovementSpeed;

            Vector3 moveDirection = transform.TransformDirection(new Vector3(moveInput.x, 0, moveInput.y)).normalized;
            anim.ChangeMovementAnimation(moveInput.x, moveInput.y);

            //Vector3 force = moveDirection * calculatedSpeed * 100f;
            //rb.AddForce(force, ForceMode.Acceleration);
            Vector3 velocity = rb.linearVelocity;

            velocity.x = moveDirection.x * calculatedSpeed;
            velocity.z = moveDirection.z * calculatedSpeed;
        }
        else anim.ChangeAnimation("Idle", .2f);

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
    public void OnLook(InputAction.CallbackContext context)
    {
        lookInput = context.ReadValue<Vector2>();
    }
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

    private void SendMinionCommandContext(InputAction.CallbackContext context)
    {
        if (playerStats.Dead || paused) return;
        Vector3 cameraForward = Camera.main.transform.forward;
        Vector3 adjustedForward = new Vector3(cameraForward.x, cameraForward.y + .15f, cameraForward.z);

        // The nearest hostile being in a 2 m wide line ahead, found the same way abilities find targets.
        Transform spawn = playerStats.abilityHandler.abilitySpawn.transform;
        TargetQuery query = TargetQuery.Line(new Aim(playerStats.transform.position, spawn.forward, spawn.position + spawn.forward * CommandRange), CommandRange, 2f, 0);
        query.Order = TargetOrder.Nearest;
        Targeting.Find(playerStats, null, query, commandCandidates);
        LivingBeing target = commandCandidates.Find(being => Relationships.Between(playerStats, being) == Relation.Hostile);
        commandCandidates.Clear();

        if (target != null)
            CommandMinion.CommandMinionToAttack(target);

        else if (Physics.Raycast(new Ray(Camera.main.transform.position, adjustedForward), out RaycastHit hit, 300))
        {
            CommandMinion.HandleCommand(hit);
        }
    }

    private void FixedUpdate()
    {
        if (playerStats.Dead)
        {
            anim.ChangeAnimation("Death", 1f);
            return;
        }

        if (!paused)
        {
            HandleMove();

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
