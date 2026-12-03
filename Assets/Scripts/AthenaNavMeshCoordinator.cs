using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

// Attach to AthenaNavigation alongside NavMeshSurface.
// This DOES NOT rebuild a NavMesh every frame, because the moving wall and
// ceiling blocks must not be treated as permanent walkable terrain.
[RequireComponent(typeof(NavMeshSurface))]
public class AthenaNavMeshCoordinator : MonoBehaviour
{
    [Header("Agent Placement Repair")]
    public bool snapUnplacedEnemiesOnStart = true;
    [Tooltip("Also repair agents whose baked NavMesh is floating above moving geometry.")]
    public bool repairUnsupportedEnemies = true;
    [Min(0.1f)] public float maximumSnapDistance = 10f;
    [Min(0f)] public float maximumVerticalCorrection = 4f;
    [Min(0f)] public float firstCheckDelay = 0.3f;
    [Tooltip("Periodically check supports, without repeatedly rebaking the labyrinth.")]
    public bool repeatSupportChecks = true;
    [Min(1f)] public float supportCheckInterval = 3f;
    [Min(0.1f)] public float supportRayDistance = 2.5f;
    public LayerMask supportLayers = ~0;
    public bool logAgentRepair = true;

    private NavMeshSurface surface;

    private void Awake()
    {
        surface = GetComponent<NavMeshSurface>();
    }

    private IEnumerator Start()
    {
        if (!snapUnplacedEnemiesOnStart)
            yield break;

        yield return new WaitForSeconds(firstCheckDelay);

        if (surface == null || surface.navMeshData == null)
        {
            Debug.LogWarning("Athena: No NavMesh data. Exit Play Mode and run " +
                "BAKE: Static Athena Routes from this component.", this);
            yield break;
        }

        RepairUnplacedEnemies();
        if (repeatSupportChecks)
        {
            while (enabled)
            {
                yield return new WaitForSeconds(supportCheckInterval);
                RepairUnplacedEnemies();
            }
        }
    }

    // Only moves ENEMIES which spawned off the NavMesh. Agents already using
    // a valid navigation link, or currently on the NavMesh, are not touched.
    [ContextMenu("TEST: Repair Unplaced Void Agents")]
    public void RepairUnplacedEnemies()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Agent repair runs only in Play Mode.", this);
            return;
        }

        int repaired = 0;
        int failed = 0;
        foreach (EnemyPatrol enemy in FindObjectsByType<EnemyPatrol>(FindObjectsSortMode.None))
        {
            if (enemy == null) continue;
            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
            if (agent == null || !agent.enabled || agent.isOnOffMeshLink) continue;

            // Do not interrupt the custom manual jump animation.
            if (agent.updatePosition == false) continue;
            bool unsupported = agent.isOnNavMesh &&
                !IsPhysicallySupportedByStaticFloor(agent.transform.position);
            if (agent.isOnNavMesh && (!repairUnsupportedEnemies || !unsupported))
                continue;

            if (FindSafeNavigationPoint(agent, out Vector3 safe))
            {
                bool wasStopped = agent.isOnNavMesh && agent.isStopped;
                if (agent.Warp(safe))
                {
                    if (agent.isOnNavMesh) agent.isStopped = wasStopped;
                    repaired++;
                    if (logAgentRepair)
                        Debug.Log($"Athena: moved {agent.name} to a supported NavMesh point.", agent);
                }
                else failed++;
            }
            else
            {
                failed++;
                if (logAgentRepair)
                    Debug.LogWarning($"Athena: {agent.name} has no reachable *supported static* NavMesh nearby. " +
                        "Check stale NavMesh surfaces, floor cross, and patrol source locations.", agent);
            }
        }
        if (logAgentRepair && (repaired > 0 || failed > 0))
            Debug.Log($"Athena support check: {repaired} corrected, {failed} without safe landing.", this);
    }

    private bool IsPhysicallySupportedByStaticFloor(Vector3 navPosition)
    {
        // A short downward cast ensures there is real ground below the NavMesh
        // instead of an invisible old bake. Ignore trigger colliders and walls.
        Vector3 start = navPosition + Vector3.up * 0.65f;
        RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down,
            supportRayDistance + 0.65f, supportLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        Collider best = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.distance >= nearest || hit.normal.y < 0.55f) continue;
            if (hit.collider.GetComponentInParent<EnemyPatrol>() != null) continue;
            nearest = hit.distance;
            best = hit.collider;
        }
        if (best == null) return false;
        AthenaLabyrinthTile tile = best.GetComponentInParent<AthenaLabyrinthTile>();
        // A moving/spike-prone tile cannot be trusted as permanent NavMesh support.
        return tile == null || (!tile.canMove && !tile.canBecomeSpiked);
    }

    private bool FindSafeNavigationPoint(NavMeshAgent agent, out Vector3 safe)
    {
        safe = default;
        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };
        Vector3 center = agent.transform.position;
        // Sample around the agent, not only directly beneath it; that direct
        // sample can land right back on the stale baked platform.
        for (float radius = 0f; radius <= maximumSnapDistance; radius += 0.75f)
        {
            int steps = radius < 0.01f ? 1 : 16;
            for (int i = 0; i < steps; i++)
            {
                float angle = i * (Mathf.PI * 2f / steps);
                Vector3 search = center + new Vector3(
                    Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (!NavMesh.SamplePosition(search, out NavMeshHit hit, 0.65f, filter))
                    continue;
                if (Mathf.Abs(hit.position.y - center.y) > maximumVerticalCorrection)
                    continue;
                if (!IsPhysicallySupportedByStaticFloor(hit.position))
                    continue;
                safe = hit.position;
                return true;
            }
        }
        return false;
    }

    [ContextMenu("BAKE: Static Athena Routes")]
    public void BakeStaticRoutes()
    {
#if UNITY_EDITOR
        if (Application.isPlaying)
        {
            Debug.LogWarning("Exit Play Mode before baking Athena navigation.", this);
            return;
        }
        if (surface == null) surface = GetComponent<NavMeshSurface>();
        if (surface == null) return;
        // NavMeshSurface collects the objects allowed by its Include Layers
        // and NavMeshModifier settings. Generated moving blocks are excluded.
        surface.BuildNavMesh();
        UnityEditor.EditorUtility.SetDirty(surface);
        if (gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        Debug.Log("Athena: Static routes baked. Check for a blue corridor " +
            "and move enemies and destinations onto reachable islands.", this);
#else
        Debug.LogWarning("Editor-only NavMesh bake.", this);
#endif
    }
}
