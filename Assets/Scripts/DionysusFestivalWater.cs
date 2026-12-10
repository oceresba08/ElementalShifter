using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attach ONCE to the first permanent wine river. Assign additional wine rivers.
/// Uses the existing intoxication meter and normal pond geometry.
/// Does not replace shared water, elemental, HUD or Wrath scripts.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(UniversalWaterBody))]
[DefaultExecutionOrder(900)]
public class DionysusFestivalWater : MonoBehaviour
{
    [Header("References")]
    public UniversalWaterBody wineRiver;
    [Tooltip("Other wine rivers in this scene. Do not attach a second festival controller.")]
    public UniversalWaterBody[] additionalWineRivers;
    public DionysusDrunkManager drunkManager;
    public Collider playerBodyCollider;
    public EnvironmentWrathDirector levelDirector;

    [Header("Wine river")]
    [Min(0f)] public float toxicityPerSecond = 5f;
    [Min(0f)] public float contactTolerance = 0.15f;
    [Tooltip("Extra height above the wine surface that still causes toxicity. Measured from the bottom of the ball; prevents swim-up from bypassing the hazard.")]
    [Min(0f)] public float swimHeightAllowance = 3f;
    [Tooltip("Optional: select ONLY the layer used by solid bridge decks. A bridge between the ball and the wine blocks toxicity. Leave the mask set to Nothing to disable this check.")]
    public LayerMask safeBridgeMask;
    [Min(0.1f)] public float maximumContactDepth = 8f;
    [Min(0.1f)] public float fallbackBallRadius = 0.5f;

    [Header("Freshwater recovery")]
    public bool recoverInPonds = true;
    [Min(0f)] public float maximumRecoveryPerSecond = 8f;
    [Min(0f)] public float minimumRecoveryPerSecond = 2f;
    [Min(0.1f)] public float resistanceExponent = 2f;
    public bool requireUndepletedPonds = true;
    public bool requireUnfrozenPonds = true;
    [Min(0.25f)] public float pondScanInterval = 1f;
    [Min(0f)] public float pondContactTolerance = 0.2f;

    [Header("Diagnostics (runtime)")]
    [SerializeField] private string waterStatus = "Not running";
    [SerializeField] private float currentToxicity;
    [SerializeField] private float signedRate;
    [SerializeField] private int detectedPonds;
    [SerializeField] private float wineSurfaceGap; // negative when submerged
    public bool logTransitions = true;

    private readonly List<UniversalWaterGameplay> ponds = new List<UniversalWaterGameplay>();
    private PlayerDurability health;
    private float nextScan;
    private float nextPlayerSearch;
    private readonly List<UniversalWaterBody> wineRivers = new List<UniversalWaterBody>();

    private void Awake()
    {
        if (wineRiver == null) wineRiver = GetComponent<UniversalWaterBody>();
        ConfigureWineRivers();
    }

    private void Start()
    {
        ConfigureWineRivers();
        if (wineRivers.Count == 0)
        {
            Debug.LogError("[DIONYSUS WATER] Assign a UniversalWaterBody with shape River.", this);
            enabled = false;
            return;
        }
        foreach (var river in wineRivers)
        {
            if (river.riverPoints == null || river.riverPoints.Length < 2)
                Debug.LogWarning("[DIONYSUS WATER] Assign at least two river waypoints.", river);
            var physics = river.GetComponent<UniversalWaterGameplay>();
            if (physics == null || !physics.isActiveAndEnabled)
                Debug.LogWarning("[DIONYSUS WATER] Add and enable UniversalWaterGameplay to restore swimming.", river);
        }
        if (levelDirector == null)
            levelDirector = FindFirstObjectByType<EnvironmentWrathDirector>();
        FindPlayer();
        RefreshPonds();
    }

    private void ConfigureWineRivers()
    {
        wineRivers.Clear();
        AddWineRiver(wineRiver);
        if (additionalWineRivers != null)
            foreach (var river in additionalWineRivers) AddWineRiver(river);
    }

    private void AddWineRiver(UniversalWaterBody river)
    {
        if (river == null || river.shape != UniversalWaterBody.WaterShape.River ||
            river.gameObject.scene != gameObject.scene || wineRivers.Contains(river)) return;
        wineRivers.Add(river);
        var physics = river.GetComponent<UniversalWaterGameplay>();
        if (physics == null) return;
        // Keep the shared water physics enabled. Disable ONLY resource behavior.
        physics.giveElementOnContact = false;
        physics.finiteElementEnergy = false;
        physics.excludeFromElementalResources = true;
        physics.countsForWrath = false;
        physics.allowVoidAbsorption = false;
        physics.respondToWeather = false;
        physics.startFrozen = false;
        physics.solidWhenFrozen = false;
        // Depth, currents and movement are configured by the user in the Inspector.
    }

    private void FindPlayer()
    {
        if (drunkManager == null)
        {
            foreach (var candidate in FindObjectsByType<DionysusDrunkManager>(FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != gameObject.scene) continue;
                drunkManager = candidate;
                break;
            }
        }
        if (drunkManager == null) return;
        health = drunkManager.GetComponentInParent<PlayerDurability>();
        if (health == null) health = drunkManager.GetComponentInChildren<PlayerDurability>();
        if (playerBodyCollider == null)
        {
            Transform root = health != null ? health.transform : drunkManager.transform;
            foreach (Collider candidate in root.GetComponentsInChildren<Collider>())
            {
                if (!candidate.enabled || candidate.isTrigger) continue;
                if (playerBodyCollider == null) playerBodyCollider = candidate;
                if (candidate is SphereCollider) { playerBodyCollider = candidate; break; }
            }
        }
    }

    [ContextMenu("DEBUG: Refresh Freshwater Ponds (Play Mode)")]
    public void RefreshPonds()
    {
        if (!Application.isPlaying) return;
        ponds.Clear();
        foreach (UniversalWaterGameplay water in FindObjectsByType<UniversalWaterGameplay>(FindObjectsSortMode.None))
        {
            if (water == null || !water.isActiveAndEnabled || water.gameObject.scene != gameObject.scene) continue;
            UniversalWaterBody body = water.body != null ? water.body : water.GetComponent<UniversalWaterBody>();
            if (body == null || wineRivers.Contains(body) || body.shape != UniversalWaterBody.WaterShape.PondOrLake) continue;
            ponds.Add(water);
        }
        detectedPonds = ponds.Count;
        nextScan = Time.time + Mathf.Max(0.25f, pondScanInterval);
    }

    private void LateUpdate()
    {
        if (Time.timeScale <= 0f || (levelDirector != null && levelDirector.Finished))
        {
            SetStatus("Paused or trial finished", 0f);
            return;
        }
        if (drunkManager == null)
        {
            if (Time.time >= nextPlayerSearch)
            {
                nextPlayerSearch = Time.time + 1f;
                FindPlayer();
            }
            if (drunkManager == null) { SetStatus("Missing DionysusDrunkManager", 0f); return; }
        }
        currentToxicity = drunkManager.Drunkenness;
        if (!drunkManager.isActiveAndEnabled || (health != null && health.CurrentHealth <= 0f) || currentToxicity >= 100f)
        {
            SetStatus("Player inactive or defeated", 0f);
            return;
        }
        if (Time.time >= nextScan) RefreshPonds();
        Vector3 center = health != null ? health.transform.position : drunkManager.transform.position;
        float bottom = center.y - fallbackBallRadius;
        float top = center.y + fallbackBallRadius;
        float radius = fallbackBallRadius;
        if (playerBodyCollider != null && playerBodyCollider.enabled && playerBodyCollider.gameObject.activeInHierarchy)
        {
            Bounds b = playerBodyCollider.bounds;
            center = b.center;
            bottom = b.min.y;
            top = b.max.y;
            radius = Mathf.Max(b.extents.x, b.extents.z);
        }

        // Wine takes priority if a pond overlaps the river.
        if (TouchesAnyWine(center, bottom, top, radius))
        {
            float rate = Mathf.Max(0f, toxicityPerSecond);
            SetStatus("IN WINE RIVER", rate);
            if (rate > 0f) drunkManager.AddDrunkenness(rate * Time.deltaTime);
        }
        else if (recoverInPonds && TryFindFreshwater(center, bottom, top, out UniversalWaterGameplay pond))
        {
            float fraction = Mathf.Clamp01(drunkManager.Drunkenness01);
            float resistance = Mathf.Pow(1f - fraction, Mathf.Max(0.1f, resistanceExponent));
            float low = Mathf.Max(0f, minimumRecoveryPerSecond);
            float high = Mathf.Max(low, maximumRecoveryPerSecond);
            float rate = Mathf.Lerp(low, high, resistance);
            SetStatus("SOBERING IN " + pond.name, currentToxicity > 0f ? -rate : 0f);
            if (currentToxicity > 0f && rate > 0f)
                drunkManager.ReduceDrunkenness(rate * Time.deltaTime);
        }
        else SetStatus("Dry land / no usable freshwater", 0f);
        currentToxicity = drunkManager.Drunkenness;
    }

    private bool TouchesAnyWine(Vector3 center, float bottom, float top, float radius)
    {
        wineSurfaceGap = float.PositiveInfinity;
        foreach (var river in wineRivers)
            if (river != null && river.isActiveAndEnabled && TouchesWine(river, center, bottom, top, radius))
                return true;
        return false;
    }

    private bool TouchesWine(UniversalWaterBody river, Vector3 center, float bottom, float top, float radius)
    {
        Transform[] points = river.riverPoints;
        if (points == null || points.Length < 2) return false;
        Vector2 p = new Vector2(center.x, center.z);
        float reach = Mathf.Max(0.25f, river.riverWidth * 0.5f) + radius;
        float offset = river.transform.TransformVector(Vector3.up * river.surfaceHeightOffset).y;
        for (int i = 0; i + 1 < points.Length; i++)
        {
            if (points[i] == null || points[i + 1] == null) continue;
            Vector3 a = points[i].position, b = points[i + 1].position;
            Vector2 start = new Vector2(a.x, a.z);
            Vector2 segment = new Vector2(b.x - a.x, b.z - a.z);
            if (segment.sqrMagnitude < 0.0001f) continue;
            float t = Vector2.Dot(p - start, segment) / segment.sqrMagnitude;
            // Flat ends, with a small allowance for the ball touching the edge.
            float endPadding = radius / segment.magnitude;
            if (i == 0 && t < -endPadding) continue;
            if (i == points.Length - 2 && t > 1f + endPadding) continue;
            t = Mathf.Clamp01(t);
            if ((p - (start + segment * t)).sqrMagnitude > reach * reach) continue;
            float surface = Mathf.Lerp(a.y, b.y, t) + offset;
            float gap = bottom - surface;
            if (float.IsPositiveInfinity(wineSurfaceGap) || Mathf.Abs(gap) < Mathf.Abs(wineSurfaceGap))
                wineSurfaceGap = gap;
            if (gap > Mathf.Max(0f, contactTolerance) + Mathf.Max(0f, swimHeightAllowance) ||
                top < surface - maximumContactDepth) continue;
            // Only intentionally configured solid bridge decks can shelter the player.
            // Ordinary water movement and freshwater contact checks stay unchanged.
            if (safeBridgeMask.value != 0 && gap >= 0f)
            {
                Vector3 origin = new Vector3(center.x, bottom + 0.05f, center.z);
                float distance = gap + 0.05f;
                if (Physics.Raycast(origin, Vector3.down, distance, safeBridgeMask,
                    QueryTriggerInteraction.Ignore)) continue;
            }
            return true;
        }
        return false;
    }

    private bool TryFindFreshwater(Vector3 center, float bottom, float top, out UniversalWaterGameplay result)
    {
        result = null;
        foreach (UniversalWaterGameplay pond in ponds)
        {
            if (pond == null || !pond.isActiveAndEnabled) continue;
            if (requireUndepletedPonds && pond.IsDepleted) continue;
            if (requireUnfrozenPonds && pond.IsFrozen) continue;
            if (!pond.TryGetSurface(center, out float surface, out Vector3 unusedFlow)) continue;
            if (bottom > surface + pondContactTolerance || top < surface - maximumContactDepth) continue;
            result = pond;
            return true;
        }
        return false;
    }

    private void SetStatus(string status, float rate)
    {
        if (logTransitions && waterStatus != status)
            Debug.Log("[DIONYSUS WATER] " + status + " | toxicity " + currentToxicity.ToString("F1") + "%", this);
        waterStatus = status;
        signedRate = rate;
    }
}
