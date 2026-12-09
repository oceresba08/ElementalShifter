using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Athena's wall/ceiling blocks are created by AthenaTileManager rather than
// instantiated from the floor prefab. Scan its generated tiles directly.
[DefaultExecutionOrder(-100)]
public class AthenaGeneratedSurfaceSpawner : MonoBehaviour
{
    [Header("Generator")]
    public AthenaTileManager tileManager;

    [Header("Prefabs (must be actual prefab assets)")]
    public GameObject[] elementalPrefabs;
    public GameObject[] decorationPrefabs;

    [Header("Shared Decor Profile (optional)")]
    public UniversalDecorProfile decorProfile;
    public bool useDecorProfile = false;
    [Tooltip("Disable the older per-anchor randomizer on this room's tiles when using the profile.")]
    public bool disableLegacyAnchorSpawners = true;
    [Tooltip("Optional RandomLightningDecor on this scene; enable Use Athena Tiles there.")]
    public RandomLightningDecor lightningDecor;
    [Min(0)] public int minimumFloorElements = 3;
    [Tooltip("Avoid tiles marked for spikes, if desired. Moving tiles are always supported.")]
    public bool avoidSpikeEligibleTiles = false;
    private readonly Dictionary<UniversalDecorGroup, int> placedGroups = new Dictionary<UniversalDecorGroup, int>();
    private readonly List<Transform> lightningCandidates = new List<Transform>();
    private bool generatedThisTrial;
    private bool ProfileMode => useDecorProfile && decorProfile != null;

    [Header("Spawn Chance Per Tile")]
    [Range(0f, 100f)] public float floorSpawnChance = 15f;
    [Range(0f, 100f)] public float wallSpawnChance = 10f;
    [Range(0f, 100f)] public float ceilingSpawnChance = 10f;
    [Range(0f, 100f)] public float elementalChance = 70f;

    [Header("Guarantees and Limits")]
    public int minimumWallElements = 3;
    public int minimumCeilingElements = 3;
    public int maxFloorObjects = 15;
    public int maxWallObjects = 15;
    public int maxCeilingObjects = 15;

    [Header("Visibility / Position")]
    [Tooltip("Initial distance OUTSIDE the solid wall / ceiling face.")]
    public float surfaceOffset = 0.7f;
    public float edgeMargin = 0.6f;
    [Tooltip("Scale the WHOLE spawned prefab. Keep 1 if source triggers are too large.")]
    public float objectScaleMultiplier = 1.3f;
    [Tooltip("Push a prefab with an offset visual pivot outward until its renderers are visible.")]
    public bool autoFixBuriedVisuals = true;
    public float maxExtraOutwardPush = 3f;
    public bool randomRotation = true;
    [Tooltip("Temporary visible colored marker at every spawn location for troubleshooting.")]
    public bool showDebugMarkers = false;

    [Header("Runtime Results")]
    public int floorObjects;
    public int floorElements;
    public int wallObjects;
    public int ceilingObjects;
    public int wallElements;
    public int ceilingElements;
    public bool logResults = true;

    private const string AnchorName = "AthenaGeneratedObjectAnchor";
    private Material markerMaterial;

    private void Awake()
    {
        if (ProfileMode && disableLegacyAnchorSpawners)
            DisableLegacySpawners(false);
    }

    [ContextMenu("ATHENA: Disable Old Tile Object Spawners")]
    public void DisableOldTileObjectSpawners()
    {
        DisableLegacySpawners(true);
    }

    private void DisableLegacySpawners(bool report)
    {
        if (tileManager == null)
        {
            foreach (var manager in FindObjectsByType<AthenaTileManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (manager.gameObject.scene == gameObject.scene) { tileManager = manager; break; }
        }
        if (tileManager == null) { if (report) Debug.LogWarning("[ATHENA] Assign Tile Manager first.", this); return; }
        int disabled = 0;
        foreach (var tile in FindObjectsByType<AthenaLabyrinthTile>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tile.manager != tileManager || tile.gameObject.scene != gameObject.scene) continue;
            foreach (var old in tile.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (old == null || !old.enabled || old.GetType().Name != "AthenaRandomObjectSpawner") continue;
#if UNITY_EDITOR
                if (!Application.isPlaying) UnityEditor.Undo.RecordObject(old, "Disable old Athena tile spawner");
#endif
                old.enabled = false;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(old);
                    UnityEditor.EditorUtility.SetDirty(old);
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(old.gameObject.scene);
                }
#endif
                disabled++;
            }
        }
        if (report || (disabled > 0 && logResults)) Debug.Log($"[ATHENA] Disabled {disabled} old anchor spawners. Tile anchors and movement retained.", this);
    }

    IEnumerator Start()
    {
        // Generated room may initialize a frame after this component.
        for (int i = 0; i < 60; i++)
        {
            if (FindTiles().Count > 0)
            {
                if (ProfileMode && disableLegacyAnchorSpawners) DisableLegacySpawners(false);
                yield return null;
                SpawnAll();
                yield break;
            }
            yield return null;
        }
        Debug.LogWarning("[ATHENA] No AthenaLabyrinthTile objects were found.", this);
    }

    List<AthenaLabyrinthTile> FindTiles()
    {
        if (tileManager == null)
            tileManager = FindFirstObjectByType<AthenaTileManager>();

        List<AthenaLabyrinthTile> result = new List<AthenaLabyrinthTile>();
        if (tileManager == null) return result;

        var all = FindObjectsByType<AthenaLabyrinthTile>(FindObjectsSortMode.None);
        foreach (var tile in all)
            if (tile != null && tile.isActiveAndEnabled && tile.manager == tileManager &&
                (!avoidSpikeEligibleTiles || !tile.canBecomeSpiked))
                result.Add(tile);
        return result;
    }

    [ContextMenu("Spawn All Surface Objects")]
    public void SpawnAll()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Use Spawn All during Play Mode.", this);
            return;
        }

        if (generatedThisTrial) { Debug.LogWarning("[ATHENA] Layout is fixed until the next trial to preserve charges.", this); return; }
        if (FindTiles().Count == 0) return;
        generatedThisTrial = true;
        if (ProfileMode && disableLegacyAnchorSpawners) DisableLegacySpawners(false);
        placedGroups.Clear(); lightningCandidates.Clear();
        if (useDecorProfile && decorProfile == null) Debug.LogWarning("[ATHENA] Missing profile; using legacy prefab arrays.", this);
        var floors = new List<AthenaLabyrinthTile>();
        var walls = new List<AthenaLabyrinthTile>();
        var ceilings = new List<AthenaLabyrinthTile>();

        foreach (var tile in FindTiles())
        {
            switch (tile.surfaceType)
            {
                case AthenaLabyrinthTile.SurfaceType.Floor: floors.Add(tile); break;
                case AthenaLabyrinthTile.SurfaceType.Wall: walls.Add(tile); break;
                case AthenaLabyrinthTile.SurfaceType.Ceiling: ceilings.Add(tile); break;
            }
        }

        Shuffle(floors); Shuffle(walls); Shuffle(ceilings);
        floorObjects = wallObjects = ceilingObjects = 0;
        floorElements = wallElements = ceilingElements = 0;
        // Share the profile quota among all surfaces. Reserve ceiling first,
        // then wall and floor, one source each per pass until minima are met.
        var surfaces = new[] { ceilings, walls, floors };
        var types = new[] { AthenaLabyrinthTile.SurfaceType.Ceiling,
            AthenaLabyrinthTile.SurfaceType.Wall, AthenaLabyrinthTile.SurfaceType.Floor };
        var minima = new[] { minimumCeilingElements, minimumWallElements, minimumFloorElements };
        var maxima = new[] { maxCeilingObjects, maxWallObjects, maxFloorObjects };
        var chances = new[] { ceilingSpawnChance, wallSpawnChance, floorSpawnChance };
        var cursor = new int[3];
        bool progress;
        do
        {
            progress = false;
            for (int i = 0; i < 3; i++)
            {
                if (ElementCount(types[i]) >= Mathf.Max(0, Mathf.Min(minima[i], maxima[i]))) continue;
                while (cursor[i] < surfaces[i].Count)
                {
                    var tile = surfaces[i][cursor[i]++];
                    if (SpawnOnTile(tile, true, types[i])) { progress = true; break; }
                }
            }
        } while (progress);
        for (int i = 0; i < 3; i++)
            if (ElementCount(types[i]) < Mathf.Max(0, Mathf.Min(minima[i], maxima[i])))
                Debug.LogWarning($"[ATHENA] {types[i]}: only {ElementCount(types[i])}/{minima[i]} minimum sources; check profile source quota, valid prefabs and eligible tiles.", this);

        // Interleave optional placements instead of exhausting the shared quota
        // on floors/walls. Each unoccupied tile gets one chance roll.
        cursor = new int[3];
        do
        {
            progress = false;
            for (int i = 0; i < 3; i++)
            {
                if (ObjectCount(types[i]) >= Mathf.Max(0, maxima[i])) continue;
                while (cursor[i] < surfaces[i].Count)
                {
                    var tile = surfaces[i][cursor[i]++];
                    if (tile == null || tile.transform.Find(AnchorName) != null) continue;
                    if (Random.value * 100f >= chances[i]) continue;
                    bool element = Random.value * 100f < elementalChance;
                    if (!ProfileMode)
                    {
                        if (element && !HasValid(elementalPrefabs)) element = false;
                        if (!element && !HasValid(decorationPrefabs)) element = true;
                    }
                    if (SpawnOnTile(tile, element, types[i]) || (ProfileMode && SpawnOnTile(tile, !element, types[i])))
                    { progress = true; break; }
                }
            }
        } while (progress);

        if (lightningDecor == null)
            foreach (var item in FindObjectsByType<RandomLightningDecor>(FindObjectsSortMode.None))
                if (item.gameObject.scene == gameObject.scene && item.useAthenaTiles) { lightningDecor = item; break; }
        if (lightningDecor != null && lightningDecor.useAthenaTiles) lightningDecor.PrepareAthenaSources(lightningCandidates);
        if (ProfileMode && logResults)
            foreach (var g in decorProfile.groups)
                if (g != null && g.enabled && g.count > 0)
                    Debug.Log($"[ATHENA] {g.groupName}: {(placedGroups.TryGetValue(g, out int n) ? n : 0)}/{g.count} requested (tile limits/chances apply).", this);
        if (logResults)
            Debug.Log($"[ATHENA SPAWNER] Eligible: floor={floors.Count}, wall={walls.Count}, ceiling={ceilings.Count}. " +
                $"Spawned: floor={floorObjects} ({floorElements} elements), wall={wallObjects} ({wallElements} elements), " +
                $"ceiling={ceilingObjects} ({ceilingElements} elements).", this);
    }

    private int ObjectCount(AthenaLabyrinthTile.SurfaceType type)
    {
        return type == AthenaLabyrinthTile.SurfaceType.Ceiling ? ceilingObjects :
            type == AthenaLabyrinthTile.SurfaceType.Wall ? wallObjects : floorObjects;
    }

    private int ElementCount(AthenaLabyrinthTile.SurfaceType type)
    {
        return type == AthenaLabyrinthTile.SurfaceType.Ceiling ? ceilingElements :
            type == AthenaLabyrinthTile.SurfaceType.Wall ? wallElements : floorElements;
    }

    bool HasValid(GameObject[] array)
    {
        if (array == null) return false;
        foreach (var obj in array) if (obj != null) return true;
        return false;
    }

    GameObject Pick(GameObject[] array)
    {
        if (!HasValid(array)) return null;
        int start = Random.Range(0, array.Length);
        for (int n = 0; n < array.Length; n++)
        {
            var candidate = array[(start + n) % array.Length];
            if (candidate != null) return candidate;
        }
        return null;
    }

    bool SpawnOnTile(AthenaLabyrinthTile tile, bool element,
        AthenaLabyrinthTile.SurfaceType type)
    {
        if (tile == null || tile.transform.Find(AnchorName) != null) return false;
        UniversalDecorGroup group = null;
        UniversalDecorPrefabOption option = null;
        if (ProfileMode && !PickProfile(element, out group, out option)) return false;
        GameObject prefab = ProfileMode ? option.prefab : Pick(element ? elementalPrefabs : decorationPrefabs);
        if (prefab == null) return false;
        if (element && !ProfileMode && prefab.GetComponentInChildren<ElementSource>(true) == null)
        {
            Debug.LogWarning($"[ATHENA] {prefab.name} needs ElementSource to be an element.", prefab);
            return false;
        }

        if (!element && prefab.GetComponentInChildren<ElementSource>(true) != null) return false;
        BoxCollider box = tile.GetComponent<BoxCollider>();
        if (box == null) box = tile.GetComponentInChildren<BoxCollider>();
        if (box == null)
        {
            Debug.LogWarning($"[ATHENA] No BoxCollider on {tile.name}.", tile);
            return false;
        }

        Vector3 normal = InwardFaceNormal(tile);
        Vector3 facePoint = RandomPointOnFace(box, normal);
        Vector3 anchorPosition = facePoint + normal * Mathf.Max(0f, surfaceOffset);
        Quaternion facing = Quaternion.FromToRotation(Vector3.up, normal);
        if (randomRotation && (option == null || option.randomYaw))
            facing = Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * facing;

        var anchor = new GameObject(AnchorName);
        anchor.SetActive(false);
        anchor.transform.SetPositionAndRotation(anchorPosition, facing);
        anchor.transform.SetParent(tile.transform, true);
        SetWorldScale(anchor.transform, 1f);
        var obj = Instantiate(prefab, anchor.transform, false);
        obj.name = group == null ? prefab.name + "_Spawned" : "Decor_" + group.groupName + "_" + prefab.name;
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localRotation = prefab.transform.localRotation;
        float multiplier = Mathf.Max(.1f, objectScaleMultiplier);
        if (option != null) multiplier *= Mathf.Max(.05f, Random.Range(Mathf.Min(option.uniformScale.x, option.uniformScale.y), Mathf.Max(option.uniformScale.x, option.uniformScale.y)));
        obj.transform.localScale = prefab.transform.localScale * multiplier;
        obj.SetActive(true);
        foreach (Rigidbody rb in obj.GetComponentsInChildren<Rigidbody>(true))
        { rb.isKinematic = true; rb.useGravity = false; }
        var existing = obj.GetComponentsInChildren<ElementSource>(true);
        if (element)
        {
            foreach (ElementSource source in existing)
            {
                // Activate only the ancestry of actual source holders, before Awake.
                for (Transform t = source.transform; t != null && t != anchor.transform; t = t.parent) t.gameObject.SetActive(true);
            }
            if (existing.Length == 0 && group != null) CreateSource(anchor.transform, obj, group);
            else if (existing.Length == 1 && (existing[0].persistentRenderers == null || existing[0].persistentRenderers.Length == 0))
                existing[0].persistentRenderers = PhysicalMeshes(obj);
        }
        anchor.SetActive(true);
        // Measure and fix the model, not the trigger or particles. Use the moving
        // anchor's current face position, so a tile moving this frame is safe.
        if (autoFixBuriedVisuals && (group == null || group.snapBottomToGround)) SnapModel(obj, anchor.transform);
        if (option != null) obj.transform.position += anchor.transform.up * option.verticalOffset;
        if (!element && obj.GetComponentInChildren<WeatherChanger>(true) == null) lightningCandidates.Add(obj.transform);
        if (group != null) placedGroups[group] = (placedGroups.TryGetValue(group, out int done) ? done : 0) + 1;
        if (showDebugMarkers) AddDebugMarker(anchor.transform);

        if (type == AthenaLabyrinthTile.SurfaceType.Floor) { floorObjects++; if (element) floorElements++; }
        else if (type == AthenaLabyrinthTile.SurfaceType.Wall)
        {
            wallObjects++; if (element) wallElements++;
        }
        else if (type == AthenaLabyrinthTile.SurfaceType.Ceiling)
        {
            ceilingObjects++; if (element) ceilingElements++;
        }
        return true;
    }

    private bool PickProfile(bool element, out UniversalDecorGroup group, out UniversalDecorPrefabOption option)
    {
        group = null; option = null;
        var candidates = new List<UniversalDecorGroup>();
        var weights = new List<int>();
        int total = 0;
        if (decorProfile.groups == null) return false;
        foreach (var g in decorProfile.groups)
        {
            if (g == null || !g.enabled || g.IsSource != element || g.prefabs == null) continue;
            int left = g.count - (placedGroups.TryGetValue(g, out int n) ? n : 0);
            if (left <= 0 || !g.prefabs.Exists(o => ValidOption(o, g))) continue;
            candidates.Add(g); weights.Add(left); total += left;
        }
        if (total <= 0) return false;
        int roll = Random.Range(0, total);
        for (int i = 0; i < candidates.Count; i++) { roll -= weights[i]; if (roll < 0) { group = candidates[i]; break; } }
        int prefabWeight = 0;
        foreach (var o in group.prefabs) if (ValidOption(o, group)) prefabWeight += o.weight;
        roll = Random.Range(0, prefabWeight);
        foreach (var o in group.prefabs) if (ValidOption(o, group)) { roll -= o.weight; if (roll < 0) { option = o; return true; } }
        return false;
    }
    private static bool ValidOption(UniversalDecorPrefabOption o, UniversalDecorGroup g)
    {
        if (o == null || o.prefab == null || o.weight <= 0) return false;
        bool hasSource = o.prefab.GetComponentInChildren<ElementSource>(true) != null;
        return g.IsSource ? hasSource || g.touchElement != null : !hasSource;
    }
    private static Renderer[] PhysicalMeshes(GameObject model)
    {
        var list = new List<Renderer>();
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            if ((r is MeshRenderer || r is SkinnedMeshRenderer) && r.enabled) list.Add(r);
        return list.ToArray();
    }
    private static void SetWorldScale(Transform t, float size)
    {
        Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(size / Mathf.Max(.0001f, Mathf.Abs(p.x)), size / Mathf.Max(.0001f, Mathf.Abs(p.y)), size / Mathf.Max(.0001f, Mathf.Abs(p.z)));
    }
    private void SnapModel(GameObject obj, Transform anchor)
    {
        Vector3 normal = anchor.up;
        float minimum = float.PositiveInfinity;
        foreach (var r in PhysicalMeshes(obj))
        {
            if (!r.gameObject.activeInHierarchy) continue;
            Bounds b = r.bounds;
            float extent = Mathf.Abs(normal.x) * b.extents.x + Mathf.Abs(normal.y) * b.extents.y + Mathf.Abs(normal.z) * b.extents.z;
            minimum = Mathf.Min(minimum, Vector3.Dot(normal, b.center) - extent);
        }
        if (!float.IsInfinity(minimum))
            obj.transform.position += normal * Mathf.Clamp(Vector3.Dot(normal, anchor.position) - minimum, -maxExtraOutwardPush, maxExtraOutwardPush);
    }
    private static void CreateSource(Transform anchor, GameObject model, UniversalDecorGroup g)
    {
        // Parent is inactive, so all ElementSource settings exist before Awake.
        if (g.disableEmbeddedSourceEffects)
        {
            foreach (var ps in model.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main; main.playOnAwake = false;
                var em = ps.emission; em.enabled = false;
                var r = ps.GetComponent<ParticleSystemRenderer>(); if (r != null) r.enabled = false;
            }
            foreach (var light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
        }
        if (g.sourcePassThrough) foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        var trigger = new GameObject("Source_" + g.touchElement.name);
        trigger.transform.SetParent(anchor, false); trigger.transform.localPosition = Vector3.up * g.touchHeight; SetWorldScale(trigger.transform, 1f);
        var c2 = trigger.AddComponent<SphereCollider>(); c2.isTrigger = true; c2.radius = Mathf.Max(.1f, g.touchRadius);
        var fx = new GameObject("SourceEffectsAnchor"); fx.transform.SetParent(anchor, false); fx.transform.localPosition = Vector3.up * g.elementalParticleHeight; SetWorldScale(fx.transform, Mathf.Max(.1f, g.elementalParticleScale));
        var source = trigger.AddComponent<ElementSource>();
        source.grantsElement = g.touchElement; source.startingCharges = Mathf.Max(1, g.touchMaxGrants);
        source.absorbCooldown = g.touchReuseSeconds; source.countsForWrath = g.sourceCountsForWrath;
        source.requiresWeather = g.sourceRequiresWeather; source.onlyDuring = g.sourceRequiredWeather;
        source.extinguishedByRainOrSnow = g.extinguishDuringWetWeather || g.touchElement.id == ElementId.Fire;
        source.effectsAnchor = fx.transform; source.defaultAuraPrefab = g.elementalParticlePrefab; source.unavailableEffectPrefab = g.unavailableEffectPrefab;
        source.forceHierarchyParticleScaling = true; source.persistentRenderers = PhysicalMeshes(model);
        source.tintWhenDepleted = true; source.tintAllPersistentRenderersOnDepletion = true; source.depletedColor = Color.black;
        if (!g.disableEmbeddedSourceEffects)
        { source.embeddedFireParticles = model.GetComponentsInChildren<ParticleSystem>(true); source.embeddedFireLights = model.GetComponentsInChildren<Light>(true); }
    }

    Vector3 InwardFaceNormal(AthenaLabyrinthTile tile)
    {
        if (tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Floor) return Vector3.up;
        if (tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Ceiling) return Vector3.down;
        Vector3 n = tile.customWorldDirection;
        return n.sqrMagnitude > 0.001f ? n.normalized : Vector3.forward;
    }

    Vector3 RandomPointOnFace(BoxCollider box, Vector3 normal)
    {
        Vector3 localNormal = box.transform.InverseTransformDirection(normal).normalized;
        Vector3 half = box.size * 0.5f;
        Vector3 point = box.center;
        float x = Mathf.Max(0f, half.x - edgeMargin);
        float y = Mathf.Max(0f, half.y - edgeMargin);
        float z = Mathf.Max(0f, half.z - edgeMargin);
        Vector3 abs = new Vector3(Mathf.Abs(localNormal.x),
            Mathf.Abs(localNormal.y), Mathf.Abs(localNormal.z));
        if (abs.x >= abs.y && abs.x >= abs.z)
        {
            point.x += Mathf.Sign(localNormal.x) * half.x;
            point.y += Random.Range(-y, y);
            point.z += Random.Range(-z, z);
        }
        else if (abs.y >= abs.x && abs.y >= abs.z)
        {
            point.y += Mathf.Sign(localNormal.y) * half.y;
            point.x += Random.Range(-x, x);
            point.z += Random.Range(-z, z);
        }
        else
        {
            point.z += Mathf.Sign(localNormal.z) * half.z;
            point.x += Random.Range(-x, x);
            point.y += Random.Range(-y, y);
        }
        return box.transform.TransformPoint(point);
    }

    void AddDebugMarker(Transform parent)
    {
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        marker.name = "TEMP_SpawnMarker_TurnOffInInspector";
        marker.transform.SetParent(parent, false);
        marker.transform.localPosition = Vector3.up * 0.35f;
        marker.transform.localScale = Vector3.one * 0.22f;
        Collider col = marker.GetComponent<Collider>();
        if (col != null) Destroy(col);
        if (markerMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader != null)
            {
                markerMaterial = new Material(shader);
                markerMaterial.color = Color.magenta;
            }
        }
        Renderer r = marker.GetComponent<Renderer>();
        if (markerMaterial != null && r != null) r.sharedMaterial = markerMaterial;
    }

    void Shuffle(List<AthenaLabyrinthTile> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            var temp = list[i]; list[i] = list[j]; list[j] = temp;
        }
    }

    void OnDestroy()
    {
        if (markerMaterial != null) Destroy(markerMaterial);
    }
}
