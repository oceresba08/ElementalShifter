using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

// Runs after the normal movement motors, so their speed cap cannot erase the dash.
[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class PlayerRightClickDash : MonoBehaviour
{
    [Header("Dash")]
    public bool dashEnabled = true;
    [Min(1f)] public float dashSpeed = 23f;
    [Min(.02f)] public float dashDuration = .20f;
    [Min(0f)] public float dashCooldown = .85f;
    public bool allowAirDash = true;
    public bool respectReversedControls = true;
    public bool ignoreWhenOverUI = true;
    public Transform cameraTransform;

    [Header("Obstacle check")]
    public LayerMask obstacleMask = ~0;
    [Range(.1f, .95f)] public float castRadiusFraction = .65f;
    [Min(0f)] public float wallClearance = .06f;
    public ParticleSystem dashBurst;
    public AudioSource dashSound;
    public bool logEvents;

    public bool IsDashing => remaining > 0f;
    public float CooldownRemaining => Mathf.Max(0f, nextAllowed - Time.time);
    private Rigidbody body;
    private BallMotor motor;
    private AthenaSurfaceMotor athena;
    private Collider ballCollider;
    private Vector3 direction;
    private float remaining, nextAllowed;
    private bool queued;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        motor = GetComponent<BallMotor>();
        athena = GetComponent<AthenaSurfaceMotor>();
        ballCollider = GetComponent<Collider>();
        if (ballCollider == null) ballCollider = GetComponentInChildren<Collider>();
    }

    private Vector3 Up => athena != null && athena.isActiveAndEnabled && athena.Up.sqrMagnitude > .01f
        ? athena.Up.normalized : Vector3.up;

    private void Update()
    {
        if (!dashEnabled || Time.timeScale <= 0f) { queued = false; remaining = 0f; return; }
        if (Mouse.current == null || !Mouse.current.rightButton.wasPressedThisFrame) return;
        if (ignoreWhenOverUI && Cursor.lockState != CursorLockMode.Locked &&
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        if (!IsDashing && Time.time >= nextAllowed) queued = true;
    }

    private void FixedUpdate()
    {
        if (!dashEnabled || body == null || body.isKinematic || Time.timeScale <= 0f)
        { queued = false; remaining = 0f; return; }
        if (queued)
        {
            queued = false;
            if (Time.time >= nextAllowed && !IsDashing && CanDash()) BeginDash();
        }
        if (!IsDashing) return;
        Vector3 up = Up;
        direction = Vector3.ProjectOnPlane(direction, up).normalized;
        if (direction.sqrMagnitude < .01f) { remaining = 0f; return; }
        float speed = Mathf.Max(1f, dashSpeed);
        // Keep the jump/fall velocity on the current gravity axis.
        Vector3 normal = Vector3.Project(body.linearVelocity, up);
        float step = Mathf.Min(remaining, Time.fixedDeltaTime);
        float travel = speed * step;
        float clear = ClearTravel(direction, up, travel);
        if (clear < travel - .001f)
        {
            body.linearVelocity = normal + direction * (clear / Mathf.Max(.001f, Time.fixedDeltaTime));
            remaining = 0f;
            return;
        }
        body.linearVelocity = normal + direction * (travel / Mathf.Max(.001f, Time.fixedDeltaTime));
        body.WakeUp();
        remaining = Mathf.Max(0f, remaining - Time.fixedDeltaTime);
    }

    private bool CanDash()
    {
        if (allowAirDash) return true;
        if (athena != null && athena.isActiveAndEnabled) return athena.IsAttached;
        return motor != null && motor.IsGrounded;
    }

    private void BeginDash()
    {
        Transform view = cameraTransform != null ? cameraTransform : Camera.main != null ? Camera.main.transform : transform;
        Vector3 up = Up;
        Vector3 forward = Vector3.ProjectOnPlane(view.forward, up);
        if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(view.up, up);
        if (forward.sqrMagnitude < .01f) forward = Vector3.Cross(view.right, up);
        forward.Normalize();
        Vector3 right = Vector3.Cross(up, forward).normalized;
        Keyboard k = Keyboard.current;
        Vector2 input = k == null ? Vector2.zero : new Vector2(
            (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
            (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
        direction = input.sqrMagnitude > .01f ? (right * input.x + forward * input.y).normalized : forward;
        if (respectReversedControls && motor != null && motor.isActiveAndEnabled && motor.externalInputMultiplier < 0f)
            direction = -direction;
        if (direction.sqrMagnitude < .01f) return;
        remaining = Mathf.Max(.02f, dashDuration);
        nextAllowed = Time.time + remaining + Mathf.Max(0f, dashCooldown);
        if (dashBurst != null) dashBurst.Play();
        if (dashSound != null) dashSound.Play();
        if (logEvents) Debug.Log("[DASH] " + direction, this);
    }

    private float ClearTravel(Vector3 dir, Vector3 up, float travel)
    {
        Vector3 center = ballCollider != null ? ballCollider.bounds.center : body.worldCenterOfMass;
        float radius = ballCollider != null ? Mathf.Min(ballCollider.bounds.extents.x,
            Mathf.Min(ballCollider.bounds.extents.y, ballCollider.bounds.extents.z)) : .35f;
        radius = Mathf.Max(.04f, radius * castRadiusFraction);
        float allowed = travel;
        foreach (RaycastHit hit in Physics.SphereCastAll(center, radius, dir, travel + wallClearance,
            obstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == null || hit.collider.attachedRigidbody == body || hit.collider.transform.IsChildOf(transform)) continue;
            // Do not cancel on the supporting floor or gentle ramps.
            if (Vector3.Dot(hit.normal, up) > .65f || Vector3.Dot(hit.normal, dir) >= -.1f) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - wallClearance));
        }
        return allowed;
    }

    private void OnDisable() { queued = false; remaining = 0f; }
}
