using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Moves the local player's camera for effect: it shakes when a hit of theirs lands or they are hit (never at other
/// creatures' fights), and its view widens at dashes and charges. Hits are worked out on the host, which tells a joined
/// player about theirs (NetworkPlayer).
/// </summary>
public class CameraShakeManager : MonoBehaviour
{
    [Tooltip("How hard the camera shakes when a hit of the local player's lands. Shakes never add up: the strongest one counts. 0: not at all.")]
    [SerializeField, Min(0)] private float shakeOnHitting = .4f;
    [Tooltip("How hard it shakes when the local player is hit.")]
    [SerializeField, Min(0)] private float shakeOnBeingHit = 1f;
    [Tooltip("Seconds a shake takes to die down.")]
    [SerializeField, Min(.01f)] private float shakeSeconds = .3f;
    private float shake; // now; 0: still

    public static CameraShakeManager Instance { private set; get; }
    [field: SerializeField] public CinemachineCamera virtualCamera { private set; get; }

    private CinemachineBasicMultiChannelPerlin cameraShaker;
    private float baseFieldOfView;
    private Coroutine fieldOfViewRoutine;
    private const float FieldOfViewRiseTime = .06f;

    private void Awake()
    {
        if (Instance != null) Destroy(this);
        else Instance = this;
    }
    private void Start()
    {
        if (virtualCamera == null) throw new System.Exception("Camera not assigned to camera shaker script.");
        baseFieldOfView = virtualCamera.Lens.FieldOfView;
        if (virtualCamera.TryGetComponent(out CinemachineBasicMultiChannelPerlin cameraShakeComponent))
        {
            cameraShaker = cameraShakeComponent;
        }
    }
    private void OnEnable()
    {
        CombatStatHandler.HitDealt += OnHit;
    }

    private void OnDisable()
    {
        CombatStatHandler.HitDealt -= OnHit;
    }

    // Host or offline, where hits are worked out.
    private void OnHit(LivingBeing caster, LivingBeing target, float dealt)
    {
        PlayerStats player = PlayerStats.Instance;
        if (player == null || dealt <= 0f) return;
        if (target == player) ShakeForHit(true);
        else if (caster == player) ShakeForHit(false);
    }

    /// <summary>Shakes the camera for a hit on the local player, or one of theirs that landed.</summary>
    public void ShakeForHit(bool wasHit) => shake = Mathf.Max(shake, wasHit ? shakeOnBeingHit : shakeOnHitting);

    private void Update()
    {
        if (cameraShaker == null || (shake <= 0f && cameraShaker.AmplitudeGain <= 0f)) return;
        cameraShaker.AmplitudeGain = shake;
        shake = Mathf.MoveTowards(shake, 0f, Mathf.Max(shakeOnHitting, shakeOnBeingHit) / shakeSeconds * Time.deltaTime);
    }

    /// <summary>
    /// Widens the view for a moment, the way a burst of speed feels (dashes, charges): quickly out by extraDegrees,
    /// then eased back over settleTime.
    /// </summary>
    public void PunchFieldOfView(float extraDegrees, float settleTime)
    {
        if (virtualCamera == null) return;
        if (fieldOfViewRoutine != null) StopCoroutine(fieldOfViewRoutine);
        fieldOfViewRoutine = StartCoroutine(FieldOfViewPunch(extraDegrees, settleTime));
    }

    private IEnumerator FieldOfViewPunch(float extraDegrees, float settleTime)
    {
        float from = virtualCamera.Lens.FieldOfView; // may be partway through an earlier punch
        float peak = baseFieldOfView + extraDegrees;
        for (float t = 0f; t < FieldOfViewRiseTime; t += Time.deltaTime)
        {
            SetFieldOfView(Mathf.Lerp(from, peak, t / FieldOfViewRiseTime));
            yield return null;
        }
        for (float t = 0f; t < settleTime; t += Time.deltaTime)
        {
            float left = 1f - t / settleTime;
            SetFieldOfView(baseFieldOfView + extraDegrees * left * left);
            yield return null;
        }
        SetFieldOfView(baseFieldOfView);
        fieldOfViewRoutine = null;
    }

    private void SetFieldOfView(float fieldOfView)
    {
        LensSettings lens = virtualCamera.Lens;
        lens.FieldOfView = fieldOfView;
        virtualCamera.Lens = lens;
    }

}
