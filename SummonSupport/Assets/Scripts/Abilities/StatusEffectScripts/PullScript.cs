using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Plant vines (Pulled): grab the enemies around and pull them in. Radius, pull and time: balance settings (Status effects: debuffs).</summary>
public class PullScript : MonoBehaviour
{
    [SerializeField, Tooltip("Shown for a few seconds on each creature the vines grab.")] private GameObject grabbedEffect;

    private List<Rigidbody> targets = new();
    private WaitForSeconds waitTime = new WaitForSeconds(.1f);
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;
    void Start()
    {
        transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);

        Collider[] rangeChecks = Physics.OverlapSphere(transform.position, Balance.VineRadius, LayerMask.GetMask("Enemy"));
        foreach (Collider col in rangeChecks)
        {
            if (col.gameObject.TryGetComponent(out Rigidbody rb))
            {
                if (!targets.Contains(rb))
                {
                    targets.Add(rb);
                    if (grabbedEffect != null) Destroy(Instantiate(grabbedEffect, rb.transform.position, Quaternion.identity, rb.transform), 3f);
                }
            }
        }
        StartCoroutine(PullTargets());
        Destroy(gameObject, Balance.VineSeconds);

    }

    private IEnumerator PullTargets()
    {
        // Pulls until the vines are gone (see Start).
        while (true)
        {
            foreach (Rigidbody rb in targets)
            {
                if (rb == null) continue;
                Vector3 direction = (transform.position - rb.position).normalized;
                rb.AddForce(direction * Balance.VinePullStrength, ForceMode.Impulse);
            }

            yield return waitTime;
        }
    }


}
