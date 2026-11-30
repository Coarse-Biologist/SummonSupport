using UnityEngine;

/// <summary>
/// Moves a turret's model when it shoots: the head turns about the up axis to face the shot and the barrel kicks back,
/// then slides home. Purely visual, and run on every machine (TurretAbility calls it as each shot is replayed).
///
/// The parts keep the orientation they were modelled with: the head turns as if the whole turret faced the shot, so a
/// head imported with an axis-conversion rotation (common for FBX) is not tipped over. Without a head, the whole turret
/// turns. Shots fly level, so nothing pitches up or down.
/// </summary>
public class TurretAimRig : MonoBehaviour
{
    [SerializeField, Tooltip("Turns about the up axis to face each shot; its pivot is the point it turns around. Empty: the whole turret turns.")]
    private Transform head;
    [SerializeField, Tooltip("Kicks back away from the shot and slides home. Optional.")]
    private Transform barrel;
    [SerializeField, Min(0f), Tooltip("How far, in metres, the barrel kicks back.")]
    private float recoilDistance = 0.15f;
    [SerializeField, Min(0.01f), Tooltip("Seconds the barrel takes to slide home.")]
    private float recoilReturnTime = 0.2f;

    // The head's rotation relative to the turret as it was modelled, i.e. facing the turret's forward.
    private Quaternion headRestRelative = Quaternion.identity;
    private Vector3 barrelRestPosition;
    private Vector3 recoilWorldDirection;
    private float recoil; // 1 right after a shot, 0 at rest

    public Transform Head => head;
    public Transform Barrel => barrel;

    private void Awake()
    {
        if (head != null) headRestRelative = Quaternion.Inverse(transform.rotation) * head.rotation;
        if (barrel != null) barrelRestPosition = barrel.localPosition;
    }

    /// <summary>Faces the head along <paramref name="direction"/> (flattened) and kicks the barrel back.</summary>
    public void AimAndFire(Vector3 direction)
    {
        Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f) return;
        Quaternion facing = Quaternion.LookRotation(flat.normalized, Vector3.up);

        if (head != null) head.rotation = facing * headRestRelative;
        else transform.rotation = facing;

        if (barrel != null && recoilDistance > 0f)
        {
            recoilWorldDirection = -flat.normalized;
            recoil = 1f;
            ApplyRecoil();
        }
    }

    private void Update()
    {
        if (recoil <= 0f || barrel == null) return;
        recoil = Mathf.Max(0f, recoil - Time.deltaTime / recoilReturnTime);
        ApplyRecoil();
    }

    private void ApplyRecoil()
    {
        Vector3 kick = recoilWorldDirection * (recoilDistance * recoil);
        Transform parent = barrel.parent;
        barrel.localPosition = barrelRestPosition + (parent != null ? parent.InverseTransformVector(kick) : kick);
    }
}
