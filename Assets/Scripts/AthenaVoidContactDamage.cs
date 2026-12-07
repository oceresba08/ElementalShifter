
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class AthenaVoidContactDamage : MonoBehaviour
{
    [Header("Contact Damage")]
    [Min(0f)] public float touchDamage = 8f;
    [Min(0.1f)] public float damageCooldown = 1.2f;

    [Header("Charge Damage")]
    public AthenaPhysicsMovement movement;
    [Min(1f)] public float chargeDamageMultiplier = 2f;

    [Header("Debug")]
    public bool logDamage = false;

    private float nextDamageTime;

    void Awake()
    {
        if (movement == null)
            movement = GetComponent<AthenaPhysicsMovement>();
    }

    void OnCollisionEnter(Collision collision)
    {
        TryDamage(collision.collider);
    }

    void OnCollisionStay(Collision collision)
    {
        TryDamage(collision.collider);
    }

    void OnTriggerEnter(Collider other)
    {
        TryDamage(other);
    }

    void OnTriggerStay(Collider other)
    {
        TryDamage(other);
    }

    void TryDamage(Collider other)
    {
        if (other == null || Time.time < nextDamageTime)
            return;

        PlayerDurability player =
            other.GetComponentInParent<PlayerDurability>();

        if (player == null)
            return;

        float damage = touchDamage;

        if (movement != null && movement.IsCharging)
            damage *= chargeDamageMultiplier;

        EnemyLayers layers = GetComponentInParent<EnemyLayers>();

        player.TakeElementalDamage(
            damage,
            Vector3.zero,
            layers != null ? layers.CurrentLayer : null,
            0.85f,
            true
        );

        nextDamageTime =
            Time.time + damageCooldown;

        if (logDamage)
        {
            Debug.Log(
                "[ATHENA VOID] Hit player for " +
                damage + " damage.", this);
        }
    }
}
