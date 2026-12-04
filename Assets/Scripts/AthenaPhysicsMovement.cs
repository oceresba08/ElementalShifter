
using UnityEngine;

[RequireComponent(typeof(AthenaSurfaceMotor))]
[RequireComponent(typeof(ElementalVoidSiphon))]
public class AthenaPhysicsMovement : MonoBehaviour
{
    public enum MoveState
    {
        Patrol,
        SeekSource,
        Chase,
        Charge,
        Jump
    }

    [Header("References")]
    public Transform player;

    [Header("Movement")]
    public float searchSpeed = 4f;
    public float chaseSpeed = 7f;
    public float acceleration = 24f;
    public float stoppingDistance = 1f;

    [Header("Player Detection")]
    public float detectionRange = 7f;
    public float returnRange = 11f;

    [Header("Source Hunting")]
    public bool seekSources = true;
    public float sourceStopDistance = 1.7f;
    public float sourceApproachSpeed = 2f;
    public float slowDownDistance = 3.5f;

    [Header("Stuck Recovery")]
    public float stuckSeconds = 2f;
    public float detourDuration = 1.2f;
    public bool enableJumping = false;
    public float jumpCooldown = 2f;
    public float jumpVelocity = 6f;

    [Header("Fallback Exploration")]
    public float searchPointInterval = 3f;

    [Header("Surface Settings")]
    public LayerMask groundMask;
    public LayerMask hazardMask;

    [Header("Debug")]
    public MoveState currentState;
    public bool isGrounded;
    public int detectedSources;
    public Transform currentSource;
    public float distanceToSource;
    public int storedCharges;
    public bool siphonSeeking;
    public bool drawDebug = true;

    private AthenaSurfaceMotor motor;
    private ElementalVoidSiphon siphon;

    private bool chasingPlayer;

    private float nextPlayerSearch;
    private float nextSourceCount;

    private float stuckTimer;
    private float detourTimer;
    private float nextJumpTime;
    private float explorationTimer;

    private Vector3 previousPosition;
    private Vector3 detourDirection;
    private Vector3 explorationDirection;
    private int detourSide = 1;

    private float chargeTimer;
    private float chargeSpeed;
    private Vector3 chargeDirection;

    public bool IsCharging => chargeTimer > 0f;

    void Awake()
    {
        motor = GetComponent<AthenaSurfaceMotor>();
        siphon = GetComponent<ElementalVoidSiphon>();
    }

    void OnEnable()
    {
        if (siphon != null)
        {
            siphon.ChargeStolen += OnChargeStolen;
        }
    }

    void Start()
    {
        motor.acceleration = acceleration;
        motor.jumpSpeed = jumpVelocity;

        if (groundMask.value != 0)
            motor.surfaceMask = groundMask;

        motor.hazardMask = hazardMask;

        previousPosition = transform.position;
        FindPlayer();
        PickExplorationDirection();
    }

    void Update()
    {
        if (player == null &&
            Time.time >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.time + 1f;
            FindPlayer();
        }

        if (player != null)
        {
            float distance = Vector3.Distance(
                transform.position,
                player.position);

            if (distance <= detectionRange)
                chasingPlayer = true;

            if (distance >= returnRange)
                chasingPlayer = false;
        }
        else
        {
            chasingPlayer = false;
        }

        // Only one system decides which source
        // is being absorbed: ElementalVoidSiphon.
        bool shouldSeek =
            !chasingPlayer &&
            seekSources &&
            siphon.CanSeekResource;

        if (siphon.IsSeeking != shouldSeek)
            siphon.SetSeeking(shouldSeek);

        siphonSeeking = siphon.IsSeeking;
        storedCharges = siphon.StoredCharges;

        currentSource = siphon.TargetSource != null
            ? siphon.TargetSource.transform
            : null;

        distanceToSource = currentSource != null
            ? Vector3.Distance(
                transform.position,
                currentSource.position)
            : -1f;

        if (Time.time >= nextSourceCount)
        {
            CountAvailableSources();
            nextSourceCount = Time.time + 1f;
        }
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        isGrounded = motor.IsAttached;

        if (chargeTimer > 0f)
        {
            currentState = MoveState.Charge;

            motor.SetMoveDirection(
                chargeDirection,
                chargeSpeed /
                Mathf.Max(0.1f, motor.moveSpeed));

            chargeTimer -= dt;
            if (chargeTimer < 0f)
                chargeTimer = 0f;

            return;
        }

        // Priority 1: combat.
        if (chasingPlayer && player != null)
        {
            currentState = MoveState.Chase;

            MoveToward(
                player.position,
                chaseSpeed,
                stoppingDistance);

            return;
        }

        // Priority 2: the siphon's selected source.
        if (seekSources && siphon.CanSeekResource)
        {
            ElementSource target =
                siphon.TargetSource;

            if (target != null &&
                target.IsAvailable)
            {
                currentState = MoveState.SeekSource;

                // Must stop inside the siphon's
                // actual drain range.
                float stopDistance = Mathf.Min(
                    sourceStopDistance,
                    Mathf.Max(0.5f,
                        siphon.drainRange - 0.4f));

                MoveToward(
                    target.transform.position,
                    searchSpeed,
                    stopDistance);

                return;
            }

            // Source selection happens in the
            // siphon's Update() method.
            // Don't run after a fake target.
            currentState = MoveState.SeekSource;
            motor.StopMovement();
            ResetStuck();
            return;
        }

        // Priority 3: fallback exploration.
        currentState = MoveState.Patrol;
        Explore(dt);
    }

    Vector3 FindClimbDirection()
    {
        Vector3 up = motor.Up;

        Vector3 forward =
            Vector3.ProjectOnPlane(
                transform.forward, up).normalized;

        if (forward.sqrMagnitude < 0.01f)
            forward =
                Vector3.ProjectOnPlane(
                    Vector3.forward, up).normalized;

        if (forward.sqrMagnitude < 0.01f)
            forward = Vector3.Cross(up, Vector3.right);

        Vector3 right =
            Vector3.Cross(up, forward).normalized;

        Vector3[] directions =
        {
        forward,
        -forward,
        right,
        -right
    };

        float closest = float.PositiveInfinity;
        Vector3 chosen = forward;

        foreach (Vector3 direction in directions)
        {
            if (!Physics.Raycast(
                transform.position,
                direction,
                out RaycastHit hit,
                30f,
                motor.surfaceMask,
                QueryTriggerInteraction.Ignore))
                continue;

            float angle =
                Vector3.Angle(up, hit.normal);

            if (angle < 55f || angle > 125f)
                continue;

            if (hit.distance < closest)
            {
                closest = hit.distance;
                chosen = direction;
            }
        }

        return chosen.normalized;
    }

    void MoveToward(
        Vector3 destination,
        float speed,
        float stopDistance)
    {
        Vector3 difference =
            destination - transform.position;

        float distance = difference.magnitude;

        if (distance <= stopDistance)
        {
            motor.StopMovement();
            ResetStuck();
            return;
        }

        Vector3 direction =
            Vector3.ProjectOnPlane(
                difference, motor.Up);

        if (direction.sqrMagnitude < 0.001f)
        {
            direction = FindClimbDirection();
        }

        if (direction.sqrMagnitude < 0.001f)
        {
            direction =
                Vector3.Cross(
                    motor.Up, Vector3.right);
        }

        direction.Normalize();

        // When near an elemental source,
        // slow down rather than collide with it.
        if (currentState == MoveState.SeekSource &&
            distance < slowDownDistance)
        {
            speed = Mathf.Lerp(
                sourceApproachSpeed,
                speed,
                Mathf.InverseLerp(
                    stopDistance,
                    slowDownDistance,
                    distance));
        }

        // Try moving around obstacles rather
        // than indefinitely pushing into them.
        if (detourTimer > 0f)
        {
            detourTimer -= Time.fixedDeltaTime;

            Vector3 sideways =
                Vector3.ProjectOnPlane(
                    detourDirection, motor.Up);

            if (sideways.sqrMagnitude > 0.01f)
                direction = sideways.normalized;
        }

        motor.SetMoveDirection(
            direction,
            speed / Mathf.Max(
                0.1f, motor.moveSpeed));

        DetectStuck(direction);
    }

    void DetectStuck(Vector3 desiredDirection)
    {
        float dt = Time.fixedDeltaTime;

        Vector3 movement =
            transform.position - previousPosition;

        movement =
            Vector3.ProjectOnPlane(
                movement, motor.Up);

        previousPosition = transform.position;

        if (detourTimer > 0f)
            return;

        if (!motor.IsAttached)
        {
            stuckTimer = 0f;
            return;
        }

        if (movement.magnitude < 0.02f)
            stuckTimer += dt;
        else
            stuckTimer = 0f;

        if (stuckTimer < stuckSeconds)
            return;

        // Choose an alternate direction.
        detourSide *= -1;

        detourDirection = Vector3.Cross(
            motor.Up,
            desiredDirection).normalized * detourSide;

        detourTimer = detourDuration;
        stuckTimer = 0f;

        // Jumping is optional because jumping
        // can detach characters from ceilings.
        if (enableJumping &&
            Time.time >= nextJumpTime)
        {
            if (motor.Jump())
            {
                currentState = MoveState.Jump;
                nextJumpTime =
                    Time.time + jumpCooldown;
            }
        }
    }

    void ResetStuck()
    {
        stuckTimer = 0f;
        detourTimer = 0f;
        previousPosition = transform.position;
    }

    void FindPlayer()
    {
        PlayerElements found =
            FindFirstObjectByType<PlayerElements>();

        if (found != null)
            player = found.transform;

        if (siphon != null && player != null)
            siphon.player = player;
    }

    void CountAvailableSources()
    {
        ElementSource[] found =
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None);

        int count = 0;

        foreach (ElementSource source in found)
        {
            if (source != null &&
                source.IsAvailable)
                count++;
        }

        detectedSources = count;
    }

    void OnChargeStolen(ElementData element)
    {
        // The siphon already handles:
        // - subtracting a source charge
        // - depletion
        // - evolving elemental layers
        // - choosing another source

        storedCharges = siphon.StoredCharges;
        ResetStuck();
    }

    void Explore(float dt)
    {
        explorationTimer -= dt;

        if (explorationTimer <= 0f)
            PickExplorationDirection();

        motor.SetMoveDirection(
            explorationDirection,
            searchSpeed /
            Mathf.Max(0.1f, motor.moveSpeed));

        previousPosition = transform.position;
    }

    void PickExplorationDirection()
    {
        Vector3 random = Random.onUnitSphere;

        explorationDirection =
            Vector3.ProjectOnPlane(
                random, motor.Up).normalized;

        if (explorationDirection.sqrMagnitude < 0.01f)
            explorationDirection = transform.forward;

        explorationTimer =
            Mathf.Max(0.2f, searchPointInterval);
    }

    // Used by AthenaChargeAttack.
    public bool TryStartCharge(
        Vector3 direction,
        float duration,
        float speed)
    {
        if (IsCharging || !motor.IsAttached)
            return false;

        direction =
            Vector3.ProjectOnPlane(
                direction, motor.Up);

        if (direction.sqrMagnitude < 0.01f)
            return false;

        chargeDirection = direction.normalized;
        chargeSpeed = speed;
        chargeTimer = Mathf.Max(0.05f, duration);

        return true;
    }

    void OnDisable()
    {
        if (siphon != null)
        {
            siphon.ChargeStolen -= OnChargeStolen;
            siphon.SetSeeking(false);
        }

        if (motor != null)
            motor.StopMovement();
    }

    void OnDrawGizmosSelected()
    {
        if (!drawDebug)
            return;

        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position,
            detectionRange);

        if (currentSource != null)
        {
            Gizmos.color = Color.magenta;

            Gizmos.DrawLine(
                transform.position,
                currentSource.position);
        }

        Gizmos.color = Color.green;

        Gizmos.DrawRay(
            transform.position,
            Application.isPlaying
                ? motor.Up * 1.5f
                : transform.up * 1.5f);
    }
}
