using System.Collections.Generic;
using UnityEngine;

// Spawn once per trial. Run before the ordinary Start-time resource census.
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public class RandomWeatherCloudSpawner : MonoBehaviour
{
    [Header("Clouds (each weather has its own quota)")]
    [Min(0)] public int clearCount = 2;
    [Min(0)] public int snowCount = 2;
    [Min(0)] public int rainCount = 2;
    [Min(0)] public int stormCount = 2;
    [Min(1)] public int chargesPerCloud = 3;
    [Min(.1f)] public float weatherDuration = 45f;
    [Min(0f)] public float pickupCooldown = 2f;
    public bool countsForWrath = true;
    [Tooltip("Optional existing WeatherChanger prefab. Leave empty to generate puffy sphere clouds.")]
    public WeatherChanger cloudPrefab;
    [Tooltip("Optional URP Lit material with a white base color for generated clouds.")]
    public Material cloudMaterial;

    [Header("Terrain placement")]
    public Terrain terrain;
    [Tooltip("Optional box defining playable X/Z bounds. Useful for beaches and arenas.")]
    public BoxCollider spawnBounds;
    [Tooltip("For non-terrain maps without Spawn Bounds, use this area centered on this object.")]
    public Vector2 fallbackArea = new Vector2(60f, 60f);
    [Tooltip("Select ONLY walkable ground layers. Exclude ocean, hazards, props and players.")]
    public LayerMask groundMask;
    [Tooltip("Optional layers containing water, lava or obstacles. Reject overlapping positions.")]
    public LayerMask blockedMask;
    [Min(0)] public float borderPadding = 3f;
    [Min(.1f)] public float heightAboveGround = .9f;
    [Min(.1f)] public float triggerRadius = 1.3f;
    [Min(.1f)] public float minSeparation = 7f;
    [Min(0)] public float playerClearance = 8f;
    [Range(0, 89)] public float maxGroundSlope = 35f;
    [Min(1)] public int attemptsPerCloud = 100;
    [Min(1)] public float raycastExtraHeight = 100f;
    public Transform player;
    public Transform spawnedParent;
    public bool spawnOnStart = true;
    public bool logEvents = true;

    private readonly List<Vector3> placed = new List<Vector3>();
    private Material runtimeMaterial;
    private bool spawned;
    [SerializeField] private int spawnedCount;

    private void Start() { if (spawnOnStart) SpawnClouds(); }

    [ContextMenu("Spawn Clouds Once (Play Mode)")]
    public void SpawnClouds()
    {
        if (!Application.isPlaying || spawned) return;
        if (groundMask.value == 0)
        { Debug.LogWarning("[CLOUDS] Assign a walkable Ground Mask before spawning.", this); return; }
        if (terrain == null)
            foreach (var t in Terrain.activeTerrains)
                if (t.gameObject.scene == gameObject.scene) { terrain = t; break; }
        if (player == null)
            foreach (var p in FindObjectsByType<PlayerElements>(FindObjectsSortMode.None))
                if (p.gameObject.scene == gameObject.scene) { player = p.transform; break; }
        if (cloudPrefab == null && cloudMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) { Debug.LogError("[CLOUDS] Assign a cloud material.", this); return; }
            runtimeMaterial = new Material(shader) { name = "Runtime Cloud Material" };
            if (runtimeMaterial.HasProperty("_Smoothness")) runtimeMaterial.SetFloat("_Smoothness", .3f);
        }
        spawned = true;
        Physics.SyncTransforms();
        var requests = new List<WeatherType>();
        Add(requests, WeatherType.Clear, clearCount);
        Add(requests, WeatherType.Snow, snowCount);
        Add(requests, WeatherType.Rain, rainCount);
        Add(requests, WeatherType.Storm, stormCount);
        for (int i = requests.Count - 1; i > 0; i--)
        { int j = Random.Range(0, i + 1); var w = requests[i]; requests[i] = requests[j]; requests[j] = w; }
        Bounds bounds = GetBounds();
        // Inactive staging ensures all per-instance fields are set before Awake.
        GameObject staging = new GameObject("WeatherCloudStaging");
        staging.transform.SetParent(transform, false);
        staging.SetActive(false);
        foreach (var type in requests)
        {
            if (!TryPosition(bounds, out Vector3 point))
            { Debug.LogWarning("[CLOUDS] No valid position for " + type + ". Check bounds, masks and separation.", this); continue; }
            WeatherChanger cloud = cloudPrefab != null
                ? Instantiate(cloudPrefab, point, Quaternion.identity, staging.transform)
                : BuildCloud(staging.transform, point);
            cloud.name = type + "Cloud_" + (spawnedCount + 1);
            cloud.newWeather = type;
            cloud.startingCharges = Mathf.Max(1, chargesPerCloud);
            cloud.lastsSeconds = weatherDuration;
            cloud.pickupCooldown = pickupCooldown;
            cloud.countsForWrath = countsForWrath;
            cloud.tintByWeather = true;
            // A single prefab reused for all weather types must not carry a wrong elemental association.
            cloud.preferredElement = null;
            cloud.gameObject.SetActive(true);
            cloud.transform.SetParent(spawnedParent != null ? spawnedParent : transform, true);
            placed.Add(point);
            spawnedCount++;
        }
        Destroy(staging);
        if (logEvents) Debug.Log($"[CLOUDS] Spawned {spawnedCount}/{requests.Count} weather resources.", this);
    }

    private static void Add(List<WeatherType> list, WeatherType type, int count)
    { for (int i = 0; i < Mathf.Max(0, count); i++) list.Add(type); }

    private Bounds GetBounds()
    {
        if (spawnBounds != null) return spawnBounds.bounds;
        if (terrain != null && terrain.terrainData != null)
        { Vector3 size = terrain.terrainData.size; return new Bounds(terrain.transform.position + size * .5f, size); }
        return new Bounds(transform.position, new Vector3(Mathf.Max(1, fallbackArea.x), 2f, Mathf.Max(1, fallbackArea.y)));
    }

    private bool TryPosition(Bounds b, out Vector3 point)
    {
        float padX = Mathf.Min(borderPadding, b.extents.x * .8f);
        float padZ = Mathf.Min(borderPadding, b.extents.z * .8f);
        for (int i = 0; i < Mathf.Max(1, attemptsPerCloud); i++)
        {
            float x = Random.Range(b.min.x + padX, b.max.x - padX);
            float z = Random.Range(b.min.z + padZ, b.max.z - padZ);
            var origin = new Vector3(x, b.max.y + raycastExtraHeight, z);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, b.size.y + 2f * raycastExtraHeight, groundMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.gameObject.scene != gameObject.scene || Vector3.Angle(hit.normal, Vector3.up) > maxGroundSlope) continue;
            Vector3 p = hit.point + Vector3.up * heightAboveGround;
            if (player != null && Vector3.Distance(p, player.position) < playerClearance) continue;
            if (placed.Exists(q => (q - p).sqrMagnitude < minSeparation * minSeparation)) continue;
            if (blockedMask.value != 0 && Physics.CheckSphere(p, triggerRadius, blockedMask, QueryTriggerInteraction.Collide)) continue;
            point = p; return true;
        }
        point = default; return false;
    }

    private WeatherChanger BuildCloud(Transform parent, Vector3 point)
    {
        GameObject root = new GameObject("WeatherCloud");
        root.transform.SetParent(parent, false);
        root.transform.position = point;
        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true; trigger.radius = triggerRadius;
        // A kinematic Rigidbody also supports players with nonstandard trigger setups.
        var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
        Material mat = cloudMaterial != null ? cloudMaterial : runtimeMaterial;
        Puff(root.transform, mat, new Vector3(-.65f, 0, 0), new Vector3(1.25f, .85f, 1.1f));
        Puff(root.transform, mat, new Vector3(0, .22f, 0), new Vector3(1.5f, 1.25f, 1.25f));
        Puff(root.transform, mat, new Vector3(.65f, 0, 0), new Vector3(1.25f, .8f, 1.1f));
        Puff(root.transform, mat, new Vector3(.28f, -.13f, .32f), new Vector3(1.1f, .7f, 1.1f));
        return root.AddComponent<WeatherChanger>();
    }

    private static void Puff(Transform parent, Material mat, Vector3 pos, Vector3 scale)
    {
        GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        puff.name = "Cloud Puff";
        puff.transform.SetParent(parent, false); puff.transform.localPosition = pos; puff.transform.localScale = scale;
        Collider c = puff.GetComponent<Collider>(); c.enabled = false; Destroy(c);
        puff.GetComponent<Renderer>().sharedMaterial = mat;
    }
    private void OnDestroy() { if (runtimeMaterial != null) Destroy(runtimeMaterial); }
}
