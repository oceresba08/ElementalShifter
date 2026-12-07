using System.Collections.Generic;
using UnityEngine;

// Single scene-local accounting system. GodWrathController owns all trigger rules.
[DisallowMultipleComponent]
public class ResourceDepletionLedger : MonoBehaviour
{
    public bool logChanges = true;
    [Header("Live counts (read only)")]
    [SerializeField] private int totalSources;
    [SerializeField] private int remainingSources;
    [SerializeField] private int waterUnits;
    [SerializeField] private int waterUnitsRemaining;
    [SerializeField] private int weatherCloudUnits;
    [SerializeField] private int weatherCloudUnitsRemaining;
    public int TotalSources => totalSources;
    public int RemainingSources => remainingSources;
    public int DepletedSources => Mathf.Max(0, totalSources - remainingSources);
    public bool Ready { get; private set; }
    private readonly Dictionary<ElementId, int> preferredTotals = new Dictionary<ElementId, int>();
    private readonly Dictionary<ElementId, int> preferredRemaining = new Dictionary<ElementId, int>();
    private readonly List<ElementSource> land = new List<ElementSource>();
    private readonly List<UniversalWaterGameplay> water = new List<UniversalWaterGameplay>();
    private readonly List<WeatherChanger> clouds = new List<WeatherChanger>();
    private float nextDiscovery;
    private int previousTotal = -1, previousRemaining = -1;

    public void RefreshCounts()
    {
        if (!Ready || Time.unscaledTime >= nextDiscovery)
        {
            Discover();
            nextDiscovery = Time.unscaledTime + .5f;
        }
        totalSources = remainingSources = waterUnits = waterUnitsRemaining = 0;
        weatherCloudUnits = weatherCloudUnitsRemaining = 0;
        preferredTotals.Clear(); preferredRemaining.Clear();
        foreach (ElementSource source in land)
        {
            if (!IncludeLand(source)) continue;
            ElementData original = source.DefaultElement != null ? source.DefaultElement : source.grantsElement;
            if (original == null) continue;
            int remaining = source.IsDepleted ? 0 : 1;
            totalSources++;
            remainingSources += remaining;
            if (source.countsForWrath) AddPreferred(original.id, 1, remaining);
        }
        foreach (UniversalWaterGameplay item in water)
        {
            if (item == null || !item.IsElementalResource) continue;
            int units = TotalWaterUnits(item), remaining = RemainingWaterUnits(item);
            totalSources += units; remainingSources += remaining;
            waterUnits += units; waterUnitsRemaining += remaining;
            if (item.countsForWrath) AddPreferred(ElementId.Water, units, remaining);
        }
        foreach (WeatherChanger cloud in clouds)
        {
            if (cloud == null || !cloud.isActiveAndEnabled || !cloud.countAsResource) continue;
            int remaining = cloud.IsDepleted ? 0 : 1;
            totalSources++; remainingSources += remaining;
            weatherCloudUnits++; weatherCloudUnitsRemaining += remaining;
            if (cloud.countForPreferredWrath)
            {
                switch (cloud.newWeather)
                {
                    case WeatherType.Rain: AddPreferred(ElementId.Water, 1, remaining); break;
                    case WeatherType.Snow: AddPreferred(ElementId.Ice, 1, remaining); break;
                    case WeatherType.Storm: AddPreferred(ElementId.Lightning, 1, remaining); break;
                }
            }
        }
        Ready = true;
        if (logChanges && (previousTotal != totalSources || previousRemaining != remainingSources))
            Debug.Log($"[RESOURCES] {remainingSources}/{totalSources} remaining; {DepletedSources} depleted; water {waterUnitsRemaining}/{waterUnits} units; clouds {weatherCloudUnitsRemaining}/{weatherCloudUnits}.", this);
        previousTotal = totalSources; previousRemaining = remainingSources;
    }

    private void Discover()
    {
        land.Clear(); water.Clear(); clouds.Clear();
        foreach (var item in FindObjectsByType<WeatherChanger>(FindObjectsSortMode.None))
            if (item != null && item.gameObject.scene == gameObject.scene) clouds.Add(item);
        foreach (var item in FindObjectsByType<UniversalWaterGameplay>(FindObjectsSortMode.None))
            if (item != null && item.gameObject.scene == gameObject.scene) water.Add(item);
        foreach (var item in FindObjectsByType<ElementSource>(FindObjectsSortMode.None))
            if (item != null && item.gameObject.scene == gameObject.scene) land.Add(item);
    }

    private static bool IncludeLand(ElementSource s)
    {
        return s != null && s.isActiveAndEnabled && !s.IsWaterProxy &&
            s.GetComponentInParent<UniversalWaterBody>() == null &&
            s.GetComponent("DionysusFakeSource") == null &&
            s.GetComponentInParent<WeatherChanger>() == null &&
            s.GetComponentInChildren<WeatherChanger>(true) == null;
    }

    private void AddPreferred(ElementId id, int total, int remaining)
    {
        preferredTotals.TryGetValue(id, out int oldTotal);
        preferredRemaining.TryGetValue(id, out int oldRemaining);
        preferredTotals[id] = oldTotal + total;
        preferredRemaining[id] = oldRemaining + remaining;
    }

    public void GetPreferredCounts(ElementId[] types, out int total, out int depleted)
    {
        total = depleted = 0;
        if (types == null) return;
        for (int i = 0; i < types.Length; i++)
        {
            bool repeated = false;
            for (int j = 0; j < i; j++) if (types[i] == types[j]) { repeated = true; break; }
            if (repeated) continue;
            preferredTotals.TryGetValue(types[i], out int t);
            preferredRemaining.TryGetValue(types[i], out int r);
            total += t; depleted += t - r;
        }
    }

    public static int TotalWaterUnits(UniversalWaterGameplay item)
    {
        if (item == null) return 0;
        return item.IsOcean ? Mathf.CeilToInt(item.StartingGrants / 3f) : 1;
    }

    public static int RemainingWaterUnits(UniversalWaterGameplay item)
    {
        if (item == null || item.IsDepleted) return 0;
        int total = TotalWaterUnits(item);
        if (!item.IsOcean) return total;
        return Mathf.Max(0, total - (item.StartingGrants - item.ResourceChargesRemaining) / 3);
    }

    [ContextMenu("DEBUG: Print Resource / Wrath Status (Play Mode)")]
    public void DebugPrint()
    {
        if (!Application.isPlaying) return;
        RefreshCounts();
        Debug.Log($"[RESOURCES] {remainingSources}/{totalSources} remaining; {DepletedSources} depleted; water {waterUnitsRemaining}/{waterUnits} units; clouds {weatherCloudUnitsRemaining}/{weatherCloudUnits}.", this);
        foreach (var item in water)
            if (item != null && item.IsElementalResource)
                Debug.Log($"[WATER RESOURCE] {item.name}: {item.ResourceChargesRemaining}/{item.StartingGrants} charges; {RemainingWaterUnits(item)}/{TotalWaterUnits(item)} units; frozen={item.IsFrozen}.", item);
    }
}
