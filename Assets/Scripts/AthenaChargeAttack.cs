
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(AthenaPhysicsMovement))]
public class AthenaChargeAttack : MonoBehaviour
{
    [Header("References")]
    public Transform player;

    [Header("Attack Settings")]
    public float attackRange = 5f;
    public float chargeSpeed = 8f;
    public float chargeDuration = 0.65f;
    public float chargeCooldown = 4f;

    [Header("On Hit")]
    public UnityEvent onPlayerHit;

    private AthenaPhysicsMovement movement;
    private float cooldownTimer;
    private bool hitThisCharge;
    private bool wasCharging;

    void Awake()
    {
        movement = GetComponent<AthenaPhysicsMovement>();
    }

    void FixedUpdate()
    {
        if (player == null)
            player = movement.player;

        cooldownTimer -= Time.fixedDeltaTime;

        if (wasCharging && !movement.IsCharging)
        {
            hitThisCharge = false;
        }

        wasCharging = movement.IsCharging;

        if (player == null || cooldownTimer > 0f)
            return;

        if (movement.IsCharging)
            return;

        Vector3 direction =
            player.position - transform.position;

        direction.y = 0f;

        if (direction.magnitude > attackRange)
            return;

        if (movement.TryStartCharge(
            direction.normalized,
            chargeDuration,
            chargeSpeed))
        {
            cooldownTimer = chargeCooldown;
            hitThisCharge = false;
            wasCharging = true;
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        TryHit(collision.collider);
    }

    void OnCollisionStay(Collision collision)
    {
        TryHit(collision.collider);
    }

    void TryHit(Collider other)
    {
        if (player == null)
            return;

        if (!movement.IsCharging || hitThisCharge)
            return;

        if (other.transform != player &&
            !other.transform.IsChildOf(player))
            return;

        hitThisCharge = true;
        onPlayerHit?.Invoke();
    }
}
