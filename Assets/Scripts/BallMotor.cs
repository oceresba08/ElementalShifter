using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Camera-relative rolling, responsive Space jumping, and double jump.
/// Compatible with PlayerCombat (J charge), Dionysus externalInputMultiplier,
/// and Unity 6 Rigidbody.linearVelocity. Use only one player movement motor.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BallMotor : MonoBehaviour
{
    [Header("Rolling")]
    [Min(0f)] public float acceleration = 23f;
    [Min(1f)] public float topSpeed = 8f;
    [Min(0f)] public float rollingTorque = 7f;
    public PlayerElements elements;
    public float externalInputMultiplier = 1f;

    [Header("Jump / Double Jump")]
    public bool jumpEnabled = true;
    [Range(1, 3)] public int maxJumps = 2;
    [Min(0.1f)] public float jumpStrength = 12f;
    [Range(0.1f, 2f)] public float airJumpStrengthMultiplier = 1f;
    [Tooltip("When checked, Space jumps and J is reserved for heavy charge.")]
    public bool jumpWithSpace = true;
    [Tooltip("No delay on a valid second key press. Zero is supported.")]
    [Min(0f)] public float jumpCooldown = 0f;
    [Min(0f)] public float coyoteTime = 0.15f;
    [Min(0f)] public float jumpBufferTime = 0.12f;
    [Tooltip("Additional takeoff velocity when rolling, so moving jumps feel as strong as stationary ones.")]
    [Min(0f)] public float movingJumpBonus = 1.5f;
    [Tooltip("Time after jumping during which ground detection cannot reset available jumps.")]
    [Min(0f)] public float takeoffGroundIgnoreSeconds = 0.23f;

    [Header("Ground Detection")]
    public LayerMask jumpGroundMask = ~0;
    [Min(0.01f)] public float extraGroundDistance = 0.25f;
    [Range(0f, 1f)] public float minimumGroundNormalY = 0.35f;

    [Header("Debug")]
    public bool showGroundCheck;
    public bool logJumps;
    public bool IsGrounded { get; private set; }
    public int JumpsUsed { get; private set; }
    public int JumpsRemaining => Mathf.Max(0, maxJumps - JumpsUsed);

    private Rigidbody rb;
    private Collider bodyCollider;
    private Vector2 input;
    private float lastGroundTime = -999f;
    private float lastJumpPressed = -999f;
    private float nextJumpAllowed;
    private float ignoreGroundUntil;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (elements == null) elements = GetComponent<PlayerElements>();
        bodyCollider = GetComponent<Collider>();
        if (bodyCollider == null) bodyCollider = GetComponentInChildren<Collider>();
        if (CheckGround())
        {
            IsGrounded = true;
            lastGroundTime = Time.time;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) { input = Vector2.zero; return; }
        input = Vector2.ClampMagnitude(new Vector2(
            (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
            (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f)), 1f);

        if (rb == null || rb.isKinematic || Time.timeScale <= 0f) return;
        UpdateGroundedState();
        if (jumpEnabled && (jumpWithSpace ? keyboard.spaceKey.wasPressedThisFrame : keyboard.jKey.wasPressedThisFrame))
            lastJumpPressed = Time.time;
        TryJumpNow();
    }

    private void FixedUpdate()
    {
        if (rb == null || rb.isKinematic || Time.timeScale <= 0f) return;
        UpdateGroundedState();
        ApplyRollingMovement();
        // A buffered press can activate as soon as landing is recognized.
        TryJumpNow();
    }

    private void ApplyRollingMovement()
    {
        Transform cam = Camera.main != null ? Camera.main.transform : null;
        Vector3 forward = cam != null ? cam.forward : Vector3.forward;
        Vector3 right = cam != null ? cam.right : Vector3.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector2 adjusted = input * externalInputMultiplier;
        Vector3 direction = (forward * adjusted.y + right * adjusted.x).normalized;
        float multiplier = elements != null && elements.Current != null
            ? elements.Current.speedMultiplier : 1f;
        rb.AddForce(direction * acceleration * multiplier, ForceMode.Acceleration);
        if (direction.sqrMagnitude > 0.01f)
            rb.AddTorque(Vector3.Cross(Vector3.up, direction) * rollingTorque,
                ForceMode.Acceleration);

        // Only clamp horizontal velocity. Never overwrite upward jump velocity.
        Vector3 velocity = rb.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        float maxSpeed = topSpeed * multiplier;
        if (horizontal.sqrMagnitude > maxSpeed * maxSpeed)
        {
            horizontal = horizontal.normalized * maxSpeed;
            rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
        }
    }

    private void UpdateGroundedState()
    {
        // Do not mistake the original floor for a fresh landing just after takeoff.
        if (Time.time < ignoreGroundUntil)
        {
            IsGrounded = false;
            return;
        }
        bool touchingGround = CheckGround();
        IsGrounded = touchingGround && rb.linearVelocity.y <= 1f;
        if (!IsGrounded) return;
        lastGroundTime = Time.time;
        if (JumpsUsed > 0)
        {
            JumpsUsed = 0;
            if (logJumps) Debug.Log("[BALL] Landed. Jumps restored.", this);
        }
    }

    private bool CheckGround()
    {
        if (bodyCollider == null) return false;
        Bounds b = bodyCollider.bounds;
        float radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.5f, 0.08f, 0.5f);
        Vector3 castOrigin = b.center + Vector3.up * 0.06f;
        float length = Mathf.Max(0.1f, b.extents.y - radius + extraGroundDistance + 0.06f);
        RaycastHit[] hits = Physics.SphereCastAll(castOrigin, radius, Vector3.down,
            length, jumpGroundMask, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.transform == transform ||
                hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.normal.y >= minimumGroundNormalY) return true;
        }
        return false;
    }

    private void TryJumpNow()
    {
        if (!jumpEnabled || rb == null || rb.isKinematic) return;
        if (Time.time - lastJumpPressed > jumpBufferTime) return;
        if (Time.time < nextJumpAllowed) return;

        bool firstJump = JumpsUsed == 0 &&
            (IsGrounded || Time.time - lastGroundTime <= coyoteTime);
        bool additionalJump = JumpsUsed > 0 && JumpsUsed < Mathf.Max(1, maxJumps);
        if (!firstJump && !additionalJump) return;

        Vector3 velocity = rb.linearVelocity;
        float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        float movingBoost = horizontalSpeed > 0.6f ? movingJumpBonus : 0f;
        float strength = jumpStrength * (additionalJump ? airJumpStrengthMultiplier : 1f) + movingBoost;
        // Replaces vertical velocity so falling / sloped terrain doesn't weaken takeoff.
        rb.linearVelocity = new Vector3(velocity.x, strength, velocity.z);
        rb.WakeUp();

        JumpsUsed++;
        IsGrounded = false;
        lastGroundTime = -999f;
        lastJumpPressed = -999f;
        ignoreGroundUntil = Time.time + takeoffGroundIgnoreSeconds;
        nextJumpAllowed = Time.time + jumpCooldown;
        if (logJumps)
            Debug.Log($"[BALL] Jump {JumpsUsed}/{maxJumps}, Y velocity {strength:F1}, horizontal speed {horizontalSpeed:F1}", this);
    }

    // The ferry has already applied the first jump's velocity. Consume exactly
    // one jump, clear stale buffered input, and allow the usual midair jump.
    public void RegisterFerryTakeoff()
    {
        JumpsUsed = 1;
        IsGrounded = false;
        lastGroundTime = -999f;
        lastJumpPressed = -999f;
        ignoreGroundUntil = Time.time + Mathf.Max(.23f, takeoffGroundIgnoreSeconds);
        nextJumpAllowed = Time.time;
    }

    private void OnDisable()
    {
        input = Vector2.zero;
        lastJumpPressed = -999f;
    }

    private void OnDrawGizmosSelected()
    {
        if (!showGroundCheck) return;
        Collider col = GetComponent<Collider>();
        if (col == null) return;
        Bounds b = col.bounds;
        Gizmos.color = IsGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(b.center - Vector3.up * b.extents.y, 0.3f);
    }
}
