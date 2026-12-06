using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Editor-only natural river/lake shore dressing, including large bank stones,
/// pebbles, reeds and bridges. Preserves legacy Phase-2 Shore Prefabs / Count fields.
/// No sculpting here: UniversalWaterTerrainCarver on WaterSystem does that safely.
/// Attach to each permanent lake or river, NOT to random ponds / the ocean.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(UniversalWaterBody))]
public class UniversalWaterShorelineDecor : MonoBehaviour
{
    [Header("References")]
    public UniversalWaterBody water;
    public Terrain terrain;

    [Header("Terrain-Aware Bank Shape (for UniversalWaterTerrainCarver)")]
    public bool includeInTerrainCarving = true;
    [Min(.1f)] public float carveDepth = 2f;
    [Min(.2f)] public float bankWidth = 4f;
    [Min(.01f)] public float waterEdgeDepth = .2f;
    [Min(.2f)] public float underwaterSlopeWidth = 4f;

    [Header("Old Shore Prefabs (Phase 2 compatible)")]
    public GameObject[] shorePrefabs;
    [Min(0)] public int count = 0;
    [Min(0f)] public float distanceOutsideWater = 1.0f;
    [Min(0f)] public float minSpacing = 1.6f;
    [Min(0f)] public float maxTerrainHeightDifference = 3f;
    public Vector2 randomScale = new Vector2(0.8f, 1.25f);

    [Header("Bank Rocks / Fallen Logs (optional)")]
    public GameObject[] bankPrefabs;
    [Min(0)] public int bankCount = 18;
    public Vector2 bankDistance = new Vector2(1f, 3.5f);
    public Vector2 bankScale = new Vector2(.85f, 1.3f);

    [Header("Pebbles (optional)")]
    public GameObject[] pebblePrefabs;
    [Min(0)] public int pebbleCount = 90;
    public Vector2 pebbleDistance = new Vector2(.15f, 2.5f);
    public Vector2 pebbleScale = new Vector2(.6f, 1.25f);

    [Header("Reeds / Cattails / Flowers (optional)")]
    public GameObject[] reedPrefabs;
    [Min(0)] public int reedCount = 65;
    public Vector2 reedDistance = new Vector2(.1f, 1.8f);
    public Vector2 reedScale = new Vector2(.75f, 1.2f);

    [Header("River Bridges (optional, ignored for lakes)")]
    [Tooltip("Bridge prefab should be centered on the deck, spanning along its local Z axis.")]
    public GameObject bridgePrefab;
    [Min(0)] public int bridgeCount = 1;
    [Min(0f)] public float bridgeDeckHeightAboveWater = .65f;
    [Min(0f)] public float bridgeBankOverlap = 1.5f;
    [Tooltip("Bridge model's local-Z length in world units when its transform Scale is (1,1,1).")]
    [Min(.1f)] public float bridgeModelLength = 10f;
    public bool fitBridgeLengthToRiver = true;
    [Min(0f)] public float bridgeDecorClearanceRadius = 7f;

    [Header("Placement Rules")]
    public int seed = 90210;
    [Min(1)] public int attemptsPerObject = 35;
    public bool randomYRotation = true;
    public bool alignObjectsToTerrain = false;
    public bool avoidGodStatues = true;
    [Min(0f)] public float extraStatueMargin = 2f;
    public bool printSummary = true;

    private const string GeneratedName = "_GeneratedWaterShoreDecor";
    private readonly List<Vector3> usedPositions = new List<Vector3>();
    private readonly List<float> usedRadii = new List<float>();
    private readonly List<Vector3> bridgeCenters = new List<Vector3>();
    private System.Random rng;

    private void Reset()
    {
        water = GetComponent<UniversalWaterBody>();
        if (water != null && water.shape == UniversalWaterBody.WaterShape.River)
        {
            carveDepth = 1.2f;
            bridgeCount = 1;
        }
        else bridgeCount = 0;
    }

    [ContextMenu("GENERATE: Banks + Pebbles + Reeds + Bridges (Edit Mode)")]
    public void Generate()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[WATER SHORE] Generate shores in Edit Mode only.", this);
            return;
        }
        if (water == null) water = GetComponent<UniversalWaterBody>();
        if (terrain == null) terrain = Terrain.activeTerrain;
        if (water == null || terrain == null || terrain.terrainData == null)
        {
            Debug.LogError("[WATER SHORE] Assign Water Body and Terrain first.", this);
            return;
        }
        if (water.shape == UniversalWaterBody.WaterShape.Ocean)
        {
            Debug.LogWarning("[WATER SHORE] Ocean's rectangular mesh edge isn't a shore. " +
                "Place shoreline builders on the island terrain/individual coves instead.", this);
            return;
        }
        if (water.shape == UniversalWaterBody.WaterShape.River &&
            (water.riverPoints == null || water.riverPoints.Length < 2))
        {
            Debug.LogWarning("[WATER SHORE] River needs at least two assigned River Points.", this);
            return;
        }
        Clear();
        GameObject rootObject = new GameObject(GeneratedName);
        rootObject.transform.SetParent(transform, false);
        rootObject.transform.localPosition = Vector3.zero;
        rootObject.transform.localRotation = Quaternion.identity;
#if UNITY_EDITOR
        UnityEditor.Undo.RegisterCreatedObjectUndo(rootObject, "Generate water shoreline");
#endif
        rng = new System.Random(seed);
        usedPositions.Clear(); usedRadii.Clear(); bridgeCenters.Clear();

        Transform bridgeRoot = NewGroup(rootObject.transform, "Bridges");
        Transform bankRoot = NewGroup(rootObject.transform, "Banks");
        Transform pebbleRoot = NewGroup(rootObject.transform, "Pebbles");
        Transform reedRoot = NewGroup(rootObject.transform, "Reeds");
        Transform legacyRoot = NewGroup(rootObject.transform, "OtherShoreDecor");

        int bridges = GenerateBridges(bridgeRoot);
        int banks = Scatter(bankPrefabs, bankCount, bankDistance, bankScale, Mathf.Max(2f, minSpacing), bankRoot);
        int pebbles = Scatter(pebblePrefabs, pebbleCount, pebbleDistance, pebbleScale, Mathf.Max(.35f, minSpacing * .35f), pebbleRoot);
        int reeds = Scatter(reedPrefabs, reedCount, reedDistance, reedScale, Mathf.Max(.65f, minSpacing * .65f), reedRoot);
        int other = Scatter(shorePrefabs, count, new Vector2(distanceOutsideWater,
            distanceOutsideWater + bankWidth * .5f), randomScale, minSpacing, legacyRoot);
        if (printSummary)
            Debug.Log("[WATER SHORE] " + water.name + ": bridges=" + bridges + ", bank objects=" + banks +
                ", pebbles=" + pebbles + ", reeds=" + reeds + ", others=" + other + ". " +
                "If count is 0, check prefab assignments, terrain heights and spacing.", this);
#if UNITY_EDITOR
        if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    [ContextMenu("GENERATE: Shore Decorations (Edit Mode)")]
    public void GenerateLegacyMenu() => Generate();

    [ContextMenu("CLEAR: Generated Shore Decorations (Edit Mode)")]
    public void Clear()
    {
        if (Application.isPlaying) return;
        Transform existing = transform.Find(GeneratedName);
        if (existing == null) return;
#if UNITY_EDITOR
        UnityEditor.Undo.DestroyObjectImmediate(existing.gameObject);
#else
        DestroyImmediate(existing.gameObject);
#endif
    }

    private int Scatter(GameObject[] options, int desired, Vector2 distance, Vector2 scale,
        float spacing, Transform parent)
    {
        if (options == null || options.Length == 0 || desired <= 0) return 0;
        List<GameObject> valid = new List<GameObject>();
        foreach (GameObject prefab in options)
        {
            if (prefab == null) continue;
            if (prefab.GetComponentInChildren<ElementSource>(true) != null)
            {
                Debug.LogWarning("[WATER SHORE] Avoid ElementSource prefabs in natural shore decoration: " + prefab.name, this);
                continue;
            }
            valid.Add(prefab);
        }
        if (valid.Count == 0) return 0;
        int actual = 0;
        for (int i = 0; i < desired; i++)
        {
            bool placed = false;
            for (int a = 0; a < attemptsPerObject; a++)
            {
                float d = Mathf.Lerp(distance.x, distance.y, (float)rng.NextDouble());
                if (!TrySampleShore(Mathf.Max(0f, d), out Vector3 point, out float waterY, out Vector3 shoreNormal)) break;
                if (!IsOnTerrain(point)) continue;
                point.y = TerrainHeight(point);
                if (Mathf.Abs(point.y - waterY) > maxTerrainHeightDifference) continue;
                if (avoidGodStatues && TooCloseToStatue(point)) continue;
                bool crowded = false;
                for (int n = 0; n < usedPositions.Count; n++)
                    if (DistanceXZ(usedPositions[n], point) < usedRadii[n] + spacing) { crowded = true; break; }
                if (crowded) continue;
                for (int n = 0; n < bridgeCenters.Count; n++)
                    if (DistanceXZ(bridgeCenters[n], point) < bridgeDecorClearanceRadius + spacing)
                    { crowded = true; break; }
                if (crowded) continue;
                GameObject prefab = valid[rng.Next(valid.Count)];
                GameObject obj = Spawn(prefab, parent);
                if (obj == null) continue;
                obj.transform.position = point;
                float yaw = randomYRotation ? (float)rng.NextDouble() * 360f : 0f;
                obj.transform.rotation = alignObjectsToTerrain
                    ? Quaternion.FromToRotation(Vector3.up, TerrainNormal(point)) * Quaternion.Euler(0f, yaw, 0f)
                    : Quaternion.Euler(0f, yaw, 0f);
                float s = Mathf.Lerp(scale.x, scale.y, (float)rng.NextDouble());
                obj.transform.localScale *= Mathf.Max(.05f, s);
                usedPositions.Add(point); usedRadii.Add(spacing);
                actual++;
                placed = true;
                break;
            }
            if (!placed && i == 0)
                Debug.LogWarning("[WATER SHORE] Could not fit " + parent.name + " near " + water.name +
                    ". Reduce spacing or loosen Max Terrain Height Difference.", this);
        }
        return actual;
    }

    private int GenerateBridges(Transform parent)
    {
        if (water.shape != UniversalWaterBody.WaterShape.River || bridgePrefab == null || bridgeCount <= 0) return 0;
        List<Vector3> route = ValidRiverPoints();
        if (route.Count < 2) return 0;
        float total = 0f;
        for (int i = 0; i < route.Count - 1; i++) total += DistanceXZ(route[i], route[i + 1]);
        if (total < 1f) return 0;
        int placed = 0;
        for (int k = 0; k < bridgeCount; k++)
        {
            float percent = (k + 1f) / (bridgeCount + 1f);
            float jitter = ((float)rng.NextDouble() - .5f) * .09f;
            float targetLength = total * Mathf.Clamp(percent + jitter, .1f, .9f);
            float passed = 0f;
            for (int i = 0; i < route.Count - 1; i++)
            {
                Vector3 a = route[i], b = route[i + 1];
                float length = DistanceXZ(a, b);
                if (passed + length < targetLength) { passed += length; continue; }
                float t = length < .001f ? 0f : Mathf.Clamp01((targetLength - passed) / length);
                Vector3 center = Vector3.Lerp(a, b, t);
                Vector3 tangent = b - a; tangent.y = 0f;
                if (tangent.sqrMagnitude < .01f) break;
                tangent.Normalize();
                if (avoidGodStatues && TooCloseToStatue(center)) break;
                center.y += water.transform.TransformVector(Vector3.up * water.surfaceHeightOffset).y + bridgeDeckHeightAboveWater;
                GameObject instance = Spawn(bridgePrefab, parent);
                if (instance == null) break;
                instance.transform.position = center;
                Vector3 across = new Vector3(-tangent.z, 0f, tangent.x);
                instance.transform.rotation = Quaternion.LookRotation(across, Vector3.up);
                if (fitBridgeLengthToRiver)
                {
                    Vector3 localScale = instance.transform.localScale;
                    localScale.z *= (water.riverWidth + bridgeBankOverlap * 2f) / Mathf.Max(.1f, bridgeModelLength);
                    instance.transform.localScale = localScale;
                }
                instance.name = "GeneratedBridge_" + placed;
                bridgeCenters.Add(center);
                // Reserve this crossing from later re-generated ordinary decoration.
                GameObject keepClear = new GameObject("NoDecor_BridgeLanding_" + placed);
                keepClear.transform.SetParent(instance.transform, false);
                keepClear.transform.localPosition = Vector3.zero;
                UniversalDecorZone zone = keepClear.AddComponent<UniversalDecorZone>();
                zone.blockAllDecoration = true;
                zone.shape = UniversalDecorZone.Shape.Circle;
                zone.radius = bridgeDecorClearanceRadius;
                zone.extraClearance = 0f;
                placed++;
                break;
            }
        }
        return placed;
    }

    private bool TrySampleShore(float outsideDistance, out Vector3 worldPoint,
        out float waterLevel, out Vector3 outNormal)
    {
        worldPoint = transform.position;
        waterLevel = transform.position.y;
        outNormal = Vector3.forward;
        if (water.shape == UniversalWaterBody.WaterShape.PondOrLake)
        {
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            Vector3 local = new Vector3(cos * water.pondRadii.x, water.surfaceHeightOffset,
                sin * water.pondRadii.y);
            Vector3 normal = new Vector3(cos / Mathf.Max(.01f, water.pondRadii.x), 0f,
                sin / Mathf.Max(.01f, water.pondRadii.y)).normalized;
            local += normal * outsideDistance;
            worldPoint = water.transform.TransformPoint(local);
            outNormal = water.transform.TransformDirection(normal).normalized;
            waterLevel = water.transform.TransformPoint(new Vector3(0f, water.surfaceHeightOffset, 0f)).y;
            return true;
        }
        List<Vector3> route = ValidRiverPoints();
        if (route.Count < 2) return false;
        float total = 0;
        for (int i = 0; i < route.Count - 1; i++) total += DistanceXZ(route[i], route[i + 1]);
        if (total < .001f) return false;
        float target = (float)rng.NextDouble() * total;
        float walked = 0f;
        for (int i = 0; i < route.Count - 1; i++)
        {
            float length = DistanceXZ(route[i], route[i + 1]);
            if (walked + length < target && i < route.Count - 2) { walked += length; continue; }
            float t = length < .001f ? 0f : Mathf.Clamp01((target - walked) / length);
            Vector3 center = Vector3.Lerp(route[i], route[i + 1], t);
            Vector3 heading = route[i + 1] - route[i]; heading.y = 0;
            if (heading.sqrMagnitude < .001f) return false;
            heading.Normalize();
            Vector3 side = new Vector3(-heading.z, 0f, heading.x) * (rng.NextDouble() < .5 ? 1f : -1f);
            worldPoint = center + side * (water.riverWidth * .5f + outsideDistance);
            waterLevel = center.y + water.transform.TransformVector(Vector3.up * water.surfaceHeightOffset).y;
            outNormal = side;
            return true;
        }
        return false;
    }

    private List<Vector3> ValidRiverPoints()
    {
        List<Vector3> result = new List<Vector3>();
        if (water.riverPoints != null)
            foreach (Transform t in water.riverPoints) if (t != null) result.Add(t.position);
        return result;
    }

    private bool IsOnTerrain(Vector3 p)
    {
        Vector3 origin = terrain.transform.position, size = terrain.terrainData.size;
        return p.x >= origin.x && p.x <= origin.x + size.x && p.z >= origin.z && p.z <= origin.z + size.z;
    }
    private float TerrainHeight(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;
    private Vector3 TerrainNormal(Vector3 p)
    {
        Vector3 d = p - terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        return terrain.terrainData.GetInterpolatedNormal(Mathf.Clamp01(d.x / size.x), Mathf.Clamp01(d.z / size.z));
    }
    private bool TooCloseToStatue(Vector3 p)
    {
        foreach (PermanentGodStatueClearing statue in FindObjectsByType<PermanentGodStatueClearing>(FindObjectsSortMode.None))
            if (statue != null && statue.gameObject.scene == gameObject.scene &&
                DistanceXZ(p, statue.transform.position) < statue.clearanceRadius + extraStatueMargin) return true;
        return false;
    }
    private static float DistanceXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z; return Mathf.Sqrt(dx * dx + dz * dz);
    }
    private static Transform NewGroup(Transform parent, string name)
    {
        GameObject child = new GameObject(name); child.transform.SetParent(parent, false);
        return child.transform;
    }
    private GameObject Spawn(GameObject prefab, Transform parent)
    {
#if UNITY_EDITOR
        GameObject instance = UnityEditor.PrefabUtility.InstantiatePrefab(prefab,gameObject.scene) as GameObject;
        if (instance == null) instance = Instantiate(prefab);
        UnityEditor.Undo.RegisterCreatedObjectUndo(instance,"Generate shoreline object");
#else
        GameObject instance = Instantiate(prefab);
#endif
        instance.transform.SetParent(parent, true);
        return instance;
    }
}
