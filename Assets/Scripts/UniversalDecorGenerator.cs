using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Universal, scene-safe decoration generator. EditorStatic groups are built once
/// in Edit Mode (bake the NavMesh AFTER generating). RuntimeCosmetic groups are
/// independently rerolled each Play session. Does not edit TerrainData, existing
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

    [Header("Permanent Landmarks")]
    [Tooltip("Collect all PermanentGodStatueClearing components in the current scene. No statue prefab will ever be generated or deleted.")]
    public bool protectPermanentStatues = true;

    [Header("Seeds")]
    public int editorSeed = 12345;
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
    private readonly HashSet<string> loggedTouchWarnings = new HashSet<string>();
    [Header("Shared Placement (optional scene reference)")]
    [Tooltip("Assign WorldPlacementCoordinator from Systems/WorldPlacement. Auto-find if empty.")]
    public WorldPlacementCoordinator placementCoordinator;

    private System.Random rng;

    private struct Placed
    {
        public Vector3 point;
        public float radius;
        public Placed(Vector3 p, float r) { point = p; radius = r; }
    }

    private void Start()
    {
        if (generateRuntimeCosmeticsOnStart)
            GenerateRuntimeDetails();
    }

    [ContextMenu("GENERATE: Static Decor In Editor")]
    public void GenerateEditorLayout()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[DECOR] Exit Play Mode before rebuilding permanent scenery.", this);
            return;
        }
        if (!Validate()) return;
        ClearEditorLayout();
        editorGeneratedRoot = CreateRoot(EditorRootName);
        Prepare(editorSeed, false);
        int placed = GenerateGroups(UniversalDecorPlacementMode.EditorStatic, editorGeneratedRoot);
        if (printPlacementSummary) Debug.Log("[DECOR] Editor layout created: " + placed + " objects. Save scene, then rebake NavMesh if paths changed.", this);
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    [ContextMenu("CLEAR: Static Decor ONLY")]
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
            Debug.LogWarning("[DECOR] Runtime detail rerolls happen during Play Mode. Use Generate Static Decor in Edit Mode for trees/ruins.", this);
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
        if (profile == null)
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
        if (placementCoordinator != null) placementCoordinator.RefreshCache();
        rng = new System.Random(seed);
        used.Clear();
        zones.Clear();
        fixedSourcePositions.Clear();
        permanentStatues.Clear();
        loggedTouchWarnings.Clear();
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

    private int GenerateGroups(UniversalDecorPlacementMode mode, Transform parent)
    {
        if (parent == null || profile == null) return 0;
        int total = 0;
        foreach (UniversalDecorGroup group in profile.groups)
        {
            if (group == null || !group.enabled || group.placementMode != mode || group.count <= 0) continue;
            if (group.kind == UniversalDecorKind.FunctionalElementSource && mode != UniversalDecorPlacementMode.EditorStatic)
            {
                Debug.LogWarning("[DECOR] Functional ElementSources may only be generated in Edit Mode, before level directors count them. Skipping " + group.groupName, this);
                continue;
            }
            List<UniversalDecorPrefabOption> valid = new List<UniversalDecorPrefabOption>();
            foreach (UniversalDecorPrefabOption option in group.prefabs)
            {
                if (option == null || option.prefab == null || option.weight <= 0) continue;
                bool hasSource = option.prefab.GetComponentInChildren<ElementSource>(true) != null;
                if (group.kind == UniversalDecorKind.FunctionalElementSource && !hasSource)
                {
                    Debug.LogWarning("[DECOR] Functional source prefab lacks ElementSource: " + option.prefab.name, option.prefab);
                    continue;
                }
                if (group.kind != UniversalDecorKind.FunctionalElementSource && hasSource)
                {
                    Debug.LogWarning("[DECOR] Decorative prefab carries ElementSource and would affect God Wrath: " + option.prefab.name + ". Use a source-free decorative variant.", option.prefab);
                    continue;
                }
                valid.Add(option);
            }
            if (valid.Count == 0)
            {
                Debug.LogWarning("[DECOR] Group '" + group.groupName + "' has no usable prefab options.", this);
                continue;
            }
            List<UniversalDecorZone> allowedZones = new List<UniversalDecorZone>();
            if (!string.IsNullOrWhiteSpace(group.allowedZoneId))
            {
                foreach (UniversalDecorZone zone in zones)
                    if (!zone.blockAllDecoration && zone.zoneId == group.allowedZoneId) allowedZones.Add(zone);
                if (allowedZones.Count == 0)
                {
                    Debug.LogWarning("[DECOR] No allowed zone found with ID '" + group.allowedZoneId + "' for " + group.groupName, this);
                    continue;
                }
            }
            List<Vector3> clusters = new List<Vector3>();
            if (group.useClusters)
                for (int k = 0; k < Mathf.Max(1, group.clusterCount); k++)
                    clusters.Add(RandomXZ(allowedZones));

            int completed = 0;
            int wanted = Mathf.Min(group.count, Mathf.Max(0, safetyMaximumObjects - total));
            for (int i = 0; i < wanted; i++)
            {
                bool success = false;
                for (int attempt = 0; attempt < maxPlacementAttemptsPerObject; attempt++)
                {
                    UniversalDecorPrefabOption chosen = WeightedChoice(valid);
                    float scale = Mathf.Lerp(chosen.uniformScale.x, chosen.uniformScale.y, (float)rng.NextDouble());
                    scale = Mathf.Max(.05f, scale);
                    float footprint = Mathf.Max(.1f, chosen.footprintRadius * scale);
                    Vector3 point = group.useClusters && clusters.Count > 0
                        ? ClusterCandidate(clusters, group.clusterRadius)
                        : RandomXZ(allowedZones);
                    if (!InAllowedZones(point, allowedZones) || !TrySurface(point, out Vector3 groundPoint, out Vector3 normal)) continue;
                    if (Vector3.Angle(normal, Vector3.up) > group.maximumSlopeDegrees) continue;
                    if (IsBlocked(groundPoint, footprint + group.extraSpacing)) continue;
                    if (placementCoordinator != null &&
                        !placementCoordinator.CanPlaceDecor(groundPoint, footprint + group.extraSpacing,
                            group.waterPlacement, group.extraWaterClearance,
                            group.shorelineMinDistance, group.shorelineMaxDistance)) continue;
                    GameObject spawned = Spawn(chosen, group, groundPoint, normal, scale, parent);
                    if (spawned == null) continue;
                    used.Add(new Placed(groundPoint, footprint + group.extraSpacing));
                    success = true;
                    completed++;
                    total++;
                    break;
                }
                if (!success && i == wanted - 1)
                    Debug.LogWarning("[DECOR] '" + group.groupName + "' couldn't fit its last object. Try fewer items, smaller footprints, or wider zones.", this);
            }
            if (printPlacementSummary)
                Debug.Log("[DECOR] " + group.groupName + ": " + completed + "/" + wanted + " placed (" + mode + ")", this);
        }
        return total;
    }

    private GameObject Spawn(UniversalDecorPrefabOption option, UniversalDecorGroup group,
                             Vector3 point, Vector3 normal, float scale, Transform parent)
    {
        GameObject obj;
#if UNITY_EDITOR
        if (!Application.isPlaying && UnityEditor.PrefabUtility.IsPartOfPrefabAsset(option.prefab))
            obj = UnityEditor.PrefabUtility.InstantiatePrefab(option.prefab, parent) as GameObject;
        else
#endif
        obj = Instantiate(option.prefab, parent);
        if (obj == null) return null;
        obj.name = "Decor_" + group.groupName + "_" + option.prefab.name;
        obj.transform.position = point + Vector3.up * option.verticalOffset;
        float yaw = option.randomYaw ? (float)rng.NextDouble() * 360f : 0f;
        obj.transform.rotation = (option.alignToSlope ? Quaternion.FromToRotation(Vector3.up, normal) : Quaternion.identity)
                                 * Quaternion.Euler(0f, yaw, 0f) * option.prefab.transform.rotation;
        obj.transform.localScale = option.prefab.transform.localScale * scale;
        DecorGeneratedFootprint footprint = obj.GetComponent<DecorGeneratedFootprint>();
        if (footprint == null) footprint = obj.AddComponent<DecorGeneratedFootprint>();
        footprint.radius = Mathf.Max(.1f, option.footprintRadius * scale);
        footprint.kind = group.kind;
        if (group.kind == UniversalDecorKind.AmbientElemental)
        {
            ElementalAmbientProp ambient = obj.GetComponent<ElementalAmbientProp>();
            if (ambient == null) ambient = obj.AddComponent<ElementalAmbientProp>();
            ambient.element = group.ambientElement;
        }
        TryMakeElementalTouchVariant(obj, group);
        return obj;
    }

    // Turns a random fraction of ordinary decorations into glowing, touchable
    // elemental props. No ElementSource is created, so enemy siphoning and source
    // depletion continue to use the actual ElementSource objects in the scene.
    private void TryMakeElementalTouchVariant(GameObject obj, UniversalDecorGroup group)
    {
        if (obj == null || group.elementalTouchChance <= 0f ||
            rng.NextDouble() >= Mathf.Clamp01(group.elementalTouchChance)) return;
        if (group.touchElement == null)
        {
            WarnTouchOnce(group.groupName, "Touch Element is empty. Assign an ElementData asset.");
            return;
        }

        // Avoid invisible touch-to-transform objects. A prefab with its own
        // particles works too; otherwise supply a particle effect prefab.
        bool hasParticles = obj.GetComponentInChildren<ParticleSystem>(true) != null;
        if (!hasParticles && group.elementalParticlePrefab == null)
        {
            WarnTouchOnce(group.groupName, "No ParticleSystem found. Assign Elemental Particle Prefab (or use a prefab that already has particles).");
            return;
        }

        GameObject triggerObject = new GameObject("ElementalTouch_" + group.touchElement.name);
        triggerObject.transform.SetParent(obj.transform, false);
        triggerObject.transform.localPosition = new Vector3(0f, group.touchHeight, 0f);
        SphereCollider trigger = triggerObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = Mathf.Max(0.1f, group.touchRadius);

        if (group.elementalParticlePrefab != null)
        {
            GameObject particles = Instantiate(group.elementalParticlePrefab, triggerObject.transform);
            particles.name = "ElementalParticles";
            particles.transform.localPosition = Vector3.zero;
            particles.transform.localRotation = Quaternion.identity;
        }

        ElementalDecorTouch touch = triggerObject.AddComponent<ElementalDecorTouch>();
        touch.elementToGrant = group.touchElement;
        touch.cooldownSeconds = Mathf.Max(0f, group.touchReuseSeconds);
        touch.requireParticleSystem = true;
        touch.onlyOncePerVisit = true;
        touch.visualRoot = obj.transform;
        touch.maximumSuccessfulGrants = Mathf.Max(1, group.touchMaxGrants);
        touch.turnBlackWhenDepleted = group.turnBlackWhenDepleted;
        touch.depletedColor = group.depletedColor;
        touch.stopParticlesWhenDepleted = group.stopParticlesWhenDepleted;
        touch.disableLightsWhenDepleted = group.disableLightsWhenDepleted;
        touch.InitializeRuntimeState();
    }

    private void WarnTouchOnce(string groupName, string issue)
    {
        string key = groupName + ":" + issue;
        if (loggedTouchWarnings.Add(key))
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
                ", Placement=" + group.placementMode +
                ", ValidPrefabOptions=" + valid +
                ", ElementalChance=" + Mathf.RoundToInt(group.elementalTouchChance * 100f) +
                "%, WaterPlacement=" + group.waterPlacement, this);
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
            hitPoint.y = targetTerrain.SampleHeight(sample); // WORLD Y in Unity 6.
            normal = targetTerrain.terrainData.GetInterpolatedNormal(nx, nz).normalized;
            return true;
        }
        Vector3 center = areaCenter != null ? areaCenter.position : transform.position;
        Vector3 origin = new Vector3(sample.x, center.y + raycastHeight, sample.z);
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                raycastHeight * 2f + 50f, groundMask, QueryTriggerInteraction.Ignore)) return false;
        hitPoint = hit.point;
        normal = hit.normal;
        return normal.y > .2f;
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
        Transform actual = FindRoot(expectedName);
        if (actual != null)
        {
            if (Application.isPlaying) Destroy(actual.gameObject);
            else DestroyImmediate(actual.gameObject);
        }
        cached = null;
    }
}
