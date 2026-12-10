using System;
using System.Collections.Generic;
using UnityEngine.AI;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Water gameplay and one shared resource pool per UniversalWaterBody (pond, river, ocean):
/// Water/Ice touch, finite energy, depleted tint, freeze/thaw, drag, buoyancy,
/// swim-up and currents. No collider required to detect water contact.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(UniversalWaterBody))]
public class UniversalWaterGameplay : MonoBehaviour
{
    public enum DepthMode { Shallow, SampleTerrain, Deep }

    [Header("References")]
    public UniversalWaterBody body;
    public UniversalWaterRules rules;
    public PlayerElements player;
    public Terrain depthTerrain;

    [Header("Elemental Energy")]
    public bool giveElementOnContact = true;
    public bool finiteElementEnergy = true;
    [Min(1)] public int startingGrants = 8;
    public bool oneGrantPerEntry = true;
    [Tooltip("The water stays physically present when elemental power runs out.")]
    public bool continueWaterPhysicsWhenDepleted = true;
    [Tooltip("Print a Console line whenever a successful absorption consumes water energy.")]
    public bool logEnergyOnSuccessfulAbsorption = true;

    [Header("Shared Resource / Void Access")]
    public bool excludeFromElementalResources = false;
    public bool countsForWrath = true;
    public bool allowVoidAbsorption = true;
    [Tooltip("Optional accessible shore positions. If empty, sample the baked NavMesh near the water surface.")]
    public Transform[] voidAccessPoints;
    [Range(1, 24)] public int maximumVoidAccessPoints = 8;
    [Tooltip("Retry automatically when water initializes before the navigation mesh.")]
    public bool retryMissingVoidAccess = true;
    [Min(1f)] public float voidAccessRetrySeconds = 5f;
    [SerializeField] private int generatedVoidAccessCount;
    private float nextVoidAccessRetry;
    [Min(.5f)] public float shoreSampleDistance = 4f;
    [Min(.1f)] public float maximumShoreHeightDifference = 3f;
    private readonly List<ElementSource> voidProxies = new List<ElementSource>();
    private bool warnedNoAccess;
    private static Material defaultBlackWaterMaterial;
    public bool IsOcean => body != null && body.shape == UniversalWaterBody.WaterShape.Ocean;
    public int ResourceChargesRemaining => initialized ? Mathf.Clamp(remainingGrants, 0, StartingGrants) : StartingGrants;
    public bool IsSoulRiver
    {
        get
        {
            for (Transform t = transform; t != null; t = t.parent)
                if (t.GetComponent("HadesRiverOfSouls") != null) return true;
            return false;
        }
    }
    public bool IsElementalResource => isActiveAndEnabled && !excludeFromElementalResources && !IsSoulRiver &&
        giveElementOnContact && finiteElementEnergy && rules != null && rules.waterElement != null;
    public ElementData OriginalWaterElement => rules != null ? rules.waterElement : null;
    public ElementData CurrentWaterElement => rules == null ? null : isFrozen ? rules.iceElement : rules.waterElement;
    public bool CanVoidDrain => IsElementalResource && allowVoidAbsorption && !isDepleted && ResourceChargesRemaining > 0 && CurrentWaterElement != null;

    [Header("Weather and ice")]
    public bool respondToWeather = true;
    public bool startFrozen = false;
    [Tooltip("Optional: adds a MeshCollider on the generated ice surface while frozen. Use on lakes/ponds only initially; not NavMesh baking.")]
    public bool solidWhenFrozen = false;

    [Header("Depth and movement")]
    public bool applyWaterMovement = true;
    public DepthMode depthMode = DepthMode.SampleTerrain;
    [Min(0f)] public float manualDepth = 3f;
    [Tooltip("For a flat pond overlay, choose Shallow. For an ocean choose Deep, even if islands are meshes.")]
    [Min(0f)] public float contactTolerance = 0.35f;
    public bool allowSwimUpWithSpace = true;
    [Tooltip("Current in world X/Z for lakes and oceans. Rivers use their waypoint direction if enabled.")]
    public Vector3 currentDirection = Vector3.zero;
    [Min(0f)] public float currentMultiplier = 1f;
    public bool riverFollowsWaypoints = true;

    [Header("Runtime (read only)")]
    [SerializeField] private bool isFrozen;
    [SerializeField] private bool isDepleted;
    [SerializeField] private int remainingGrants;
    [SerializeField] private bool playerInside;
    [SerializeField] private bool playerInDeepWater;

    public bool IsFrozen => isFrozen;
    public bool IsDepleted => isDepleted;
    public int RemainingGrants => remainingGrants;
    public int StartingGrants => Mathf.Max(1, startingGrants);
    public bool PlayerInside => playerInside;

    public static event Action<UniversalWaterGameplay, PlayerElements, ElementData> PlayerAbsorbedWater;
    public event Action<UniversalWaterGameplay> Depleted;
    public event Action<UniversalWaterGameplay, bool> FrozenChanged;

    private Rigidbody playerBody;
    private Collider playerCollider;
    private Renderer waterRenderer;
    private MeshCollider frozenCollider;
    private bool initialized;
    private bool grantedDuringEntry;
    private float nextGrantTime;
    private float nextPlayerLookup;
    private float nextRendererLookup;
    private WeatherManager subscribedWeather;
    private bool weatherInitialized;
    private bool observedWeather;
    private WeatherType lastObservedWeather;
    private bool cachedVisualSettings;
    private bool originalRipple;
    private bool originalScroll;
    private bool pendingAppearance = true;
    private MaterialPropertyBlock colorBlock;
    private float surfaceLevel;
    private Vector3 flowDirection;
    private bool warnedNoElement;

    private void Awake()
    {
        if (body == null) body = GetComponent<UniversalWaterBody>();
        colorBlock = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (Application.isPlaying) SubscribeWeather();
    }

    private void Start()
    {
        if (IsSoulRiver) { enabled = false; return; }
        if (!initialized) InitializeRuntimeState();
        // Water owns its charge pool. Legacy sources on this same body must not collect independently.
        if (IsElementalResource)
            foreach (ElementSource oldSource in GetComponentsInChildren<ElementSource>(true))
                if (oldSource != null && !oldSource.IsWaterProxy) oldSource.enabled = false;
        FindPlayer();
        SubscribeWeather();
        if (respondToWeather && WeatherManager.Instance != null)
            ApplyWeather(WeatherManager.Instance.Current);
        pendingAppearance = true;
        RefreshAppearance();
        BuildVoidAccessPoints();
    }

    /// <summary>Called by procedural pond spawner after serialized defaults are assigned.</summary>
    public void InitializeRuntimeState()
    {
        if (body == null) body = GetComponent<UniversalWaterBody>();
        remainingGrants = Mathf.Max(1, startingGrants);
        isDepleted = false;
        isFrozen = startFrozen;
        initialized = true;
        playerInside = false;
        grantedDuringEntry = false;
        nextGrantTime = 0f;
        pendingAppearance = true;
        if (Application.isPlaying) RefreshAppearance();
        SyncVoidProxies();
    }

    private void SubscribeWeather()
    {
        if (!Application.isPlaying) return;
        WeatherManager current = respondToWeather ? WeatherManager.Instance : null;
        if (subscribedWeather != current || !weatherInitialized)
        {
            if (subscribedWeather != null) subscribedWeather.WeatherChanged -= ApplyWeather;
            subscribedWeather = current;
            if (subscribedWeather != null)
            {
                subscribedWeather.WeatherChanged += ApplyWeather;
                if (initialized) ApplyWeather(subscribedWeather.Current);
            }
            weatherInitialized = true;
        }
    }

    private void OnDisable()
    {
        if (subscribedWeather != null) subscribedWeather.WeatherChanged -= ApplyWeather;
        subscribedWeather = null;
        weatherInitialized = false;
        playerInside = false;
        playerInDeepWater = false;
    }

    private void ApplyWeather(WeatherType weather)
    {
        if (!respondToWeather || rules == null) return;
        observedWeather = true;
        lastObservedWeather = weather;
        if (weather == WeatherType.Snow && rules.freezeInSnow)
            SetFrozen(true);
        else if (weather != WeatherType.Snow && rules.thawInOtherWeather)
            SetFrozen(false);
    }

    [ContextMenu("TEST: Freeze Water (Play Mode)")]
    public void Freeze() => SetFrozen(true);

    [ContextMenu("TEST: Thaw Water (Play Mode)")]
    public void Thaw() => SetFrozen(false);

    public void SetFrozen(bool value)
    {
        if (!initialized) InitializeRuntimeState();
        if (isFrozen == value) return;
        isFrozen = value;
        // Changing Water -> Ice may allow a second valid transformation even
        // if the ball is still standing in the same body of water.
        grantedDuringEntry = false;
        nextGrantTime = 0f;
        pendingAppearance = true;
        if (Application.isPlaying) RefreshAppearance();
        SyncVoidProxies();
        FrozenChanged?.Invoke(this, isFrozen);
    }

    [ContextMenu("DEBUG: Print Water Energy Status")]
    public void PrintEnergyStatus()
    {
        Debug.Log("[WATER ENERGY] " + name + ": " + remainingGrants + "/" + StartingGrants +
            " grants left; Frozen=" + isFrozen + "; Depleted=" + isDepleted +
            "; Finite=" + finiteElementEnergy + "; OneGrantPerEntry=" + oneGrantPerEntry +
            "; PlayerInside=" + playerInside + "; Counted=" + IsElementalResource +
            "; ResourceUnits=" + (IsElementalResource ? ResourceDepletionLedger.RemainingWaterUnits(this) : 0) + "/" +
            (IsElementalResource ? ResourceDepletionLedger.TotalWaterUnits(this) : 0), this);
    }

    [ContextMenu("TEST: Apply Starting Grants Now (Play Mode)")]
    public void ApplyInspectorStartingGrants()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[WATER ENERGY] Enter Play Mode before applying runtime charge counts.", this);
            return;
        }
        RestoreEnergy();
        PrintEnergyStatus();
    }

    [ContextMenu("TEST: Exhaust Water Energy (Play Mode)")]
    public void ExhaustEnergy()
    {
        if (!initialized) InitializeRuntimeState();
        if (isDepleted) return;
        remainingGrants = 0;
        SetDepleted();
    }

    [ContextMenu("TEST: Restore Water Energy (Play Mode)")]
    public void RestoreEnergy()
    {
        remainingGrants = Mathf.Max(1, startingGrants);
        isDepleted = false;
        grantedDuringEntry = false;
        nextGrantTime = 0f;
        pendingAppearance = true;
        if (Application.isPlaying) RefreshAppearance();
        SyncVoidProxies();
    }

    private void SetDepleted()
    {
        if (isDepleted) return;
        isDepleted = true;
        pendingAppearance = true;
        RefreshAppearance();
        SyncVoidProxies();
        Depleted?.Invoke(this);
    }

    private void FindPlayer()
    {
        if (player == null) player = FindFirstObjectByType<PlayerElements>();
        if (player == null) return;
        playerBody = player.GetComponent<Rigidbody>();
        playerCollider = player.GetComponent<Collider>();
        if (playerCollider == null) playerCollider = player.GetComponentInChildren<Collider>();
    }

    private void Update()
    {
        if (!Application.isPlaying || IsSoulRiver) return;
        if (!initialized) InitializeRuntimeState();
        if (retryMissingVoidAccess && CanVoidDrain && voidProxies.Count == 0 && Time.time >= nextVoidAccessRetry)
        {
            nextVoidAccessRetry = Time.time + Mathf.Max(1f, voidAccessRetrySeconds);
            BuildVoidAccessPoints();
        }
        SubscribeWeather();
        if (respondToWeather && subscribedWeather != null && rules != null)
        {
            // Also handles managers that change Current without sending an event.
            // Do not override the manual Freeze/Thaw test on every frame; only on actual weather changes.
            if (!observedWeather || lastObservedWeather != subscribedWeather.Current)
                ApplyWeather(subscribedWeather.Current);
        }
        if (pendingAppearance && Time.unscaledTime >= nextRendererLookup)
        {
            nextRendererLookup = Time.unscaledTime + .5f;
            RefreshAppearance();
        }
        if (player == null)
        {
            if (Time.unscaledTime >= nextPlayerLookup)
            {
                nextPlayerLookup = Time.unscaledTime + 1f;
                FindPlayer();
            }
            return;
        }

        Vector3 pos = player.transform.position;
        float feet = playerCollider != null ? playerCollider.bounds.min.y : pos.y - .45f;
        bool insideXZ = TryGetSurface(pos, out surfaceLevel, out flowDirection);
        bool nowInside = insideXZ && feet <= surfaceLevel + contactTolerance;
        if (!nowInside)
        {
            playerInside = false;
            playerInDeepWater = false;
            grantedDuringEntry = false;
            return;
        }
        if (!playerInside) grantedDuringEntry = false;
        playerInside = true;
        playerInDeepWater = !isFrozen && ComputeDepth(pos) >= (rules != null ? rules.deepWaterThreshold : 1.1f);
        TryGrantElement();
    }

    private void TryGrantElement()
    {
        if (!giveElementOnContact || excludeFromElementalResources || IsSoulRiver || isDepleted || player == null || rules == null) return;
        if (oneGrantPerEntry && grantedDuringEntry) return;
        if (Time.time < nextGrantTime) return;
        ElementData form = isFrozen ? rules.iceElement : rules.waterElement;
        if (form == null)
        {
            if (!warnedNoElement)
            {
                Debug.LogWarning("[WATER] Assign both Water and Ice ElementData on UniversalWaterRules: " + name, this);
                warnedNoElement = true;
            }
            return;
        }
        // Absorb() already checks ShiftingEnabled, the player's current form,
        // fusion and elemental charge. Never consume our grant on a rejected absorption.
        if (!player.Absorb(form)) return;
        PlayerAbsorbedWater?.Invoke(this, player, form);
        grantedDuringEntry = true;
        nextGrantTime = Time.time + (rules != null ? rules.touchCooldownSeconds : 1f);
        if (finiteElementEnergy)
        {
            ConsumeResourceCharge("player");
        }
        else if (logEnergyOnSuccessfulAbsorption)
        {
            Debug.Log("[WATER ENERGY] " + name + " has infinite elemental energy (Finite Element Energy OFF).", this);
        }
    }

    // Both the player and all enemy access points consume this exact pool.
    private bool ConsumeResourceCharge(string who)
    {
        if (!finiteElementEnergy || isDepleted || remainingGrants <= 0) return false;
        remainingGrants = Mathf.Max(0, remainingGrants - 1);
        if (logEnergyOnSuccessfulAbsorption)
            Debug.Log($"[WATER ENERGY] {name}: {remainingGrants}/{StartingGrants} after {who} drained {CurrentWaterElement}.", this);
        if (remainingGrants == 0) SetDepleted();
        else SyncVoidProxies();
        return true;
    }
    public bool TryDrainByVoid() => CanVoidDrain && ConsumeResourceCharge("Void");

    [ContextMenu("TEST: Drain One Water Charge (Play Mode)")]
    public void TestDrainOneWaterCharge()
    {
        if (!Application.isPlaying || !IsElementalResource) return;
        if (!initialized) InitializeRuntimeState();
        ConsumeResourceCharge("test");
        PrintEnergyStatus();
    }

    private void SyncVoidProxies()
    {
        foreach (var proxy in voidProxies) if (proxy != null) proxy.SyncWaterProxy();
    }

    [ContextMenu("BUILD: Void Water Access Points (Play Mode)")]
    public void BuildVoidAccessPoints()
    {
        if (!Application.isPlaying) return;
        foreach (var proxy in voidProxies)
            if (proxy != null) { proxy.gameObject.SetActive(false); Destroy(proxy.gameObject); }
        voidProxies.Clear();
        generatedVoidAccessCount = 0;
        nextVoidAccessRetry = Time.time + Mathf.Max(1f, voidAccessRetrySeconds);
        if (!IsElementalResource || !allowVoidAbsorption || body == null) return;
        var candidates = new List<Vector3>();
        if (voidAccessPoints != null && voidAccessPoints.Length > 0)
        {
            foreach (Transform marker in voidAccessPoints)
                if (marker != null) AddDistinct(candidates, marker.position, .5f);
        }
        else
        {
            // Sample the actual walkable shore, not an arbitrary center of a deep ocean.
            if (body.shape == UniversalWaterBody.WaterShape.River && body.riverPoints != null)
            {
                var points = body.riverPoints;
                for (int i = 0; i + 1 < points.Length; i++)
                {
                    if (points[i] == null || points[i + 1] == null) continue;
                    Vector3 a = points[i].position, b = points[i + 1].position;
                    Vector3 tangent = b - a; tangent.y = 0;
                    Vector3 side = Vector3.Cross(Vector3.up, tangent.normalized) * body.riverWidth * .48f;
                    int steps = Mathf.Clamp(Mathf.CeilToInt(tangent.magnitude / 4f), 1, 48);
                    for (int j = 0; j <= steps; j++)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (float)j / steps);
                        TryAddShore(candidates, p + side); TryAddShore(candidates, p - side);
                        TryAddShore(candidates, p + side * .75f); TryAddShore(candidates, p - side * .75f);
                    }
                }
            }
            else if (!IsOcean)
            {
                for (int i = 0; i < 64; i++)
                {
                    float angle = i * Mathf.PI * 2f / 64f;
                    Vector3 local = new Vector3(Mathf.Cos(angle) * body.pondRadii.x * .95f, body.surfaceHeightOffset, Mathf.Sin(angle) * body.pondRadii.y * .95f);
                    TryAddShore(candidates, body.transform.TransformPoint(local));
                }
            }
            else
            {
                // Sample NavMesh polygon edges, not the ocean object's center or distant border.
                // Intermediate edge points catch broad island polygons and long beaches.
                NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
                var verts = mesh.vertices;
                int stride = Mathf.Max(1, Mathf.CeilToInt(verts.Length / 8000f));
                for (int i = 0; i < verts.Length && candidates.Count < 1200; i += stride)
                    TryAddShore(candidates, verts[i]);
                int triangleStride = Mathf.Max(1, Mathf.CeilToInt(mesh.indices.Length / 3f / 3500f)) * 3;
                for (int i = 0; i + 2 < mesh.indices.Length && candidates.Count < 1200; i += triangleStride)
                {
                    Vector3 a = verts[mesh.indices[i]], b = verts[mesh.indices[i + 1]], c = verts[mesh.indices[i + 2]];
                    TryAddOceanEdge(candidates, a, b); TryAddOceanEdge(candidates, b, c); TryAddOceanEdge(candidates, c, a);
                    TryAddShore(candidates, (a + b + c) / 3f);
                }
                for (int x = 0; x <= 20 && candidates.Count < 1200; x++) for (int z = 0; z <= 20 && candidates.Count < 1200; z++)
                    TryAddShore(candidates, body.transform.TransformPoint(new Vector3((x / 20f - .5f) * body.oceanSize.x, body.surfaceHeightOffset, (z / 20f - .5f) * body.oceanSize.y)));
            }
        }
        // Spread access points apart instead of crowding one corner. They all share a single pool.
        var selected = new List<Vector3>();
        while (candidates.Count > 0 && selected.Count < Mathf.Max(1, maximumVoidAccessPoints))
        {
            int best = 0; float bestDistance = -1f;
            for (int i = 0; i < candidates.Count && selected.Count > 0; i++)
            {
                float nearest = float.PositiveInfinity;
                foreach (Vector3 p in selected) nearest = Mathf.Min(nearest, (p - candidates[i]).sqrMagnitude);
                if (nearest > bestDistance) { bestDistance = nearest; best = i; }
            }
            Vector3 position = candidates[best]; candidates.RemoveAt(best); selected.Add(position);
            var go = new GameObject("WaterVoidAccess_" + (selected.Count));
            go.SetActive(false);
            go.transform.SetParent(transform, true); go.transform.position = position;
            SphereCollider col = go.AddComponent<SphereCollider>(); col.isTrigger = true; col.enabled = false;
            ElementSource proxy = go.AddComponent<ElementSource>();
            proxy.ConfigureWaterProxy(this, selected.Count == 1);
            voidProxies.Add(proxy); go.SetActive(true);
        }
        generatedVoidAccessCount = voidProxies.Count;
        if (voidProxies.Count == 0 && !warnedNoAccess)
        {
            warnedNoAccess = true;
            Debug.LogWarning("[WATER] No accessible shore for Voids: " + name + ". Check the baked NavMesh near the water; automatic search will retry. Water is still collectible by player and counted.", this);
        }
        else if (voidProxies.Count > 0) Debug.Log($"[WATER] {name}: {voidProxies.Count} Void access points, one shared pool.", this);
    }
    private void TryAddOceanEdge(List<Vector3> points, Vector3 a, Vector3 b)
    {
        int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / 5f), 1, 12);
        for (int i = 0; i <= steps && points.Count < 1200; i++) TryAddShore(points, Vector3.Lerp(a, b, (float)i / steps));
    }
    private void TryAddShore(List<Vector3> points, Vector3 candidate)
    {
        if (!TryGetSurface(candidate, out float y, out _)) return;
        if (points.Count >= 1200) return;
        // Try the actual navmesh candidate height first (important for sloped coastlines).
        NavMeshHit hit;
        bool nearSurface = Mathf.Abs(candidate.y - y) <= maximumShoreHeightDifference;
        if (!nearSurface || !NavMesh.SamplePosition(candidate, out hit, .35f, NavMesh.AllAreas))
        {
            candidate.y = y;
            if (!NavMesh.SamplePosition(candidate, out hit, Mathf.Max(.5f, shoreSampleDistance), NavMesh.AllAreas)) return;
        }
        if (Mathf.Abs(hit.position.y - y) > maximumShoreHeightDifference) return;
        AddDistinct(points, hit.position, 2f);
    }
    private static void AddDistinct(List<Vector3> points, Vector3 p, float distance)
    {
        float sq = distance * distance;
        foreach (Vector3 other in points) if ((other - p).sqrMagnitude < sq) return;
        points.Add(p);
    }

    private void FixedUpdate()
    {
        if (!Application.isPlaying || !playerInside || isFrozen || !applyWaterMovement || playerBody == null ||
            (isDepleted && !continueWaterPhysicsWhenDepleted)) return;
        float shallowDrag = rules != null ? rules.shallowDrag : 3f;
        float buoyancy = rules != null ? rules.buoyancyAcceleration : 12.5f;
        float damping = rules != null ? rules.verticalDamping : 3f;
        float swim = rules != null ? rules.swimUpAcceleration : 8f;
        float current = rules != null ? rules.currentAcceleration : 3f;

        if (playerInDeepWater)
        {
            float upForce = buoyancy - damping * playerBody.linearVelocity.y;
            playerBody.AddForce(Vector3.up * upForce, ForceMode.Acceleration);
            if (allowSwimUpWithSpace && Keyboard.current != null && Keyboard.current.spaceKey.isPressed)
                playerBody.AddForce(Vector3.up * swim, ForceMode.Acceleration);
        }
        else
        {
            Vector3 velocity = playerBody.linearVelocity;
            velocity.y = 0f;
            playerBody.AddForce(-velocity * shallowDrag, ForceMode.Acceleration);
        }
        Vector3 flow = flowDirection.sqrMagnitude > 0.001f ? flowDirection.normalized : currentDirection.normalized;
        if (flow.sqrMagnitude > 0.001f && currentMultiplier > 0f)
            playerBody.AddForce(flow * current * currentMultiplier, ForceMode.Acceleration);
    }

    private float ComputeDepth(Vector3 worldPoint)
    {
        if (depthMode == DepthMode.Shallow) return 0f;
        if (depthMode == DepthMode.Deep) return Mathf.Max(0f, manualDepth);
        Terrain t = depthTerrain != null ? depthTerrain : Terrain.activeTerrain;
        if (t == null || t.terrainData == null) return Mathf.Max(0f, manualDepth);
        Vector3 local = worldPoint - t.transform.position;
        if (local.x < 0 || local.z < 0 || local.x > t.terrainData.size.x || local.z > t.terrainData.size.z)
            return Mathf.Max(0f, manualDepth);
        float ground = t.transform.position.y + t.terrainData.GetInterpolatedHeight(local.x / t.terrainData.size.x, local.z / t.terrainData.size.z);
        return Mathf.Max(0f, surfaceLevel - ground);
    }

    /// <summary>Geometry test in X/Z; robust for surfaces without physics colliders.</summary>
    public bool TryGetSurface(Vector3 worldPoint, out float surfaceY, out Vector3 riverCurrent)
    {
        surfaceY = transform.position.y;
        riverCurrent = Vector3.zero;
        if (body == null) body = GetComponent<UniversalWaterBody>();
        if (body == null) return false;

        if (body.shape == UniversalWaterBody.WaterShape.River)
        {
            Transform[] points = body.riverPoints;
            if (points == null || points.Length < 2) return false;
            float best = float.PositiveInfinity;
            bool found = false;
            float yOffset = body.transform.TransformVector(Vector3.up * body.surfaceHeightOffset).y;
            for (int i = 0; i < points.Length - 1; i++)
            {
                if (points[i] == null || points[i + 1] == null) continue;
                Vector3 a = points[i].position, b = points[i + 1].position;
                Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
                float lengthSq = ab.sqrMagnitude;
                if (lengthSq < 0.0001f) continue;
                Vector2 ap = new Vector2(worldPoint.x - a.x, worldPoint.z - a.z);
                float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / lengthSq);
                Vector2 closest = new Vector2(a.x, a.z) + ab * t;
                float d2 = (closest - new Vector2(worldPoint.x, worldPoint.z)).sqrMagnitude;
                if (d2 >= best) continue;
                best = d2;
                surfaceY = Mathf.Lerp(a.y, b.y, t) + yOffset;
                riverCurrent = riverFollowsWaypoints ? new Vector3(ab.x, 0f, ab.y).normalized : Vector3.zero;
                found = true;
            }
            return found && best <= Mathf.Pow(body.riverWidth * .5f, 2);
        }

        Vector3 localPos = body.transform.InverseTransformPoint(worldPoint);
        surfaceY = body.transform.TransformPoint(new Vector3(localPos.x, body.surfaceHeightOffset, localPos.z)).y;
        if (body.shape == UniversalWaterBody.WaterShape.Ocean)
            return Mathf.Abs(localPos.x) <= Mathf.Max(1f, body.oceanSize.x) * .5f &&
                   Mathf.Abs(localPos.z) <= Mathf.Max(1f, body.oceanSize.y) * .5f;
        float rx = Mathf.Max(.25f, body.pondRadii.x);
        float rz = Mathf.Max(.25f, body.pondRadii.y);
        return (localPos.x * localPos.x / (rx * rx) + localPos.z * localPos.z / (rz * rz)) <= 1f;
    }

    private void RefreshAppearance()
    {
        if (body == null) body = GetComponent<UniversalWaterBody>();
        if (body == null) return;
        Transform surface = body.transform.Find("_WaterSurfaceGenerated");
        if (surface == null) { pendingAppearance = true; return; }
        if (waterRenderer == null) waterRenderer = surface.GetComponent<MeshRenderer>();
        if (waterRenderer == null) { pendingAppearance = true; return; }
        if (!cachedVisualSettings)
        {
            originalRipple = body.animateSurface;
            originalScroll = body.scrollMaterialUVs;
            cachedVisualSettings = true;
        }
        // A frozen surface is visually still; a depleted liquid can still ripple.
        body.animateSurface = isFrozen ? false : originalRipple;
        body.scrollMaterialUVs = isFrozen ? false : originalScroll;
        Material desired = null;
        if (isDepleted)
        {
            desired = rules != null ? rules.depletedMaterial : null;
            if (desired == null)
            {
                if (defaultBlackWaterMaterial == null)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader == null) shader = Shader.Find("Unlit/Color");
                    if (shader != null)
                    {
                        defaultBlackWaterMaterial = new Material(shader) { name = "Runtime_DepletedWater", hideFlags = HideFlags.DontSave };
                        if (defaultBlackWaterMaterial.HasProperty("_BaseColor")) defaultBlackWaterMaterial.SetColor("_BaseColor", Color.black);
                        if (defaultBlackWaterMaterial.HasProperty("_Color")) defaultBlackWaterMaterial.SetColor("_Color", Color.black);
                    }
                }
                desired = defaultBlackWaterMaterial;
            }
        }
        else if (isFrozen) desired = rules != null ? rules.iceMaterial : null;
        if (desired == null && rules != null && !isFrozen) desired = rules.liquidMaterial;
        if (desired == null) desired = body.waterMaterial;
        if (desired != null && waterRenderer.sharedMaterial != desired)
            waterRenderer.sharedMaterial = desired;

        waterRenderer.GetPropertyBlock(colorBlock);
        // If an explicit depleted/ice material exists, let that material control its own color.
        if (isDepleted && (rules == null || rules.depletedMaterial == null))
        {
            Color color = Color.black;
            colorBlock.SetColor("_BaseColor", color);
            colorBlock.SetColor("_Color", color);
        }
        else if (isFrozen && (rules == null || rules.iceMaterial == null))
        {
            Color color = rules != null ? rules.frozenTint : new Color(.72f, .88f, 1f, 1f);
            colorBlock.SetColor("_BaseColor", color);
            colorBlock.SetColor("_Color", color);
        }
        else
        {
            colorBlock.Clear();
        }
        waterRenderer.SetPropertyBlock(colorBlock);
        ApplyIceCollider(surface);
        pendingAppearance = false;
    }

    private void ApplyIceCollider(Transform surface)
    {
        if (frozenCollider == null) frozenCollider = surface.GetComponent<MeshCollider>();
        if (!solidWhenFrozen || !isFrozen)
        {
            if (frozenCollider != null) frozenCollider.enabled = false;
            return;
        }
        MeshFilter mesh = surface.GetComponent<MeshFilter>();
        if (mesh == null || mesh.sharedMesh == null) return;
        if (frozenCollider == null) frozenCollider = surface.gameObject.AddComponent<MeshCollider>();
        frozenCollider.sharedMesh = null;
        frozenCollider.sharedMesh = mesh.sharedMesh;
        frozenCollider.convex = false;
        frozenCollider.isTrigger = false;
        frozenCollider.enabled = true;
    }

    private void OnDrawGizmosSelected()
    {
        if (body == null) body = GetComponent<UniversalWaterBody>();
        if (body == null) return;
        Gizmos.color = isDepleted ? new Color(.3f, .1f, .3f, .6f) : isFrozen ? Color.cyan : Color.blue;
        if (body.shape == UniversalWaterBody.WaterShape.PondOrLake)
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(body.pondRadii.x, body.pondRadii.y));
        else if (body.shape == UniversalWaterBody.WaterShape.Ocean)
            Gizmos.DrawWireCube(transform.position, new Vector3(body.oceanSize.x, .2f, body.oceanSize.y));
    }
}
