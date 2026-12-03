using System.Collections;
using SummonSupportEvents;
using Unity.Cinemachine;
using UnityEngine;

public class CameraShakeManager : MonoBehaviour
{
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
            // Debug.Log("Mission accomplished");
            cameraShaker = cameraShakeComponent;
        }
    }
    private void OnEnable()
    {
        EventDeclarer.ShakeCamera?.AddListener(ShakeCamera);
    }

    private void OnDisable()
    {
        EventDeclarer.ShakeCamera?.RemoveListener(ShakeCamera);

    }
    public void ShakeCamera(float shakeAmplitude)
    {
        cameraShaker.AmplitudeGain += shakeAmplitude;
        Invoke("ResetShake", .3f);
    }
    private void ResetShake()
    {
        cameraShaker.AmplitudeGain = 0;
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
