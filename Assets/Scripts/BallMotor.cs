using UnityEngine;
using UnityEngine.InputSystem;

// Universal movement for every level: camera-relative WASD rolling + double jump.
[RequireComponent(typeof(Rigidbody))]
public class BallMotor : MonoBehaviour
{
    [Header("Rolling (original values retained)")]
    [Min(0f)] public float acceleration = 23f;
    [Min(1f)] public float topSpeed = 8f;
    [Min(0f)] public float rollingTorque = 7f;
    public PlayerElements elements;

    [HideInInspector]
    public float externalInputMultiplier = 1f;

    [Header("Universal Double Jump")]
    public bool jumpEnabled = true;
    [Range(1, 3)] public int maxJumps = 2;
    [Min(0.1f)] public float jumpStrength = 9f;
    [Range(0.1f, 2f)] public float airJumpStrengthMultiplier = 0.95f;
    [Tooltip("Unchecked = J. Checked = Space. Check for combat key conflicts first.")]
    public bool jumpWithSpace = false;
    [Min(0f)] public float jumpCooldown = 0.16f;
    [Min(0f)] public float coyoteTime = 0.12f;
    [Min(0f)] public float jumpBufferTime = 0.15f;

    [Header("Ground Detection")]
    public LayerMask jumpGroundMask = ~0;
    [Min(0.01f)] public float extraGroundDistance = 0.18f;
    [Range(0f, 1f)] public float minimumGroundNormalY = 0.55f;
    [Min(0f)] public float takeoffGroundIgnoreSeconds = 0.17f;

    [Header("Debug")]
    public bool showGroundCheck = false;
    public bool logJumps = false;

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
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            input = Vector2.zero;
            return;
        }

        Vector2 movement = Vector2.zero;
        if (keyboard.wKey.isPressed) movement.y++;
        if (keyboard.sKey.isPressed) movement.y--;
        if (keyboard.dKey.isPressed) movement.x++;
        if (keyboard.aKey.isPressed) movement.x--;
        input = Vector2.ClampMagnitude(movement, 1f);

        if (!jumpEnabled) return;
        bool pressed = jumpWithSpace ? keyboard.spaceKey.wasPressedThisFrame :
            keyboard.jKey.wasPressedThisFrame;
        if (pressed) lastJumpPressed = Time.time;
    }

    private void FixedUpdate()
    {
        if (rb == null || rb.isKinematic) return;
        UpdateGroundedState();
        ApplyRollingMovement();
        TryJump();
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

        Vector3 direction =
    (forward * input.y + right * input.x).normalized
    * externalInputMultiplier;
        float multiplier = elements != null && elements.Current != null
            ? elements.Current.speedMultiplier : 1f;

        rb.AddForce(direction * acceleration * multiplier, ForceMode.Acceleration);
        if (direction.sqrMagnitude > 0.01f)
            rb.AddTorque(Vector3.Cross(Vector3.up, direction) * rollingTorque,
                ForceMode.Acceleration);

        Vector3 horizontal = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        float max = topSpeed * multiplier;
        if (horizontal.magnitude > max)
        {
            horizontal = horizontal.normalized * max;
            rb.linearVelocity = new Vector3(horizontal.x, rb.linearVelocity.y, horizontal.z);
        }
    }

    private void UpdateGroundedState()
    {
        IsGrounded = CheckGround();
        if (!IsGrounded || Time.time < ignoreGroundUntil ||
            rb.linearVelocity.y > 0.35f) return;

        lastGroundTime = Time.time;
        if (JumpsUsed > 0)
        {
            JumpsUsed = 0;
            if (logJumps) Debug.Log("Ball landed: double jump restored.", this);
        }
    }

    private bool CheckGround()
    {
        if (bodyCollider == null) return false;
        Bounds b = bodyCollider.bounds;
        float radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.55f,
            0.08f, 0.45f);
        Vector3 origin = b.center + Vector3.up * 0.04f;
        float castDistance = Mathf.Max(0.08f,
            b.extents.y - radius + extraGroundDistance + 0.04f);

        // SphereCastAll lets us filter out the ball's own colliders.
        RaycastHit[] hits = Physics.SphereCastAll(origin, radius, Vector3.down,
            castDistance, jumpGroundMask, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform == transform ||
                hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.normal.y >= minimumGroundNormalY) return true;
        }
        return false;
    }

    private void TryJump()
    {
        if (!jumpEnabled) return;
        if (Time.time - lastJumpPressed > jumpBufferTime) return;
        if (Time.time < nextJumpAllowed) return;

        bool canFirstJump = JumpsUsed == 0 &&
            Time.time - lastGroundTime <= coyoteTime;
        bool canExtraJump = JumpsUsed > 0 && JumpsUsed < Mathf.Max(1, maxJumps);
        if (!canFirstJump && !canExtraJump) return;

        bool airJump = JumpsUsed > 0;
        float strength = jumpStrength * (airJump ? airJumpStrengthMultiplier : 1f);
        Vector3 v = rb.linearVelocity;
        v.y = strength;  // Keep horizontal motion from rolling.
        rb.linearVelocity = v;

        JumpsUsed++;
        IsGrounded = false;
        lastGroundTime = -999f;
        lastJumpPressed = -999f;
        nextJumpAllowed = Time.time + jumpCooldown;
        ignoreGroundUntil = Time.time + takeoffGroundIgnoreSeconds;
        if (logJumps) Debug.Log(airJump ? "DOUBLE JUMP!" : "FIRST JUMP!", this);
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
        float radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.55f,
            0.08f, 0.45f);
        float distance = Mathf.Max(0.08f,
            b.extents.y - radius + extraGroundDistance + 0.04f);
        Gizmos.color = IsGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(b.center + Vector3.up * (0.04f - distance), radius);
    }
}
