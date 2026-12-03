
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class BallMotor : MonoBehaviour
{
    [Header("Rolling Movement")]
    [Min(0f)] public float acceleration = 23f;
    [Min(1f)] public float topSpeed = 8f;
    [Min(0f)] public float rollingTorque = 7f;

    public PlayerElements elements;

    [Header("Universal Jump")]
    public bool jumpEnabled = true;

    [Range(1, 3)]
    public int maxJumps = 2;

    [Min(0.1f)]
    public float jumpStrength = 9f;

    [Range(0.1f, 2f)]
    public float doubleJumpStrengthMultiplier = 0.95f;

    [Tooltip("Use Space instead of J.")]
    public bool jumpWithSpace = false;

    [Header("Jump Forgiveness")]
    [Min(0f)]
    public float jumpCooldown = 0.18f;

    [Min(0f)]
    public float coyoteTime = 0.12f;

    [Min(0f)]
    public float jumpBufferTime = 0.15f;

    [Header("Ground Detection")]
    public LayerMask jumpGroundMask = ~0;

    [Min(0f)]
    public float groundCheckExtraDistance = 0.18f;

    [Range(0f, 1f)]
    public float minimumGroundNormalY = 0.55f;

    [Tooltip("Prevents the ground check from resetting jumps immediately after takeoff.")]
    [Min(0f)]
    public float groundResetDelay = 0.18f;

    [Header("Debug")]
    public bool showGroundCheck = false;
    public bool logJumps = false;

    public bool IsGrounded { get; private set; }

    public int JumpsUsed { get; private set; }

    public int JumpsRemaining =>
        Mathf.Max(0, maxJumps - JumpsUsed);

    private Rigidbody rb;
    private Collider bodyCollider;

    private Vector2 movementInput;

    private float lastGroundedTime = -1000f;
    private float lastJumpPressedTime = -1000f;
    private float nextAllowedJumpTime;
    private float groundResetAllowedTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (elements == null)
            elements = GetComponent<PlayerElements>();

        bodyCollider = GetComponent<Collider>();

        if (bodyCollider == null)
            bodyCollider = GetComponentInChildren<Collider>();
    }

    // =====================================
    // INPUT
    // =====================================

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            movementInput = Vector2.zero;
            return;
        }

        Vector2 input = Vector2.zero;

        if (keyboard.wKey.isPressed)
            input.y += 1f;

        if (keyboard.sKey.isPressed)
            input.y -= 1f;

        if (keyboard.dKey.isPressed)
            input.x += 1f;

        if (keyboard.aKey.isPressed)
            input.x -= 1f;

        movementInput =
            Vector2.ClampMagnitude(input, 1f);

        if (!jumpEnabled)
            return;

        bool jumpPressed = jumpWithSpace
            ? keyboard.spaceKey.wasPressedThisFrame
            : keyboard.jKey.wasPressedThisFrame;

        if (jumpPressed)
            lastJumpPressedTime = Time.time;
    }

    private void FixedUpdate()
    {
        if (rb == null || rb.isKinematic)
            return;

        UpdateGroundedState();
        ApplyRollingMovement();
        ApplyJump();
    }

    // =====================================
    // ORIGINAL ROLLING MOVEMENT
    // =====================================

    private void ApplyRollingMovement()
    {
        Transform cam =
            Camera.main != null
                ? Camera.main.transform
                : null;

        Vector3 forward =
            cam != null
                ? cam.forward
                : Vector3.forward;

        Vector3 right =
            cam != null
                ? cam.right
                : Vector3.right;

        forward.y = 0f;
        right.y = 0f;

        forward.Normalize();
        right.Normalize();

        Vector3 direction =
            (forward * movementInput.y +
             right * movementInput.x).normalized;

        float multiplier =
            elements != null &&
            elements.Current != null
                ? elements.Current.speedMultiplier
                : 1f;

        rb.AddForce(
            direction * acceleration * multiplier,
            ForceMode.Acceleration
        );

        if (direction.sqrMagnitude > 0.01f)
        {
            rb.AddTorque(
                Vector3.Cross(
                    Vector3.up,
                    direction
                ) * rollingTorque,
                ForceMode.Acceleration
            );
        }

        Vector3 horizontal = new Vector3(
            rb.linearVelocity.x,
            0f,
            rb.linearVelocity.z
        );

        float limit = topSpeed * multiplier;

        if (horizontal.magnitude > limit)
        {
            horizontal =
                horizontal.normalized * limit;

            rb.linearVelocity = new Vector3(
                horizontal.x,
                rb.linearVelocity.y,
                horizontal.z
            );
        }
    }

    // =====================================
    // GROUND DETECTION
    // =====================================

    private void UpdateGroundedState()
    {
        IsGrounded = CheckForGround();

        if (!IsGrounded)
            return;

        // Don't reset jumps immediately after
        // leaving the floor.
        if (Time.time < groundResetAllowedTime)
            return;

        // Only reset when resting or landing,
        // never while traveling upward.
        if (rb.linearVelocity.y > 0.25f)
            return;

        lastGroundedTime = Time.time;

        if (JumpsUsed > 0)
        {
            JumpsUsed = 0;

            if (logJumps)
                Debug.Log("Jumps restored!", this);
        }
    }

    private bool CheckForGround()
    {
        if (bodyCollider == null)
            return false;

        Bounds bounds = bodyCollider.bounds;

        float radius = Mathf.Clamp(
            Mathf.Min(
                bounds.extents.x,
                bounds.extents.z
            ) * 0.6f,
            0.08f,
            0.45f
        );

        Vector3 origin =
            bounds.center + Vector3.up * 0.05f;

        float distance = Mathf.Max(
            0.05f,
            bounds.extents.y - radius +
            groundCheckExtraDistance + 0.05f
        );

        if (Physics.SphereCast(
            origin,
            radius,
            Vector3.down,
            out RaycastHit hit,
            distance,
            jumpGroundMask,
            QueryTriggerInteraction.Ignore))
        {
            // A near-vertical wall is not
            // a valid landing surface.
            return hit.normal.y >=
                minimumGroundNormalY;
        }

        return false;
    }

    // =====================================
    // DOUBLE JUMP
    // =====================================

    private void ApplyJump()
    {
        if (!jumpEnabled)
            return;

        bool bufferedInput =
            Time.time - lastJumpPressedTime <=
            jumpBufferTime;

        if (!bufferedInput)
            return;

        if (Time.time < nextAllowedJumpTime)
            return;

        bool canGroundJump =
            JumpsUsed == 0 &&
            Time.time - lastGroundedTime <=
                coyoteTime;

        bool canAirJump =
            JumpsUsed > 0 &&
            JumpsUsed < Mathf.Max(1, maxJumps);

        if (!canGroundJump && !canAirJump)
            return;

        bool isDoubleJump =
            JumpsUsed >= 1;

        float strength = jumpStrength;

        if (isDoubleJump)
        {
            strength *=
                doubleJumpStrengthMultiplier;
        }

        // Replace vertical velocity only.
        // Keep all horizontal rolling momentum.
        Vector3 velocity = rb.linearVelocity;

        velocity.y = strength;

        rb.linearVelocity = velocity;

        JumpsUsed++;

        lastJumpPressedTime = -1000f;
        lastGroundedTime = -1000f;

        nextAllowedJumpTime =
            Time.time + jumpCooldown;

        groundResetAllowedTime =
            Time.time + groundResetDelay;

        IsGrounded = false;

        if (logJumps)
        {
            Debug.Log(
                isDoubleJump
                    ? "DOUBLE JUMP!"
                    : "FIRST JUMP!",
                this
            );
        }
    }

    private void OnDisable()
    {
        movementInput = Vector2.zero;
        lastJumpPressedTime = -1000f;
    }

    private void OnDrawGizmosSelected()
    {
        if (!showGroundCheck)
            return;

        Collider col = GetComponent<Collider>();

        if (col == null)
            return;

        Bounds bounds = col.bounds;

        float radius = Mathf.Clamp(
            Mathf.Min(
                bounds.extents.x,
                bounds.extents.z
            ) * 0.6f,
            0.08f,
            0.45f
        );

        float distance = Mathf.Max(
            0.05f,
            bounds.extents.y - radius +
            groundCheckExtraDistance + 0.05f
        );

        Gizmos.color =
            IsGrounded ? Color.green : Color.red;

        Gizmos.DrawWireSphere(
            bounds.center +
            Vector3.up * (0.05f - distance),
            radius
        );
    }
}
