using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nyx's random arena hazards. Existing BeginWrath/StopWrath hooks remain unchanged.
/// Exposes first-wave counts, repeating burst counts, simultaneous caps, and visible hole FX.
/// </summary>
public class NyxShadowSystem : MonoBehaviour
{
    [Header("Prefabs")]
    public NyxRandomHole holePrefab;
    public NyxRandomPendulum pendulumPrefab;
    public Transform player;
    public Transform spawnedHazardsParent;

    [Header("Ground Detection")]
    public LayerMask groundMask = ~0;
    public Vector2 spawnAreaXZ = new Vector2(64f, 64f);
    public Transform areaCenter;
    public float raycastHeight = 150f;
    public float minDistanceFromPlayer = 4f;
    public float minDistanceBetweenHazards = 3f;
    public int placementAttempts = 32;

    [Header("Timing")]
    public bool testWrathOnStart = false;
    public float initialDelay = .5f;
    [Min(.2f)] public float holeInterval = 8f;
    [Min(.2f)] public float pendulumInterval = 12f;
    [Tooltip("Total holes created during the Wrath; set 0 to disable.")]
    [Min(0)] public int maxHoles = 14;
    [Tooltip("Total pendulums created during the Wrath; set 0 to disable.")]
    [Min(0)] public int maxPendulums = 20;

    [Header("How Many Appear Together")]
    [Min(0)] public int initialHoles = 2;
    [Min(0)] public int initialPendulums = 4;
    [Min(0)] public int holesPerWave = 1;
    [Min(0)] public int pendulumsPerWave = 3;
    [Min(1)] public int maximumActiveHoles = 6;
    [Min(1)] public int maximumActivePendulums = 9;
    [Tooltip("Destroy spawned hazards after a while to make room for new waves. Set to 0 to leave them until the Wrath ends.")]
    [Min(0f)] public float holeLifetimeSeconds = 24f;
    [Min(0f)] public float pendulumLifetimeSeconds = 25f;
    [Tooltip("Small spacing between hazards in one burst so they don't all appear on the same frame.")]
    [Min(0f)] public float gapBetweenBurstSpawns = .12f;

    [Header("Pendulum Placement")]
    public float pendulumPivotHeight = 6f;
    public bool randomPendulumOrientation = true;

    [Header("Hole Visibility")]
    public bool addGlowingHoleFX = true;
    public Color holeGlowColor = new Color(0.6f, 0.36f, 1f, 1f);
    [Min(.1f)] public float holeGlowRadius = .8f;
    [Min(0f)] public float holeGlowLightIntensity = 5f;
    [Min(.1f)] public float holeGlowLightRange = 5f;

    [Header("Debug")]
    public bool wrathActive;
    public int holesSpawned;
    public int pendulumsSpawned;
    public bool logSpawns = false;

    private Coroutine spawnRoutine;
    private readonly List<NyxRandomHole> liveHoles = new List<NyxRandomHole>();
    private readonly List<NyxRandomPendulum> livePendulums = new List<NyxRandomPendulum>();

    private void Start()
    {
        if (player == null)
        {
            PlayerDurability hp = FindFirstObjectByType<PlayerDurability>();
            if (hp != null) player = hp.transform;
        }
        if (testWrathOnStart) BeginWrath();
    }

    [ContextMenu("TEST: Begin Nyx Wrath")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive) return;
        wrathActive = true;
        holesSpawned = 0;
        pendulumsSpawned = 0;
        // Keep any previous instances tracked until they are destroyed.
        liveHoles.RemoveAll(x => x == null);
        livePendulums.RemoveAll(x => x == null);
        spawnRoutine = StartCoroutine(SpawnLoop());
        if (logSpawns) Debug.Log("[NYX] Started: pendulum bursts and glowing holes enabled.", this);
    }

    [ContextMenu("TEST: Stop Nyx Wrath")]
    public void StopWrath()
    {
        wrathActive = false;
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        spawnRoutine = null;
        // Destroy Nyx-only hazards on ending so they don't remain in the next phase.
        foreach (NyxRandomHole hole in liveHoles) if (hole != null && !hole.playerTrapped) Destroy(hole.gameObject);
        foreach (NyxRandomPendulum pendulum in livePendulums) if (pendulum != null) Destroy(pendulum.gameObject);
        liveHoles.Clear();
        livePendulums.Clear();
    }

    private IEnumerator SpawnLoop()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, initialDelay));
        yield return SpawnBurst(initialHoles, initialPendulums);
        float holeClock = 0f, pendulumClock = 0f;
        while (wrathActive)
        {
            yield return null;
            holeClock += Time.deltaTime;
            pendulumClock += Time.deltaTime;
            if (holeClock >= holeInterval)
            {
                holeClock = 0f;
                yield return SpawnBurst(holesPerWave, 0);
            }
            if (pendulumClock >= pendulumInterval)
            {
                pendulumClock = 0f;
                yield return SpawnBurst(0, pendulumsPerWave);
            }
        }
    }

    private IEnumerator SpawnBurst(int holes, int pendulums)
    {
        for (int i = 0; i < holes && wrathActive; i++)
        {
            SpawnHole();
            if (gapBetweenBurstSpawns > 0f) yield return new WaitForSeconds(gapBetweenBurstSpawns);
        }
        for (int i = 0; i < pendulums && wrathActive; i++)
        {
            SpawnPendulum();
            if (gapBetweenBurstSpawns > 0f) yield return new WaitForSeconds(gapBetweenBurstSpawns);
        }
    }

    private bool TryFindPoint(out Vector3 point)
    {
        point = default;
        Vector3 center = areaCenter != null ? areaCenter.position : transform.position;
        liveHoles.RemoveAll(x => x == null);
        livePendulums.RemoveAll(x => x == null);
        for (int attempt = 0; attempt < Mathf.Max(1, placementAttempts); attempt++)
        {
            float x = center.x + Random.Range(-spawnAreaXZ.x * .5f, spawnAreaXZ.x * .5f);
            float z = center.z + Random.Range(-spawnAreaXZ.y * .5f, spawnAreaXZ.y * .5f);
            Vector3 origin = new Vector3(x, center.y + raycastHeight, z);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, raycastHeight * 2f,
                groundMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y < .85f) continue;
            if (player != null && Vector3.Distance(hit.point, player.position) < minDistanceFromPlayer) continue;
            bool tooClose = false;
            foreach (NyxRandomHole h in liveHoles)
                if (h != null && Vector3.Distance(hit.point, h.transform.position) < minDistanceBetweenHazards) { tooClose = true; break; }
            if (tooClose) continue;
            foreach (NyxRandomPendulum p in livePendulums)
                if (p != null && Vector2.Distance(new Vector2(hit.point.x, hit.point.z),
                    new Vector2(p.transform.position.x, p.transform.position.z)) < minDistanceBetweenHazards) { tooClose = true; break; }
            if (tooClose) continue;
            point = hit.point;
            return true;
        }
        return false;
    }

    [ContextMenu("TEST: Spawn Hole Now")]
    public void SpawnHole()
    {
        liveHoles.RemoveAll(x => x == null);
        if (!Application.isPlaying || holePrefab == null || holesSpawned >= maxHoles || liveHoles.Count >= maximumActiveHoles) return;
        if (!TryFindPoint(out Vector3 point)) { if (logSpawns) Debug.LogWarning("[NYX] No valid hole ground point.", this); return; }
        NyxRandomHole hole = Instantiate(holePrefab, point + Vector3.up * .035f, Quaternion.identity, spawnedHazardsParent);
        hole.gameObject.SetActive(true);
        if (holeLifetimeSeconds > 0f) { hole.remainOpen = false; hole.openLifetime = holeLifetimeSeconds; }
        if (addGlowingHoleFX)
        {
            NyxHoleGlowFX fx = hole.GetComponent<NyxHoleGlowFX>();
            if (fx == null) fx = hole.gameObject.AddComponent<NyxHoleGlowFX>();
            fx.glowColor = holeGlowColor;
            fx.radius = holeGlowRadius;
            fx.lightIntensity = holeGlowLightIntensity;
            fx.lightRange = holeGlowLightRange;
            fx.Build();
        }
        hole.BeginOpening();
        liveHoles.Add(hole);
        holesSpawned++;
        if (logSpawns) Debug.Log("[NYX] Hole " + holesSpawned + " at " + point, hole);
    }

    [ContextMenu("TEST: Spawn Pendulum Now")]
    public void SpawnPendulum()
    {
        livePendulums.RemoveAll(x => x == null);
        if (!Application.isPlaying || pendulumPrefab == null || pendulumsSpawned >= maxPendulums || livePendulums.Count >= maximumActivePendulums) return;
        if (!TryFindPoint(out Vector3 point)) { if (logSpawns) Debug.LogWarning("[NYX] No valid pendulum ground point.", this); return; }
        float yaw = randomPendulumOrientation ? Random.Range(0f, 360f) : 0f;
        NyxRandomPendulum pendulum = Instantiate(pendulumPrefab,
            point + Vector3.up * pendulumPivotHeight, Quaternion.Euler(0f, yaw, 0f), spawnedHazardsParent);
        pendulum.gameObject.SetActive(true);
        pendulum.BeginSwinging();
        livePendulums.Add(pendulum);
        pendulumsSpawned++;
        if (pendulumLifetimeSeconds > 0f) Destroy(pendulum.gameObject, pendulumLifetimeSeconds);
        if (logSpawns) Debug.Log("[NYX] Pendulum " + pendulumsSpawned + " at " + point, pendulum);
    }

    private void OnDisable() { if (Application.isPlaying) StopWrath(); }
}
