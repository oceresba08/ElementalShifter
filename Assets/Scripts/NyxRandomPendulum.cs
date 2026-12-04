using UnityEngine;

public class NyxRandomPendulum : MonoBehaviour
{
    [Header("Pendulum")]
    public Transform arm;
    public Transform shadowHead;
    public float swingAngle = 55f;
    public float cyclesPerSecond = 0.4f;
    public float phaseOffset;
    public bool swingOnStart;

    [Header("Damage and Launch")]
    public float headRadius = 0.65f;
    public float damage = 15f;
    public float hitCooldown = 1.2f;
    [Tooltip("Velocity change delivered on hit; 14 is a strong starting value.")]
    public float launchImpulse = 14f;
    public float upwardImpulse = 5f;
    public LayerMask playerLayers = ~0;
    public NyxWrathDeathPresentation deathPresentation;
    public bool logDamage;

    private bool swinging;
    private Quaternion restingRotation;
    private float startTime;
    private float nextHit;
    private Vector3 oldHeadPosition;

    private void Awake()
    {
        if (arm == null) arm = transform;
        restingRotation = arm.localRotation;
        if (shadowHead != null) oldHeadPosition = shadowHead.position;
    }

    private void Start()
    {
        if (deathPresentation == null)
            deathPresentation = FindFirstObjectByType<NyxWrathDeathPresentation>();
        if (swingOnStart) BeginSwinging();
    }

    [ContextMenu("TEST: Begin Swinging")]
    public void BeginSwinging()
    {
        swinging = true;
        startTime = Time.time;
        if (arm != null) restingRotation = arm.localRotation;
        if (shadowHead != null) oldHeadPosition = shadowHead.position;
    }

    private void LateUpdate()
    {
        if (!swinging || arm == null || shadowHead == null) return;
        float phase = (Time.time - startTime) * cyclesPerSecond * Mathf.PI * 2f + phaseOffset;
        arm.localRotation = restingRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(phase) * swingAngle);
        Vector3 newPosition = shadowHead.position;

        if (Time.time >= nextHit)
        {
            Collider[] colliders = Physics.OverlapCapsule(
                oldHeadPosition, newPosition, headRadius, playerLayers, QueryTriggerInteraction.Collide);
            foreach (Collider col in colliders)
            {
                PlayerDurability player = col.GetComponentInParent<PlayerDurability>();
                if (player == null) continue;

                Rigidbody body = player.GetComponent<Rigidbody>();
                Vector3 away = player.transform.position - newPosition;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f)
                {
                    away = newPosition - oldHeadPosition;
                    away.y = 0f;
                }
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                Vector3 launch = away.normalized * launchImpulse + Vector3.up * upwardImpulse;

                // Mark before damage in case the hit is lethal and the director shows a defeat screen.
                if (deathPresentation != null) deathPresentation.MarkPendulumHit();
                player.TakeDamage(damage, Vector3.zero);

                if (body != null && !body.isKinematic)
                {
                    body.AddForce(launch, ForceMode.VelocityChange);
                }
                nextHit = Time.time + Mathf.Max(0.1f, hitCooldown);
                if (logDamage) Debug.Log("[NYX] Pendulum hit " + player.name, this);
                break;
            }
        }
        oldHeadPosition = newPosition;
    }
}
