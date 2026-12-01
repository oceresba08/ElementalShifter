
using UnityEngine;

public class DemeterFlowerKnockback : MonoBehaviour
{
    [Header("Explosion Knockback")]
    [Min(0.1f)]
    public float explosionRadius = 5f;

    [Min(0f)]
    public float horizontalForce = 12f;

    [Min(0f)]
    public float upwardForce = 10f;

    [Header("Player Detection")]
    public LayerMask playerLayers = ~0;

    [Header("Debug")]
    public bool showExplosionRadius = true;

    // Call this when the flower actually explodes.
    public void ApplyKnockback()
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position,
            explosionRadius,
            playerLayers,
            QueryTriggerInteraction.Collide
        );

        // Prevent applying the same explosion
        // multiple times to one player's Rigidbody.
        System.Collections.Generic.HashSet<Rigidbody>
            affectedBodies =
            new System.Collections.Generic.HashSet<Rigidbody>();

        foreach (Collider hit in hits)
        {
            PlayerElements player =
                hit.GetComponentInParent<PlayerElements>();

            if (player == null)
                continue;

            Rigidbody rb =
                player.GetComponent<Rigidbody>();

            if (rb == null)
                rb = player.GetComponentInParent<Rigidbody>();

            if (rb == null || !affectedBodies.Add(rb))
                continue;

            Vector3 direction =
                rb.worldCenterOfMass - transform.position;

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.01f)
                direction = Vector3.forward;

            direction.Normalize();

            Vector3 launch =
                direction * horizontalForce +
                Vector3.up * upwardForce;

            rb.WakeUp();

            rb.AddForce(
                launch,
                ForceMode.Impulse
            );
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!showExplosionRadius)
            return;

        Gizmos.color = Color.magenta;

        Gizmos.DrawWireSphere(
            transform.position,
            explosionRadius
        );
    }
}
