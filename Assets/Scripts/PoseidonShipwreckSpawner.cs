using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Level3 Island: randomize shore shipwreck cover, loose fragments and floating
/// artifacts. It only spawns provided prefabs; it never alters TerrainData,
/// the existing Ocean, water rules, or elemental source counts.
/// </summary>
[DefaultExecutionOrder(180)]
public class PoseidonShipwreckSpawner : MonoBehaviour
{
    [Header("References")]
    public PoseidonShipwreckProfile profile;
    public UniversalWaterBody ocean;
    [Tooltip("Optional: first terrain used to find beach elevation. With no Terrain, uses Ground Mask raycasts.")]
    public Terrain islandTerrain;
    public LayerMask groundMask = ~0;
    public Transform playerSpawn;
    public WorldPlacementCoordinator placementCoordinator;

    [Header("Randomized shipwreck region")]
    [Tooltip("Center this GameObject where the ship ran aground. Rectangle is X/Z full size = 2 x half-extents.")]
    public Vector2 areaHalfExtents = new Vector2(65f, 45f);
    [Min(0f)] public float floatingWaterOffset = 0.25f;
    [Min(0f)] public float minimumDepthForFloating = 0f;
    public bool generateOnStart = true;
    public bool logGeneratedObjects = false;

    [Header("Wreckage Physics Safety")]
    [Min(0f)] public float groundSpawnClearance = 0.08f;
    [Min(0f)] public float minimumDryHeight = 0.05f;
    public bool floatWashedUpDebrisInOcean = true;
    public bool recoverFallenDebris = true;
    public bool logColliderRepairs = false;

    private const string GeneratedName = "_RandomShipwreck_Runtime";
    private Transform generatedRoot;
    private int generation;
    private readonly List<Vector3> placed = new List<Vector3>();
    private readonly List<float> radii = new List<float>();
    private ElementSource[] sources;
    private UniversalDecorZone[] zones;
    private PermanentGodStatueClearing[] statues;
    private DecorGeneratedFootprint[] existingDecor;
    private UniversalWaterBody[] otherWater;
    private System.Random random;
    private float seaY;

    private void Start()
    {
        if (generateOnStart) GenerateWreckage();
    }

    [ContextMenu("POSEIDON: Reroll Shipwreck (Play Mode)")]
    public void GenerateWreckage()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[POSEIDON] This scene's wreckage is randomized at Play Mode start. The cover uses runtime NavMeshObstacle carving.", this);
            return;
        }
        if (profile == null || ocean == null || ocean.shape != UniversalWaterBody.WaterShape.Ocean)
        {
            Debug.LogError("[POSEIDON] Assign a Poseidon Shipwreck Profile and the Ocean UniversalWaterBody.", this);
            return;
        }
        if (generatedRoot == null) generatedRoot = transform.Find(GeneratedName);
        if (generatedRoot != null) { generatedRoot.gameObject.SetActive(false); Destroy(generatedRoot.gameObject); }
        GameObject generated = new GameObject(GeneratedName);
        generated.transform.SetParent(transform, false);
        generatedRoot = generated.transform;

        seaY = ocean.transform.position.y + ocean.surfaceHeightOffset;
        if (islandTerrain == null) islandTerrain = Terrain.activeTerrain;
        if (islandTerrain != null)
        {
            TerrainCollider terrainCollider = islandTerrain.GetComponent<TerrainCollider>();
            if (terrainCollider == null || !terrainCollider.enabled)
                Debug.LogWarning("[POSEIDON] Island Terrain needs an enabled TerrainCollider for solid debris physics.", islandTerrain);
        }
        int seed = profile.newSeedEachPlay
            ? unchecked(Environment.TickCount ^ profile.fixedSeed ^ (++generation * 17011))
            : profile.fixedSeed;
        random = new System.Random(seed);
        placed.Clear(); radii.Clear();
        sources = FindObjectsByType<ElementSource>(FindObjectsSortMode.None);
        zones = FindObjectsByType<UniversalDecorZone>(FindObjectsSortMode.None);
        statues = FindObjectsByType<PermanentGodStatueClearing>(FindObjectsSortMode.None);
        existingDecor = FindObjectsByType<DecorGeneratedFootprint>(FindObjectsSortMode.None);
        otherWater = FindObjectsByType<UniversalWaterBody>(FindObjectsSortMode.None);
        if (placementCoordinator == null)
            placementCoordinator = FindFirstObjectByType<WorldPlacementCoordinator>();
        if (placementCoordinator != null) placementCoordinator.RefreshCache();

        int cover = SpawnCategory("Cover", profile.coverPrefabs, profile.coverCount, 0);
        int washed = SpawnCategory("WashedUp", profile.washedUpPrefabs, profile.washedUpCount, 1);
        int floaters = SpawnCategory("Floating", profile.floatingPrefabs, profile.floatingCount, 2);
        if (profile.printSummary)
            Debug.Log("[POSEIDON] Shipwreck spawned: " + cover + " solid cover, " + washed +
                " beach pieces, " + floaters + " floating pieces. Seed " + seed, this);
    }

    private int SpawnCategory(string category, List<PoseidonWreckPrefabOption> options,
                              int requested, int mode)
    {
        if (options == null || requested <= 0) return 0;
        List<PoseidonWreckPrefabOption> valid = new List<PoseidonWreckPrefabOption>();
        int totalWeight = 0;
        foreach (PoseidonWreckPrefabOption option in options)
        {
            if (option == null || option.prefab == null || option.weight <= 0) continue;
            valid.Add(option);
            totalWeight += option.weight;
        }
        if (valid.Count == 0)
        {
            if (profile.printSummary)
                Debug.LogWarning("[POSEIDON] " + category + " has no valid prefabs yet. Skipped.", this);
            return 0;
        }

        GameObject categoryObject = new GameObject(category);
        categoryObject.transform.SetParent(generatedRoot, false);
        int created = 0;
        for (int i = 0; i < requested; i++)
        {
            PoseidonWreckPrefabOption chosen = Pick(valid, totalWeight);
            float radius = Mathf.Max(0.2f, chosen.footprintRadius);
            for (int attempt = 0; attempt < Mathf.Max(1, profile.attemptsPerObject); attempt++)
            {
                Vector3 center = transform.position;
                Vector3 sample = new Vector3(
                    center.x + Mathf.Lerp(-areaHalfExtents.x, areaHalfExtents.x, (float)random.NextDouble()),
                    seaY,
                    center.z + Mathf.Lerp(-areaHalfExtents.y, areaHalfExtents.y, (float)random.NextDouble()));
                bool onLand = mode != 2;
                if (onLand)
                {
                    if (!TryGroundHeight(sample, out float groundY)) continue;
                    float above = groundY - seaY;
                    float minH = Mathf.Min(profile.shoreHeightAboveWater.x, profile.shoreHeightAboveWater.y);
                    float maxH = Mathf.Max(profile.shoreHeightAboveWater.x, profile.shoreHeightAboveWater.y);
                    if (above < Mathf.Max(minH, minimumDryHeight) || above > maxH) continue;
                    sample.y = groundY;
                }
                else
                {
                    // Floating pieces need real ocean under them, not dry island ground.
                    if (TryGroundHeight(sample, out float groundY) &&
                        groundY > seaY - minimumDepthForFloating) continue;
                    sample.y = seaY + floatingWaterOffset;
                }

                float scale = Mathf.Lerp(Mathf.Min(chosen.uniformScaleRange.x, chosen.uniformScaleRange.y),
                    Mathf.Max(chosen.uniformScaleRange.x, chosen.uniformScaleRange.y), (float)random.NextDouble());
                scale = Mathf.Max(0.01f, scale);
                float scaledRadius = radius * scale;
                if (!WithinOceanBounds(sample, radius) || !IsSafe(sample, radius)) continue;
                Quaternion rotation = chosen.randomYaw
                    ? Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) : Quaternion.identity;
                GameObject obj = Instantiate(chosen.prefab,
                    sample + Vector3.up * chosen.verticalOffset, rotation, categoryObject.transform);
                obj.name = category + "_" + chosen.prefab.name + "_" + (i + 1).ToString("00");
                obj.transform.localScale *= scale;
                // Raw FBX assets often have no collider. Fit one before enabling physics.
                Collider collider = PoseidonWaveDebris.EnsureSolidCollider(obj, mode != 0);
                if (collider == null)
                {
                    Debug.LogWarning("[POSEIDON] Skipping " + obj.name + ": no solid collider or mesh bounds available.", obj);
                    obj.SetActive(false);
                    Destroy(obj);
                    continue;
                }
                if (logColliderRepairs) Debug.Log("[POSEIDON] Solid collider ready: " + obj.name, obj);
                Physics.SyncTransforms();
                if (PoseidonWaveDebris.TrySolidBounds(obj, out Bounds spawnBounds))
                {
                    // Align the hull/debris bottom, not the arbitrary FBX pivot.
                    float desiredBottom = sample.y + chosen.verticalOffset + (onLand ? groundSpawnClearance : 0f);
                    obj.transform.position += Vector3.up * (desiredBottom - spawnBounds.min.y);
                    // A Rigidbody in a supplied prefab may already have been initialized.
                    Rigidbody existingBody = obj.GetComponent<Rigidbody>();
                    if (existingBody != null) existingBody.position = obj.transform.position;
                    Physics.SyncTransforms();
                }
                if (mode == 0)
                {
                    PoseidonWaveDebris oldDebris = obj.GetComponent<PoseidonWaveDebris>();
                    if (oldDebris != null) oldDebris.enabled = false;
                    Rigidbody coverRB = obj.GetComponent<Rigidbody>();
                    if (coverRB != null) { coverRB.collisionDetectionMode = CollisionDetectionMode.Discrete; coverRB.isKinematic = true; coverRB.useGravity = false; }
                    if (profile.addWaveCoverToLargePieces && obj.GetComponent<PoseidonWaveCover>() == null)
                        obj.AddComponent<PoseidonWaveCover>();
                    if (profile.addCarvingNavMeshObstacles && collider != null)
                    {
                        NavMeshObstacle obstacle = obj.GetComponent<NavMeshObstacle>();
                        if (obstacle == null) obstacle = obj.AddComponent<NavMeshObstacle>();
                        obstacle.shape = NavMeshObstacleShape.Box;
                        Bounds b = collider.bounds;
                        obstacle.center = obj.transform.InverseTransformPoint(b.center);
                        Vector3 s = obj.transform.lossyScale;
                        obstacle.size = new Vector3(
                            Mathf.Max(0.2f, b.size.x / Mathf.Max(0.01f, Mathf.Abs(s.x))),
                            Mathf.Max(profile.fallbackObstacleHeight, b.size.y / Mathf.Max(0.01f, Mathf.Abs(s.y))),
                            Mathf.Max(0.2f, b.size.z / Mathf.Max(0.01f, Mathf.Abs(s.z))));
                        obstacle.carving = true;
                    }
                }
                else
                {
                    foreach (PoseidonWaveCover looseCover in obj.GetComponentsInChildren<PoseidonWaveCover>(true))
                        looseCover.enabled = false;
                    foreach (NavMeshObstacle looseObstacle in obj.GetComponentsInChildren<NavMeshObstacle>(true))
                        looseObstacle.enabled = false;
                    Rigidbody rb = obj.GetComponent<Rigidbody>();
                    if (rb == null) rb = obj.AddComponent<Rigidbody>();
                    rb.isKinematic = false;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    PoseidonWaveDebris behavior = obj.GetComponent<PoseidonWaveDebris>();
                    if (behavior == null) behavior = obj.AddComponent<PoseidonWaveDebris>();
                    behavior.floatWashedUpDebrisInOcean = floatWashedUpDebrisInOcean;
                    behavior.recoverFallenDebris = recoverFallenDebris;
                    behavior.Configure(ocean, mode == 2, islandTerrain);
                }
                placed.Add(sample); radii.Add(scaledRadius);
                created++;
                if (logGeneratedObjects) Debug.Log("[POSEIDON] Created " + obj.name, obj);
                break;
            }
        }
        if (profile.printSummary && created < requested)
            Debug.LogWarning("[POSEIDON] " + category + " placed " + created + "/" + requested + ". Check shore height, footprint, placement area and attempts.", this);
        return created;
    }

    private PoseidonWreckPrefabOption Pick(List<PoseidonWreckPrefabOption> valid, int totalWeight)
    {
        int roll = random.Next(0, totalWeight);
        foreach (PoseidonWreckPrefabOption option in valid)
        {
            roll -= option.weight;
            if (roll < 0) return option;
        }
        return valid[valid.Count - 1];
    }

    private bool TryGroundHeight(Vector3 point, out float groundY)
    {
        if (islandTerrain != null && islandTerrain.terrainData != null)
        {
            Vector3 origin = islandTerrain.transform.position;
            Vector3 size = islandTerrain.terrainData.size;
            if (point.x >= origin.x && point.x <= origin.x + size.x &&
                point.z >= origin.z && point.z <= origin.z + size.z)
            {
                groundY = islandTerrain.SampleHeight(point) + origin.y;
                return true;
            }
        }
        if (Physics.Raycast(new Vector3(point.x, seaY + 300f, point.z), Vector3.down,
            out RaycastHit hit, 650f, groundMask, QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
            return true;
        }
        groundY = 0f;
        return false;
    }

    private bool WithinOceanBounds(Vector3 point, float radius)
    {
        Vector3 p = ocean.transform.InverseTransformPoint(point);
        float margin = radius + 2f;
        return Mathf.Abs(p.x) <= ocean.oceanSize.x * 0.5f - margin &&
               Mathf.Abs(p.z) <= ocean.oceanSize.y * 0.5f - margin;
    }

    private bool IsSafe(Vector3 point, float radius)
    {
        for (int i = 0; i < placed.Count; i++)
            if (WorldPlacementCoordinator.DistanceXZ(point, placed[i]) <
                radius + radii[i] + profile.spawnSeparation) return false;
        if (playerSpawn != null && WorldPlacementCoordinator.DistanceXZ(point, playerSpawn.position) <
            radius + profile.keepClearOfPlayer) return false;
        foreach (ElementSource source in sources)
            if (source != null && source.gameObject.scene == gameObject.scene &&
                WorldPlacementCoordinator.DistanceXZ(point, source.transform.position) <
                radius + profile.keepClearOfElements) return false;
        foreach (DecorGeneratedFootprint item in existingDecor)
            if (item != null && item.gameObject.scene == gameObject.scene &&
                WorldPlacementCoordinator.DistanceXZ(point, item.transform.position) <
                radius + item.radius + profile.spawnSeparation) return false;
        foreach (UniversalWaterBody body in otherWater)
            if (body != null && body != ocean && body.gameObject.scene == gameObject.scene &&
                WorldPlacementCoordinator.EdgeDistanceXZ(point, body) < radius + profile.spawnSeparation)
                return false;
        foreach (UniversalDecorZone zone in zones)
            if (zone != null && zone.gameObject.scene == gameObject.scene && zone.blockAllDecoration &&
                zone.Contains(point, radius)) return false;
        foreach (PermanentGodStatueClearing statue in statues)
            if (statue != null && statue.gameObject.scene == gameObject.scene &&
                WorldPlacementCoordinator.DistanceXZ(point, statue.transform.position) <
                radius + statue.clearanceRadius) return false;
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.identity, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero,
            new Vector3(areaHalfExtents.x * 2f, 0.1f, areaHalfExtents.y * 2f));
    }
}
