using UnityEngine;

// Athena-only rolling motor. Shift chooses gravity explicitly for the player;
// the Void can optionally turn onto a wall after real contact.
// Do NOT run BallMotor or other Rigidbody movement scripts alongside it.
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(SphereCollider))]
public class AthenaSurfaceMotor : MonoBehaviour
{
    [Header("Walkable Surfaces")]
    public LayerMask surfaceMask;
    public LayerMask hazardMask;

    [Header("Rolling Physics")]
    public bool rollingPhysics = true;
    public float moveSpeed = 8f;
    public float acceleration = 24f;
    public float rollingTorque = 7f;
    public float idleDrag = 1.2f;
    public bool respectElementSpeed = true;
    [Range(0f, 1f)] public float airControl = 0.3f;
    [Min(1f)] public float maximumTravelSpeed = 12f;

    [Header("Gentle Local Gravity")]
    public float gravityStrength = 9.81f;
    public float stickForce = 0.8f;
    public float maxInwardSpeed = 8f;
    public float rotationSpeed = 8f; // Used only if rollingPhysics is off.
    public bool resetGravityAfterLongFall = true;
    public float fallResetSeconds = 3f;

    [Header("Surface Contact")]
    public float probeDistance = 0.22f;
    public float cornerReach = 0.15f; // Retained for Inspector compatibility.
    public float surfaceSwitchCooldown = 0.6f;
    // Only affects non-player characters. Player gravity always requires Shift.
    public bool switchOnContact = true;
    public bool manualGravityOnly = false; // Enabled automatically by player input.
    [Range(0.5f, 1f)] public float minimumApproachDot = 0.85f;

    [Header("Shift Gravity Selection")]
    public float cameraAimDistance = 35f;
    public float maxShiftDistanceFromBall = 7f;
    public bool logGravityShifts = true;

    [Header("Jump")]
    public float jumpSpeed = 7f;
    [Range(1, 3)] public int maxJumps = 2;
    [Range(0.1f, 1f)] public float airJumpMultiplier = 0.95f;
    public float jumpCooldown = 0.35f;
    public float jumpDetachSeconds = 0.24f;

    [Header("Debug")]
    public bool isAttached;
    public Vector3 surfaceNormal = Vector3.up;
    public Transform currentSurface;
    public bool drawGizmos = true;

    private Rigidbody rb;
    private SphereCollider sphere;
    private PlayerElements elements;
    private Collider attachedCollider;
    private Vector3 moveInput;
    private float requestedMultiplier = 1f;
    private float jumpTimer, detachTimer, switchTimer, detachedSeconds;
    private int jumpsUsed;
    private Collider pendingFace;
    private Vector3 pendingNormal;
    private float pendingScore;
    private Collider supportingContact;
    private readonly RaycastHit[] probeHits = new RaycastHit[24];
    private readonly RaycastHit[] forwardHits = new RaycastHit[16];

    public Rigidbody Body => rb;
    public bool IsAttached => isAttached;
    public Vector3 Up => surfaceNormal;
    public bool HasMovementInput => moveInput.sqrMagnitude > 0.02f;

    [Header("Gravity Mode Switching")]
    public float gravityShiftPullSpeed = 12f;
    public float gravityShiftCooldown = 0.12f;
    private float nextGravityShiftTime;

    // Explicit gravity selection. Does not depend on the ball's rotation.
    public bool SetGravityDirection(Vector3 outwardNormal)
    {
        if (Time.time < nextGravityShiftTime ||
            outwardNormal.sqrMagnitude < 0.001f) return false;
        surfaceNormal = outwardNormal.normalized;
        manualGravityOnly = true;
        switchOnContact = false;
        resetGravityAfterLongFall = false;
        nextGravityShiftTime = Time.time + gravityShiftCooldown;
        detachTimer = 0.1f;
        switchTimer = gravityShiftCooldown;
        isAttached = false;
        currentSurface = null;
        attachedCollider = null;
        detachedSeconds = 0f;
        // Remove old normal momentum before accelerating toward the chosen face.
        Vector3 tangent = Vector3.ProjectOnPlane(rb.linearVelocity, surfaceNormal);
        rb.linearVelocity = tangent - surfaceNormal * gravityShiftPullSpeed;
        if (logGravityShifts)
            Debug.Log("[ATHENA] Gravity toward " + (-surfaceNormal), this);
        return true;
    }

    // For the Void rescue: no residual angular or linear momentum.
    public void ResetAfterRescue()
    {
        surfaceNormal = Vector3.up;
        currentSurface = null;
        attachedCollider = null;
        isAttached = false;
        pendingFace = null;
        supportingContact = null;
        detachTimer = 0.25f;
        switchTimer = 1f;
        detachedSeconds = 0f;
        jumpsUsed = 0;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        StopMovement();
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        sphere = GetComponent<SphereCollider>();
        elements = GetComponent<PlayerElements>();
        rb.useGravity = false;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints = RigidbodyConstraints.None;
        rb.maxAngularVelocity = 25f;
        rb.maxDepenetrationVelocity = 6f;
        rb.solverIterations = 12;
        rb.solverVelocityIterations = 8;
        // Always start on the room's conventional floor.
        surfaceNormal = Vector3.up;
    }

    public void SetMoveDirection(Vector3 worldDirection, float multiplier = 1f)
    {
        moveInput = Vector3.ClampMagnitude(worldDirection, 1f);
        requestedMultiplier = Mathf.Clamp(multiplier, 0f, 2f);
    }

    public void StopMovement()
    {
        moveInput = Vector3.zero;
        requestedMultiplier = 0f;
    }

    // Called only when the player presses Left Shift. Aim the gameplay camera
    // toward a nearby walkable floor/wall/ceiling before pressing it.
    public bool TryShiftGravityFromView(Transform view)
    {
        if (view == null) return false;
        RaycastHit[] hits = Physics.RaycastAll(
            view.position, view.forward, Mathf.Max(1f, cameraAimDistance),
            surfaceMask, QueryTriggerInteraction.Ignore);

        RaycastHit selected = new RaycastHit();
        bool found = false;
        float closest = float.PositiveInfinity;
        Vector3 center = Center();

        foreach (RaycastHit hit in hits)
        {
            if (!Walkable(hit.collider)) continue;
            if (Vector3.Distance(center, hit.point) >
                Mathf.Max(1f, maxShiftDistanceFromBall)) continue;
            if (hit.distance >= closest) continue;
            closest = hit.distance;
            selected = hit;
            found = true;
        }

        if (!found)
        {
            if (logGravityShifts)
                Debug.Log("[ATHENA] Look toward a nearby Ground surface and press Shift.", this);
            return false;
        }

        surfaceNormal = selected.normal.normalized;
        currentSurface = selected.collider.transform;
        attachedCollider = null;
        isAttached = false;
        // Don't reattach immediately during a jump or switch.
        detachTimer = 0.08f;
        switchTimer = Mathf.Max(0.1f, surfaceSwitchCooldown);
        detachedSeconds = 0f;

        // Avoid carrying high velocity into the newly selected wall.
        Vector3 v = rb.linearVelocity;
        float inwardSpeed = Vector3.Dot(v, -surfaceNormal);
        if (inwardSpeed > 3f)
            rb.linearVelocity = v + surfaceNormal * (inwardSpeed - 3f);

        if (logGravityShifts)
            Debug.Log("[ATHENA] Shift gravity toward " + selected.collider.name, this);
        return true;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        jumpTimer -= dt;
        detachTimer -= dt;
        switchTimer -= dt;

        ProbeAttachment();
        if (isAttached)
        {
            jumpsUsed = 0;
            detachedSeconds = 0f;
        }
        else
        {
            detachedSeconds += dt;
            // Only a long fall resets to normal gravity, never immediately
            // after leaving a ceiling or wall.
            if (resetGravityAfterLongFall && detachedSeconds > fallResetSeconds)
            {
                surfaceNormal = Vector3.up;
                detachedSeconds = 0f;
            }
        }

        // Player surfaces NEVER auto-switch: only Shift changes their gravity.
        if (!manualGravityOnly && elements == null && switchOnContact && isAttached &&
            switchTimer <= 0f && detachTimer <= 0f && pendingFace != null)
            SwitchToContact(pendingFace, pendingNormal);
        pendingFace = null;
        pendingScore = 0f;
        supportingContact = null;

        float gravity = Mathf.Max(0f, gravityStrength) +
            (isAttached ? Mathf.Max(0f, stickForce) : 0f);
        rb.AddForce(-surfaceNormal * gravity, ForceMode.Acceleration);

        if (rollingPhysics)
            ApplyRolling(dt);
        else
        {
            ApplyGuidedMovement(dt);
            AlignRotation(dt);
        }

        // Limit speed toward the selected surface, not along it.
        Vector3 vNow = rb.linearVelocity;
        float inward = Vector3.Dot(vNow, -surfaceNormal);
        if (inward > Mathf.Max(2f, maxInwardSpeed))
            rb.linearVelocity = vNow + surfaceNormal *
                (inward - Mathf.Max(2f, maxInwardSpeed));
    }

    bool Walkable(Collider c)
    {
        if (c == null || c.isTrigger || c.attachedRigidbody == rb) return false;
        int bit = 1 << c.gameObject.layer;
        return (surfaceMask.value & bit) != 0 && (hazardMask.value & bit) == 0;
    }

    float Radius()
    {
        Vector3 scale = transform.lossyScale;
        float largest = Mathf.Max(Mathf.Abs(scale.x),
            Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        return Mathf.Max(0.05f, sphere.radius * largest);
    }

    Vector3 Center() => transform.TransformPoint(sphere.center);

    void ProbeAttachment()
    {
        isAttached = false;
        attachedCollider = null;
        currentSurface = null;
        if (detachTimer > 0f) return;

        float radius = Radius();
        float castRadius = Mathf.Max(0.04f, radius * 0.65f);
        float length = radius - castRadius + Mathf.Max(0.04f, probeDistance);
        int hits = Physics.SphereCastNonAlloc(
            Center() + surfaceNormal * 0.02f, castRadius,
            -surfaceNormal, probeHits, length + 0.02f,
            surfaceMask, QueryTriggerInteraction.Ignore);

        float best = float.PositiveInfinity;
        for (int i = 0; i < hits; i++)
        {
            RaycastHit h = probeHits[i];
            if (!Walkable(h.collider)) continue;
            if (Vector3.Dot(h.normal, surfaceNormal) < 0.7f) continue;
            if (h.distance >= best) continue;
            best = h.distance;
            isAttached = true;
            attachedCollider = h.collider;
            currentSurface = h.collider.transform;
        }
        // Contact data from the prior simulation helps when a spherecast
        // starts just inside a touching moving collider.
        if (!isAttached && supportingContact != null && Walkable(supportingContact))
        {
            isAttached = true;
            attachedCollider = supportingContact;
            currentSurface = supportingContact.transform;
        }
    }

    void OnCollisionStay(Collision collision)
    {
        if (!Walkable(collision.collider)) return;
        Vector3 heading = Vector3.ProjectOnPlane(moveInput, surfaceNormal);
        foreach (ContactPoint contact in collision.contacts)
        {
            Vector3 n = contact.normal.normalized;
            if (Vector3.Dot(n, surfaceNormal) > 0.7f)
                supportingContact = collision.collider;

            if (manualGravityOnly || elements != null || !switchOnContact ||
                !isAttached || detachTimer > 0f || switchTimer > 0f) continue;
            float angle = Vector3.Angle(surfaceNormal, n);
            if (angle < 65f || angle > 115f) continue;
            if (heading.sqrMagnitude < 0.1f) continue;
            float approach = Vector3.Dot(heading.normalized, -n);
            if (approach < minimumApproachDot || approach <= pendingScore) continue;
            pendingFace = collision.collider;
            pendingNormal = n;
            pendingScore = approach;
        }
    }

    void SwitchToContact(Collider c, Vector3 n)
    {
        if (!Walkable(c)) return;
        surfaceNormal = n.normalized;
        isAttached = false; // A real surface probe must confirm the new side.
        attachedCollider = null;
        switchTimer = Mathf.Max(0.1f, surfaceSwitchCooldown);
        // Never boost momentum into a moving wall while changing faces.
        Vector3 v = rb.linearVelocity;
        float into = Vector3.Dot(v, -surfaceNormal);
        if (into > 2f)
            rb.linearVelocity = v + surfaceNormal * (into - 2f);
    }

    Vector3 PlatformVelocity()
    {
        if (!isAttached || attachedCollider == null) return Vector3.zero;
        Rigidbody platform = attachedCollider.attachedRigidbody;
        return platform != null && platform != rb
            ? platform.GetPointVelocity(rb.position) : Vector3.zero;
    }

    // Prevent persistent force into a wall that blocks our rolling direction.
    Vector3 SafeInput(Vector3 input, float dt)
    {
        if (!isAttached || input.sqrMagnitude < 0.001f) return input;
        Vector3 dir = input.normalized;
        float radius = Radius();
        float castRadius = Mathf.Max(0.04f, radius * 0.7f);
        float lookAhead = Mathf.Max(0.12f,
            (radius - castRadius) + maximumTravelSpeed * dt * 1.4f);
        int count = Physics.SphereCastNonAlloc(
            Center(), castRadius, dir, forwardHits, lookAhead,
            surfaceMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = forwardHits[i];
            if (!Walkable(hit.collider)) continue;
            if (Vector3.Angle(hit.normal, surfaceNormal) < 45f) continue;
            if (Vector3.Dot(dir, hit.normal) > -0.35f) continue;
            // Limit wall pressure. For an AI, leave a tiny contact force
            // so the contact-based gravity switch can still occur.
            Vector3 slide = Vector3.ProjectOnPlane(input, hit.normal);
            if (elements == null && !manualGravityOnly && switchOnContact)
                slide += dir * 0.12f;
            return Vector3.ClampMagnitude(slide, 1f);
        }
        return input;
    }

    void ApplyRolling(float dt)
    {
        Vector3 input = Vector3.ClampMagnitude(
            Vector3.ProjectOnPlane(moveInput, surfaceNormal), 1f);
        input = SafeInput(input, dt);
        Vector3 platform = PlatformVelocity();
        Vector3 planar = Vector3.ProjectOnPlane(rb.linearVelocity - platform,
            surfaceNormal);
        float control = isAttached ? 1f : Mathf.Clamp01(airControl);
        float elementFactor = respectElementSpeed && elements != null &&
            elements.Current != null ? elements.Current.speedMultiplier : 1f;
        float desiredMax = Mathf.Min(Mathf.Max(1f, maximumTravelSpeed),
            Mathf.Max(1f, moveSpeed * requestedMultiplier * elementFactor));

        if (input.sqrMagnitude > 0.001f)
        {
            float force = acceleration * requestedMultiplier * elementFactor * control;
            rb.AddForce(input * force, ForceMode.Acceleration);
            if (isAttached)
                rb.AddTorque(Vector3.Cross(surfaceNormal, input) *
                    rollingTorque * requestedMultiplier * elementFactor,
                    ForceMode.Acceleration);
        }
        else if (isAttached)
        {
            rb.AddForce(-planar * idleDrag, ForceMode.Acceleration);
        }

        // Speed cap only tangential to the chosen surface.
        if (planar.magnitude > desiredMax)
            rb.linearVelocity -= planar.normalized * (planar.magnitude - desiredMax);
    }

    void ApplyGuidedMovement(float dt)
    {
        Vector3 input = SafeInput(Vector3.ProjectOnPlane(moveInput,
            surfaceNormal), dt);
        Vector3 platform = PlatformVelocity();
        Vector3 velocity = rb.linearVelocity;
        Vector3 planar = Vector3.ProjectOnPlane(velocity, surfaceNormal);
        Vector3 desired = input * moveSpeed * requestedMultiplier +
            Vector3.ProjectOnPlane(platform, surfaceNormal);
        Vector3 result = Vector3.MoveTowards(planar, desired,
            acceleration * (isAttached ? 1f : airControl) * dt);
        rb.linearVelocity = result + (velocity - planar);
    }

    void AlignRotation(float dt)
    {
        Quaternion delta = Quaternion.FromToRotation(
            rb.rotation * Vector3.up, surfaceNormal);
        rb.angularVelocity = Vector3.zero;
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, delta * rb.rotation,
            Mathf.Clamp01(rotationSpeed * dt)));
    }

    public bool Jump()
    {
        if (jumpTimer > 0f || jumpsUsed >= Mathf.Max(1, maxJumps)) return false;
        if (!isAttached && jumpsUsed == 0) return false;
        float strength = jumpSpeed * (jumpsUsed > 0 ? airJumpMultiplier : 1f);
        Vector3 tangent = Vector3.ProjectOnPlane(rb.linearVelocity, surfaceNormal);
        rb.linearVelocity = tangent + surfaceNormal * strength;
        jumpsUsed++;
        jumpTimer = Mathf.Max(0.05f, jumpCooldown);
        detachTimer = Mathf.Max(0.08f, jumpDetachSeconds);
        isAttached = false;
        currentSurface = null;
        attachedCollider = null;
        return true;
    }

    public bool TryJump() => Jump();

    void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;
        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position, surfaceNormal * 1.4f);
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, -surfaceNormal * 1.4f);
    }
}
