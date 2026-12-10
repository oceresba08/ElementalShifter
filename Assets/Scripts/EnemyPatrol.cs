using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyPatrol : MonoBehaviour
{
    [Header("Patrol")]
    public Transform[] patrolPoints;
    public Transform player;

    public float detectionDistance = 7f;
    public float returnDistance = 11f;
    public float patrolArrivalDistance = 1f;

    [Header("Automatic Exploration")]
    [Tooltip("Ignore manual patrol points and select new reachable destinations at runtime.")]
    public bool randomExploration = true;
    [Tooltip("Zero explores the entire connected NavMesh; positive values limit each destination's distance from the enemy.")]
    [Min(0f)] public float explorationRadius = 0f;
    [Min(0.1f)] public float minimumRoamDistance = 5f;
    [Min(1)] public int randomDestinationAttempts = 24;
    [Min(0.1f)] public float roamSampleDistance = 2f;
    [Min(0.1f)] public float retryRoamSeconds = 0.75f;
    [Min(0.5f)] public float stuckTimeout = 4f;
    public bool exploreWhileSearching = true;
    public bool logExploration = false;
    [SerializeField] private string explorationStatus;
    [SerializeField] private Vector3 currentRoamDestination;
    [SerializeField] private int randomDestinationsChosen;

    [Header("Random Spawn (existing enemy, not additional enemies)")]
    public bool randomizeSpawn = true;
    public bool randomizeInErisArena = false;
    [Min(0f)] public float spawnPlayerClearance = 12f;
    [Min(0f)] public float spawnEnemyClearance = 5f;
    [Min(1)] public int spawnAttempts = 90;
    [Min(0f)] public float initialSpawnDelay = .25f;
    [Min(.5f)] public float spawnMeshWait = 6f;
    [Tooltip("Optional world-space bounds to restrict spawning and recovery. Use an enabled trigger collider on a dedicated bounds object (bounds only).")]
    public Collider movementBounds;

    [Header("Stuck Recovery (no manual NavMesh Links required)")]
    public bool recoverWhenStuck = true;
    [Min(1f)] public float recoveryStuckSeconds = 3f;
    [Min(1f)] public float recoveryJumpDistance = 14f;
    [Min(.5f)] public float recoveryMinDistance = 2.5f;
    [Min(0f)] public float recoveryJumpHeight = 7f;
    [Min(.1f)] public float recoveryJumpDuration = .95f;
    [Min(.5f)] public float recoveryCooldown = 2.5f;
    [Min(0f)] public float recoveryMaxVerticalDifference = 9f;
    [Min(0f)] public float recoveryPlayerClearance = 3.5f;
    [Min(0f)] public float recoveryEnemyClearance = 1.5f;
    [Min(.05f)] public float recoveryBodyRadius = .4f;
    [Tooltip("Solid obstacles only; exclude the enemy, player and FX layers if necessary. The arc is checked before taking off.")]
    public LayerMask recoveryObstacleMask = ~0;
    public bool teleportToResourcesAsFallback = true;
    [Min(1)] public int failedHopsBeforeTeleport = 2;
    [Min(.5f)] public float resourceLandingRadius = 3f;
    [Min(0f)] public float maxTeleportDistance = 0f;
    public bool logRecovery = false;
    [SerializeField] private string recoveryStatus = "Waiting";
    [SerializeField] private int recoveryJumps;
    [SerializeField] private int recoveryTeleports;

    [Header("Resource Hunting")]
    public bool seekResources = true;
    public float sourceStopDistance = 2.2f;

    [Header("Activity Timing")]
    public float patrolSeconds = 8f;
    public float seekSeconds = 20f;

    [Header("Universal Void Jump")]
    public bool jumpEnabled = true;

    [Min(0.1f)]
    public float jumpDuration = 0.7f;

    [Min(0f)]
    public float jumpHeight = 1.8f;

    [Tooltip("Rotate toward the landing point while jumping.")]
    public bool faceJumpDirection = true;

    [Min(0f)]
    public float jumpTurnSpeed = 10f;

    [Header("Debug")]
    public bool logJumps = false;

    private enum Activity
    {
        Patrol,
        Seek,
        Chase
    }

    private Activity activity = Activity.Patrol;
    private Activity previousActivity = Activity.Patrol;

    private NavMeshAgent agent;
    private EnemyChargeAttack attack;
    private EnemyLayers enemyLayers;
    private ElementalVoidSiphon siphon;

    private int nextPoint;
    private bool hasRoamDestination;
    private float nextRoamAttempt;
    private float lastRoamProgressTime;
    private Vector3 lastRoamProgressPosition;
    private NavMeshPath roamPath;
    private ElementSource lastSeekTarget;
    private Vector3 lastSeekDestination;
    private float nextSeekRepath;
    private static NavMeshTriangulation cachedMesh;
    private static readonly List<int> cachedTriangles = new List<int>();
    private static readonly List<float> cumulativeAreas = new List<float>();
    private static float cachedTotalArea;
    private static float nextMeshRefresh = -1f;
    private static ulong cachedScene = ulong.MaxValue;
    private float activityEndTime;

    private bool isJumping;
    private Coroutine jumpRoutine;

    private NavMeshPath recoveryPath;
    private bool spawnResolved;
    private float spawnTryAt, spawnDeadline;
    private float lastRecoveryProgress, nextRecoveryAttempt;
    private Vector3 recoveryProgressPosition;
    private bool recoveryTracking, recoveryInFlight;
    private Vector3 recoveryTakeoffNav;
    private int failedRecoveries;
    private Vector3 lastRecoveryTakeoff;
    private float avoidLastTakeoffUntil;

    private bool savedUpdatePosition;
    private bool savedUpdateRotation;

    public bool IsJumping => isJumping;

    // ==========================================
    // INITIALIZATION
    // ==========================================

    private void Awake()
    {
        roamPath = new NavMeshPath();
        recoveryPath = new NavMeshPath();
        agent = GetComponent<NavMeshAgent>();

        attack = GetComponent<EnemyChargeAttack>();
        enemyLayers = GetComponent<EnemyLayers>();

        siphon = GetComponent<ElementalVoidSiphon>();

        // When enabled, we animate navigation
        // links manually instead of allowing
        // the agent to glide across them.
        agent.autoTraverseOffMeshLink = !jumpEnabled;
    }

    private void Start()
    {
        activityEndTime = Time.time + patrolSeconds;
        spawnTryAt = Time.time + initialSpawnDelay;
        spawnDeadline = spawnTryAt + spawnMeshWait;
        spawnResolved = !randomizeSpawn || (!randomizeInErisArena &&
            gameObject.scene.name.IndexOf("Colosseum", System.StringComparison.OrdinalIgnoreCase) >= 0);

        if (siphon != null)
        {
            siphon.SetSeeking(false);

            siphon.ChargeStolen += OnChargeStolen;

            siphon.AbsorptionInterrupted +=
                OnAbsorptionInterrupted;
        }
    }

    // ==========================================
    // ABSORPTION EVENTS
    // ==========================================

    private void OnAbsorptionInterrupted()
    {
        ChangeActivity(Activity.Patrol);

        if (agent != null &&
            agent.enabled &&
            agent.isOnNavMesh &&
            !isJumping)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private void OnChargeStolen(ElementData element)
    {
        // A successful absorption finishes
        // the current resource-search trip.
        ChangeActivity(Activity.Patrol);
    }

    // ==========================================
    // ACTIVITY MANAGEMENT
    // ==========================================

    private void ChangeActivity(Activity next)
    {
        if (activity != next)
        {
            hasRoamDestination = false;
            nextRoamAttempt = 0f;
            lastSeekTarget = null;
            nextSeekRepath = 0f;
        }
        activity = next;

        if (activity == Activity.Patrol)
        {
            activityEndTime =
                Time.time + patrolSeconds;
        }
        else if (activity == Activity.Seek)
        {
            activityEndTime =
                Time.time + seekSeconds;
        }

        if (siphon != null)
        {
            siphon.SetSeeking(
                activity == Activity.Seek
            );
        }
    }

    // ==========================================
    // MAIN AI UPDATE
    // ==========================================

    private void Update()
    {
        if (agent == null || !agent.enabled || isJumping) return;
        if (enemyLayers != null && enemyLayers.CurrentLayer == null) return;

        if (player == null)
        {
            PlayerElements found = FindFirstObjectByType<PlayerElements>();
            if (found != null) player = found.transform;
        }

        // Existing placed enemies are redistributed once, without changing the count.
        if (!spawnResolved)
        {
            if (Time.time < spawnTryAt) return;
            spawnTryAt = Time.time + .5f;
            if (TryRandomSpawn())
            {
                spawnResolved = true;
                activityEndTime = Time.time + patrolSeconds;
            }
            else if (Time.time >= spawnDeadline)
            {
                spawnResolved = true;
                recoveryStatus = "No valid random spawn; kept original location";
            }
            else return;
        }

        if (!agent.isOnNavMesh)
        {
            if (recoverWhenStuck && Time.time >= nextRecoveryAttempt)
            {
                nextRecoveryAttempt = Time.time + recoveryCooldown;
                TryRecoverOffMesh();
            }
            return;
        }

        if (siphon != null &&
            siphon.IsInterrupted)
        {
            agent.isStopped = true;
            agent.ResetPath();
            hasRoamDestination = false;
            lastSeekTarget = null;
            ResetRecoveryProgress();
            return;
        }

        if (attack != null && attack.IsCharging)
        {
            hasRoamDestination = false;
            lastSeekTarget = null;
            ResetRecoveryProgress();
            return;
        }

        // ======================================
        // UNIVERSAL ENEMY JUMP DETECTION
        // ======================================

        if (jumpEnabled &&
            agent.isOnOffMeshLink)
        {
            jumpRoutine = StartCoroutine(
                JumpAcrossCurrentLink()
            );

            return;
        }

        // ======================================
        // PLAYER DETECTION
        // ======================================

        if (player != null)
        {
            float distance = Vector3.Distance(
                transform.position,
                player.position
            );

            if (activity != Activity.Chase &&
                distance <= detectionDistance)
            {
                previousActivity = activity;
                ChangeActivity(Activity.Chase);
            }
            else if (activity == Activity.Chase &&
                     distance > returnDistance)
            {
                ChangeActivity(Activity.Patrol);
            }
        }

        // ======================================
        // CHASE
        // ======================================

        if (activity == Activity.Chase)
        {
            ChasePlayer();
            if (player != null) CheckRecovery(true, player.position, 1.9f);
            else ResetRecoveryProgress();
            return;
        }

        // ======================================
        // ALTERNATE PATROL / SEEK
        // ======================================

        if (Time.time >= activityEndTime)
        {
            if (activity == Activity.Patrol &&
                seekResources &&
                siphon != null &&
                siphon.CanSeekResource)
            {
                ChangeActivity(Activity.Seek);
            }
            else
            {
                ChangeActivity(Activity.Patrol);
            }
        }

        if (activity == Activity.Seek)
        {
            SeekElementSource();
        }
        else
        {
            if (randomExploration) ExploreRandomly();
            else FollowPatrolPoints();
        }
    }

    // ==========================================
    // CHASE PLAYER
    // ==========================================

    private void ChasePlayer()
    {
        if (player == null)
            return;

        agent.isStopped = false;
        agent.stoppingDistance = 1.7f;

        agent.SetDestination(player.position);
    }

    // ==========================================
    // SEEK ELEMENT SOURCE
    // ==========================================

    private void SeekElementSource()
    {
        if (siphon == null ||
            !siphon.CanSeekResource)
        {
            ChangeActivity(Activity.Patrol);
            return;
        }

        ElementSource target =
            siphon.TargetSource;

        if (target == null)
        {
            lastSeekTarget = null;
            // Continue moving while the siphon scans for resources.
            if (randomExploration && exploreWhileSearching)
                ExploreRandomly();
            else
            {
                agent.isStopped = true;
                agent.ResetPath();
                ResetRecoveryProgress();
            }
            return;
        }

        hasRoamDestination = false;
        agent.isStopped = false;
        // Stop close enough for the siphon's real 3D absorption range.
        agent.stoppingDistance = Mathf.Min(Mathf.Max(0.1f, sourceStopDistance),
            Mathf.Max(0.1f, siphon.drainRange * 0.65f));
        Vector3 destination = target.transform.position;
        // Water access markers already sit near the shore. Snap to this agent's
        // NavMesh to avoid aiming at a slightly elevated or moving marker.
        if (target.IsWaterProxy)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (NavMesh.SamplePosition(destination, out NavMeshHit shore, 1.5f, filter))
                destination = shore.position;
        }
        if (lastSeekTarget != target || Time.time >= nextSeekRepath ||
            (destination - lastSeekDestination).sqrMagnitude > 0.5f * 0.5f)
        {
            lastSeekTarget = target;
            lastSeekDestination = destination;
            nextSeekRepath = Time.time + 0.75f;
            agent.SetDestination(destination);
        }
        explorationStatus = "Seeking " + target.name;
        // Absorbing at a source is intentional, not a stuck condition.
        CheckRecovery(true, target.transform.position, Mathf.Max(.2f, siphon.drainRange));
    }

    // ==========================================
    // FOLLOW PATROL POINTS
    // ==========================================

    private void FollowPatrolPoints()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            ExploreRandomly();
            return;
        }

        nextPoint = Mathf.Clamp(nextPoint, 0, patrolPoints.Length - 1);
        Transform point =
            patrolPoints[nextPoint];

        if (point == null)
        {
            nextPoint =
                (nextPoint + 1) %
                patrolPoints.Length;

            return;
        }

        agent.isStopped = false;
        agent.stoppingDistance = 0f;

        agent.SetDestination(point.position);
        if (CheckRecovery(true, point.position, patrolArrivalDistance)) return;

        if (!agent.pathPending &&
            agent.remainingDistance <=
            patrolArrivalDistance)
        {
            nextPoint =
                (nextPoint + 1) %
                patrolPoints.Length;
        }
    }

    // ==========================================
    // AUTOMATIC NAVMESH EXPLORATION
    // ==========================================

    private void ExploreRandomly()
    {
        agent.isStopped = false;
        agent.stoppingDistance = 0f;
        if (hasRoamDestination)
        {
            if ((agent.nextPosition - lastRoamProgressPosition).sqrMagnitude >= 0.15f * 0.15f)
            {
                lastRoamProgressPosition = agent.nextPosition;
                lastRoamProgressTime = Time.time;
            }
            if (CheckRecovery(true, currentRoamDestination, patrolArrivalDistance)) return;
            if (agent.pathPending) return;
            bool reached = !agent.hasPath || agent.remainingDistance <= Mathf.Max(0.1f, patrolArrivalDistance);
            bool blocked = agent.pathStatus != NavMeshPathStatus.PathComplete ||
                Time.time - lastRoamProgressTime >= stuckTimeout;
            if (!reached && !blocked) return;
            if (reached && !blocked && Vector3.Distance(agent.nextPosition, currentRoamDestination) <= patrolArrivalDistance + .25f)
                ResetRecoveryProgress();
            hasRoamDestination = false;
            nextRoamAttempt = 0f;
        }
        if (Time.time < nextRoamAttempt) return;
        nextRoamAttempt = Time.time + Mathf.Max(0.1f, retryRoamSeconds);
        if (TryChooseRoamDestination()) return;
        agent.ResetPath();
        explorationStatus = "No reachable random destination; retrying";
        CheckRecovery(false, Vector3.zero, 0f);
    }

    private void RefreshRoamMesh()
    {
        // Shared cache across all voids. Refresh for scene switches and late NavMesh builds.
        ulong sceneHandle = gameObject.scene.handle.GetRawData();
        if (cachedScene == sceneHandle && Time.unscaledTime < nextMeshRefresh) return;
        cachedScene = sceneHandle;
        cachedMesh = NavMesh.CalculateTriangulation();
        nextMeshRefresh = Time.unscaledTime + (cachedMesh.indices == null || cachedMesh.indices.Length < 3 ? .5f : 10f);
        cachedTriangles.Clear();
        cumulativeAreas.Clear();
        cachedTotalArea = 0f;
        if (cachedMesh.indices == null || cachedMesh.vertices == null) return;
        for (int i = 0; i + 2 < cachedMesh.indices.Length; i += 3)
        {
            Vector3 a = cachedMesh.vertices[cachedMesh.indices[i]];
            Vector3 b = cachedMesh.vertices[cachedMesh.indices[i + 1]];
            Vector3 c = cachedMesh.vertices[cachedMesh.indices[i + 2]];
            float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            if (area <= 0.001f) continue;
            cachedTotalArea += area;
            cachedTriangles.Add(i);
            cumulativeAreas.Add(cachedTotalArea);
        }
    }

    private bool TryChooseRoamDestination()
    {
        Vector3 origin = agent.nextPosition;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        int attempts = Mathf.Max(1, randomDestinationAttempts);
        if (explorationRadius <= 0f) RefreshRoamMesh();
        for (int i = 0; i < attempts; i++)
        {
            Vector3 candidate;
            // Whole-map samples for the first half of attempts; local fallback
            // helps small/disconnected islands without requiring manual markers.
            bool global = explorationRadius <= 0f && cachedTotalArea > 0f && i < Mathf.Max(1, attempts / 2);
            if (global)
            {
                int index = cumulativeAreas.BinarySearch(Random.value * cachedTotalArea);
                if (index < 0) index = ~index;
                int t = cachedTriangles[Mathf.Clamp(index, 0, cachedTriangles.Count - 1)];
                Vector3 a = cachedMesh.vertices[cachedMesh.indices[t]];
                Vector3 b = cachedMesh.vertices[cachedMesh.indices[t + 1]];
                Vector3 c = cachedMesh.vertices[cachedMesh.indices[t + 2]];
                float u = Mathf.Sqrt(Random.value), v = Random.value;
                candidate = (1f - u) * a + u * (1f - v) * b + u * v * c;
            }
            else
            {
                float radius = explorationRadius > 0f ? explorationRadius : Mathf.Max(12f, minimumRoamDistance * 3f);
                Vector2 offset = Random.insideUnitCircle * radius;
                candidate = origin + new Vector3(offset.x, 0f, offset.y);
            }
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, Mathf.Max(0.1f, roamSampleDistance), filter)) continue;
            if (!InsideMovementBounds(hit.position)) continue;
            float distance = Vector3.Distance(origin, hit.position);
            if (explorationRadius > 0f && distance > explorationRadius) continue;
            // Relax spacing for the last attempts on very small walkable surfaces.
            float minimum = i >= attempts * 3 / 4 ? Mathf.Max(0.3f, patrolArrivalDistance + 0.2f) : Mathf.Max(minimumRoamDistance, patrolArrivalDistance + 0.2f);
            if (distance < minimum) continue;
            if (!agent.CalculatePath(hit.position, roamPath) || roamPath.status != NavMeshPathStatus.PathComplete) continue;
            if (!agent.SetPath(roamPath)) continue;
            currentRoamDestination = hit.position;
            hasRoamDestination = true;
            lastRoamProgressTime = Time.time;
            lastRoamProgressPosition = origin;
            randomDestinationsChosen++;
            explorationStatus = "Exploring reachable NavMesh";
            if (logExploration) Debug.Log("[VOID ROAM] " + name + " -> " + hit.position, this);
            return true;
        }
        return false;
    }

    // ==========================================
    // RANDOM SPAWN + DISCONNECTED NAVMESH RECOVERY
    // ==========================================

    private NavMeshQueryFilter NavigationFilter => new NavMeshQueryFilter
    { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

    private bool InsideMovementBounds(Vector3 p)
    {
        return movementBounds == null || movementBounds.bounds.Contains(p);
    }

    private bool RandomMeshPoint(out Vector3 point)
    {
        point = Vector3.zero;
        if (cachedTotalArea <= 0f || cachedTriangles.Count == 0) return false;
        int index = cumulativeAreas.BinarySearch(Random.value * cachedTotalArea);
        if (index < 0) index = ~index;
        int t = cachedTriangles[Mathf.Clamp(index, 0, cachedTriangles.Count - 1)];
        Vector3 a = cachedMesh.vertices[cachedMesh.indices[t]];
        Vector3 b = cachedMesh.vertices[cachedMesh.indices[t + 1]];
        Vector3 c = cachedMesh.vertices[cachedMesh.indices[t + 2]];
        float u = Mathf.Sqrt(Random.value), v = Random.value;
        Vector3 guess = (1f - u) * a + u * (1f - v) * b + u * v * c;
        if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 1.2f, NavigationFilter)) return false;
        point = hit.position;
        return InsideMovementBounds(point);
    }

    private bool SafeLanding(Vector3 point, float playerClearance, float enemyClearance, EnemyLayers[] others)
    {
        if (!InsideMovementBounds(point)) return false;
        Vector3 center = point + Vector3.up * Mathf.Max(0f, agent.baseOffset);
        if (player != null && Vector3.Distance(center, player.position) < playerClearance) return false;
        foreach (EnemyLayers other in others)
        {
            if (other == null || other.transform == transform || other.gameObject.scene != gameObject.scene) continue;
            if (Vector3.Distance(center, other.transform.position) < enemyClearance) return false;
        }
        // Check body clearance at the destination, excluding our own collider.
        float radius = Mathf.Max(.05f, recoveryBodyRadius);
        Vector3 check = point + Vector3.up * Mathf.Max(agent.baseOffset, radius + .12f);
        foreach (Collider col in Physics.OverlapSphere(check, radius, recoveryObstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (col == movementBounds) continue;
            return false;
        }
        return true;
    }

    private bool TryRandomSpawn()
    {
        RefreshRoamMesh();
        EnemyLayers[] others = FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None);
        for (int i = 0; i < Mathf.Max(1, spawnAttempts); i++)
        {
            if (!RandomMeshPoint(out Vector3 point)) continue;
            if (!SafeLanding(point, spawnPlayerClearance, spawnEnemyClearance, others)) continue;
            if (!TryWarpTo(point)) continue;
            if (agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped = false; }
            hasRoamDestination = false;
            ResetRecoveryProgress();
            recoveryStatus = "Random spawn placed";
            if (logRecovery) Debug.Log("[VOID SPAWN] " + name + " -> " + point, this);
            return true;
        }
        return false;
    }

    private void ResetRecoveryProgress()
    {
        recoveryTracking = false;
        lastRecoveryProgress = Time.time;
        recoveryProgressPosition = transform.position;
        failedRecoveries = 0;
    }

    private bool CheckRecovery(bool hasGoal, Vector3 goal, float arrivalDistance)
    {
        if (!recoverWhenStuck || !agent.isOnNavMesh || isJumping || agent.isOnOffMeshLink) return false;
        Vector3 here = transform.position;
        if (hasGoal && Vector3.Distance(here, goal) <= Mathf.Max(.25f, arrivalDistance))
        {
            ResetRecoveryProgress();
            return false;
        }
        if (!recoveryTracking)
        {
            recoveryTracking = true;
            lastRecoveryProgress = Time.time;
            recoveryProgressPosition = here;
            return false;
        }
        if (Vector3.Distance(here, recoveryProgressPosition) >= .45f)
        {
            recoveryProgressPosition = here;
            lastRecoveryProgress = Time.time;
            failedRecoveries = 0;
            return false;
        }
        if (Time.time < nextRecoveryAttempt || Time.time - lastRecoveryProgress < recoveryStuckSeconds) return false;
        // Partial paths can report remainingDistance == 0 at the last reachable edge.
        // The true world-space goal check above deliberately does not trust that value.
        nextRecoveryAttempt = Time.time + recoveryCooldown;
        return AttemptRecovery(hasGoal, goal);
    }

    private bool AttemptRecovery(bool hasGoal, Vector3 goal)
    {
        Vector3 origin = agent.nextPosition;
        EnemyLayers[] others = FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None);
        Vector3 best = Vector3.zero;
        float bestScore = float.NegativeInfinity;
        Vector3 forward = hasGoal ? Vector3.ProjectOnPlane(goal - origin, Vector3.up).normalized : Vector3.zero;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        // Probe directions at several distances, even across disconnected NavMesh islands.
        for (int i = 0; i < 48; i++)
        {
            int ring = i / 12;
            float distance = Mathf.Lerp(Mathf.Min(recoveryMinDistance + .5f, recoveryJumpDistance), recoveryJumpDistance, ring / 3f);
            float angle = (i % 12) * 30f;
            Vector3 guess = origin + Quaternion.AngleAxis(angle, Vector3.up) * forward * distance;
            float sampleRadius = Mathf.Clamp(distance * .38f, 1.5f, Mathf.Max(1.5f, recoveryMaxVerticalDifference));
            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, sampleRadius, NavigationFilter)) continue;
            Vector3 point = hit.position;
            float span = Vector3.Distance(origin, point);
            if (span < recoveryMinDistance || span > recoveryJumpDistance || Mathf.Abs(point.y - origin.y) > recoveryMaxVerticalDifference) continue;
            if (Time.time < avoidLastTakeoffUntil && Vector3.Distance(point, lastRecoveryTakeoff) < recoveryMinDistance) continue;
            float progress = hasGoal ? Vector3.Distance(origin, goal) - Vector3.Distance(point, goal) : 0f;
            if (hasGoal && progress < .5f) continue;
            if (!SafeLanding(point, recoveryPlayerClearance, recoveryEnemyClearance, others)) continue;
            bool disconnected = !agent.CalculatePath(point, recoveryPath) || recoveryPath.status != NavMeshPathStatus.PathComplete;
            float score = (disconnected ? 5f : 0f) + progress * 1.5f - span * .12f;
            if (score <= bestScore || !ArcClear(transform.position, JumpWorldPosition(point))) continue;
            best = point;
            bestScore = score;
        }
        if (!float.IsNegativeInfinity(bestScore))
        {
            jumpRoutine = StartCoroutine(JumpToPatch(best));
            return true;
        }
        failedRecoveries++;
        recoveryStatus = "No clear jump arc (attempt " + failedRecoveries + ")";
        if (teleportToResourcesAsFallback && failedRecoveries >= failedHopsBeforeTeleport && TryResourceTeleport()) return true;
        if (logRecovery) Debug.Log("[VOID RECOVERY] " + recoveryStatus, this);
        return false;
    }

    private Vector3 JumpWorldPosition(Vector3 navPoint)
    {
        return navPoint + Vector3.up * agent.baseOffset;
    }

    private Vector3 ArcPoint(Vector3 from, Vector3 to, float t)
    {
        return Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * recoveryJumpHeight);
    }

    private bool ArcClear(Vector3 from, Vector3 to)
    {
        float radius = Mathf.Max(.05f, recoveryBodyRadius);
        Vector3 offset = Vector3.up * Mathf.Max(0f, radius + .12f - agent.baseOffset);
        Vector3 previous = from + offset;
        for (int i = 1; i <= 16; i++)
        {
            Vector3 next = ArcPoint(from, to, i / 16f) + offset;
            Vector3 delta = next - previous;
            foreach (RaycastHit hit in Physics.SphereCastAll(previous, radius, delta.normalized, delta.magnitude, recoveryObstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform) || hit.collider == movementBounds) continue;
                return false;
            }
            previous = next;
        }
        return true;
    }

    private IEnumerator JumpToPatch(Vector3 destination)
    {
        isJumping = true;
        recoveryInFlight = true;
        recoveryTakeoffNav = agent.nextPosition;
        Vector3 from = transform.position;
        Vector3 to = JumpWorldPosition(destination);
        savedUpdatePosition = agent.updatePosition;
        savedUpdateRotation = agent.updateRotation;
        agent.isStopped = true;
        agent.ResetPath();
        agent.updatePosition = false;
        agent.updateRotation = false;
        if (siphon != null) siphon.SetSeeking(false);
        recoveryStatus = "Jumping to another NavMesh patch";
        float elapsed = 0f;
        bool cancelled = false;
        while (elapsed < recoveryJumpDuration)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || (siphon != null && siphon.IsInterrupted))
            { cancelled = true; break; }
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(.1f, recoveryJumpDuration));
            transform.position = ArcPoint(from, to, t);
            Vector3 facing = Vector3.ProjectOnPlane(to - from, Vector3.up);
            if (faceJumpDirection && facing.sqrMagnitude > .01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing), jumpTurnSpeed * Time.deltaTime);
            yield return null;
        }
        bool landed = false;
        if (!cancelled && agent != null && agent.enabled && NavMesh.SamplePosition(destination, out NavMeshHit hit, .65f, NavigationFilter) &&
            SafeLanding(hit.position, recoveryPlayerClearance, recoveryEnemyClearance, FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None)))
        {
            landed = agent.Warp(hit.position);
            if (landed) transform.position = JumpWorldPosition(hit.position);
        }
        if (!landed && agent != null && agent.enabled)
        {
            agent.Warp(recoveryTakeoffNav);
            transform.position = from;
        }
        recoveryInFlight = false;
        RestoreJumpNavigation();
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
        if (siphon != null) siphon.SetSeeking(activity == Activity.Seek && !siphon.IsInterrupted);
        hasRoamDestination = false;
        lastSeekTarget = null;
        nextSeekRepath = 0f;
        nextRoamAttempt = 0f;
        if (landed)
        {
            recoveryJumps++;
            lastRecoveryTakeoff = recoveryTakeoffNav;
            avoidLastTakeoffUntil = Time.time + 8f;
            recoveryStatus = "Recovery jump successful";
            ResetRecoveryProgress();
            // A chase/seek goal is recalculated by the regular AI next frame.
        }
        else
        {
            failedRecoveries++;
            recoveryStatus = "Landing blocked; returned to takeoff";
        }
        nextRecoveryAttempt = Time.time + recoveryCooldown;
        if (logRecovery) Debug.Log("[VOID RECOVERY] " + recoveryStatus, this);
    }

    private bool TryResourceTeleport()
    {
        EnemyLayers[] others = FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None);
        ElementSource preferred = siphon != null ? siphon.TargetSource : null;
        ElementSource[] sources = FindObjectsByType<ElementSource>(FindObjectsSortMode.None);
        Vector3 origin = transform.position;
        Vector3 best = Vector3.zero;
        float score = float.PositiveInfinity;
        foreach (ElementSource source in sources)
        {
            if (source == null || !source.IsAvailable || source.gameObject.scene != gameObject.scene) continue;
            for (int i = 0; i < 9; i++)
            {
                Vector3 offset = i == 0 ? Vector3.zero : Quaternion.AngleAxis((i - 1) * 45f, Vector3.up) * Vector3.forward * resourceLandingRadius * .7f;
                if (!NavMesh.SamplePosition(source.transform.position + offset, out NavMeshHit hit, resourceLandingRadius, NavigationFilter)) continue;
                float distance = Vector3.Distance(origin, hit.position);
                if (distance < recoveryMinDistance || (maxTeleportDistance > 0f && distance > maxTeleportDistance)) continue;
                if (!SafeLanding(hit.position, Mathf.Max(recoveryPlayerClearance, 5f), recoveryEnemyClearance, others)) continue;
                float value = distance + Vector3.Distance(hit.position, source.transform.position) * 2f - (source == preferred ? 20f : 0f);
                if (value < score) { score = value; best = hit.position; }
            }
        }
        if (float.IsPositiveInfinity(score) || !TryWarpTo(best)) return false;
        AfterTeleport("Teleported to an available elemental source");
        return true;
    }

    private bool TryWarpTo(Vector3 point)
    {
        if (agent == null || !agent.enabled) return false;
        if (agent.isOnNavMesh) return agent.Warp(point);
        // A newly enabled agent can be unbound after spawning or falling.
        // Move it onto the sampled surface and rebind instead of calling
        // navigation commands while it has no NavMesh location.
        Vector3 oldPosition = transform.position;
        agent.enabled = false;
        transform.position = JumpWorldPosition(point);
        agent.enabled = true;
        if (agent.isOnNavMesh) return true;
        agent.enabled = false;
        transform.position = oldPosition;
        agent.enabled = true;
        return false;
    }

    private void TryRecoverOffMesh()
    {
        EnemyLayers[] others = FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None);
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavigationFilter) &&
            SafeLanding(hit.position, recoveryPlayerClearance, recoveryEnemyClearance, others) && TryWarpTo(hit.position))
        {
            AfterTeleport("Returned to nearby NavMesh");
            return;
        }
        if (teleportToResourcesAsFallback && TryResourceTeleport()) return;
        // If an enemy fell off the world, try a safe map location rather than leaving it stranded forever.
        if (TryRandomSpawn()) AfterTeleport("Recovered off-map enemy");
    }

    private void AfterTeleport(string status)
    {
        if (agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped = false; }
        hasRoamDestination = false;
        lastSeekTarget = null;
        nextSeekRepath = 0f;
        nextRoamAttempt = 0f;
        recoveryTeleports++;
        recoveryStatus = status;
        ResetRecoveryProgress();
        nextRecoveryAttempt = Time.time + recoveryCooldown;
        if (logRecovery) Debug.Log("[VOID RECOVERY] " + status, this);
    }

    // ==========================================
    // UNIVERSAL NAVMESH JUMP
    // ==========================================

    private IEnumerator JumpAcrossCurrentLink()
    {
        if (isJumping ||
            agent == null ||
            !agent.isOnOffMeshLink)
        {
            yield break;
        }

        isJumping = true;

        OffMeshLinkData link =
            agent.currentOffMeshLinkData;

        Vector3 start =
            transform.position;

        Vector3 end =
            link.endPos +
            Vector3.up * agent.baseOffset;

        // Save navigation synchronization
        // so it can be restored after jumping.
        savedUpdatePosition =
            agent.updatePosition;

        savedUpdateRotation =
            agent.updateRotation;

        // Keep the NavMesh simulation from
        // snapping our visual movement flat
        // during the jump.
        agent.updatePosition = false;
        agent.updateRotation = false;

        float elapsed = 0f;

        if (logJumps)
        {
            Debug.Log(
                name + " started jumping.",
                this
            );
        }

        while (elapsed < jumpDuration)
        {
            if (agent == null ||
                !agent.enabled ||
                !agent.isOnNavMesh ||
                !agent.isOnOffMeshLink)
            {
                RestoreJumpNavigation();
                yield break;
            }

            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed /
                Mathf.Max(
                    0.1f,
                    jumpDuration
                )
            );

            // Travel from start to end.
            Vector3 position =
                Vector3.Lerp(
                    start,
                    end,
                    t
                );

            // Jump arc:
            // 0 at start, peak in the middle,
            // 0 again at the end.
            float arc =
                Mathf.Sin(
                    t * Mathf.PI
                ) * jumpHeight;

            position.y += arc;

            transform.position = position;

            if (faceJumpDirection)
            {
                Vector3 direction =
                    end - start;

                direction.y = 0f;

                if (direction.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRotation =
                        Quaternion.LookRotation(
                            direction
                        );

                    transform.rotation =
                        Quaternion.Slerp(
                            transform.rotation,
                            targetRotation,
                            jumpTurnSpeed *
                            Time.deltaTime
                        );
                }
            }

            yield return null;
        }

        // Finish precisely at the landing point.
        transform.position = end;

        // Complete the active link BEFORE
        // returning position control to
        // the navigation agent.
        if (agent != null &&
            agent.enabled &&
            agent.isOnOffMeshLink)
        {
            agent.CompleteOffMeshLink();
        }

        RestoreJumpNavigation();

        if (logJumps)
        {
            Debug.Log(
                name + " completed its jump.",
                this
            );
        }
    }

    // ==========================================
    // RESTORE NAVIGATION
    // ==========================================

    private void RestoreJumpNavigation()
    {
        if (agent != null)
        {
            agent.updatePosition =
                savedUpdatePosition;

            agent.updateRotation =
                savedUpdateRotation;
        }

        isJumping = false;
        jumpRoutine = null;
    }

    // ==========================================
    // CLEANUP
    // ==========================================

    private void OnDisable()
    {
        if (jumpRoutine != null)
        {
            StopCoroutine(jumpRoutine);
            jumpRoutine = null;
        }

        if (recoveryInFlight)
        {
            if (agent != null && agent.enabled)
            {
                agent.Warp(recoveryTakeoffNav);
                transform.position = JumpWorldPosition(recoveryTakeoffNav);
                if (agent.isOnNavMesh) agent.isStopped = false;
            }
            recoveryInFlight = false;
            hasRoamDestination = false;
            lastSeekTarget = null;
            nextSeekRepath = 0f;
        }
        if (isJumping)
            RestoreJumpNavigation();
    }

    private void OnDestroy()
    {
        if (siphon != null)
        {
            siphon.ChargeStolen -=
                OnChargeStolen;

            siphon.AbsorptionInterrupted -=
                OnAbsorptionInterrupted;
        }
    }
}
