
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

    [Min(0.1f)]
    public float jumpStrength = 7f;

    [Tooltip("Use Space instead of J. Check for conflicts with existing controls.")]
    public bool jumpWithSpace = false;

    [Header("Jump Forgiveness")]
    [Min(0f)] public float jumpCooldown = 0.2f;
    [Min(0f)] public float coyoteTime = 0.12f;
    [Min(0f)] public float jumpBufferTime = 0.15f;

    [Header("Ground Detection")]
    [Tooltip("Include floor and wall-top collider layers.")]
    public LayerMask jumpGroundMask = ~0;

    [Min(0f)]
    public float groundCheckExtraDistance = 0.18f;

    [Range(0f, 1f)]
    public float minimumGroundNormalY = 0.55f;

    [Header("Debug")]
    public bool showGroundCheck = false;
    public bool logJumps = false;

    public bool IsGrounded { get; private set; }

    private Rigidbody rb;
    private Collider bodyCollider;

    private Vector2 movementInput;

    private float lastGroundedTime = -1000f;
    private float lastJumpPressedTime = -1000f;
    private float nextAllowedJumpTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (elements == null)
            elements = GetComponent<PlayerElements>();

        bodyCollider = GetComponent<Collider>();

        if (bodyCollider == null)
            bodyCollider = GetComponentInChildren<Collider>();
    }

    // ==========================================
    // INPUT
    // ==========================================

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

        // Read the key press during Update so
        // it doesn't get missed between physics steps.
        if (jumpEnabled)
        {
            bool jumpPressed = jumpWithSpace
                ? keyboard.spaceKey.wasPressedThisFrame
                : keyboard.jKey.wasPressedThisFrame;

            if (jumpPressed)
                lastJumpPressedTime = Time.time;
        }
    }

    // ==========================================
    // PHYSICS
    // ==========================================

    private void FixedUpdate()
    {
        if (rb == null || rb.isKinematic)
            return;

        UpdateGroundedState();

        ApplyRollingMovement();

        ApplyJump();
    }

    // ==========================================
    // ORIGINAL ROLLING MOVEMENT
    // ==========================================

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

        // Preserve the existing force-based movement.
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

        // Only limit horizontal velocity.
        // Do not limit vertical jumping velocity.
        Vector3 horizontal = new Vector3(
            rb.linearVelocity.x,
            0f,
            rb.linearVelocity.z
        );

        float limit = topSpeed * multiplier;

        if (horizontal.magnitude > limit)
        {
            horizontal = horizontal.normalized * limit;

            rb.linearVelocity = new Vector3(
                horizontal.x,
                rb.linearVelocity.y,
                horizontal.z
            );
        }
    }

    // ==========================================
    // UNIVERSAL GROUND DETECTION
    // ==========================================

    private void UpdateGroundedState()
    {
        IsGrounded = CheckForGround();

        if (IsGrounded)
            lastGroundedTime = Time.time;
    }

    private bool CheckForGround()
    {
        if (bodyCollider == null)
            return false;

        Bounds bounds = bodyCollider.bounds;

        // Use the horizontal size of the ball to
        // build a small sphere beneath its center.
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

        float distance =
            Mathf.Max(
                0.05f,
                bounds.extents.y -
                radius +
                groundCheckExtraDistance +
                0.05f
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
            // Don't treat a vertical wall
            // as the ground.
            if (hit.normal.y >= minimumGroundNormalY)
                return true;
        }

        return false;
    }

    // ==========================================
    // UNIVERSAL JUMP
    // ==========================================

    private void ApplyJump()
    {
        if (!jumpEnabled)
            return;

        // Jump buffer: a slightly early key press
        // can still trigger when landing.
        bool buffered =
            Time.time - lastJumpPressedTime <=
            jumpBufferTime;

        if (!buffered)
            return;

        // Coyote time: allow jumping briefly
        // after walking off a ledge.
        bool canJumpFromGround =
            Time.time - lastGroundedTime <=
            coyoteTime;

        if (!canJumpFromGround)
            return;

        if (Time.time < nextAllowedJumpTime)
            return;

        Vector3 velocity = rb.linearVelocity;

        // Keep horizontal movement, but provide
        // reliable upward jump velocity.
        velocity.y = Mathf.Max(
            velocity.y,
            jumpStrength
        );

        rb.linearVelocity = velocity;

        lastJumpPressedTime = -1000f;
        lastGroundedTime = -1000f;

        nextAllowedJumpTime =
            Time.time + jumpCooldown;

        IsGrounded = false;

        if (logJumps)
            Debug.Log("Ball jumped!", this);
    }

    private void OnDisable()
    {
        movementInput = Vector2.zero;
        lastJumpPressedTime = -1000f;
    }

    // ==========================================
    // DEBUG
    // ==========================================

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

        float distance =
            Mathf.Max(
                0.05f,
                bounds.extents.y -
                radius +
                groundCheckExtraDistance +
                0.05f
            );

        Gizmos.color = IsGrounded
            ? Color.green
            : Color.red;

        Gizmos.DrawWireSphere(
            bounds.center +
            Vector3.up * 0.05f +
            Vector3.down * distance,
            radius
        );
    }
}
