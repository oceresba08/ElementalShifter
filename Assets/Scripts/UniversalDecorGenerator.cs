using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Universal, scene-safe decoration generator. By default all enabled groups
/// are built in Edit Mode (bake the NavMesh AFTER generating). Optional runtime
/// scenery rerolls remain available when the all-editor option is disabled. Does not edit TerrainData, existing
/// ElementSources, god statues, enemies, paths, or the NavMesh.
/// </summary>
public class UniversalDecorGenerator : MonoBehaviour
{
    public enum SurfaceMode { UnityTerrain, PhysicsGround }

    [Header("Preset")]
    public UniversalDecorProfile profile;

    [Header("Placement Surface")]
    public SurfaceMode surfaceMode = SurfaceMode.UnityTerrain;
    [Tooltip("Forest: assign the actual Terrain object. For other levels choose PhysicsGround.")]
    public Terrain targetTerrain;
    [Tooltip("Used only for PhysicsGround. The collider must have a valid ground layer.")]
    public LayerMask groundMask = ~0;
    public Transform areaCenter;
    [Tooltip("Only for PhysicsGround: HALF the width/length in world units.")]
    public Vector2 physicsAreaHalfExtents = new Vector2(150f, 150f);
    [Min(2f)] public float raycastHeight = 75f;
    [Min(0f)] public float borderPadding = 8f;

    [Header("Protect Gameplay")]
    [Tooltip("Assign the starting player position (or Player transform before Play Mode).")]
    public Transform playerSpawn;
    [Min(0f)] public float playerSpawnClearance = 17f;
    [Min(0f)] public float existingSourceClearance = 5f;
    [Tooltip("Additional clearance between all generated object footprints.")]
    [Min(0f)] public float globalSpacing = .15f;
    [Tooltip("Optional: block building/collider overlaps. Do not include the Ground/Terrain layer.")]
    public LayerMask blockingObjectMask = 0;
    [Min(1)] public int maxPlacementAttemptsPerObject = 55;
    [Min(1)] public int safetyMaximumObjects = 2000;

    [Header("Ocean / Island Protection")]
    [Tooltip("Reject land decor on terrain below a UniversalWaterBody ocean surface, even if the shared coordinator ignores ocean rectangles.")]
    public bool preventSubmergedOceanDecor = true;
    [Tooltip("Minimum vertical clearance above the still ocean surface, in world units.")]
    [Min(0f)] public float oceanMinimumDryHeight = .35f;
    [Tooltip("Check eight points around each decor footprint on Terrain, in addition to its center.")]
    public bool checkOceanFootprintEdges = true;

    [Header("Permanent Landmarks")]
    [Tooltip("Collect all PermanentGodStatueClearing components in the current scene. No statue prefab will ever be generated or deleted.")]
    public bool protectPermanentStatues = true;

    [Header("Seeds")]
    [Tooltip("Generate every enabled group in Edit Mode, regardless of its old Placement Mode. Prevents duplicate runtime scenery.")]
    public bool generateAllDecorInEditor = true;
    [Tooltip("Reroll all enabled groups every time Generate All Decor is selected. Disable to reproduce Editor Seed.")]
    public bool randomizeEditorSeedEveryGeneration = true;
    public int editorSeed = 12345;
    [Tooltip("If a cluster runs out of room, try other valid positions instead of silently underfilling it.")]
    public bool allowClusterFallback = true;
    public bool generateRuntimeCosmeticsOnStart = true;
    public bool newRuntimeSeedEveryPlay = true;
    public int fixedRuntimeSeed = 54321;
    public bool printPlacementSummary = true;

    [Header("Generated Roots (read only; do not place your own scene objects here)")]
    [SerializeField] private Transform editorGeneratedRoot;
    [SerializeField] private Transform runtimeGeneratedRoot;

    private const string EditorRootName = "_GeneratedDecor_EditorLayout";
    private const string RuntimeRootName = "_GeneratedDecor_RuntimeDetails";

    private readonly List<Placed> used = new List<Placed>();
    private readonly List<UniversalDecorZone> zones = new List<UniversalDecorZone>();
    private readonly List<Vector3> fixedSourcePositions = new List<Vector3>();
    private readonly List<PermanentGodStatueClearing> permanentStatues = new List<PermanentGodStatueClearing>();
    private readonly Dictionary<UniversalDecorPrefabOption, List<Vector3>> meshCorners = new Dictionary<UniversalDecorPrefabOption, List<Vector3>>();
    private readonly HashSet<string> loggedWarnings = new HashSet<string>();
    [Header("Shared Placement (optional scene reference)")]
    [Tooltip("Assign WorldPlacementCoordinator from Systems/WorldPlacement. Auto-find if empty.")]
    public WorldPlacementCoordinator placementCoordinator;

    private readonly List<UniversalWaterBody> placementOceans = new List<UniversalWaterBody>();
    private System.Random rng;

    private struct Placed
    {
        public Vector3 point;
        public float radius;
        public Placed(Vector3 p, float r) { point = p; radius = r; }
    }

    private void Start()
    {
        if (!generateAllDecorInEditor && generateRuntimeCosmeticsOnStart)
            GenerateRuntimeDetails();
    }

    [ContextMenu("GENERATE: All Decor In Editor")]
    public void GenerateAllEditorLayout()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[DECOR] Exit Play Mode before generating all scenery.", this);
            return;
        }
        if (!Validate()) return;
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Enable all-editor decor generation");
#endif
        generateAllDecorInEditor = true;
        GenerateEditorLayout();
    }

    [ContextMenu("GENERATE: Editor Layout (Use Current Settings)")]
    public void GenerateEditorLayout()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[DECOR] Exit Play Mode before rebuilding permanent scenery.", this);
            return;
        }
        if (!Validate()) return;
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Change decor generation seed");
#endif
        if (randomizeEditorSeedEveryGeneration)
        {
            int newSeed;
            do { newSeed = Guid.NewGuid().GetHashCode(); } while (newSeed == editorSeed);
            editorSeed = newSeed;
        }
        ClearEditorLayout();
        if (generateAllDecorInEditor)
            DestroyGeneratedRoot(ref runtimeGeneratedRoot, RuntimeRootName);
        Physics.SyncTransforms();
        editorGeneratedRoot = CreateRoot(EditorRootName);
        Debug.Log($"[DECOR] Generating profile '{profile.name}', seed {editorSeed}, all groups={generateAllDecorInEditor}", this);
        Prepare(editorSeed, false);
        int placed = GenerateGroups(UniversalDecorPlacementMode.EditorStatic, editorGeneratedRoot, generateAllDecorInEditor);
        Debug.Log("[DECOR] Editor layout created: " + placed + " objects; seed " + editorSeed + ". Save scene, then rebake NavMesh.", this);
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    [ContextMenu("CLEAR: Generated Editor Decor")]
    public void ClearEditorLayout()
    {
        if (Application.isPlaying) return;
        DestroyGeneratedRoot(ref editorGeneratedRoot, EditorRootName);
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    [ContextMenu("GENERATE: Runtime Details (Play Mode)")]
    public void GenerateRuntimeDetails()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[DECOR] Runtime detail rerolls happen during Play Mode. Use Generate All Decor In Editor for the complete layout.", this);
            return;
        }
        if (generateAllDecorInEditor)
        {
            Debug.Log("[DECOR] All groups are baked in Edit Mode. Runtime generation is disabled to avoid duplicates.", this);
            return;
        }
        if (!Validate()) return;
        DestroyGeneratedRoot(ref runtimeGeneratedRoot, RuntimeRootName);
        runtimeGeneratedRoot = CreateRoot(RuntimeRootName);
        int seed = newRuntimeSeedEveryPlay ? unchecked(Environment.TickCount ^ fixedRuntimeSeed) : fixedRuntimeSeed;
        Prepare(seed, true);
        int count = GenerateGroups(UniversalDecorPlacementMode.RuntimeCosmetic, runtimeGeneratedRoot);
        if (printPlacementSummary) Debug.Log("[DECOR] Runtime details: " + count + " objects; seed " + seed, this);
    }

    private bool Validate()
    {
        if (profile == null || profile.groups == null)
        {
            Debug.LogError("[DECOR] Assign a UniversalDecorProfile asset.", this);
            return false;
        }
        if (surfaceMode == SurfaceMode.UnityTerrain)
        {
            if (targetTerrain == null) targetTerrain = Terrain.activeTerrain;
            if (targetTerrain == null || targetTerrain.terrainData == null)
            {
                Debug.LogError("[DECOR] Assign your Forest Terrain or choose PhysicsGround.", this);
                return false;
            }
        }
        return true;
    }

    private void Prepare(int seed, bool includeEditorFootprints)
    {
        if (placementCoordinator == null)
        {
            foreach (WorldPlacementCoordinator candidate in FindObjectsByType<WorldPlacementCoordinator>(FindObjectsSortMode.None))
                if (candidate != null && candidate.gameObject.scene == gameObject.scene)
                { placementCoordinator = candidate; break; }
        }
        rng = new System.Random(seed);
        used.Clear();
        zones.Clear();
        fixedSourcePositions.Clear();
        permanentStatues.Clear();
        loggedWarnings.Clear();
        meshCorners.Clear();
        if (protectPermanentStatues)
        {
            foreach (PermanentGodStatueClearing landmark in
                     FindObjectsByType<PermanentGodStatueClearing>(FindObjectsSortMode.None))
            {
                if (landmark == null || landmark.gameObject.scene != gameObject.scene ||
                    !landmark.isActiveAndEnabled) continue;

                // Recenter only when an editor generation is explicitly requested.
                // Never reposition during Play Mode, since GodStatueVisual may shake the statue.
                if (!Application.isPlaying && landmark.centerWhenGeneratingEditorDecor)
                    landmark.CenterOnTerrain();

                permanentStatues.Add(landmark);
            }
        }
        Physics.SyncTransforms();
        if (placementCoordinator != null) placementCoordinator.RefreshCache();
        placementOceans.Clear();
        if (preventSubmergedOceanDecor)
        {
            foreach (UniversalWaterBody water in FindObjectsByType<UniversalWaterBody>(FindObjectsSortMode.None))
            {
                if (water != null && water.gameObject.scene == gameObject.scene &&
                    water.isActiveAndEnabled && water.shape == UniversalWaterBody.WaterShape.Ocean)
                    placementOceans.Add(water);
            }
            if (printPlacementSummary && placementOceans.Count > 0)
            {
                foreach (UniversalWaterBody ocean in placementOceans)
                    Debug.Log($"[DECOR] Ocean guard: {ocean.name}, surface Y={ocean.transform.TransformPoint(Vector3.up * ocean.surfaceHeightOffset).y:F2}, minimum dry height={oceanMinimumDryHeight:F2}.", this);
            }
        }
        foreach (UniversalDecorZone zone in FindObjectsByType<UniversalDecorZone>(FindObjectsSortMode.None))
            if (zone != null && zone.gameObject.scene == gameObject.scene) zones.Add(zone);
        foreach (ElementSource source in FindObjectsByType<ElementSource>(FindObjectsSortMode.None))
            if (source != null && source.gameObject.scene == gameObject.scene)
                fixedSourcePositions.Add(source.transform.position);
        if (includeEditorFootprints)
        {
            Transform root = FindRoot(EditorRootName);
            if (root != null)
                foreach (DecorGeneratedFootprint item in root.GetComponentsInChildren<DecorGeneratedFootprint>(true))
                    if (item != null) used.Add(new Placed(item.transform.position, item.radius));
        }
    }

    private int GenerateGroups(UniversalDecorPlacementMode mode, Transform parent, bool includeAllGroups = false)
    {
        if (parent == null || profile == null || profile.groups == null) return 0;
        int total = 0;
        foreach (UniversalDecorGroup group in profile.groups)
        {
            if (group == null || !group.enabled) continue;
            // Functional sources always exist in Edit Mode, even if an older asset
            // still has RuntimeCosmetic selected. No runtime source registration race.
            UniversalDecorPlacementMode groupMode = group.IsSource
                ? UniversalDecorPlacementMode.EditorStatic : group.placementMode;
            if (!includeAllGroups && groupMode != mode) continue;
            if (group.count <= 0)
            {
                if (printPlacementSummary) Debug.Log($"[DECOR] {group.groupName}: 0/0 (count is zero).", this);
                continue;
            }
            if (!group.IsSource && (group.elementalTouchChance > 0f || group.kind == UniversalDecorKind.AmbientElemental))
                WarnOnce(group.groupName, "Legacy touch settings are ignored. Choose Elemental Source for genuine resources.");
            List<UniversalDecorPrefabOption> valid = new List<UniversalDecorPrefabOption>();
            if (group.prefabs == null) { WarnOnce(group.groupName, "No prefab list; requested " + group.count); continue; }
            foreach (UniversalDecorPrefabOption option in group.prefabs)
            {
                if (option == null || option.prefab == null || option.weight <= 0) continue;
                ElementSource[] sources = option.prefab.GetComponentsInChildren<ElementSource>(true);
                if (!option.prefab.activeSelf)
                {
                    WarnOnce(group.groupName, "Inactive prefab: " + option.prefab.name);
                    continue;
                }
                if (option.prefab.GetComponentInChildren<ElementalDecorTouch>(true) != null ||
                    option.prefab.GetComponentInChildren<ElementalAmbientProp>(true) != null)
                {
                    WarnOnce(group.groupName, "Legacy elemental component on " + option.prefab.name + ". Use its plain visual prefab instead.");
                    continue;
                }
                if (!group.IsSource && sources.Length > 0)
                {
                    WarnOnce(group.groupName, "Normal scenery cannot contain ElementSource: " + option.prefab.name);
                    continue;
                }
                if (group.IsCounterfeit)
                {
                    if (sources.Length > 1)
                    {
                        WarnOnce(group.groupName, "Counterfeit groups need a plain model or a single-source prefab: " + option.prefab.name);
                        continue;
                    }
                    bool alreadyFake = sources.Length == 1 && sources[0].GetComponent<DionysusFakeSource>() != null;
                    if (!alreadyFake && !HasValidCounterfeitTemplate())
                    {
                        WarnOnce(group.groupName, "Assign one configured Counterfeit Template prefab component on the profile before generating counterfeits.");
                        continue;
                    }
                }
                if (group.IsSource && sources.Length == 0)
                {
                    if (group.touchElement == null)
                    {
                        WarnOnce(group.groupName, "Assign an ElementData asset in Element before generating " + option.prefab.name);
                        continue;
                    }
                    if (group.elementalParticlePrefab == null && group.touchElement.loopingAuraPrefab == null)
                    {
                        WarnOnce(group.groupName, "Assign a visible Particle Prefab (or an ElementData looping aura) for " + option.prefab.name);
                        continue;
                    }
                }
                if (group.IsSource && sources.Length > 0)
                    WarnOnce(group.groupName, "Existing ElementSource prefab keeps its own source settings: " + option.prefab.name);
                valid.Add(option);
            }
            if (valid.Count == 0)
            {
                Debug.LogWarning("[DECOR] Group '" + group.groupName + "': placed 0/" + group.count + " requested (no usable prefab options).", this);
                continue;
            }
            List<UniversalDecorZone> allowedZones = new List<UniversalDecorZone>();
            if (!string.IsNullOrWhiteSpace(group.allowedZoneId))
            {
                foreach (UniversalDecorZone zone in zones)
                    if (!zone.blockAllDecoration && zone.zoneId == group.allowedZoneId) allowedZones.Add(zone);
                if (allowedZones.Count == 0)
                {
                    Debug.LogWarning("[DECOR] " + group.groupName + ": placed 0/" + group.count + " requested; no allowed zone found with ID '" + group.allowedZoneId + "'", this);
                    continue;
                }
            }
            List<Vector3> clusters = new List<Vector3>();
            if (group.useClusters)
                for (int k = 0; k < Mathf.Max(1, group.clusterCount); k++)
                    clusters.Add(RandomXZ(allowedZones));

            int completed = 0;
            int requested = Mathf.Max(0, group.count);
            int wanted = Mathf.Min(requested, Mathf.Max(0, safetyMaximumObjects - total));
            int surfaceRejected = 0, slopeRejected = 0, spacingRejected = 0, waterRejected = 0, oceanRejected = 0;
            int attempts = Mathf.Max(1, maxPlacementAttemptsPerObject);
            for (int i = 0; i < wanted; i++)
            {
                for (int attempt = 0; attempt < attempts; attempt++)
                {
                    UniversalDecorPrefabOption chosen = WeightedChoice(valid);
                    float scale = Mathf.Lerp(chosen.uniformScale.x, chosen.uniformScale.y, (float)rng.NextDouble());
                    scale = Mathf.Max(.05f, scale);
                    bool tryCluster = group.useClusters && clusters.Count > 0 &&
                        (!allowClusterFallback || attempt < Mathf.CeilToInt(attempts * .6f));
                    Vector3 point = tryCluster ? ClusterCandidate(clusters, group.clusterRadius) : RandomXZ(allowedZones);
                    if (!InAllowedZones(point, allowedZones) || !TrySurface(point, out Vector3 groundPoint, out Vector3 normal)) { surfaceRejected++; continue; }
                    if (Vector3.Angle(normal, Vector3.up) > group.maximumSlopeDegrees) { slopeRejected++; continue; }
                    float yaw = chosen.randomYaw ? (float)rng.NextDouble() * 360f : 0f;
                    Quaternion rotation = (chosen.alignToSlope ? Quaternion.FromToRotation(Vector3.up, normal) : Quaternion.identity)
                        * Quaternion.Euler(0f, yaw, 0f) * chosen.prefab.transform.rotation;
                    float footprint = CalculateFootprint(chosen, group, rotation, scale);
                    float reserved = footprint + Mathf.Max(0f, group.extraSpacing);
                    if (!IsDryAboveOcean(groundPoint, footprint, group, chosen.verticalOffset)) { oceanRejected++; continue; }
                    if (IsBlocked(groundPoint, reserved)) { spacingRejected++; continue; }
                    if (placementCoordinator != null &&
                        !placementCoordinator.CanPlaceDecor(groundPoint, reserved,
                            group.waterPlacement, group.extraWaterClearance,
                            group.shorelineMinDistance, group.shorelineMaxDistance)) { waterRejected++; continue; }
                    GameObject spawned = Spawn(chosen, group, groundPoint, rotation, scale, reserved, parent);
                    if (spawned == null) continue;
                    used.Add(new Placed(groundPoint, reserved));
                    completed++;
                    total++;
                    break;
                }

            }
            if (completed < requested)
                Debug.LogWarning($"[DECOR] {group.groupName}: placed {completed}/{requested} requested. " +
                    $"Safety-cap allowance={wanted}; rejected attempts: ground/zone={surfaceRejected}, slope={slopeRejected}, " +
                    $"spacing/obstacles/clearings={spacingRejected}, water={waterRejected}, ocean/submerged={oceanRejected}. " +
                    "Try more attempts, fewer objects, wider zones, or smaller accurate footprints; raise the safety cap only if needed.", this);
            else if (printPlacementSummary)
                Debug.Log($"[DECOR] {group.groupName}: placed {completed}/{requested} requested ({mode}); ocean/submerged rejected={oceanRejected}.", this);
        }
        return total;
    }

    // The ocean is a visual plane, not a terrain hole or collider. Use the
    // same local rectangle and world-space water level as UniversalWaterBody.
    // This deliberately does NOT change the shared pond/river placement rules.
    private bool IsDryAboveOcean(Vector3 groundPoint, float footprint,
                                 UniversalDecorGroup group, float verticalOffset)
    {
        if (!preventSubmergedOceanDecor || placementOceans.Count == 0) return true;
        float sink = Mathf.Min(0f, verticalOffset);
        if (IsOceanSubmerged(groundPoint + Vector3.up * sink)) return false;
        if (!checkOceanFootprintEdges || surfaceMode != SurfaceMode.UnityTerrain) return true;

        float radius = Mathf.Max(.1f, footprint);
        if (group.waterPlacement == UniversalDecorWaterPlacement.AvoidWater)
            radius += Mathf.Max(0f, group.extraWaterClearance);
        // Sample actual terrain heights, not the center height, to catch
        // shoreline slopes. The footprint may be intentionally reduced for trees.
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            Vector3 sample = groundPoint + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            if (!TrySurface(sample, out Vector3 edgeGround, out _)) return false;
            if (IsOceanSubmerged(edgeGround + Vector3.up * sink)) return false;
        }
        return true;
    }

    private bool IsOceanSubmerged(Vector3 groundPoint)
    {
        foreach (UniversalWaterBody ocean in placementOceans)
        {
            if (ocean == null) continue;
            Vector3 local = ocean.transform.InverseTransformPoint(groundPoint);
            if (Mathf.Abs(local.x) > Mathf.Max(1f, ocean.oceanSize.x) * .5f ||
                Mathf.Abs(local.z) > Mathf.Max(1f, ocean.oceanSize.y) * .5f) continue;
            float surfaceY = ocean.transform.TransformPoint(new Vector3(local.x, ocean.surfaceHeightOffset, local.z)).y;
            if (groundPoint.y <= surfaceY + Mathf.Max(0f, oceanMinimumDryHeight)) return true;
        }
        return false;
    }

    // Measure the corners of real renderer bounds once per prefab option.
    // The candidate rotation and scale are then applied before the spacing check.
    private List<Vector3> GetMeshCorners(UniversalDecorPrefabOption option)
    {
        if (meshCorners.TryGetValue(option, out List<Vector3> cached)) return cached;
        var corners = new List<Vector3>();
        Transform root = option.prefab.transform;
        foreach (Renderer renderer in option.prefab.GetComponentsInChildren<Renderer>(true))
        {
            if (!IsPhysicalRenderer(renderer, root)) continue;
            Bounds bounds = renderer.localBounds;
            Matrix4x4 relative = root.worldToLocalMatrix * renderer.localToWorldMatrix;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 local = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
                        corners.Add(Vector3.Scale(relative.MultiplyPoint3x4(local), root.localScale));
                    }
        }
        meshCorners[option] = corners;
        return corners;
    }

    private static bool IsPhysicalRenderer(Renderer renderer, Transform root)
    {
        if (renderer == null || !renderer.enabled ||
            !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) return false;
        Transform cursor = renderer.transform;
        while (cursor != null && cursor != root)
        {
            if (!cursor.gameObject.activeSelf) return false;
            cursor = cursor.parent;
        }
        return true;
    }

    private float CalculateFootprint(UniversalDecorPrefabOption option, UniversalDecorGroup group,
        Quaternion rotation, float scale)
    {
        float radius = Mathf.Max(.1f, option.footprintRadius * scale);
        if (group.automaticFootprint)
        {
            var corners = GetMeshCorners(option);
            if (corners.Count > 0)
            {
                float maxSquared = 0f;
                foreach (Vector3 corner in corners)
                {
                    Vector3 v = rotation * (corner * scale);
                    maxSquared = Mathf.Max(maxSquared, v.x * v.x + v.z * v.z);
                }
                radius = Mathf.Sqrt(maxSquared);
            }
        }
        return Mathf.Max(.1f, radius * Mathf.Max(.1f, group.footprintMultiplier));
    }

    private GameObject Spawn(UniversalDecorPrefabOption option, UniversalDecorGroup group,
                             Vector3 point, Quaternion rotation, float scale, float reservedRadius, Transform parent)
    {
        // An unscaled placement root keeps the model, collection trigger and aura independent.
        // This also keeps the shared placement marker centered on the original ground point.
        GameObject placement = new GameObject("Decor_" + group.groupName + "_" + option.prefab.name);
        placement.transform.SetParent(parent, false);
        placement.transform.position = point;
        placement.transform.rotation = Quaternion.identity;
        SetWorldScale(placement.transform, 1f);
        GameObject obj;
#if UNITY_EDITOR
        if (!Application.isPlaying && UnityEditor.PrefabUtility.IsPartOfPrefabAsset(option.prefab))
            obj = UnityEditor.PrefabUtility.InstantiatePrefab(option.prefab, placement.transform) as GameObject;
        else
#endif
        obj = Instantiate(option.prefab, placement.transform);
        if (obj == null)
        {
            if (Application.isPlaying) Destroy(placement); else DestroyImmediate(placement);
            return null;
        }
        obj.transform.position = point + Vector3.up * option.verticalOffset;
        obj.transform.rotation = rotation;
        obj.transform.localScale = option.prefab.transform.localScale * scale;
        if (group.snapBottomToGround)
            SnapBottomToGround(obj, point.y + option.verticalOffset);

        DecorGeneratedFootprint footprint = placement.AddComponent<DecorGeneratedFootprint>();
        footprint.radius = reservedRadius;
        footprint.kind = group.IsCounterfeit ? UniversalDecorKind.CounterfeitSource :
            group.IsSource ? UniversalDecorKind.FunctionalElementSource : UniversalDecorKind.NormalScenery;
        // Remove duplicate marker components inherited from a template, on this copy only.
        foreach (DecorGeneratedFootprint old in obj.GetComponentsInChildren<DecorGeneratedFootprint>(true))
        {
            if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
        }
        if (group.IsSource)
        {
            ElementSource[] existing = obj.GetComponentsInChildren<ElementSource>(true);
            if (existing.Length == 0)
                CreateFunctionalSource(placement, obj, group, point);
            else if (existing.Length == 1)
                BindSourceModelVisuals(existing[0], obj);
            else WarnOnce(group.groupName, "Multi-source prefab needs separate Persistent Renderers and embedded effect assignments for each source: " + option.prefab.name);
            if (group.IsCounterfeit)
            {
                var generatedSource = placement.GetComponentInChildren<ElementSource>(true);
                if (!ConfigureCounterfeit(generatedSource, group))
                {
                    // Never leave an ordinary collectible behind when a counterfeit fails setup.
                    if (Application.isPlaying) Destroy(placement); else DestroyImmediate(placement);
                    return null;
                }
            }
        }
        return placement;
    }

    // Inspect the baked layout without changing placement, source settings or the profile.
    [ContextMenu("DEBUG: Audit and Fix Counterfeit Labels")]
    public void AuditAndFixCounterfeitLabels()
    {
        Transform root = FindRoot(EditorRootName);
        if (root == null)
        {
            Debug.LogWarning("[COUNTERFEIT AUDIT] No generated editor layout found.", this);
            return;
        }
        int real = 0, fakeCount = 0, fixedLabels = 0, issues = 0;
        foreach (var marker in root.GetComponentsInChildren<DecorGeneratedFootprint>(true))
        {
            if (marker == null) continue;
            var sources = marker.GetComponentsInChildren<ElementSource>(true);
            int marked = 0;
            foreach (var source in sources)
            {
                if (source == null) continue;
                var fake = source.GetComponent<DionysusFakeSource>();
                if (fake == null) { real++; continue; }
                marked++;
                fakeCount++;
                if (!fake.enabled || !source.enabled || !source.gameObject.activeInHierarchy ||
                    source.countsForWrath || source.startingCharges != 1)
                {
                    issues++;
                    Debug.LogWarning("[COUNTERFEIT AUDIT] Check enabled state, one charge and Counts For Wrath OFF: " + marker.name, source);
                }
            }
            // Only correct labels on objects whose actual fake component proves their identity.
            if (sources.Length == 1 && marked == 1 && marker.kind != UniversalDecorKind.CounterfeitSource)
            {
                if (!Application.isPlaying)
                {
#if UNITY_EDITOR
                    UnityEditor.Undo.RecordObject(marker, "Correct counterfeit label");
                    marker.kind = UniversalDecorKind.CounterfeitSource;
                    UnityEditor.EditorUtility.SetDirty(marker);
                    UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                    fixedLabels++;
#endif
                }
                else Debug.Log("[COUNTERFEIT AUDIT] Fake behavior present; old label on " + marker.name, marker);
            }
            // Match exact generated names using the current profile, not a guessed Fake prefix.
            bool expectedFake = false, expectedOther = false;
            if (profile != null && profile.groups != null)
                foreach (var group in profile.groups)
                {
                    if (group == null || !group.enabled || group.prefabs == null) continue;
                    foreach (var option in group.prefabs)
                    {
                        if (option == null || option.prefab == null) continue;
                        if (marker.name != "Decor_" + group.groupName + "_" + option.prefab.name) continue;
                        if (group.IsCounterfeit) expectedFake = true; else expectedOther = true;
                    }
                }
            if ((marker.kind == UniversalDecorKind.CounterfeitSource || (expectedFake && !expectedOther)) &&
                (sources.Length != 1 || marked != 1))
            {
                issues++;
                Debug.LogWarning("[COUNTERFEIT AUDIT] Expected one source with DionysusFakeSource, found " +
                    sources.Length + " source(s) and " + marked + " fake marker(s): " + marker.name +
                    ". Check the profile template and regenerate if needed.", marker);
            }
        }
#if UNITY_EDITOR
        if (!Application.isPlaying && fixedLabels > 0)
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        Debug.Log("[COUNTERFEIT AUDIT] Real source components=" + real + ", fake source components=" + fakeCount +
            ", labels corrected=" + fixedLabels + ", issues=" + issues +
            ". Existing locations, effects and charges were not changed.", this);
    }

    private bool HasValidCounterfeitTemplate()
    {
#if UNITY_EDITOR
        return profile != null && profile.counterfeitTemplate != null &&
            UnityEditor.EditorUtility.IsPersistent(profile.counterfeitTemplate);
#else
        return false; // source groups are editor-generated, never runtime cosmetics
#endif
    }

    private bool ConfigureCounterfeit(ElementSource source, UniversalDecorGroup group)
    {
        if (source == null) return false;
#if UNITY_EDITOR
        if (Application.isPlaying) return false;
        var fake = source.GetComponent<DionysusFakeSource>();
        if (fake == null)
        {
            if (!HasValidCounterfeitTemplate()) return false;
            fake = source.gameObject.AddComponent<DionysusFakeSource>();
        }
        if (HasValidCounterfeitTemplate())
        {
            var template = profile.counterfeitTemplate;
            // Copy only Unity-serialized managed fields, not the template object's identity.
            UnityEditor.EditorUtility.CopySerializedManagedFieldsOnly(template, fake);
            // A serialized source reference must point at this new source, not the template.
            // Other asset references (effect data, prefabs, audio) stay intact.
            var serialized = new UnityEditor.SerializedObject(fake);
            var property = serialized.GetIterator();
            var templateSource = template.GetComponent<ElementSource>();
            while (property.Next(true))
            {
                if (property.propertyType != UnityEditor.SerializedPropertyType.ObjectReference ||
                    property.propertyPath.StartsWith("m_", StringComparison.Ordinal)) continue;
                UnityEngine.Object value = property.objectReferenceValue;
                if (value == null) continue;
                if (value == template) property.objectReferenceValue = fake;
                else if (templateSource != null && value == templateSource) property.objectReferenceValue = source;
                else if (value == template.gameObject) property.objectReferenceValue = source.gameObject;
                else if (value == template.transform) property.objectReferenceValue = source.transform;
                else if (value is Component component && component.transform.root == template.transform.root)
                {
                    // Do not copy references to a template's visual hierarchy.
                    property.objectReferenceValue = null;
                    WarnOnce(group.groupName, "Counterfeit template contains a local component reference (" + property.propertyPath + "). Use a self-contained penalty template.");
                }
                else if (value is GameObject go && go.transform.root == template.transform.root)
                {
                    property.objectReferenceValue = null;
                    WarnOnce(group.groupName, "Counterfeit template contains a local object reference (" + property.propertyPath + "). Use a self-contained penalty template.");
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        fake.enabled = true;
        // One use means a spent counterfeit never becomes a harmless multi-charge pickup.
        source.startingCharges = 1;
        source.countsForWrath = false;
        UnityEditor.EditorUtility.SetDirty(fake);
        UnityEditor.EditorUtility.SetDirty(source);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(fake);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(source);
        return true;
#else
        return false;
#endif
    }

    private static void SetWorldScale(Transform transform, float size)
    {
        Vector3 p = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(size / Mathf.Max(.0001f, Mathf.Abs(p.x)),
            size / Mathf.Max(.0001f, Mathf.Abs(p.y)), size / Mathf.Max(.0001f, Mathf.Abs(p.z)));
    }

    private static void SnapBottomToGround(GameObject obj, float groundY)
    {
        float minY = float.PositiveInfinity;
        foreach (Renderer renderer in obj.GetComponentsInChildren<Renderer>(true))
            if (IsPhysicalRenderer(renderer, obj.transform)) minY = Mathf.Min(minY, renderer.bounds.min.y);
        if (!float.IsInfinity(minY)) obj.transform.position += Vector3.up * (groundY - minY);
    }

    private void CreateFunctionalSource(GameObject placement, GameObject model, UniversalDecorGroup group, Vector3 point)
    {
        // Only called during editor generation. All fields are serialized before Awake runs.
        if (group.disableEmbeddedSourceEffects)
        {
            foreach (ParticleSystem ps in model.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main; main.playOnAwake = false;
                var emission = ps.emission; emission.enabled = false;
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
                if (renderer != null) renderer.enabled = false;
            }
            foreach (Light light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
        }
        if (group.sourcePassThrough)
        {
            foreach (Collider col in model.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (Rigidbody rb in model.GetComponentsInChildren<Rigidbody>(true))
            { rb.isKinematic = true; rb.useGravity = false; }
        }
        GameObject triggerObject = new GameObject("Source_" + group.touchElement.name);
        triggerObject.transform.SetParent(placement.transform, false);
        triggerObject.transform.position = point + Vector3.up * group.touchHeight;
        SetWorldScale(triggerObject.transform, 1f);
        SphereCollider trigger = triggerObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = Mathf.Max(.1f, group.touchRadius);

        GameObject effects = new GameObject("SourceEffectsAnchor");
        effects.transform.SetParent(placement.transform, false);
        effects.transform.position = point + Vector3.up * group.elementalParticleHeight;
        SetWorldScale(effects.transform, Mathf.Max(.1f, group.elementalParticleScale));

        ElementSource source = triggerObject.AddComponent<ElementSource>();
        source.grantsElement = group.touchElement;
        source.startingCharges = Mathf.Max(1, group.touchMaxGrants);
        source.absorbCooldown = Mathf.Max(0f, group.touchReuseSeconds);
        source.countsForWrath = group.sourceCountsForWrath;
        source.requiresWeather = group.sourceRequiresWeather;
        source.onlyDuring = group.sourceRequiredWeather;
        // Fire always extinguishes in rain, snow and storm for auto-generated sources.
        source.extinguishedByRainOrSnow = group.extinguishDuringWetWeather || group.touchElement.id == ElementId.Fire;
        source.effectsAnchor = effects.transform;
        source.defaultAuraPrefab = group.elementalParticlePrefab;
        source.unavailableEffectPrefab = group.unavailableEffectPrefab;
        source.forceHierarchyParticleScaling = true;
        source.tintWhenDepleted = true;
        source.tintAllPersistentRenderersOnDepletion = true;
        source.depletedColor = Color.black;
        var meshes = new List<Renderer>();
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            if (IsPhysicalRenderer(renderer, model.transform)) meshes.Add(renderer);
        source.persistentRenderers = meshes.ToArray();
        source.tintRenderer = null; // keep original material colors while available
        BindSourceModelVisuals(source, model);
    }

    // Bind the whole model and its embedded effects for single-source prefabs.
    // Multiple independent sources retain their own explicit visual assignments.
    private static void BindSourceModelVisuals(ElementSource source, GameObject model)
    {
        if (source == null) return;
        source.tintWhenDepleted = true;
        source.tintAllPersistentRenderersOnDepletion = true;
        source.depletedColor = Color.black;
        var meshes = new List<Renderer>();
        if (source.persistentRenderers != null) meshes.AddRange(source.persistentRenderers);
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            if (IsPhysicalRenderer(renderer, model.transform) && !meshes.Contains(renderer)) meshes.Add(renderer);
        source.persistentRenderers = meshes.ToArray();
        var particles = new List<ParticleSystem>();
        if (source.embeddedFireParticles != null) particles.AddRange(source.embeddedFireParticles);
        foreach (var ps in model.GetComponentsInChildren<ParticleSystem>(true))
            if (!particles.Contains(ps)) particles.Add(ps);
        source.embeddedFireParticles = particles.ToArray();
        var lights = new List<Light>();
        if (source.embeddedFireLights != null) lights.AddRange(source.embeddedFireLights);
        foreach (var light in model.GetComponentsInChildren<Light>(true))
            if (!lights.Contains(light)) lights.Add(light);
        source.embeddedFireLights = lights.ToArray();
    }

    private void WarnOnce(string groupName, string issue)
    {
        if (loggedWarnings.Add(groupName + ":" + issue))
            Debug.LogWarning("[DECOR] " + groupName + ": " + issue, this);
    }

    [ContextMenu("DEBUG: Check Profile and Placement Setup")]
    public void DebugCheckSetup()
    {
        if (!Validate()) return;
        if (surfaceMode == SurfaceMode.UnityTerrain)
        {
            Vector3 terrainSize = targetTerrain.terrainData.size;
            Debug.Log("[DECOR CHECK] Terrain: " + targetTerrain.name +
                      ", size: " + terrainSize +
                      ", origin: " + targetTerrain.transform.position, this);
        }
        else
        {
            Debug.Log("[DECOR CHECK] Physics area half-extents: " + physicsAreaHalfExtents, this);
        }
        if (protectPermanentStatues)
        {
            foreach (PermanentGodStatueClearing statue in
                     FindObjectsByType<PermanentGodStatueClearing>(FindObjectsSortMode.None))
                if (statue != null && statue.gameObject.scene == gameObject.scene)
                    Debug.Log("[DECOR CHECK] Permanent statue: " + statue.name +
                              ", position=" + statue.transform.position +
                              ", clearing radius=" + statue.clearanceRadius, statue);
        }
        if (profile.groups == null) return;
        foreach (UniversalDecorGroup group in profile.groups)
        {
            if (group == null || !group.enabled) continue;
            int valid = 0;
            if (group.prefabs != null)
            {
                foreach (UniversalDecorPrefabOption option in group.prefabs)
                    if (option != null && option.prefab != null && option.weight > 0)
                        valid++;
            }
            Debug.Log("[DECOR CHECK] " + group.groupName + ": Count=" + group.count +
                ", Placement=" + (generateAllDecorInEditor || group.IsSource ? UniversalDecorPlacementMode.EditorStatic : group.placementMode) +
                ", ValidPrefabOptions=" + valid +
                ", Kind=" + (group.IsCounterfeit ? "Counterfeit Source" : group.IsSource ? "Elemental Source" : "Normal Scenery") +
                ", WaterPlacement=" + group.waterPlacement, this);
        }
    }

    private bool IsBlocked(Vector3 point, float footprint)
    {
        Vector3 center = areaCenter != null ? areaCenter.position : transform.position;
        if (surfaceMode == SurfaceMode.UnityTerrain)
        {
            Vector3 p = targetTerrain.transform.position;
            Vector3 s = targetTerrain.terrainData.size;
            if (point.x < p.x + borderPadding + footprint || point.x > p.x + s.x - borderPadding - footprint ||
                point.z < p.z + borderPadding + footprint || point.z > p.z + s.z - borderPadding - footprint)
                return true;
        }
        else
        {
            if (Mathf.Abs(point.x - center.x) > physicsAreaHalfExtents.x - borderPadding - footprint ||
                Mathf.Abs(point.z - center.z) > physicsAreaHalfExtents.y - borderPadding - footprint)
                return true;
        }
        if (playerSpawn != null && HorizontalDistance(point, playerSpawn.position) < playerSpawnClearance + footprint) return true;
        // Protect the god statue's whole movement/clearing area, accounting for the
        // footprint of the generated tree, rock, bush, or elemental decor as well.
        foreach (PermanentGodStatueClearing statue in permanentStatues)
            if (statue != null && HorizontalDistance(point, statue.transform.position)
                < statue.clearanceRadius + footprint) return true;
        foreach (Vector3 sourcePos in fixedSourcePositions)
            if (HorizontalDistance(point, sourcePos) < existingSourceClearance + footprint) return true;
        foreach (UniversalDecorZone zone in zones)
            if (zone.blockAllDecoration && zone.Contains(point, footprint)) return true;
        foreach (Placed other in used)
            if (HorizontalDistance(point, other.point) < footprint + other.radius + globalSpacing) return true;
        if (blockingObjectMask.value != 0)
        {
            Collider[] overlaps = Physics.OverlapSphere(point + Vector3.up * .75f,
                Mathf.Max(.2f, footprint), blockingObjectMask, QueryTriggerInteraction.Ignore);
            foreach (Collider other in overlaps)
                if (other != null && (targetTerrain == null || other.gameObject != targetTerrain.gameObject)) return true;
        }
        return false;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private bool TrySurface(Vector3 sample, out Vector3 hitPoint, out Vector3 normal)
    {
        hitPoint = sample;
        normal = Vector3.up;
        if (surfaceMode == SurfaceMode.UnityTerrain)
        {
            Vector3 p = targetTerrain.transform.position;
            Vector3 s = targetTerrain.terrainData.size;
            float nx = (sample.x - p.x) / s.x;
            float nz = (sample.z - p.z) / s.z;
            if (nx < 0f || nx > 1f || nz < 0f || nz > 1f) return false;
            hitPoint.y = p.y + targetTerrain.terrainData.GetInterpolatedHeight(nx, nz);
            normal = targetTerrain.terrainData.GetInterpolatedNormal(nx, nz).normalized;
            return true;
        }
        Vector3 center = areaCenter != null ? areaCenter.position : transform.position;
        Vector3 origin = new Vector3(sample.x, center.y + raycastHeight, sample.z);
        // Do not place new decorations on top of previously generated props.
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down,
            raycastHeight * 2f + 50f, groundMask, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.GetComponentInParent<DecorGeneratedFootprint>() != null) continue;
            if (hit.normal.y <= .2f) continue;
            hitPoint = hit.point;
            normal = hit.normal;
            return true;
        }
        return false;
    }

    private Vector3 RandomXZ(List<UniversalDecorZone> allowedZones)
    {
        if (allowedZones != null && allowedZones.Count > 0)
            return allowedZones[rng.Next(allowedZones.Count)].RandomPoint(rng);
        if (surfaceMode == SurfaceMode.UnityTerrain)
        {
            Vector3 p = targetTerrain.transform.position;
            Vector3 size = targetTerrain.terrainData.size;
            return new Vector3(p.x + (float)rng.NextDouble() * size.x, p.y,
                               p.z + (float)rng.NextDouble() * size.z);
        }
        Vector3 center = areaCenter != null ? areaCenter.position : transform.position;
        return center + new Vector3(((float)rng.NextDouble() * 2f - 1f) * physicsAreaHalfExtents.x, 0f,
                                    ((float)rng.NextDouble() * 2f - 1f) * physicsAreaHalfExtents.y);
    }

    private Vector3 ClusterCandidate(List<Vector3> centers, float radius)
    {
        Vector3 c = centers[rng.Next(centers.Count)];
        float theta = (float)rng.NextDouble() * Mathf.PI * 2f;
        float r = Mathf.Sqrt((float)rng.NextDouble()) * Mathf.Max(1f, radius);
        return c + new Vector3(Mathf.Cos(theta) * r, 0f, Mathf.Sin(theta) * r);
    }

    private bool InAllowedZones(Vector3 point, List<UniversalDecorZone> allowedZones)
    {
        if (allowedZones == null || allowedZones.Count == 0) return true;
        foreach (UniversalDecorZone zone in allowedZones)
            if (zone.Contains(point)) return true;
        return false;
    }

    private UniversalDecorPrefabOption WeightedChoice(List<UniversalDecorPrefabOption> options)
    {
        int total = 0;
        foreach (UniversalDecorPrefabOption item in options) total += Mathf.Max(1, item.weight);
        int result = rng.Next(total);
        foreach (UniversalDecorPrefabOption item in options)
        {
            result -= Mathf.Max(1, item.weight);
            if (result < 0) return item;
        }
        return options[options.Count - 1];
    }

    private Transform FindRoot(string rootName)
    {
        Transform candidate = transform.Find(rootName);
        return candidate != null && candidate.parent == transform ? candidate : null;
    }

    private Transform CreateRoot(string rootName)
    {
        GameObject root = new GameObject(rootName);
        root.transform.SetParent(transform, false);
        return root.transform;
    }

    private void DestroyGeneratedRoot(ref Transform cached, string expectedName)
    {
        // Remove every exact generated root, including duplicates left by older versions.
        // Never remove manually authored objects outside these reserved roots.
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform actual = transform.GetChild(i);
            if (actual.name != expectedName) continue;
            if (Application.isPlaying)
            {
                actual.gameObject.SetActive(false);
                actual.name = expectedName + "_PendingDestroy";
                Destroy(actual.gameObject);
            }
            else DestroyImmediate(actual.gameObject);
        }
        cached = null;
    }
}
