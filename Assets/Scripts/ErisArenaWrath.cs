using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.AI;

/// <summary>
/// Arena-safe wrapper for ONE god. Does not alter the arena or rebuild its NavMesh.
/// Assign self-contained hazard prefabs from the god's existing level.
/// BeginWrath / StopWrath can also invoke existing scene controllers via UnityEvents.
/// </summary>
public class ErisArenaWrath : MonoBehaviour
{
    public enum God { Demeter, Zeus, Poseidon, Hades, Artemis, Athena, Apollo, Nyx, Eris, Dionysus }
    [Header("Identity")]
    public God god;
    [Header("Arena / hazard spawn")]
    public Transform arenaCenter;
    public Transform player;
    public Transform hazardParent;
    public GameObject[] hazardPrefabs;
    public Transform[] spawnMarkers;
    public bool chooseRandomPositions = true;
    public Vector2 arenaHalfExtents = new Vector2(32f, 32f);
    public LayerMask arenaGroundMask = ~0;
    public float raycastHeight = 70f;
    public float minimumDistanceFromPlayer = 4f;
    public float spawnHeightOffset = 0.12f;
    public bool requireNavMesh = true;
    public float navMeshSampleRadius = 2f;
    [Header("Rates and limits")]
    [Min(0.2f)] public float spawnEverySeconds = 5f;
    [Min(0)] public int spawnOnActivation = 1;
    [Min(1)] public int maximumSimultaneousHazards = 5;
    [Min(0f)] public float automaticCleanupSeconds = 16f;
    public bool stopAndRemoveHazardsOnDisable = true;
    [Header("Optional existing controller hookups")]
    [Tooltip("Call BeginWrath on a compatible existing controller, or a custom arena adaptation.")]
    public UnityEvent onWrathBegin;
    [Tooltip("Call StopWrath on a compatible existing controller.")]
    public UnityEvent onWrathEnd;
    [Header("Runtime")]
    public bool active;
    private Coroutine routine;
    private readonly List<GameObject> live = new List<GameObject>();

    public void BeginWrath()
    {
        if (!Application.isPlaying || active) return;
        active = true;
        if (player == null)
        {
            PlayerElements found = FindFirstObjectByType<PlayerElements>();
            if (found != null) player = found.transform;
        }
        onWrathBegin?.Invoke();
        for (int i = 0; i < spawnOnActivation; i++) SpawnOne();
        if (hazardPrefabs != null && hazardPrefabs.Length > 0)
            routine = StartCoroutine(SpawnLoop());
        Debug.Log("[ERIS] Shadow Wrath activated: " + god, this);
    }

    public void StopWrath()
    {
        if (!active) return;
        active = false;
        if (routine != null) StopCoroutine(routine);
        routine = null;
        onWrathEnd?.Invoke();
        if (stopAndRemoveHazardsOnDisable)
        {
            for (int i = 0; i < live.Count; i++) if (live[i] != null) Destroy(live[i]);
            live.Clear();
        }
    }

    private IEnumerator SpawnLoop()
    {
        while (active)
        {
            yield return new WaitForSeconds(Mathf.Max(.2f, spawnEverySeconds));
            if (active) SpawnOne();
        }
    }

    public void SpawnOne()
    {
        if (!active || hazardPrefabs == null || hazardPrefabs.Length == 0) return;
        live.RemoveAll(x => x == null);
        if (live.Count >= maximumSimultaneousHazards) return;
        List<GameObject> valid = new List<GameObject>();
        foreach (GameObject prefab in hazardPrefabs) if (prefab != null) valid.Add(prefab);
        if (valid.Count == 0 || !TryFindSpawn(out Vector3 pos, out Quaternion rot)) return;
        GameObject created = Instantiate(valid[Random.Range(0, valid.Count)], pos, rot,
            hazardParent != null ? hazardParent : transform);
        created.name = "Eris_" + god + "_" + created.name;
        live.Add(created);
        if (automaticCleanupSeconds > 0) Destroy(created, automaticCleanupSeconds);
    }

    private bool TryFindSpawn(out Vector3 pos, out Quaternion rot)
    {
        pos = transform.position;
        rot = Quaternion.identity;
        for (int attempt = 0; attempt < 35; attempt++)
        {
            Vector3 test;
            if (spawnMarkers != null && spawnMarkers.Length > 0 && (!chooseRandomPositions || attempt % 3 == 0))
            {
                Transform marker = spawnMarkers[Random.Range(0, spawnMarkers.Length)];
                if (marker == null) continue;
                test = marker.position;
                rot = marker.rotation;
            }
            else
            {
                Vector3 center = arenaCenter != null ? arenaCenter.position : transform.position;
                test = center + new Vector3(Random.Range(-arenaHalfExtents.x, arenaHalfExtents.x), 0f,
                    Random.Range(-arenaHalfExtents.y, arenaHalfExtents.y));
                rot = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            }
            if (player != null && Vector3.Distance(test, player.position) < minimumDistanceFromPlayer) continue;
            // Raycast to the actual flat arena. Configure mask to exclude spectators and arena walls.
            Vector3 origin = test + Vector3.up * raycastHeight;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                2f * raycastHeight + 20f, arenaGroundMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y < .75f) continue;
            pos = hit.point + Vector3.up * spawnHeightOffset;
            if (requireNavMesh)
            {
                if (!NavMesh.SamplePosition(hit.point, out NavMeshHit navHit,
                    navMeshSampleRadius, NavMesh.AllAreas)) continue;
                pos = navHit.position + Vector3.up * spawnHeightOffset;
            }
            return true;
        }
        return false;
    }

    private void OnDisable() { if (Application.isPlaying) StopWrath(); }
}
