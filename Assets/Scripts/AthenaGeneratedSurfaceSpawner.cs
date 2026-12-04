using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Athena's wall/ceiling blocks are created by AthenaTileManager rather than
// instantiated from the floor prefab. Scan its generated tiles directly.
public class AthenaGeneratedSurfaceSpawner : MonoBehaviour
{
    [Header("Generator")]
    public AthenaTileManager tileManager;

    [Header("Prefabs (must be actual prefab assets)")]
    public GameObject[] elementalPrefabs;
    public GameObject[] decorationPrefabs;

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
    public int wallObjects;
    public int ceilingObjects;
    public int wallElements;
    public int ceilingElements;
    public bool logResults = true;

    private const string AnchorName = "AthenaGeneratedObjectAnchor";
    private Material markerMaterial;

    IEnumerator Start()
    {
        // Generated room may initialize a frame after this component.
        for (int i = 0; i < 60; i++)
        {
            if (FindTiles().Count > 0)
            {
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
            if (tile != null && tile.isActiveAndEnabled && tile.manager == tileManager)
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
        wallElements = ceilingElements = 0;
        PlaceGroup(walls, wallSpawnChance, minimumWallElements, maxWallObjects,
            AthenaLabyrinthTile.SurfaceType.Wall);
        PlaceGroup(ceilings, ceilingSpawnChance, minimumCeilingElements, maxCeilingObjects,
            AthenaLabyrinthTile.SurfaceType.Ceiling);
        PlaceGroup(floors, floorSpawnChance, 0, maxFloorObjects,
            AthenaLabyrinthTile.SurfaceType.Floor);

        if (logResults)
            Debug.Log($"[ATHENA SPAWNER] Eligible: floor={floors.Count}, wall={walls.Count}, ceiling={ceilings.Count}. " +
                $"Spawned: floor={floorObjects}, wall={wallObjects} ({wallElements} elements), " +
                $"ceiling={ceilingObjects} ({ceilingElements} elements).", this);
    }

    void PlaceGroup(List<AthenaLabyrinthTile> tiles, float chance, int guaranteed,
        int maximum, AthenaLabyrinthTile.SurfaceType type)
    {
        int count = 0;
        int elementCount = 0;
        maximum = Mathf.Max(0, maximum);

        foreach (var tile in tiles)
        {
            if (count >= maximum || elementCount >= guaranteed) break;
            if (SpawnOnTile(tile, true, type)) { count++; elementCount++; }
        }

        foreach (var tile in tiles)
        {
            if (count >= maximum) break;
            if (Random.value * 100f >= chance) continue;
            bool element = Random.value * 100f < elementalChance;
            if (element && !HasValid(elementalPrefabs)) element = false;
            if (!element && !HasValid(decorationPrefabs)) element = true;
            if (SpawnOnTile(tile, element, type)) count++;
        }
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
        GameObject prefab = Pick(element ? elementalPrefabs : decorationPrefabs);
        if (prefab == null) return false;
        if (element && prefab.GetComponentInChildren<ElementSource>(true) == null)
        {
            Debug.LogWarning($"[ATHENA] {prefab.name} needs ElementSource to be an element.", prefab);
            return false;
        }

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
        if (randomRotation)
            facing = Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * facing;

        var anchor = new GameObject(AnchorName);
        anchor.transform.SetPositionAndRotation(anchorPosition, facing);
        anchor.transform.SetParent(tile.transform, true);
        var obj = Instantiate(prefab, anchor.transform.position, anchor.transform.rotation, anchor.transform);
        obj.name = prefab.name + "_Spawned";

        // Instantiate preserves the source prefab's active state.
        // Many ElementSource prefab roots were saved unchecked, so clones
        // silently arrived disabled. Always activate actual spawned objects.
        obj.SetActive(true);

        // A source may itself live on a disabled child of the prefab root.
        // Activate the ElementSource holder, but leave individual VFX children
        // alone because ElementSource manages their active/visible states.
        if (element)
        {
            foreach (ElementSource source in
                obj.GetComponentsInChildren<ElementSource>(true))
            {
                if (source != null && !source.gameObject.activeSelf)
                    source.gameObject.SetActive(true);
            }
        }

        obj.transform.localScale *= Mathf.Max(0.1f, objectScaleMultiplier);

        if (autoFixBuriedVisuals)
            StartCoroutine(BringVisibleToFront(anchor.transform, obj, facePoint, normal));
        if (showDebugMarkers) AddDebugMarker(anchor.transform);

        if (type == AthenaLabyrinthTile.SurfaceType.Floor) floorObjects++;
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

    IEnumerator BringVisibleToFront(Transform anchor, GameObject obj,
        Vector3 originalFacePoint, Vector3 worldNormal)
    {
        // ElementSource.Start() spawns its aura. Wait until those renderers exist.
        yield return null;
        if (anchor == null || obj == null) yield break;

        var renderers = obj.GetComponentsInChildren<Renderer>(true);
        bool hasOpaque = false;
        foreach (var r in renderers)
            if (r != null && r.enabled && r.gameObject.activeInHierarchy &&
                !(r is ParticleSystemRenderer)) hasOpaque = true;

        bool found = false;
        float minimumProjection = float.PositiveInfinity;
        foreach (var r in renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (hasOpaque && r is ParticleSystemRenderer) continue;
            Bounds b = r.bounds;
            float extent = Mathf.Abs(worldNormal.x) * b.extents.x +
                Mathf.Abs(worldNormal.y) * b.extents.y +
                Mathf.Abs(worldNormal.z) * b.extents.z;
            minimumProjection = Mathf.Min(minimumProjection,
                Vector3.Dot(worldNormal, b.center) - extent);
            found = true;
        }
        if (!found)
        {
            Debug.LogWarning($"[ATHENA] {obj.name} has no active renderers. Check its visual prefab/aura.", obj);
            yield break;
        }
        float targetProjection = Vector3.Dot(worldNormal, originalFacePoint) +
            Mathf.Max(0f, surfaceOffset);
        float correction = targetProjection - minimumProjection;
        if (correction > 0f)
            anchor.position += worldNormal * Mathf.Min(correction, Mathf.Max(0f, maxExtraOutwardPush));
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
