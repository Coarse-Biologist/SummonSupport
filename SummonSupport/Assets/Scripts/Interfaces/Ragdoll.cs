using System.Collections.Generic;
using UnityEngine;

public class Ragdoll : MonoBehaviour, I_Destruction, IElementalModelListener
{
    [field: SerializeField] public Animator animator;
    private List<Quaternion> startingRotations = new();
    private List<Vector3> startingPositions = new();
    [field: SerializeField] public float ragdollFreedom = 2f;
    [field: SerializeField] public Collider mainCollider;
    [field: SerializeField] public List<Rigidbody> rigidbodies = new();
    [field: SerializeField] public List<Collider> colliders = new();

    // How far a piece of the fallen body may come away from where it was when it fell, in metres. Well inside the
    // reach of a downed being's Revivable, so the body lies where the being can be brought back, however its pieces
    // tumble (many models' pieces are not jointed to each other) and whoever walks into them.
    private const float BodySpread = 1f;
    private readonly List<ConfigurableJoint> tethers = new();

    /// <summary>Whether it has bodies to fall with; without any, dying only stops its animator.</summary>
    public bool HasBodies => rigidbodies.Count > 0;

    private Animator defaultAnimator;
    private List<Rigidbody> defaultRigidbodies;
    private List<Collider> defaultColliders;

    public void OnElementalModelChanged(ElementalModel current, bool isBaseModel)
    {
        if (current == null) return;
        if (defaultRigidbodies == null)
        {
            if (gameObject.TryGetComponent(out MinionStats ms))
            {
                Debug.Log($"Collider found: {ms}");
            }
            defaultAnimator = animator;
            defaultRigidbodies = new List<Rigidbody>(rigidbodies);
            defaultColliders = new List<Collider>(colliders);
        }

        if (current.RagdollBodies.Count > 0)
        {
            animator = current.Animator;
            rigidbodies = new List<Rigidbody>(current.RagdollBodies);
            colliders = new List<Collider>(current.RagdollColliders);
        }
        else if (isBaseModel)
        {
            animator = defaultAnimator;
            rigidbodies = new List<Rigidbody>(defaultRigidbodies);
            colliders = new List<Collider>(defaultColliders);
        }
        else
        {
            animator = current.Animator;
            rigidbodies.Clear();
            colliders.Clear();
        }
        startingPositions.Clear();
        startingRotations.Clear();
    }

    public void CauseDestruction(bool SaveTransformData = false)
    {
        if (SaveTransformData) SavePreRagdollTransformData();

        RagDoll(true);
    }

    private void RagDoll(bool isRagdoll)
    {
        if (animator != null)
            animator.enabled = !isRagdoll;
        if (mainCollider != null) mainCollider.enabled = false;

        Invoke("EnableMainCollider", ragdollFreedom);

        if (colliders.Count != 0)
            foreach (Collider collider in colliders)
            {
                if (collider == null)
                {
                    Debug.Log($"Collider of {gameObject} not found: {collider}");
                }
                else
                {
                    Debug.Log($"Collider of {gameObject} found: {collider}");

                    collider.enabled = isRagdoll;
                }
            }
        if (rigidbodies.Count == 0) return;

        else foreach (Rigidbody rb in rigidbodies)
        {
            if (rb != null)
            {
                Debug.Log($"Rigid Body of {gameObject} found: {rb}");
                rb.isKinematic = !isRagdoll;
                rb.useGravity = isRagdoll;
                if (isRagdoll)
                {
                    Tether(rb);
                    Vector3 randomDirection = Random.insideUnitSphere.normalized;
                    rb.AddForce(randomDirection * 3, ForceMode.Impulse);
                }
            }
            else Debug.Log($"Rigid Body of {gameObject} not found: {rb}");


        }
    }
    // Holds a piece within BodySpread of where it is now: it falls and turns freely, but goes no farther.
    private void Tether(Rigidbody piece)
    {
        ConfigurableJoint tether = piece.gameObject.AddComponent<ConfigurableJoint>();
        tether.autoConfigureConnectedAnchor = false;
        tether.anchor = Vector3.zero;
        tether.connectedAnchor = piece.transform.position; // no connected body: a point in the world
        tether.xMotion = tether.yMotion = tether.zMotion = ConfigurableJointMotion.Limited;
        tether.angularXMotion = tether.angularYMotion = tether.angularZMotion = ConfigurableJointMotion.Free;
        tether.linearLimit = new SoftJointLimit { limit = BodySpread };
        tethers.Add(tether);
    }

    private void ReleaseTethers()
    {
        foreach (ConfigurableJoint tether in tethers)
            if (tether != null) Destroy(tether);
        tethers.Clear();
    }

    private void EnableMainCollider()
    {
        if (mainCollider != null)
            mainCollider.enabled = true;
    }
    public void SavePreRagdollTransformData()
    {
        startingRotations.Clear();
        startingPositions.Clear();
        for (int i = 0; i < rigidbodies.Count; i++)
        {
            startingRotations.Add(rigidbodies[i].transform.localRotation);
            startingPositions.Add(rigidbodies[i].transform.localPosition);
        }
    }
    public void ReverseDestruction()
    {
        ReleaseTethers();
        if (rigidbodies != null && rigidbodies.Count > 0)
        {
            for (int i = 0; i < rigidbodies.Count; i++)
            {
                rigidbodies[i].transform.localPosition = startingPositions[i];
                rigidbodies[i].transform.localRotation = startingRotations[i];
            }
            RagDoll(false);
        }
    }
}
