using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Put this on a scene Systems GameObject. Automatically observes actual
/// collections from all ElementSource objects, including spawned ones.
/// Ignores sources with DionysusFakeSource and only works with Water.
/// Requires ElementSource.CollectedByPlayer event.
/// </summary>
public class DionysusRealWaterRecovery : MonoBehaviour
{
    [Header("Recovery From Real Water")]
    [Tooltip("Points removed when toxicity is near 0.")]
    public float maximumRecovery = 20f;
    [Tooltip("Points removed when toxicity is near 100.")]
    public float minimumRecovery = 2f;
    [Tooltip("Larger values make high toxicity harder to cure.")]
    [Min(0.1f)] public float resistanceExponent = 2f;
    [Min(0.5f)] public float sourceScanInterval = 2f;
    public bool logRecovery = true;

    private readonly HashSet<DionysusWaterSourceRelay> relays =
        new HashSet<DionysusWaterSourceRelay>();
    private float nextScan;

    void OnEnable() { UniversalWaterGameplay.PlayerAbsorbedWater += HandleWaterBody; Scan(); }
    private void HandleWaterBody(UniversalWaterGameplay water, PlayerElements player, ElementData element)
    {
        if (water == null || water.gameObject.scene != gameObject.scene || !water.IsElementalResource) return;
        Recover(player, element, water);
    }

    void Update()
    {
        if (Time.time < nextScan) return;
        nextScan = Time.time + Mathf.Max(0.5f, sourceScanInterval);
        Scan();
    }

    void Scan()
    {
        // Attach the lightweight relay to each real source. The relay holds
        // the source identity, which a normal (player, element) event lacks.
        foreach (ElementSource source in
            FindObjectsByType<ElementSource>(FindObjectsSortMode.None))
        {
            if (source == null || source.gameObject.scene != gameObject.scene || source.IsWaterProxy) continue;
            DionysusWaterSourceRelay relay =
                source.GetComponent<DionysusWaterSourceRelay>();
            if (relay == null)
                relay = source.gameObject.AddComponent<DionysusWaterSourceRelay>();
            relay.Initialize(source, this);
            relays.Add(relay);
        }
    }

    internal void HandleCollection(ElementSource source,
        PlayerElements player, ElementData element)
    {
        if (source == null || player == null || element == null) return;
        if (source.GetComponent<DionysusFakeSource>() != null || source.IsWaterProxy) return;
        Recover(player, element, source);
    }

    private void Recover(PlayerElements player, ElementData element, Component source)
    {
        if (player == null || element == null) return;
        if (!string.Equals(element.id.ToString(), "Water",
                System.StringComparison.OrdinalIgnoreCase)) return;

        DionysusDrunkManager manager =
            player.GetComponent<DionysusDrunkManager>();
        if (manager == null || manager.Drunkenness <= 0f) return;

        float fraction = Mathf.Clamp01(manager.Drunkenness01);
        float resistance = Mathf.Pow(1f - fraction,
            Mathf.Max(.1f, resistanceExponent));
        float recovery = Mathf.Lerp(minimumRecovery, maximumRecovery, resistance);
        float before = manager.Drunkenness;
        manager.ReduceDrunkenness(recovery);

        if (logRecovery)
            Debug.Log($"[DIONYSUS] Real Water relieved {before - manager.Drunkenness:F1} " +
                      $"toxicity points ({before:F1}% -> {manager.Drunkenness:F1}%).", source);
    }

    void OnDisable()
    {
        UniversalWaterGameplay.PlayerAbsorbedWater -= HandleWaterBody;
        foreach (DionysusWaterSourceRelay relay in relays)
            if (relay != null) relay.RemoveOwner(this);
        relays.Clear();
    }
}

/// <summary>
/// Automatically attached during play. No manual setup.
/// </summary>
public class DionysusWaterSourceRelay : MonoBehaviour
{
    private ElementSource source;
    private DionysusRealWaterRecovery owner;
    private bool subscribed;

    public void Initialize(ElementSource newSource, DionysusRealWaterRecovery newOwner)
    {
        if (source != null && subscribed)
            source.CollectedByPlayer -= OnCollected;

        source = newSource;
        owner = newOwner;
        subscribed = false;
        if (source != null)
        {
            source.CollectedByPlayer += OnCollected;
            subscribed = true;
        }
    }

    private void OnCollected(PlayerElements player, ElementData element)
    {
        if (owner != null && owner.isActiveAndEnabled)
            owner.HandleCollection(source, player, element);
    }

    public void RemoveOwner(DionysusRealWaterRecovery previousOwner)
    {
        if (owner != previousOwner) return;
        if (source != null && subscribed)
            source.CollectedByPlayer -= OnCollected;
        subscribed = false;
        owner = null;
    }

    private void OnDestroy()
    {
        if (source != null && subscribed)
            source.CollectedByPlayer -= OnCollected;
    }
}
