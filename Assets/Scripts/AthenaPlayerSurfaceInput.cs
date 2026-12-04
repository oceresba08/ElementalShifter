using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(AthenaSurfaceMotor))]
public class AthenaPlayerSurfaceInput : MonoBehaviour
{
    public enum GravityMode { Floor, Wall, Ceiling }

    [Header("Camera")]
    public Transform cameraTransform;

    [Header("Rolling")]
    public float walkingSpeed = 9f;
    public float sprintSpeed = 13f;

    [Header("Shift: Floor -> Wall -> Ceiling -> Floor")]
    public GravityMode gravityMode = GravityMode.Floor;
    public LayerMask surfaceMask;
    public float surfaceSearchDistance = 35f;
    public float wallSearchDistance = 22f;
    public bool logSelection = true;

    private AthenaSurfaceMotor motor;
    private Vector2 input;
    private bool sprinting;
    private bool jumpQueued;
    private bool shiftQueued;
    private Vector3 priorForward = Vector3.forward;
    private Vector3 priorRight = Vector3.right;

    void Awake()
    {
        motor = GetComponent<AthenaSurfaceMotor>();
        motor.manualGravityOnly = true;
        motor.switchOnContact = false;
        motor.resetGravityAfterLongFall = false;
        if (surfaceMask.value == 0) surfaceMask = motor.surfaceMask;
    }

    void Update()
    {
        Keyboard k = Keyboard.current;
        if (k == null) { input = Vector2.zero; return; }
        input = Vector2.ClampMagnitude(new Vector2(
            (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f),
            (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f)), 1f);
        sprinting = k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
        if (k.spaceKey.wasPressedThisFrame) jumpQueued = true;
        if (k.leftShiftKey.wasPressedThisFrame) shiftQueued = true;
    }

    void FixedUpdate()
    {
        Transform view = cameraTransform != null ? cameraTransform :
            Camera.main != null ? Camera.main.transform : transform;

        if (shiftQueued)
        {
            shiftQueued = false;
            GravityMode next = (GravityMode)(((int)gravityMode + 1) % 3);
            if (TrySelect(next, view)) gravityMode = next;
        }
        if (jumpQueued) { jumpQueued = false; motor.Jump(); }

        Vector3 up = motor.Up;
        Vector3 f = Vector3.ProjectOnPlane(view.forward, up);
        Vector3 r = Vector3.ProjectOnPlane(view.right, up);
        if (f.sqrMagnitude < 0.01f) f = Vector3.ProjectOnPlane(view.up, up);
        if (f.sqrMagnitude < 0.01f) f = Vector3.ProjectOnPlane(priorForward, up);
        if (r.sqrMagnitude < 0.01f) r = Vector3.ProjectOnPlane(priorRight, up);
        if (f.sqrMagnitude < 0.01f) f = Vector3.ProjectOnPlane(transform.forward, up);
        if (r.sqrMagnitude < 0.01f) r = Vector3.Cross(up, f);
        f.Normalize(); r.Normalize();
        // Keep right and left relative to the camera image, including on ceilings.
        priorForward = f; priorRight = r;
        Vector3 direction = Vector3.ClampMagnitude(f * input.y + r * input.x, 1f);
        float speed = sprinting ? sprintSpeed : walkingSpeed;
        motor.SetMoveDirection(direction, speed / Mathf.Max(0.1f, motor.moveSpeed));
    }

    bool TrySelect(GravityMode mode, Transform view)
    {
        Vector3 origin = transform.position;
        Vector3 normal;
        if (mode == GravityMode.Floor)
        {
            if (!FindFace(origin, Vector3.down, 0.7f, surfaceSearchDistance,
                out normal)) return ReportMissing(mode);
            normal = Vector3.up;
        }
        else if (mode == GravityMode.Ceiling)
        {
            if (!FindFace(origin, Vector3.up, 0.7f, surfaceSearchDistance,
                out normal)) return ReportMissing(mode);
            normal = Vector3.down;
        }
        else
        {
            // Prefer the wall the camera looks toward, then the closest side wall.
            Vector3 fromView = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            normal = Vector3.zero;
            bool found = false;
            if (fromView.sqrMagnitude > 0.01f)
                found = FindFace(origin, fromView.normalized, -1f,
                    wallSearchDistance, out normal);
            if (!found)
            {
                float best = float.PositiveInfinity;
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI * 2f / 16f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    if (!FindFace(origin, dir, -1f, wallSearchDistance,
                        out Vector3 n, out float d)) continue;
                    if (d < best) { best = d; normal = n; found = true; }
                }
            }
            if (!found) return ReportMissing(mode);
        }
        bool ok = motor.SetGravityDirection(normal);
        if (ok && logSelection) Debug.Log("[ATHENA] Gravity mode: " + mode, this);
        return ok;
    }

    bool FindFace(Vector3 origin, Vector3 direction, float minVerticalNormal,
        float range, out Vector3 normal)
    {
        return FindFace(origin, direction, minVerticalNormal, range,
            out normal, out _);
    }

    bool FindFace(Vector3 origin, Vector3 direction, float minVerticalNormal,
        float range, out Vector3 normal, out float distance)
    {
        normal = Vector3.zero; distance = float.PositiveInfinity;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, range,
            surfaceMask, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger ||
                hit.collider.transform.IsChildOf(transform)) continue;
            if (minVerticalNormal > 0f)
            {
                if (Mathf.Abs(hit.normal.y) < minVerticalNormal) continue;
            }
            else if (Mathf.Abs(hit.normal.y) > 0.45f) continue;
            if (hit.distance >= distance) continue;
            normal = hit.normal; distance = hit.distance;
        }
        return distance < float.PositiveInfinity;
    }

    bool ReportMissing(GravityMode mode)
    {
        if (logSelection) Debug.LogWarning(
            "[ATHENA] Cannot select " + mode + ": no matching Ground collider in range.", this);
        return false;
    }

    void OnDisable() { if (motor != null) motor.StopMovement(); }
}
