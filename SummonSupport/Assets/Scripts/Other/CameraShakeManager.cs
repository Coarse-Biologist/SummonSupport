using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Moves the local player's camera for effect: it shakes when they are hit and when a hit of theirs lands (AbilityVfx),
/// never at other creatures' fights, and its view widens at dashes and charges. Damage is worked out on the host, which
/// tells a joined player they were hit (NetworkPlayer).
/// </summary>
public class CameraShakeManager : MonoBehaviour
{
    [Tooltip("How hard the camera shakes when the local player is hit (0: not at all). Shakes never add up: the strongest one counts. For the player's own hits, see AbilityVfxSettings.")]
    [SerializeField, Min(0)] private float shakeOnBeingHit = 1f;
    [Tooltip("Seconds a shake of strength 1 takes to die down; a weaker one takes less.")]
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
        if (dealt > 0f && target != null && target == PlayerStats.Instance) ShakeForBeingHit();
    }

    public void ShakeForBeingHit() => Shake(shakeOnBeingHit);

    /// <summary>Shakes the camera, dying down from the amplitude; a weaker shake than the one going on changes nothing.</summary>
    public void Shake(float amplitude) => shake = Mathf.Max(shake, amplitude);

    private void Update()
    {
        if (cameraShaker == null || (shake <= 0f && cameraShaker.AmplitudeGain <= 0f)) return;
        cameraShaker.AmplitudeGain = shake;
        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime / shakeSeconds);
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
