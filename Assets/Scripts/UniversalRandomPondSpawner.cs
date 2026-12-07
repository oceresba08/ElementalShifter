using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Safe runtime-only placement of shallow visual water patches on nearly flat terrain.
/// Run after UniversalDecorGenerator so candidate ponds avoid trees, sources and statues.
/// These do NOT sculpt a depression or change NavMesh.
/// </summary>
[DefaultExecutionOrder(150)]
public class UniversalRandomPondSpawner : MonoBehaviour
{
    [Header("Separate Water Profile (optional)")]
    [Tooltip("Owns random pond settings. Does not contain decorations or scene Transform references.")]
    public UniversalWaterProfile waterProfile;
    [Tooltip("If checked, this profile's settings are applied before generation. Leave unchecked to use existing inspector settings.")]
    public bool useWaterProfile = false;

    [Header("Shared Placement (optional scene reference)")]
    public WorldPlacementCoordinator placementCoordinator;

    [Header("Surface / Rendering")]
    public Terrain terrain;
    public Material waterMaterial;
    [Min(0)] public int pondCount = 4;
    public Vector2 radiusRange = new Vector2(4f, 9f);
    [Min(0f)] public float surfaceOffset = 0.08f;
    [Min(0f)] public float maximumHeightDifferenceAcrossPond = 0.45f;

    [Header("Exclusion / Safety")]
    public Transform playerSpawn;
    [Min(0f)] public float playerClearance = 18f;
    [Min(0f)] public float sourceClearance = 7f;
    [Min(0f)] public float addedStatueClearance = 8f;
    [Header("Protected God Statue (works without a clearing component)")]
    [Tooltip("Assign the GreekStatue root explicitly. If empty, tries PermanentGodStatueClearing, GodStatueVisual, or an object named GreekStatue.")]
    public Transform protectedGodStatue;
    public bool autoFindGodStatue = true;
    [Tooltip("Fallback radius if the statue has no PermanentGodStatueClearing component. Does not include pond radius or Added Statue Clearance.")]
    [Min(0f)] public float fallbackStatueClearingRadius = 30f;
    [Header("Avoid Existing Lakes and Rivers")]
    public bool avoidPermanentWater = true;
    [Min(0f)] public float permanentWaterEdgeClearance = 4f;
    [Min(0f)] public float decorationClearance = 1.5f;
    [Min(0f)] public float minimumPondSeparation = 8f;
    [Min(0f)] public float terrainBorderPadding = 10f;
    [Min(1)] public int attemptsPerPond = 80;

    [Header("Phase 2: Elemental Touch / Depletion / Wading")]
    [Tooltip("Assign your shared Water Rules asset. Newly generated ponds receive Water/Ice, finite energy and wading automatically.")]
    public UniversalWaterRules waterRules;
    public bool enableWaterGameplayOnPonds = true;
    [Tooltip("Use 0 to use Water Rules > Random Pond Grants; otherwise override that per pond.")]
    [Min(0)] public int grantsPerPondOverride = 0;

    [Header("Optional Magical Drifting Ponds")]
    [Tooltip("If enabled, the pond surface slowly wanders around its chosen location during Play Mode. No terrain geometry moves.")]
    public bool driftPondsDuringPlay = false;
    [Min(0f)] public float driftRadius = 0.8f;
    [Min(0.01f)] public float driftSpeed = 0.4f;

    [Header("Runtime Randomization")]
    public bool generateOnStart = true;
    public bool newSeedEachPlay = true;
    public int fixedSeed = 54321;
    public bool printSummary = true;

    [SerializeField] private int spawnedPonds;
    private Transform generatedRoot;
    private readonly List<Vector3> pondCenters = new List<Vector3>();
    private readonly List<float> pondSizes = new List<float>();

    private void Start()
    {
        if (useWaterProfile && waterProfile != null) ApplyWaterProfile();
        if (generateOnStart) GeneratePonds();
    }

    [ContextMenu("APPLY: Water Profile To Spawner")]
    public void ApplyWaterProfile()
    {
        if (waterProfile == null) { Debug.LogWarning("[WATER] Assign a Water Profile first.", this); return; }
        pondCount = waterProfile.pondCount;
        radiusRange = waterProfile.radiusRange;
        surfaceOffset = waterProfile.surfaceOffset;
        maximumHeightDifferenceAcrossPond = waterProfile.maximumHeightDifferenceAcrossPond;
        minimumPondSeparation = waterProfile.minimumPondSeparation;
        terrainBorderPadding = waterProfile.terrainBorderPadding;
        attemptsPerPond = waterProfile.attemptsPerPond;
        playerClearance = waterProfile.playerClearance;
        sourceClearance = waterProfile.sourceClearance;
        addedStatueClearance = waterProfile.addedStatueClearance;
        decorationClearance = waterProfile.decorationClearance;
        avoidPermanentWater = waterProfile.avoidPermanentWater;
        permanentWaterEdgeClearance = waterProfile.permanentWaterEdgeClearance;
        enableWaterGameplayOnPonds = waterProfile.enableWaterGameplayOnPonds;
        grantsPerPondOverride = waterProfile.grantsPerPondOverride;
        driftPondsDuringPlay = waterProfile.driftPondsDuringPlay;
        driftRadius = waterProfile.driftRadius;
        driftSpeed = waterProfile.driftSpeed;
        generateOnStart = waterProfile.generateOnStart;
        newSeedEachPlay = waterProfile.newSeedEachPlay;
        fixedSeed = waterProfile.fixedSeed;
        if (waterProfile.waterRules != null) waterRules = waterProfile.waterRules;
        if (waterProfile.pondMaterial != null) waterMaterial = waterProfile.pondMaterial;
    }

    [ContextMenu("COPY: Current Spawner Settings To Water Profile (Edit Mode)")]
    public void CopySettingsToProfile()
    {
        if (Application.isPlaying || waterProfile == null)
        {
            Debug.LogWarning("[WATER] Assign Water Profile and exit Play Mode before copying settings.", this);
            return;
        }
        waterProfile.pondCount = pondCount;
        waterProfile.radiusRange = radiusRange;
        waterProfile.surfaceOffset = surfaceOffset;
        waterProfile.maximumHeightDifferenceAcrossPond = maximumHeightDifferenceAcrossPond;
        waterProfile.minimumPondSeparation = minimumPondSeparation;
        waterProfile.terrainBorderPadding = terrainBorderPadding;
        waterProfile.attemptsPerPond = attemptsPerPond;
        waterProfile.playerClearance = playerClearance;
        waterProfile.sourceClearance = sourceClearance;
        waterProfile.addedStatueClearance = addedStatueClearance;
        waterProfile.decorationClearance = decorationClearance;
        waterProfile.avoidPermanentWater = avoidPermanentWater;
        waterProfile.permanentWaterEdgeClearance = permanentWaterEdgeClearance;
        waterProfile.enableWaterGameplayOnPonds = enableWaterGameplayOnPonds;
        waterProfile.grantsPerPondOverride = grantsPerPondOverride;
        waterProfile.driftPondsDuringPlay = driftPondsDuringPlay;
        waterProfile.driftRadius = driftRadius;
        waterProfile.driftSpeed = driftSpeed;
        waterProfile.generateOnStart = generateOnStart;
        waterProfile.newSeedEachPlay = newSeedEachPlay;
        waterProfile.fixedSeed = fixedSeed;
        waterProfile.waterRules = waterRules;
        waterProfile.pondMaterial = waterMaterial;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(waterProfile);
        UnityEditor.AssetDatabase.SaveAssets();
#endif
        Debug.Log("[WATER] Copied current pond spawner settings into " + waterProfile.name, this);
    }

    [ContextMenu("GENERATE: Shallow Ponds (Once Per Run)")]
    public void GeneratePonds()
    {
        if (useWaterProfile && waterProfile != null) ApplyWaterProfile();
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[WATER] Random shallow ponds are generated during Play Mode. Use a UniversalWaterBody for permanent editor water.", this);
            return;
        }
        if (placementCoordinator == null)
        {
            foreach (WorldPlacementCoordinator candidate in FindObjectsByType<WorldPlacementCoordinator>(FindObjectsSortMode.None))
                if (candidate != null && candidate.gameObject.scene == gameObject.scene)
                { placementCoordinator = candidate; break; }
        }
        if (placementCoordinator != null) placementCoordinator.RefreshCache();
        if (terrain == null) terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogError("[WATER] Assign a Terrain to the pond spawner.", this);
            return;
        }
        if (generatedRoot != null)
        {
            Debug.LogWarning("[WATER] Ponds are generated once per run to preserve the resource pool. Restart the level for a new random layout.", this);
            return;
        }
        GameObject root = new GameObject("_RandomShallowPonds_Runtime");
        root.transform.SetParent(transform, false);
        generatedRoot = root.transform;
        pondCenters.Clear();
        pondSizes.Clear();
        spawnedPonds = 0;

        System.Random random = new System.Random(newSeedEachPlay
            ? unchecked(System.Environment.TickCount ^ fixedSeed) : fixedSeed);
        DecorGeneratedFootprint[] decor = FindObjectsByType<DecorGeneratedFootprint>(FindObjectsSortMode.None);
        ElementSource[] sources = FindObjectsByType<ElementSource>(FindObjectsSortMode.None);
        PermanentGodStatueClearing[] statues = FindObjectsByType<PermanentGodStatueClearing>(FindObjectsSortMode.None);
        UniversalDecorZone[] zones = FindObjectsByType<UniversalDecorZone>(FindObjectsSortMode.None);
        UniversalWaterBody[] otherWater = FindObjectsByType<UniversalWaterBody>(FindObjectsSortMode.None);
        Transform statueAnchor = ResolveStatueAnchor(statues);
        if (statueAnchor == null && printSummary)
            Debug.LogWarning("[WATER] No statue anchor detected. Assign Protected God Statue on RandomPonds to reserve its clearing.", this);
        TerrainData data = terrain.terrainData;
        Vector3 terrainOrigin = terrain.transform.position;
        float lowRadius = Mathf.Max(.5f, Mathf.Min(radiusRange.x, radiusRange.y));
        float highRadius = Mathf.Max(lowRadius, Mathf.Max(radiusRange.x, radiusRange.y));

        for (int index = 0; index < pondCount; index++)
        {
            bool success = false;
            for (int tryIndex = 0; tryIndex < attemptsPerPond; tryIndex++)
            {
                float radius = Mathf.Lerp(lowRadius, highRadius, (float)random.NextDouble());
                float pad = radius + terrainBorderPadding;
                if (data.size.x <= 2 * pad || data.size.z <= 2 * pad) break;
                float x = terrainOrigin.x + pad + (float)random.NextDouble() * (data.size.x - pad * 2);
                float z = terrainOrigin.z + pad + (float)random.NextDouble() * (data.size.z - pad * 2);
                Vector3 sample = new Vector3(x, 0f, z);
                float centerHeight = SampleTerrainWorldHeight(x, z);
                sample.y = centerHeight;
                float protectedRadius = radius + (driftPondsDuringPlay ? driftRadius : 0f);
                if (!IsFlatEnough(sample, protectedRadius)) continue;
                if (IsBlocked(sample, protectedRadius, decor, sources, statues, zones, statueAnchor, otherWater)) continue;
                if (placementCoordinator != null && !placementCoordinator.CanPlacePond(sample, protectedRadius)) continue;

                GameObject go = new GameObject("ShallowPond_" + (index + 1).ToString("00"));
                go.transform.SetParent(generatedRoot, false);
                go.transform.position = sample + Vector3.up * surfaceOffset;
                UniversalWaterBody water = go.AddComponent<UniversalWaterBody>();
                water.shape = UniversalWaterBody.WaterShape.PondOrLake;
                water.waterMaterial = waterMaterial != null ? waterMaterial :
                    (waterRules != null ? waterRules.liquidMaterial : null);
                water.pondRadii = new Vector2(radius, radius * Mathf.Lerp(.72f, 1f, (float)random.NextDouble()));
                water.protectFromDecor = false;  // Decor already spawned; we filter overlaps instead.
                water.animateSurface = true;
                water.rippleHeight = 0.025f;
                water.rippleSpeed = 1.5f;
                water.BuildWaterSurface();
                if (enableWaterGameplayOnPonds)
                {
                    UniversalWaterGameplay gameplay = go.AddComponent<UniversalWaterGameplay>();
                    gameplay.body = water;
                    gameplay.rules = waterRules;
                    gameplay.startingGrants = Mathf.Max(1, grantsPerPondOverride > 0 ? grantsPerPondOverride :
                        (waterRules != null ? waterRules.randomPondGrants : 2));
                    gameplay.depthMode = UniversalWaterGameplay.DepthMode.Shallow;
                    gameplay.respondToWeather = true;
                    gameplay.applyWaterMovement = true;
                    gameplay.solidWhenFrozen = false;
                    gameplay.InitializeRuntimeState();
                }
                if (driftPondsDuringPlay)
                {
                    UniversalWaterPondDrift drift = go.AddComponent<UniversalWaterPondDrift>();
                    drift.terrain = terrain;
                    drift.roamRadius = driftRadius;
                    drift.speed = driftSpeed;
                    drift.waterSurfaceOffset = surfaceOffset;
                }
                pondCenters.Add(sample);
                pondSizes.Add(protectedRadius);
                spawnedPonds++;
                success = true;
                break;
            }
            if (!success && printSummary)
                Debug.LogWarning("[WATER] Could not find safe terrain for shallow pond " + (index + 1) +
                    ". Try reducing radius, tree density, slope strictness or requested count.", this);
        }
        if (printSummary)
            Debug.Log("[WATER] Spawned " + spawnedPonds + "/" + pondCount +
                " shallow ponds. Water gameplay is active when Water Rules is assigned; terrain is unchanged.", this);
    }

    private bool IsFlatEnough(Vector3 center, float radius)
    {
        // The surface is a flat horizontal disc; avoid visibly clipping it through rolling hills.
        const int samples = 8;
        float maxDifference = Mathf.Max(0f, maximumHeightDifferenceAcrossPond);
        for (int i = 0; i < samples; i++)
        {
            float angle = i * Mathf.PI * 2f / samples;
            float x = center.x + Mathf.Cos(angle) * radius * .85f;
            float z = center.z + Mathf.Sin(angle) * radius * .85f;
            if (Mathf.Abs(SampleTerrainWorldHeight(x, z) - center.y) > maxDifference)
                return false;
        }
        return true;
    }

    private float SampleTerrainWorldHeight(float x, float z)
    {
        Vector3 p = new Vector3(x, terrain.transform.position.y + 1000f, z);
        return terrain.transform.position.y + terrain.terrainData.GetInterpolatedHeight((x - terrain.transform.position.x) / terrain.terrainData.size.x, (z - terrain.transform.position.z) / terrain.terrainData.size.z);
    }

    private bool IsBlocked(Vector3 p, float radius,
        DecorGeneratedFootprint[] decor, ElementSource[] sources,
        PermanentGodStatueClearing[] statues, UniversalDecorZone[] zones,
        Transform statueAnchor, UniversalWaterBody[] otherWater)
    {
        if (playerSpawn != null && DistXZ(p, playerSpawn.position) < radius + playerClearance)
            return true;
        foreach (DecorGeneratedFootprint d in decor)
            if (d != null && d.gameObject.scene == gameObject.scene &&
                DistXZ(p, d.transform.position) < radius + d.radius + decorationClearance)
                return true;
        foreach (ElementSource s in sources)
            if (s != null && s.gameObject.scene == gameObject.scene &&
                DistXZ(p, s.transform.position) < radius + sourceClearance)
                return true;
        // Protect EVERY marked statue, plus the explicit or auto-discovered root.
        // Radius is added to the pond radius so even pond edges stay outside the clearing.
        foreach (PermanentGodStatueClearing s in statues)
            if (s != null && s.gameObject.scene == gameObject.scene &&
                DistXZ(p, s.transform.position) < radius + s.clearanceRadius + addedStatueClearance)
                return true;
        if (statueAnchor != null)
        {
            PermanentGodStatueClearing marker = statueAnchor.GetComponent<PermanentGodStatueClearing>();
            if (marker == null) marker = statueAnchor.GetComponentInChildren<PermanentGodStatueClearing>();
            float clearing = marker != null ? marker.clearanceRadius : fallbackStatueClearingRadius;
            if (DistXZ(p, statueAnchor.position) < radius + clearing + addedStatueClearance)
                return true;
        }
        if (avoidPermanentWater)
            foreach (UniversalWaterBody water in otherWater)
                if (water != null && water.gameObject.scene == gameObject.scene &&
                    water.GetComponentInParent<UniversalRandomPondSpawner>() == null &&
                    IntersectsPermanentWater(p, radius + permanentWaterEdgeClearance, water))
                    return true;
        foreach (UniversalDecorZone z in zones)
            if (z != null && z.gameObject.scene == gameObject.scene &&
                z.blockAllDecoration && z.Contains(p, radius))
                return true;
        for (int i = 0; i < pondCenters.Count; i++)
            if (DistXZ(p, pondCenters[i]) < radius + pondSizes[i] + minimumPondSeparation)
                return true;
        return false;
    }

    private Transform ResolveStatueAnchor(PermanentGodStatueClearing[] markedStatues)
    {
        // Explicit assignment is best, especially if your statue's mesh is animated.
        if (protectedGodStatue != null) return protectedGodStatue;
        if (!autoFindGodStatue) return null;
        foreach (PermanentGodStatueClearing statue in markedStatues)
            if (statue != null && statue.gameObject.scene == gameObject.scene)
                return statue.transform;
        GodStatueVisual visual = FindFirstObjectByType<GodStatueVisual>();
        if (visual != null && visual.gameObject.scene == gameObject.scene)
            return visual.transform;
        GameObject namedStatue = GameObject.Find("GreekStatue");
        if (namedStatue != null && namedStatue.scene == gameObject.scene)
            return namedStatue.transform;
        return null;
    }

    // Prevent random ponds from overlapping existing permanent ponds/lakes and rivers.
    private static bool IntersectsPermanentWater(Vector3 point, float radius, UniversalWaterBody water)
    {
        if (water.shape == UniversalWaterBody.WaterShape.Ocean)
            return false; // Ocean is handled as sea-level geography, not a lake/river bank.
        if (water.shape == UniversalWaterBody.WaterShape.PondOrLake)
        {
            float scale = Mathf.Max(Mathf.Abs(water.transform.lossyScale.x),
                                    Mathf.Abs(water.transform.lossyScale.z));
            float existingRadius = Mathf.Max(water.pondRadii.x, water.pondRadii.y) * scale;
            return DistXZ(point, water.transform.position) < radius + existingRadius;
        }
        if (water.riverPoints == null) return false;
        float scaleRiver = Mathf.Max(Mathf.Abs(water.transform.lossyScale.x),
                                   Mathf.Abs(water.transform.lossyScale.z));
        float halfWidth = water.riverWidth * 0.5f * scaleRiver;
        Transform prev = null;
        foreach (Transform next in water.riverPoints)
        {
            if (next == null) continue;
            if (prev != null && DistPointToSegmentXZ(point, prev.position, next.position) < radius + halfWidth)
                return true;
            prev = next;
        }
        return false;
    }

    private static float DistPointToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
    {
        float abX = b.x - a.x, abZ = b.z - a.z;
        float lenSq = abX * abX + abZ * abZ;
        float t = lenSq < 0.00001f ? 0f :
            Mathf.Clamp01(((p.x - a.x) * abX + (p.z - a.z) * abZ) / lenSq);
        float dx = p.x - (a.x + t * abX);
        float dz = p.z - (a.z + t * abZ);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    [ContextMenu("DEBUG: Check Statue and Permanent Water")]
    public void DebugSafeZones()
    {
        PermanentGodStatueClearing[] clearings = FindObjectsByType<PermanentGodStatueClearing>(FindObjectsSortMode.None);
        Transform statue = ResolveStatueAnchor(clearings);
        if (statue == null)
            Debug.LogWarning("[WATER] No statue found. Assign Protected God Statue to your GreekStatue root.", this);
        else
        {
            PermanentGodStatueClearing marker = statue.GetComponent<PermanentGodStatueClearing>();
            if (marker == null) marker = statue.GetComponentInChildren<PermanentGodStatueClearing>();
            float clearing = marker != null ? marker.clearanceRadius : fallbackStatueClearingRadius;
            Debug.Log("[WATER] Statue protected: " + statue.name + " at " + statue.position +
                      "; radius " + clearing + " + extra " + addedStatueClearance +
                      " + each pond's own radius.", this);
        }
        foreach (UniversalWaterBody body in FindObjectsByType<UniversalWaterBody>(FindObjectsSortMode.None))
        {
            if (body == null || body.gameObject.scene != gameObject.scene ||
                (generatedRoot != null && body.transform.IsChildOf(generatedRoot))) continue;
            if (statue != null && body.shape == UniversalWaterBody.WaterShape.PondOrLake)
            {
                float distance = DistXZ(body.transform.position, statue.position);
                float size = Mathf.Max(body.pondRadii.x, body.pondRadii.y) *
                             Mathf.Max(Mathf.Abs(body.transform.lossyScale.x), Mathf.Abs(body.transform.lossyScale.z));
                PermanentGodStatueClearing marker = statue.GetComponent<PermanentGodStatueClearing>();
                if (marker == null) marker = statue.GetComponentInChildren<PermanentGodStatueClearing>();
                float clearingRadius = marker != null ? marker.clearanceRadius : fallbackStatueClearingRadius;
                if (distance < size + clearingRadius)
                    Debug.LogWarning("[WATER] PERMANENT lake/pond '" + body.name +
                        "' overlaps the statue clearing! Move this water body in Edit Mode. " +
                        "The random spawner does not move permanent water.", body);
            }
        }
    }

    private static float DistXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
