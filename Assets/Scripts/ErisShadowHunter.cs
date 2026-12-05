using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Eris arena shadow: always hunts the player, never seeks or drains elements.
/// Add to a dedicated NavMesh shadow enemy prefab. Do not combine with EnemyPatrol,
/// AthenaVoidPhysicsAI, or another movement controller.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class ErisShadowHunter : MonoBehaviour
{
    [Header("Player")]
    public Transform player;
    [Min(0.05f)] public float repathSeconds = 0.2f;
    [Min(0.2f)] public float attackDistance = 2f;

    [Header("Movement")]
    [Min(0.1f)] public float moveSpeed = 7f;
    [Min(0.1f)] public float acceleration = 22f;
    [Min(0f)] public float turnSpeedDegrees = 720f;
    [Min(0.1f)] public float spawnNavMeshSnapRadius = 4f;

    [Header("Optional Simple Attack")]
    [Tooltip("Enable if the prefab's EnemyChargeAttack is disabled or requires EnemyPatrol.")]
    public bool useSimpleAttack = true;
    [Min(0f)] public float attackDamage = 8f;
    [Min(0.1f)] public float attackCooldown = 1.6f;
    [Min(0f)] public float knockbackForce = 4f;

    [Header("Debug")]
    public bool logMissingNavMesh = true;

    public bool IsAlive => layers == null || layers.CurrentLayer != null;

    private NavMeshAgent agent;
    private EnemyLayers layers;
    private PlayerDurability victim;
    private float nextRepath;
    private float nextAttack;
    private float nextFindPlayer;
    private bool reportedBadMesh;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        layers = GetComponent<EnemyLayers>();
        agent.speed = moveSpeed;
        agent.acceleration = acceleration;
        agent.angularSpeed = turnSpeedDegrees;
        agent.stoppingDistance = attackDistance * 0.75f;
        agent.autoBraking = true;
        agent.updateRotation = false;

        // No siphoning under Eris, even if accidentally left on a copied prefab.
        ElementalVoidSiphon siphon = GetComponent<ElementalVoidSiphon>();
        if (siphon != null) siphon.enabled = false;
    }

    private void Start()
    {
        TrySnapToNavMesh();
        LocatePlayer();
    }

    private void Update()
    {
        if (agent == null || !agent.enabled) return;
        if (!IsAlive)
        {
            if (agent.isOnNavMesh) agent.isStopped = true;
            enabled = false;
            return;
        }

        if (player == null && Time.time >= nextFindPlayer)
        {
            nextFindPlayer = Time.time + 0.75f;
            LocatePlayer();
        }

        if (!agent.isOnNavMesh)
        {
            TrySnapToNavMesh();
            return;
        }

        if (player == null) return;
        agent.isStopped = false;
        if (Time.time >= nextRepath)
        {
            nextRepath = Time.time + Mathf.Max(0.05f, repathSeconds);
            agent.SetDestination(player.position);
        }

        Vector3 facing = agent.desiredVelocity;
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(facing), turnSpeedDegrees * Time.deltaTime);

        if (useSimpleAttack && Time.time >= nextAttack &&
            Vector3.Distance(transform.position, player.position) <= attackDistance)
        {
            nextAttack = Time.time + attackCooldown;
            if (victim == null) victim = player.GetComponent<PlayerDurability>();
            if (victim == null) victim = player.GetComponentInParent<PlayerDurability>();
            if (victim != null)
            {
                Vector3 pushDirection = (player.position - transform.position).normalized;
                victim.TakeDamage(attackDamage, pushDirection * knockbackForce);
            }
        }
    }

    private void LocatePlayer()
    {
        PlayerElements found = FindFirstObjectByType<PlayerElements>();
        if (found == null) return;
        player = found.transform;
        victim = found.GetComponent<PlayerDurability>();
    }

    private void TrySnapToNavMesh()
    {
        if (agent == null || !agent.enabled || agent.isOnNavMesh) return;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit,
            spawnNavMeshSnapRadius, agent.areaMask))
        {
            agent.Warp(hit.position);
            reportedBadMesh = false;
        }
        else if (logMissingNavMesh && !reportedBadMesh)
        {
            Debug.LogWarning("[ERIS] " + name + " is not on a baked NavMesh. Check ArenaFloor and NavMeshSurface.", this);
            reportedBadMesh = true;
        }
    }
}
