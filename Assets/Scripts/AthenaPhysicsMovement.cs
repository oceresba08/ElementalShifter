
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(SphereCollider))]
public class AthenaPhysicsMovement : MonoBehaviour
{
    public enum MoveState
    {
        Patrol,
        SeekSource,
        Chase,
        Charge
    }

    [Header("References")]
    public Transform player;

    [Header("Aggressive Movement")]
    public float searchSpeed = 3.5f;
    public float chaseSpeed = 7f;
    public float acceleration = 35f;
    public float stoppingDistance = 0.7f;

    [Header("Player Detection")]
    public float detectionRange = 15f;
    public float returnRange = 22f;

    [Header("Element Hunting")]
    public bool seekSources = true;
    public float sourceSearchRange = 100f;
    public float sourceStopDistance = 2.2f;
    public float sourceRefreshInterval = 1.5f;
    public float sourceRetargetInterval = 2f;

    [Header("Searching Without Sources")]
    public float searchRadius = 5f;
    public float searchPointInterval = 2f;

    [Header("Platform Safety")]
    public LayerMask groundMask;
    public LayerMask hazardMask;
    public float edgeLookAhead = 0.65f;
    public float groundProbeHeight = 0.7f;
    public float groundProbeDistance = 2f;
    public float maxGroundAngle = 50f;

    [Header("Debug")]
    public MoveState currentState = MoveState.SeekSource;
    public bool isGrounded;
    public bool drawDebug = true;

    private Rigidbody rb;
    private SphereCollider sphere;

    private Collider currentGround;
    private Transform homePlatform;
    private Vector3 homeLocalPosition;

    private AthenaSourceMarker[] sources;
    private AthenaSourceMarker sourceTarget;

    private float sourceRefreshTimer;
    private float sourceRetargetTimer;

    private Vector3 searchPoint;
    private float searchTimer;
    private bool hasSearchPoint;

    private bool chasingPlayer;

    private float chargeTimer;
    private float chargeSpeed;
    private Vector3 chargeDirection;

    public bool IsCharging => chargeTimer > 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        sphere = GetComponent<SphereCollider>();

        rb.useGravity = true;
        rb.isKinematic = false;
        rb.interpolation =
            RigidbodyInterpolation.Interpolate;

        rb.collisionDetectionMode =
            CollisionDetectionMode.Continuous;

        rb.constraints |=
            RigidbodyConstraints.FreezeRotationX |
            RigidbodyConstraints.FreezeRotationZ;
    }

    void Start()
    {
        RefreshSources();
        CheckGround();

        homePlatform = currentGround != null
            ? currentGround.transform
            : null;

        homeLocalPosition = homePlatform != null
            ? homePlatform.InverseTransformPoint(rb.position)
            : rb.position;

        PickSearchPoint();
    }

    void FixedUpdate()
    {
        CheckGround();

        sourceRefreshTimer -= Time.fixedDeltaTime;
        sourceRetargetTimer -= Time.fixedDeltaTime;

        if (sourceRefreshTimer <= 0f)
        {
            RefreshSources();
            sourceRefreshTimer = sourceRefreshInterval;
        }

        if (IsCharging)
        {
            currentState = MoveState.Charge;

            Move(chargeDirection, chargeSpeed);

            chargeTimer -= Time.fixedDeltaTime;

            if (chargeTimer <= 0f)
                chargeTimer = 0f;

            return;
        }

        // First priority: aggressively pursue the player.
        if (TryGetPlayerTarget(out Vector3 playerTarget))
        {
            currentState = MoveState.Chase;

            MoveToward(
                playerTarget,
                chaseSpeed,
                stoppingDistance);

            return;
        }

        // Second priority: actively hunt elemental sources.
        if (seekSources &&
            TryGetSourceTarget(out Vector3 sourcePosition))
        {
            currentState = MoveState.SeekSource;

            MoveToward(
                sourcePosition,
                searchSpeed,
                sourceStopDistance);

            return;
        }

        // No accessible sources: explore the platform.
        currentState = MoveState.Patrol;
        SearchArea();
    }

    void CheckGround()
    {
        Vector3 origin =
            rb.position + Vector3.up * groundProbeHeight;

        if (Physics.Raycast(
            origin,
            Vector3.down,
            out RaycastHit hit,
            groundProbeDistance,
            groundMask,
            QueryTriggerInteraction.Ignore))
        {
            isGrounded =
                Vector3.Angle(hit.normal, Vector3.up)
                <= maxGroundAngle;

            currentGround =
                isGrounded ? hit.collider : null;
        }
        else
        {
            isGrounded = false;
            currentGround = null;
        }
    }

    bool IsSafeStep(Vector3 direction)
    {
        if (!isGrounded)
            return false;

        if (direction.sqrMagnitude < 0.001f)
            return false;

        direction.y = 0f;
        direction.Normalize();

        Vector3 nextPosition =
            rb.position + direction * edgeLookAhead;

        Vector3 origin =
            nextPosition + Vector3.up * groundProbeHeight;

        if (!Physics.Raycast(
            origin,
            Vector3.down,
            out RaycastHit hit,
            groundProbeDistance,
            groundMask,
            QueryTriggerInteraction.Ignore))
            return false;

        if (Vector3.Angle(hit.normal, Vector3.up)
            > maxGroundAngle)
            return false;

        Vector3 hazardPoint =
            hit.point + Vector3.up * 0.25f;

        if (Physics.CheckSphere(
            hazardPoint,
            0.35f,
            hazardMask,
            QueryTriggerInteraction.Collide))
            return false;

        return true;
    }

    void MoveToward(
        Vector3 destination,
        float speed,
        float stopDistance)
    {
        Vector3 direction =
            destination - rb.position;

        direction.y = 0f;

        if (direction.magnitude <= stopDistance)
        {
            Brake();
            return;
        }

        Move(direction.normalized, speed);
    }

    void Move(Vector3 direction, float speed)
    {
        if (!isGrounded)
            return;

        direction.y = 0f;

        if (!IsSafeStep(direction))
        {
            Brake();
            return;
        }

        Vector3 platformVelocity =
            GetPlatformVelocity();

        Vector3 desired =
            direction.normalized * speed;

        desired += new Vector3(
            platformVelocity.x,
            0f,
            platformVelocity.z);

        Vector3 oldVelocity = rb.linearVelocity;

        Vector3 horizontal = new Vector3(
            oldVelocity.x,
            0f,
            oldVelocity.z);

        Vector3 newVelocity = Vector3.MoveTowards(
            horizontal,
            desired,
            acceleration * Time.fixedDeltaTime);

        rb.linearVelocity = new Vector3(
            newVelocity.x,
            oldVelocity.y,
            newVelocity.z);
    }

    void Brake()
    {
        Vector3 oldVelocity = rb.linearVelocity;
        Vector3 platformVelocity =
            GetPlatformVelocity();

        Vector3 horizontal = new Vector3(
            oldVelocity.x, 0f, oldVelocity.z);

        Vector3 desired = new Vector3(
            platformVelocity.x, 0f, platformVelocity.z);

        Vector3 result = Vector3.MoveTowards(
            horizontal,
            desired,
            acceleration * Time.fixedDeltaTime);

        rb.linearVelocity = new Vector3(
            result.x,
            oldVelocity.y,
            result.z);
    }

    Vector3 GetPlatformVelocity()
    {
        if (currentGround == null)
            return Vector3.zero;

        Rigidbody platformRb =
            currentGround.attachedRigidbody;

        if (platformRb == null)
            return Vector3.zero;

        return platformRb.GetPointVelocity(rb.position);
    }

    bool TryGetPlayerTarget(out Vector3 target)
    {
        target = Vector3.zero;

        if (player == null)
            return false;

        Vector3 difference =
            player.position - rb.position;

        difference.y = 0f;

        float distance = difference.magnitude;

        if (distance <= detectionRange)
            chasingPlayer = true;

        if (distance > returnRange)
            chasingPlayer = false;

        if (!chasingPlayer)
            return false;

        target = player.position;
        return true;
    }

    public void RefreshSources()
    {
        sources =
            FindObjectsByType<AthenaSourceMarker>(
                FindObjectsSortMode.None);
    }


    bool TryGetSourceTarget(out Vector3 target)
    {
        target = Vector3.zero;

        if (!seekSources)
            return false;

        if (sourceTarget != null &&
            !sourceTarget.IsAvailable)
        {
            sourceTarget = null;
        }

        if (sourceTarget == null ||
            sourceRetargetTimer <= 0f)
        {
            FindBestSource();
            sourceRetargetTimer =
                Mathf.Max(0.1f, sourceRetargetInterval);
        }

        if (sourceTarget == null)
            return false;

        target = sourceTarget.transform.position;
        return true;
    }

    void FindBestSource()
    {
        if (sources == null)
            RefreshSources();

        AthenaSourceMarker best = null;
        float bestDistance = sourceSearchRange;

        foreach (AthenaSourceMarker source in sources)
        {
            if (source == null || !source.IsAvailable)
                continue;

            Vector3 direction =
                source.transform.position - rb.position;

            direction.y = 0f;

            float distance = direction.magnitude;

            // Prefer sources on reachable ground.
            if (!IsSourceReachable(source))
                continue;

            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = source;
            }
        }

        sourceTarget = best;
    }


    bool IsSourceReachable(AthenaSourceMarker source)
    {
        if (currentGround == null)
            return false;

        Vector3 origin =
            source.transform.position + Vector3.up * 1.5f;

        if (!Physics.Raycast(
            origin,
            Vector3.down,
            out RaycastHit hit,
            4f,
            groundMask,
            QueryTriggerInteraction.Ignore))
            return false;

        // Same collider means the target is on
        // the same continuous platform surface.
        if (hit.collider == currentGround)
            return true;

        Rigidbody a = hit.collider.attachedRigidbody;
        Rigidbody b = currentGround.attachedRigidbody;

        // Different colliders may belong to one platform.
        return a != null && a == b;
    }

    void SearchArea()
    {
        searchTimer -= Time.fixedDeltaTime;

        if (!hasSearchPoint ||
            searchTimer <= 0f)
        {
            PickSearchPoint();
        }

        MoveToward(
            searchPoint,
            searchSpeed,
            0.5f);
    }

    void PickSearchPoint()
    {
        Vector3 home =
            homePlatform != null
            ? homePlatform.TransformPoint(homeLocalPosition)
            : homeLocalPosition;

        Vector2 random =
            Random.insideUnitCircle * searchRadius;

        Vector3 candidate = home +
            new Vector3(random.x, 0f, random.y);

        Vector3 origin =
            candidate + Vector3.up * 2f;

        if (Physics.Raycast(
            origin,
            Vector3.down,
            out RaycastHit hit,
            5f,
            groundMask,
            QueryTriggerInteraction.Ignore))
        {
            searchPoint = hit.point;
        }
        else
        {
            searchPoint = rb.position;
        }

        searchTimer = searchPointInterval;
        hasSearchPoint = true;
    }

    public bool TryStartCharge(
        Vector3 direction,
        float duration,
        float speed)
    {
        if (IsCharging || !isGrounded)
            return false;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.01f)
            return false;

        direction.Normalize();

        if (!IsSafeStep(direction))
            return false;

        chargeDirection = direction;
        chargeSpeed = speed;

        chargeTimer =
            Mathf.Max(0.05f, duration);

        return true;
    }

    void OnDrawGizmosSelected()
    {
        if (!drawDebug)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(
            transform.position,
            detectionRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(
            transform.position,
            searchRadius);

        if (Application.isPlaying)
        {
            if (sourceTarget != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(
                    transform.position,
                    sourceTarget.transform.position);
            }

            Gizmos.color =
                isGrounded ? Color.green : Color.red;

            Gizmos.DrawLine(
                transform.position,
                transform.position + Vector3.down * 1.5f);
        }
    }
}
