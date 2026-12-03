
using System.Collections;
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
    private ElementalVoidSiphon siphon;

    private int nextPoint;
    private float activityEndTime;

    private bool isJumping;
    private Coroutine jumpRoutine;

    private bool savedUpdatePosition;
    private bool savedUpdateRotation;

    public bool IsJumping => isJumping;

    // ==========================================
    // INITIALIZATION
    // ==========================================

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        attack = GetComponent<EnemyChargeAttack>();

        siphon = GetComponent<ElementalVoidSiphon>();

        // When enabled, we animate navigation
        // links manually instead of allowing
        // the agent to glide across them.
        agent.autoTraverseOffMeshLink = !jumpEnabled;
    }

    private void Start()
    {
        activityEndTime = Time.time + patrolSeconds;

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
        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
        {
            return;
        }

        // Don't let patrol, seeking, or chasing
        // overwrite the jump animation.
        if (isJumping)
            return;

        if (siphon != null &&
            siphon.IsInterrupted)
        {
            agent.isStopped = true;
            agent.ResetPath();
            return;
        }

        if (player == null)
        {
            PlayerElements found =
                FindFirstObjectByType<PlayerElements>();

            if (found != null)
                player = found.transform;
        }

        if (attack != null && attack.IsCharging)
            return;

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
            FollowPatrolPoints();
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
            // Give the siphon time to find
            // its next available source.
            agent.isStopped = true;
            agent.ResetPath();
            return;
        }

        agent.isStopped = false;

        agent.stoppingDistance =
            Mathf.Max(
                0.5f,
                sourceStopDistance
            );

        agent.SetDestination(
            target.transform.position
        );
    }

    // ==========================================
    // FOLLOW PATROL POINTS
    // ==========================================

    private void FollowPatrolPoints()
    {
        if (patrolPoints == null ||
            patrolPoints.Length == 0)
        {
            return;
        }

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
