using UnityEngine;

// Attach to the pendulum pivot (not the swinging ball).
public class NyxShadowPendulum : MonoBehaviour
{
    [Header("Swing")]
    public Transform arm;
    [Range(5f, 85f)] public float swingAngle = 55f;
    [Min(0.1f)] public float cyclesPerSecond = 0.55f;
    public Vector3 localSwingAxis = Vector3.forward;
    public bool startInactive = true;
    public float randomPhase;

    [Header("Damage")]
    [Min(0f)] public float damage = 14f;
    [Min(0.1f)] public float hitCooldown = 1.1f;
    [Min(0f)] public float knockback = 5f;

    private Quaternion initialRotation;
    private float nextHitTime;
    private bool active;

    void Awake()
    {
        if (arm == null) arm = transform;
        initialRotation = arm.localRotation;
        randomPhase = Random.Range(0f, Mathf.PI * 2f);
        active = !startInactive;
    }

    public void Activate() { active = true; }
    public void Deactivate()
    {
        active = false;
        if (arm != null) arm.localRotation = initialRotation;
    }

    void FixedUpdate()
    {
        if (!active || arm == null) return;
        float angle = Mathf.Sin(Time.fixedTime * cyclesPerSecond * Mathf.PI * 2f + randomPhase) * swingAngle;
        arm.localRotation = initialRotation * Quaternion.AngleAxis(angle, localSwingAxis.normalized);
    }

    // Attach NyxPendulumHitbox to the swinging head collider.
    public void Hit(Collider other)
    {
        if (!active || Time.time < nextHitTime) return;
        PlayerDurability hp = other.GetComponentInParent<PlayerDurability>();
        if (hp == null) return;
        nextHitTime = Time.time + hitCooldown;
        Vector3 push = hp.transform.position - transform.position;
        push.y = Mathf.Max(0.1f, push.y);
        if (push.sqrMagnitude < 0.01f) push = Vector3.up;
        push.Normalize();
        hp.TakeDamage(damage, push * knockback);
    }
}
