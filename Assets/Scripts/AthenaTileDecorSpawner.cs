using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime decoration attached to AthenaLabyrinthTile transforms.
/// Independent of UniversalDecorGenerator and AthenaGeneratedSurfaceSpawner.
/// Existing source anchors have priority. Geometry follows moving/rotating tiles.
/// </summary>
[DefaultExecutionOrder(400)]
public class AthenaTileDecorSpawner : MonoBehaviour
{
    [Header("Athena")]
    public AthenaTileManager tileManager;
    public AthenaTileDecorProfile profile;
    public bool generateOnStart = true;
    [Tooltip("Allow tile generator and the existing source spawner to finish before placing scenery.")]
    [Range(2, 20)] public int framesAfterTilesFound = 5;
    [Range(30, 600)] public int maxWaitFrames = 180;
    [Tooltip("Does not change the tile position or the original source system.")]
    public bool printSummary = true;
    [Header("Unified tile decor")]
    public bool disableLegacyAnchorSpawners = true;
    public RandomLightningDecor lightningDecor;
    [Min(0.1f)] public float generatedParticleScale = 1f;
    public bool showGroupDiagnostics = true;
    [SerializeField] private int eligibleFloorTiles, eligibleWallTiles, eligibleCeilingTiles;
    [SerializeField] private int realSourcesSpawned;
    private bool generatedThisTrial;
    private readonly List<Transform> lightningCandidates = new List<Transform>();

    [Header("Runtime result")]
    [SerializeField] private int floorSpawned;
    [SerializeField] private int wallSpawned;
    [SerializeField] private int ceilingSpawned;
    public int TotalSpawned => floorSpawned + wallSpawned + ceilingSpawned;

    private const string DecorAnchorName = "AthenaTileDecorAnchor";
    private readonly List<GameObject> spawnedAnchors = new List<GameObject>();

    private void Awake()
    {
        if (generateOnStart && profile != null && disableLegacyAnchorSpawners)
            DisableLegacySpawners();
    }

    [ContextMenu("ATHENA: Disable Old Tile Object Spawners")]
    public void DisableLegacySpawners()
    {
        ResolveManager();
        if (tileManager == null) return;
        int count = 0;
        foreach (var tile in FindObjectsByType<AthenaLabyrinthTile>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tile.manager != tileManager || tile.gameObject.scene != gameObject.scene) continue;
            foreach (var old in tile.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (old == null || !old.enabled || old.GetType().Name != "AthenaRandomObjectSpawner") continue;
#if UNITY_EDITOR
                if (!Application.isPlaying) UnityEditor.Undo.RecordObject(old, "Disable legacy Athena anchor spawner");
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
                count++;
            }
        }
        if (count > 0 || !Application.isPlaying)
            Debug.Log($"[ATHENA DECOR] Disabled {count} legacy anchor spawners; anchors retained.", this);
    }

    private void ResolveManager()
    {
        if (tileManager != null) return;
        foreach (var manager in FindObjectsByType<AthenaTileManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (manager.gameObject.scene == gameObject.scene) { tileManager = manager; break; }
    }

    private IEnumerator Start()
    {
        if (!generateOnStart) yield break;
        List<AthenaLabyrinthTile> tiles = null;
        int lastTileCount = -1;
        for (int i = 0; i < maxWaitFrames; i++)
        {
            tiles = FindTiles();
            if (disableLegacyAnchorSpawners && profile != null && tiles.Count > 0 && tiles.Count != lastTileCount) DisableLegacySpawners();
            lastTileCount = tiles.Count;
            if (tiles.Count != 0 && (profile == null || !WantsCeiling() || tiles.Exists(t => t.surfaceType == AthenaLabyrinthTile.SurfaceType.Ceiling))) break;
            yield return null;
        }
        if (tiles == null || tiles.Count == 0)
        {
            Debug.LogWarning("[ATHENA DECOR] No AthenaLabyrinthTile objects found. Is AthenaTileManager generating the room?", this);
            yield break;
        }
        for (int i = 0; i < framesAfterTilesFound; i++) yield return null;
        if (disableLegacyAnchorSpawners && profile != null) DisableLegacySpawners();
        RerollDecor();
    }

    private List<AthenaLabyrinthTile> FindTiles()
    {
        ResolveManager();
        List<AthenaLabyrinthTile> result = new List<AthenaLabyrinthTile>();
        if (tileManager == null) return result;
        foreach (AthenaLabyrinthTile tile in FindObjectsByType<AthenaLabyrinthTile>(FindObjectsSortMode.None))
            if (tile != null && tile.isActiveAndEnabled && tile.manager == tileManager &&
                tile.gameObject.scene == gameObject.scene)
                result.Add(tile);
        return result;
    }

    private bool WantsCeiling()
    {
        return profile != null && profile.groups != null && profile.groups.Exists(g => g != null && g.enabled && g.face == AthenaDecorFace.Ceiling && g.maxObjects > 0 && g.chancePerTile > 0 && ValidChoices(g).Count > 0);
    }

    private static bool MatchesFace(AthenaLabyrinthTile tile, AthenaDecorFace face)
    {
        switch (face)
        {
            case AthenaDecorFace.Floor: return tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Floor;
            case AthenaDecorFace.Wall: return tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Wall;
            case AthenaDecorFace.Ceiling: return tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Ceiling;
            default: return false;
        }
    }

    [ContextMenu("ATHENA: Reroll Tile Decor (Play Mode)")]
    public void RerollDecor()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[ATHENA DECOR] Play Mode only. Tiles are generated at runtime.", this);
            return;
        }
        if (profile == null)
        {
            Debug.LogWarning("[ATHENA DECOR] Assign Athena_Tile_Decor_Profile.", this);
            return;
        }
        if (generatedThisTrial)
        {
            Debug.LogWarning("[ATHENA DECOR] Layout is fixed for this trial to preserve depleted charges. Restart Play Mode to reroll.", this);
            return;
        }
        ClearGeneratedDecor();
        List<AthenaLabyrinthTile> tiles = FindTiles();
        if (tiles.Count == 0)
        {
            Debug.LogWarning("[ATHENA DECOR] No tiles are available yet.", this);
            return;
        }
        generatedThisTrial = true;
        if (disableLegacyAnchorSpawners) DisableLegacySpawners();
        eligibleFloorTiles = eligibleWallTiles = eligibleCeilingTiles = realSourcesSpawned = 0;
        lightningCandidates.Clear();
        foreach (var tile in tiles)
        {
            if (MatchesFace(tile, AthenaDecorFace.Floor)) eligibleFloorTiles++;
            if (MatchesFace(tile, AthenaDecorFace.Wall)) eligibleWallTiles++;
            if (MatchesFace(tile, AthenaDecorFace.Ceiling)) eligibleCeilingTiles++;
        }
        if (WantsCeiling() && eligibleCeilingTiles == 0) Debug.LogWarning("[ATHENA DECOR] No active Ceiling tiles owned by the assigned manager. Check AthenaLabyrinthTile Surface Type and manager references.", this);
        if (printSummary) Debug.Log($"[ATHENA DECOR] Found tiles: floor={eligibleFloorTiles}, wall={eligibleWallTiles}, ceiling={eligibleCeilingTiles}", this);
        System.Random rng = new System.Random(profile.newSeedEachPlay
            ? unchecked(Environment.TickCount ^ profile.fixedSeed) : profile.fixedSeed);
        HashSet<AthenaLabyrinthTile> occupied = new HashSet<AthenaLabyrinthTile>();
        floorSpawned = wallSpawned = ceilingSpawned = 0;
        if (profile.groups == null) return;

        foreach (AthenaTileDecorGroup group in profile.groups)
        {
            if (group == null) continue;
            if (!group.enabled || group.maxObjects <= 0)
            {
                if (showGroupDiagnostics && group.face == AthenaDecorFace.Ceiling)
                    Debug.Log($"[ATHENA DECOR] {group.groupName} (Ceiling): skipped (disabled or Max Objects = 0).", this);
                continue;
            }
            List<AthenaTileDecorOption> choices = ValidChoices(group);
            if (choices.Count == 0)
            {
                Debug.LogWarning($"[ATHENA DECOR] {group.groupName} ({group.face}): no usable prefab variants. Assign a prefab with weight > 0; remove legacy ElementalDecorTouch components.", this);
                continue;
            }
            List<AthenaLabyrinthTile> candidates = new List<AthenaLabyrinthTile>();
            int matching = 0, busy = 0, sources = 0, missingCollider = 0, chanceSkipped = 0;
            foreach (AthenaLabyrinthTile tile in tiles)
            {
                if (!MatchesFace(tile, group.face)) continue;
                matching++;
                if (profile.onlyOneDecorPerTile && occupied.Contains(tile)) { busy++; continue; }
                if (group.avoidTilesWithElementSources && HasExistingSource(tile)) { sources++; continue; }
                if (FindCollider(tile) == null) { missingCollider++; continue; }
                candidates.Add(tile);
            }
            Shuffle(candidates, rng);
            int placedForGroup = 0;
            foreach (AthenaLabyrinthTile tile in candidates)
            {
                if (placedForGroup >= group.maxObjects) break;
                if (rng.NextDouble() >= Mathf.Clamp01(group.chancePerTile)) { chanceSkipped++; continue; }
                AthenaTileDecorOption selected = Pick(choices, rng);
                if (selected == null) continue;
                if (!SpawnOnTile(tile, group, selected, rng)) continue;
                placedForGroup++;
                occupied.Add(tile);
                if (group.face == AthenaDecorFace.Floor) floorSpawned++;
                if (group.face == AthenaDecorFace.Wall) wallSpawned++;
                if (group.face == AthenaDecorFace.Ceiling) ceilingSpawned++;
            }
            if (showGroupDiagnostics)
                Debug.Log($"[ATHENA DECOR] {group.groupName} ({group.face}): placed {placedForGroup}/{group.maxObjects}; matching={matching}, eligible={candidates.Count}, occupied={busy}, sourceBlocked={sources}, missingCollider={missingCollider}, chanceSkipped={chanceSkipped}", this);
        }
        if (lightningDecor == null)
            foreach (var item in FindObjectsByType<RandomLightningDecor>(FindObjectsSortMode.None))
                if (item.gameObject.scene == gameObject.scene && item.useAthenaTiles) { lightningDecor = item; break; }
        if (lightningDecor != null && lightningDecor.useAthenaTiles) lightningDecor.PrepareAthenaSources(lightningCandidates);
        if (realSourcesSpawned == 0)
            Debug.LogWarning("[ATHENA DECOR] Profile spawned no real elemental sources (before random Lightning). Add ElementSource prefabs or configure Elemental Chance, Touch Element and a visible aura.", this);
        if (printSummary)
            Debug.Log("[ATHENA DECOR] Tiles=" + tiles.Count + ", new decor floor=" + floorSpawned +
                ", wall=" + wallSpawned + ", ceiling=" + ceilingSpawned +
                ". Prefabs are parented to moving tiles. No terrain or water is used.", this);
    }

    private static List<AthenaTileDecorOption> ValidChoices(AthenaTileDecorGroup group)
    {
        List<AthenaTileDecorOption> choices = new List<AthenaTileDecorOption>();
        if (group.prefabs == null) return choices;
        foreach (AthenaTileDecorOption o in group.prefabs)
            if (o != null && o.prefab != null && o.weight > 0 &&
                o.prefab.GetComponentInChildren<ElementalDecorTouch>(true) == null)
                choices.Add(o);
        return choices;
    }

    private static AthenaTileDecorOption Pick(List<AthenaTileDecorOption> choices, System.Random rng)
    {
        int total = 0;
        foreach (var choice in choices) total += choice.weight;
        if (total <= 0) return null;
        int choiceIndex = rng.Next(total);
        foreach (var choice in choices)
        {
            choiceIndex -= choice.weight;
            if (choiceIndex < 0) return choice;
        }
        return choices[choices.Count - 1];
    }

    private static bool HasExistingSource(AthenaLabyrinthTile tile)
    {
        foreach (var source in tile.GetComponentsInChildren<ElementSource>(false))
            if (source.isActiveAndEnabled) return true;
        return false;
    }

    private static BoxCollider FindCollider(AthenaLabyrinthTile tile)
    {
        BoxCollider collider = tile.GetComponent<BoxCollider>();
        if (collider != null && collider.enabled && !collider.isTrigger) return collider;
        foreach (BoxCollider candidate in tile.GetComponentsInChildren<BoxCollider>(true))
        {
            if (!candidate.enabled || candidate.isTrigger || !candidate.gameObject.activeInHierarchy) continue;
            Transform decor = tile.transform.Find(DecorAnchorName);
            if (decor != null && candidate.transform.IsChildOf(decor)) continue;
            // Prefer actual tile colliders; don't accidentally select a spawned prop's collider.
            if (candidate.GetComponentInParent<ElementalDecorTouch>() != null) continue;
            if (candidate.GetComponentInParent<ElementSource>() != null) continue;
            if (candidate.GetComponentInParent<AthenaLabyrinthTile>() == tile)
                return candidate;
        }
        return null;
    }

    private bool SpawnOnTile(AthenaLabyrinthTile tile, AthenaTileDecorGroup group,
        AthenaTileDecorOption option, System.Random rng)
    {
        BoxCollider box = FindCollider(tile);
        if (box == null) return false;
        Vector3 normal = InwardNormal(tile);
        Vector3 face = RandomPointOnFace(box, normal, group.edgeMargin, rng);
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal);
        if (group.randomRotationAroundNormal)
            rotation = Quaternion.AngleAxis((float)rng.NextDouble() * 360f, normal) * rotation;
        // Additional rotation applies to art only, not the surface-normal trigger/effect axis.
        float distance = Mathf.Max(0f, group.surfaceOffset + option.extraFaceOffset);

        GameObject anchor = new GameObject(DecorAnchorName);
        anchor.SetActive(false);
        anchor.transform.SetPositionAndRotation(face + normal * distance, rotation);
        anchor.transform.SetParent(tile.transform, true);
        SetWorldScale(anchor.transform, 1f);
        GameObject spawned = Instantiate(option.prefab, anchor.transform, false);
        spawned.transform.localPosition = Vector3.zero;
        spawned.transform.localRotation = Quaternion.Euler(option.additionalEulerRotation) * option.prefab.transform.localRotation;
        spawned.name = "Decor_" + group.groupName + "_" + option.prefab.name;
        spawned.SetActive(true);
        float low = Mathf.Max(0.05f, Mathf.Min(option.scaleRange.x, option.scaleRange.y));
        float high = Mathf.Max(low, Mathf.Max(option.scaleRange.x, option.scaleRange.y));
        spawned.transform.localScale *= Mathf.Lerp(low, high, (float)rng.NextDouble());

        // Stop dynamic tiles from pushing the player via giant imported prop colliders.
        foreach (Rigidbody body in spawned.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.useGravity = false;
        }
        if (group.disableSolidColliders)
            foreach (Collider collider in spawned.GetComponentsInChildren<Collider>(true))
                if (!collider.isTrigger && collider.GetComponent<ElementSource>() == null) collider.enabled = false;

        var existing = spawned.GetComponentsInChildren<ElementSource>(true);
        foreach (var source in existing)
        {
            for (Transform t = source.transform; t != null && t != anchor.transform; t = t.parent)
                t.gameObject.SetActive(true);
            if (source.persistentRenderers == null || source.persistentRenderers.Length == 0)
                source.persistentRenderers = PhysicalMeshes(spawned);
            if (source.enabled) realSourcesSpawned++;
        }
        bool magical = existing.Length == 0 && group.touchElement != null && group.elementalChance > 0f &&
            rng.NextDouble() < Mathf.Clamp01(group.elementalChance);
        bool generatedSource = magical && CreateRealSource(anchor.transform, spawned, group);
        if (generatedSource) realSourcesSpawned++;
        anchor.SetActive(true);

        // Move the visual model (and any source already built into it), not the
        // independent face-normal anchor/trigger. Bounds measured after activation.
        float minimum = float.PositiveInfinity;
        foreach (Renderer renderer in PhysicalMeshes(spawned))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            Bounds b = renderer.bounds;
            float extension = Vector3.Dot(new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z)), b.extents);
            minimum = Mathf.Min(minimum, Vector3.Dot(normal, b.center) - extension);
        }
        if (!float.IsInfinity(minimum))
        {
            float desired = Vector3.Dot(normal, face) + distance;
            float correction = Mathf.Max(0f, desired - minimum);
            if (correction > 0f) spawned.transform.position += normal * correction;
        }
        if (existing.Length == 0 && !generatedSource && spawned.GetComponentInChildren<WeatherChanger>(true) == null)
            lightningCandidates.Add(spawned.transform);
        spawnedAnchors.Add(anchor);
        return true;
    }

    private static Renderer[] PhysicalMeshes(GameObject model)
    {
        var result = new List<Renderer>();
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            if (r is MeshRenderer || r is SkinnedMeshRenderer) result.Add(r);
        return result.ToArray();
    }

    private static void SetWorldScale(Transform t, float size)
    {
        Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(size / Mathf.Max(.0001f, Mathf.Abs(p.x)),
            size / Mathf.Max(.0001f, Mathf.Abs(p.y)), size / Mathf.Max(.0001f, Mathf.Abs(p.z)));
    }

    private bool CreateRealSource(Transform anchor, GameObject model, AthenaTileDecorGroup group)
    {
        GameObject aura = group.particlesPrefab != null ? group.particlesPrefab : group.touchElement.loopingAuraPrefab;
        var particles = model.GetComponentsInChildren<ParticleSystem>(true);
        if (aura == null && particles.Length == 0)
        {
            Debug.LogWarning($"[ATHENA DECOR] {group.groupName}: missing particles for {group.touchElement.name}; placed as ordinary decor.", this);
            return false;
        }
        // Avoid duplicate or permanent aura visuals if a controlled prefab is supplied.
        if (aura != null)
        {
            foreach (var ps in particles)
            {
                var main = ps.main; main.playOnAwake = false;
                var emission = ps.emission; emission.enabled = false;
                var r = ps.GetComponent<ParticleSystemRenderer>(); if (r != null) r.enabled = false;
            }
            foreach (var light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
        }
        GameObject trigger = new GameObject("Source_" + group.touchElement.id);
        trigger.transform.SetParent(anchor, false);
        trigger.transform.localPosition = Vector3.up * group.touchHeight;
        SetWorldScale(trigger.transform, 1f);
        SphereCollider c = trigger.AddComponent<SphereCollider>();
        c.isTrigger = true; c.radius = Mathf.Max(.1f, group.touchRadius);
        GameObject fx = new GameObject("SourceEffectsAnchor");
        fx.transform.SetParent(trigger.transform, false);
        SetWorldScale(fx.transform, Mathf.Max(.1f, generatedParticleScale));
        // Anchor remains inactive until all source configuration is complete.
        var source = trigger.AddComponent<ElementSource>();
        source.grantsElement = group.touchElement;
        source.startingCharges = Mathf.Max(1, group.elementalGrants);
        source.absorbCooldown = Mathf.Max(0f, group.touchCooldown);
        source.countsForWrath = true;
        source.requiresWeather = group.touchElement.id == ElementId.Lightning;
        source.onlyDuring = WeatherType.Storm;
        source.extinguishedByRainOrSnow = group.touchElement.id == ElementId.Fire;
        source.effectsAnchor = fx.transform;
        source.defaultAuraPrefab = aura;
        source.forceHierarchyParticleScaling = true;
        source.persistentRenderers = PhysicalMeshes(model);
        source.tintWhenDepleted = true;
        source.tintAllPersistentRenderersOnDepletion = true;
        source.depletedColor = Color.black;
        if (aura == null)
        {
            source.embeddedFireParticles = particles;
            source.embeddedFireLights = model.GetComponentsInChildren<Light>(true);
        }
        return true;
    }

    private static Vector3 InwardNormal(AthenaLabyrinthTile tile)
    {
        if (tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Floor) return Vector3.up;
        if (tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Ceiling) return Vector3.down;
        Vector3 n = tile.customWorldDirection;
        return n.sqrMagnitude > 0.0001f ? n.normalized : tile.transform.forward;
    }

    private static Vector3 RandomPointOnFace(BoxCollider box, Vector3 normal, float margin, System.Random rng)
    {
        Vector3 n = box.transform.InverseTransformDirection(normal).normalized;
        Vector3 half = box.size * 0.5f;
        float x = Mathf.Max(0f, half.x - margin), y = Mathf.Max(0f, half.y - margin);
        float z = Mathf.Max(0f, half.z - margin);
        Vector3 p = box.center;
        Vector3 abs = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
        if (abs.x >= abs.y && abs.x >= abs.z)
        {
            p.x += Mathf.Sign(n.x) * half.x;
            p.y += Range(-y, y, rng); p.z += Range(-z, z, rng);
        }
        else if (abs.y >= abs.x && abs.y >= abs.z)
        {
            p.y += Mathf.Sign(n.y) * half.y;
            p.x += Range(-x, x, rng); p.z += Range(-z, z, rng);
        }
        else
        {
            p.z += Mathf.Sign(n.z) * half.z;
            p.x += Range(-x, x, rng); p.y += Range(-y, y, rng);
        }
        return box.transform.TransformPoint(p);
    }

    private static float Range(float a, float b, System.Random rng)
    {
        return Mathf.Lerp(a, b, (float)rng.NextDouble());
    }

    private static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T value = list[i]; list[i] = list[j]; list[j] = value;
        }
    }

    private void ClearGeneratedDecor()
    {
        foreach (GameObject anchor in spawnedAnchors)
            if (anchor != null) Destroy(anchor);
        spawnedAnchors.Clear();
        // Destroy() is deferred until frame end; old anchors are retained only briefly.
    }
}
