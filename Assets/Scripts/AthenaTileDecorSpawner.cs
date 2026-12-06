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

    [Header("Runtime result")]
    [SerializeField] private int floorSpawned;
    [SerializeField] private int wallSpawned;
    [SerializeField] private int ceilingSpawned;
    public int TotalSpawned => floorSpawned + wallSpawned + ceilingSpawned;

    private const string DecorAnchorName = "AthenaTileDecorAnchor";
    private const string ExistingSourceAnchorName = "AthenaGeneratedObjectAnchor";
    private readonly List<GameObject> spawnedAnchors = new List<GameObject>();

    private IEnumerator Start()
    {
        if (!generateOnStart) yield break;
        List<AthenaLabyrinthTile> tiles = null;
        for (int i = 0; i < maxWaitFrames; i++)
        {
            tiles = FindTiles();
            if (tiles.Count != 0) break;
            yield return null;
        }
        if (tiles == null || tiles.Count == 0)
        {
            Debug.LogWarning("[ATHENA DECOR] No AthenaLabyrinthTile objects found. Is AthenaTileManager generating the room?", this);
            yield break;
        }
        for (int i = 0; i < framesAfterTilesFound; i++) yield return null;
        RerollDecor();
    }

    private List<AthenaLabyrinthTile> FindTiles()
    {
        if (tileManager == null) tileManager = FindFirstObjectByType<AthenaTileManager>();
        List<AthenaLabyrinthTile> result = new List<AthenaLabyrinthTile>();
        if (tileManager == null) return result;
        foreach (AthenaLabyrinthTile tile in FindObjectsByType<AthenaLabyrinthTile>(FindObjectsSortMode.None))
            if (tile != null && tile.isActiveAndEnabled && tile.manager == tileManager &&
                tile.gameObject.scene == gameObject.scene)
                result.Add(tile);
        return result;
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
        ClearGeneratedDecor();
        List<AthenaLabyrinthTile> tiles = FindTiles();
        if (tiles.Count == 0)
        {
            Debug.LogWarning("[ATHENA DECOR] No tiles are available yet.", this);
            return;
        }
        System.Random rng = new System.Random(profile.newSeedEachPlay
            ? unchecked(Environment.TickCount ^ profile.fixedSeed) : profile.fixedSeed);
        HashSet<AthenaLabyrinthTile> occupied = new HashSet<AthenaLabyrinthTile>();
        floorSpawned = wallSpawned = ceilingSpawned = 0;
        if (profile.groups == null) return;

        foreach (AthenaTileDecorGroup group in profile.groups)
        {
            if (group == null || !group.enabled || group.maxObjects <= 0) continue;
            List<AthenaTileDecorOption> choices = ValidChoices(group);
            if (choices.Count == 0) continue;
            List<AthenaLabyrinthTile> candidates = new List<AthenaLabyrinthTile>();
            foreach (AthenaLabyrinthTile tile in tiles)
            {
                if ((int)tile.surfaceType != (int)group.face) continue;
                if (profile.onlyOneDecorPerTile && occupied.Contains(tile)) continue;
                if (group.avoidTilesWithElementSources && HasExistingSource(tile)) continue;
                if (FindCollider(tile) == null) continue;
                candidates.Add(tile);
            }
            Shuffle(candidates, rng);
            int placedForGroup = 0;
            foreach (AthenaLabyrinthTile tile in candidates)
            {
                if (placedForGroup >= group.maxObjects) break;
                if (rng.NextDouble() > Mathf.Clamp01(group.chancePerTile)) continue;
                AthenaTileDecorOption selected = Pick(choices, rng);
                if (selected == null) continue;
                if (!SpawnOnTile(tile, group, selected, rng)) continue;
                placedForGroup++;
                occupied.Add(tile);
                if (group.face == AthenaDecorFace.Floor) floorSpawned++;
                if (group.face == AthenaDecorFace.Wall) wallSpawned++;
                if (group.face == AthenaDecorFace.Ceiling) ceilingSpawned++;
            }
        }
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
                o.prefab.GetComponentInChildren<ElementSource>(true) == null)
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
        if (tile.transform.Find(ExistingSourceAnchorName) != null) return true;
        return tile.GetComponentInChildren<ElementSource>(true) != null;
    }

    private static BoxCollider FindCollider(AthenaLabyrinthTile tile)
    {
        BoxCollider collider = tile.GetComponent<BoxCollider>();
        if (collider != null) return collider;
        foreach (BoxCollider candidate in tile.GetComponentsInChildren<BoxCollider>(true))
        {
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
        rotation *= Quaternion.Euler(option.additionalEulerRotation);
        float distance = Mathf.Max(0f, group.surfaceOffset + option.extraFaceOffset);

        GameObject anchor = new GameObject(DecorAnchorName);
        anchor.transform.SetPositionAndRotation(face + normal * distance, rotation);
        anchor.transform.SetParent(tile.transform, true);
        GameObject spawned = Instantiate(option.prefab, anchor.transform.position, anchor.transform.rotation, anchor.transform);
        spawned.name = option.prefab.name + "_AthenaDecor";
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
                if (!collider.isTrigger) collider.enabled = false;

        // Automatically correct prefabs whose mesh pivot would otherwise be inside the tile.
        float minimum = float.PositiveInfinity;
        foreach (Renderer renderer in spawned.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || renderer is ParticleSystemRenderer || !renderer.enabled) continue;
            Bounds b = renderer.bounds;
            float extension = Vector3.Dot(new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y),
                Mathf.Abs(normal.z)), b.extents);
            minimum = Mathf.Min(minimum, Vector3.Dot(normal, b.center) - extension);
        }
        if (!float.IsInfinity(minimum))
        {
            float desired = Vector3.Dot(normal, face) + distance;
            float correction = Mathf.Clamp(desired - minimum, 0f, 2.5f);
            if (correction > 0f) anchor.transform.position += normal * correction;
        }

        bool magical = group.touchElement != null && group.elementalChance > 0f &&
            rng.NextDouble() < Mathf.Clamp01(group.elementalChance);
        if (magical)
        {
            bool hasParticles = group.particlesPrefab != null ||
                spawned.GetComponentInChildren<ParticleSystem>(true) != null;
            if (hasParticles)
            {
                GameObject trigger = new GameObject("ElementalTouch_" + group.touchElement.id);
                trigger.transform.SetParent(anchor.transform, false);
                trigger.transform.localPosition = Vector3.up * group.touchHeight;
                SphereCollider c = trigger.AddComponent<SphereCollider>();
                c.isTrigger = true;
                c.radius = Mathf.Max(.1f, group.touchRadius);
                if (group.particlesPrefab != null)
                    Instantiate(group.particlesPrefab, trigger.transform.position,
                        trigger.transform.rotation, trigger.transform).SetActive(true);
                ElementalDecorTouch touch = trigger.AddComponent<ElementalDecorTouch>();
                touch.elementToGrant = group.touchElement;
                touch.requireParticleSystem = true;
                touch.cooldownSeconds = group.touchCooldown;
                touch.onlyOncePerVisit = true;
                touch.maximumSuccessfulGrants = Mathf.Max(1, group.elementalGrants);
                touch.visualRoot = spawned.transform;
                touch.InitializeRuntimeState();
            }
        }
        spawnedAnchors.Add(anchor);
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
