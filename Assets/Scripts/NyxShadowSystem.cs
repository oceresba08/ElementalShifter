
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NyxShadowSystem : MonoBehaviour
{
    [Header("Prefabs")]
    public NyxRandomHole holePrefab;
    public NyxRandomPendulum pendulumPrefab;
    public Transform player;
    public Transform spawnedHazardsParent;

    [Header("Ground Detection")]
    public LayerMask groundMask = ~0;

    public Vector2 spawnAreaXZ =
        new Vector2(70f, 70f);

    public Transform areaCenter;

    public float raycastHeight = 150f;
    public float minDistanceFromPlayer = 6f;
    public float minDistanceBetweenHazards = 5f;
    public int placementAttempts = 50;

    [Header("Hole Terrain Placement")]
    public bool requireFlatGroundForHoles = true;

    [Tooltip("Distance checked around each hole.")]
    public float flatCheckRadius = 0.6f;

    [Tooltip("Maximum permitted terrain height difference.")]
    public float maxHeightDifference = 0.12f;

    [Tooltip("Additional height offset for spawned holes.")]
    public float holeSpawnOffset = 0f;

    [Header("Timing")]
    public bool testWrathOnStart = false;
    public float initialDelay = 0.5f;
    public float holeInterval = 8f;
    public float pendulumInterval = 12f;
    public int maxHoles = 14;
    public int maxPendulums = 6;

    [Header("Pendulum Placement")]
    public float pendulumPivotHeight = 6f;
    public bool randomPendulumOrientation = true;

    [Header("Automatic Pendulum Height")]
    public bool autoAdjustHeadHeight = true;

    public float headCenterHeight = 0.9f;

    [Header("Debug")]
    public bool wrathActive;
    public int holesSpawned;
    public int pendulumsSpawned;
    public bool logSpawns = true;

    private Coroutine spawnRoutine;

    private readonly List<Vector3> usedPositions =
        new List<Vector3>();

    void Start()
    {
        if (player == null)
        {
            PlayerDurability hp =
                FindFirstObjectByType<PlayerDurability>();

            if (hp != null)
                player = hp.transform;
        }

        if (testWrathOnStart)
            BeginWrath();
    }

    [ContextMenu("TEST: Begin Nyx Wrath")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive)
            return;

        wrathActive = true;

        spawnRoutine =
            StartCoroutine(SpawnLoop());

        if (logSpawns)
            Debug.Log("[NYX] Wrath started.", this);
    }

    public void StopWrath()
    {
        wrathActive = false;

        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
            spawnRoutine = null;
        }
    }

    IEnumerator SpawnLoop()
    {
        yield return new WaitForSeconds(
            Mathf.Max(0f, initialDelay));

        float holeClock = 0f;
        float pendulumClock = 0f;

        if (!wrathActive)
            yield break;

        if (holePrefab != null && holesSpawned < maxHoles)
            SpawnHole();

        if (pendulumPrefab != null &&
            pendulumsSpawned < maxPendulums)
            SpawnPendulum();

        while (wrathActive)
        {
            yield return null;

            holeClock += Time.deltaTime;
            pendulumClock += Time.deltaTime;

            if (holeClock >=
                Mathf.Max(0.2f, holeInterval))
            {
                holeClock = 0f;

                if (holesSpawned < maxHoles)
                    SpawnHole();
            }

            if (pendulumClock >=
                Mathf.Max(0.2f, pendulumInterval))
            {
                pendulumClock = 0f;

                if (pendulumsSpawned < maxPendulums)
                    SpawnPendulum();
            }
        }
    }

    bool TryFindPoint(
        out Vector3 point,
        bool forHole)
    {
        point = Vector3.zero;

        Vector3 center = areaCenter != null
            ? areaCenter.position
            : transform.position;

        for (int i = 0;
             i < Mathf.Max(1, placementAttempts);
             i++)
        {
            float x = center.x + Random.Range(
                -spawnAreaXZ.x * 0.5f,
                spawnAreaXZ.x * 0.5f);

            float z = center.z + Random.Range(
                -spawnAreaXZ.y * 0.5f,
                spawnAreaXZ.y * 0.5f);

            Vector3 origin = new Vector3(
                x,
                center.y + raycastHeight,
                z);

            if (!Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit hit,
                raycastHeight * 2f,
                groundMask,
                QueryTriggerInteraction.Ignore))
                continue;

            // Reject steep surfaces.
            if (Vector3.Dot(
                hit.normal,
                Vector3.up) < 0.85f)
                continue;

            // Holes require flatter terrain.
            if (forHole &&
                requireFlatGroundForHoles &&
                !IsGroundFlatEnough(hit.point))
                continue;

            // Keep hazards away from player spawn.
            if (player != null)
            {
                Vector2 hazardXZ = new Vector2(
                    hit.point.x, hit.point.z);

                Vector2 playerXZ = new Vector2(
                    player.position.x, player.position.z);

                if (Vector2.Distance(
                    hazardXZ,
                    playerXZ) < minDistanceFromPlayer)
                    continue;
            }

            // Avoid overlapping other hazards.
            bool tooClose = false;

            foreach (Vector3 previous in usedPositions)
            {
                Vector2 a = new Vector2(
                    previous.x, previous.z);

                Vector2 b = new Vector2(
                    hit.point.x, hit.point.z);

                if (Vector2.Distance(a, b) <
                    minDistanceBetweenHazards)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
                continue;

            point = hit.point;
            return true;
        }

        return false;
    }

    bool IsGroundFlatEnough(Vector3 center)
    {
        float r = Mathf.Max(0.1f, flatCheckRadius);

        Vector3[] offsets =
        {
            new Vector3(r, 0f, 0f),
            new Vector3(-r, 0f, 0f),
            new Vector3(0f, 0f, r),
            new Vector3(0f, 0f, -r)
        };

        foreach (Vector3 offset in offsets)
        {
            Vector3 origin =
                center + offset + Vector3.up * 5f;

            if (!Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit hit,
                10f,
                groundMask,
                QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            if (Mathf.Abs(
                hit.point.y - center.y)
                > maxHeightDifference)
            {
                return false;
            }
        }

        return true;
    }

    [ContextMenu("TEST: Spawn Hole Now")]
    public void SpawnHole()
    {
        if (!Application.isPlaying ||
            holePrefab == null ||
            holesSpawned >= maxHoles)
            return;

        if (!TryFindPoint(
            out Vector3 point,
            true))
        {
            Debug.LogWarning(
                "[NYX] No flat ground found for hole.",
                this);
            return;
        }

        NyxRandomHole hole = Instantiate(
            holePrefab,
            point + Vector3.up * holeSpawnOffset,
            Quaternion.identity,
            spawnedHazardsParent);

        hole.gameObject.SetActive(true);
        hole.BeginOpening();

        usedPositions.Add(point);
        holesSpawned++;

        if (logSpawns)
        {
            Debug.Log(
                "[NYX] Hole spawned at " + point,
                hole);
        }
    }

    [ContextMenu("TEST: Spawn Pendulum Now")]
    public void SpawnPendulum()
    {
        if (!Application.isPlaying ||
            pendulumPrefab == null ||
            pendulumsSpawned >= maxPendulums)
            return;

        if (!TryFindPoint(
            out Vector3 point,
            false))
        {
            Debug.LogWarning(
                "[NYX] No valid pendulum position.",
                this);
            return;
        }

        float yaw = randomPendulumOrientation
            ? Random.Range(0f, 360f)
            : 0f;

        NyxRandomPendulum pendulum = Instantiate(
            pendulumPrefab,
            point + Vector3.up * pendulumPivotHeight,
            Quaternion.Euler(0f, yaw, 0f),
            spawnedHazardsParent);

        pendulum.gameObject.SetActive(true);

        // Adjust entire pendulum so the ball
        // hangs at the specified height.
        if (autoAdjustHeadHeight &&
            pendulum.shadowHead != null)
        {
            float desiredY =
                point.y + headCenterHeight;

            float actualY =
                pendulum.shadowHead.position.y;

            pendulum.transform.position +=
                Vector3.up * (desiredY - actualY);
        }

        pendulum.BeginSwinging();

        usedPositions.Add(point);
        pendulumsSpawned++;

        if (logSpawns)
        {
            Debug.Log(
                "[NYX] Pendulum spawned at " + point,
                pendulum);
        }
    }
}
