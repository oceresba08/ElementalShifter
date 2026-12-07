using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyLayers : MonoBehaviour
{
    [Header("Outermost layer first")]
    public ElementData[] layers;
    public bool randomizeOnStart = true;
    public ElementData[] allowedRandomElements;
    [Range(1, 5)] public int randomMinLayers = 1;
    [Range(1, 5)] public int randomMaxLayers = 3;

    [Header("Starting variety / weather survival")]
    [Tooltip("When two or more Voids would start with the same outer element, pick a different one from a randomized Void's allowed pool. Fixed setups remain fixed.")]
    public bool ensureDiverseStartingElements = true;
    [Tooltip("Rain, snow and storms can strip outer Fire layers but cannot defeat the final layer by themselves.")]
    public bool protectFinalLayerFromWeather = true;
    [Range(.05f, 1f)] public float wetFinalFireHealthFraction = .35f;
    public bool logStartingElements = false;

    [Header("Stats")]
    public float defaultHealthPerLayer = 35f;
    public Renderer bodyRenderer;
    public float extraSizePerLayer = 0.2f;
    public float wetFireLayerSeconds = 3f;

    [Header("Optional: Visual-only growth (recommended)")]
    [Tooltip("Assign VisualRoot so the NavMeshAgent and collider root never scale.")]
    public Transform visualRoot;

    public event Action<EnemyLayers> LayerChanged;
    public event Action<EnemyLayers> Defeated;

    public int RemainingLayers => layers == null ? 0 :
        Mathf.Max(0, layers.Length - currentIndex);
    public ElementData CurrentLayer => RemainingLayers > 0 ? layers[currentIndex] : null;
    public float HealthFraction => Mathf.Clamp01(health / Mathf.Max(1f, layerMaxHealth));
    public float CurrentHealth => health;
    public float CurrentMaxHealth => layerMaxHealth;

    // Index 0 is the outer layer. Index 1 is the next inner layer.
    public ElementData GetRemainingLayer(int index)
    {
        if (layers == null || index < 0 || index >= RemainingLayers) return null;
        return layers[currentIndex + index];
    }

    private int currentIndex;
    private float health, layerMaxHealth;
    private Vector3 initialRootScale;
    private Vector3 initialVisualScale;
    private bool startingLayersPrepared, started;
    private bool wetWeather, wetReactionApplied;
    private float wetFireElapsed;
    private WeatherManager subscribedWeather;
    private bool defeated;

    private void Awake()
    {
        initialRootScale = transform.localScale;
        if (visualRoot != null) initialVisualScale = visualRoot.localScale;
    }

    private void Start()
    {
        if (!startingLayersPrepared) PrepareSceneStartingLayers();
        started = true;

        if (layers == null || layers.Length == 0 || layers[0] == null)
        {
            Debug.LogWarning("Configure layers or allowedRandomElements", this);
            enabled = false;
            return;
        }

        UpdateVisualSize();
        RefreshLayer();

        if (logStartingElements)
            Debug.Log($"[VOID] {name}: starting outer element {CurrentLayer.id}, {RemainingLayers} layers.", this);
        BindWeather();
    }

    private void PrepareSceneStartingLayers()
    {
        var peers = new List<EnemyLayers>();
        foreach (var enemy in FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None))
        {
            if (enemy == null || enemy.defeated || !enemy.isActiveAndEnabled ||
                enemy.gameObject.scene != gameObject.scene) continue;
            peers.Add(enemy);
            if (!enemy.startingLayersPrepared) enemy.PrepareOwnStartingLayers();
        }
        if (!startingLayersPrepared) PrepareOwnStartingLayers();

        // Plan the initial active group before any member finishes Start. Only a not-yet-started
        // randomized member can be adjusted, so live combat and explicitly fixed layers are untouched.
        ElementData first = null;
        int valid = 0;
        bool mixed = false;
        foreach (var enemy in peers)
        {
            var outer = enemy.CurrentLayer;
            if (outer == null) continue;
            valid++;
            if (first == null) first = outer;
            else if (outer.id != first.id) mixed = true;
        }
        if (valid < 2 || mixed || first == null) return;
        var eligible = new List<EnemyLayers>();
        foreach (var enemy in peers)
            if (!enemy.started && enemy.randomizeOnStart && enemy.ensureDiverseStartingElements &&
                enemy.CurrentLayer != null && enemy.AlternativeElements(first.id).Count > 0)
                eligible.Add(enemy);
        if (eligible.Count == 0)
        {
            if (ensureDiverseStartingElements && logStartingElements)
                Debug.LogWarning("[VOID] No distinct starting element available. Enable randomization and assign at least two different ElementData IDs to the allowed pool.", this);
            return;
        }
        var chosen = eligible[UnityEngine.Random.Range(0, eligible.Count)];
        var alternatives = chosen.AlternativeElements(first.id);
        chosen.layers[0] = alternatives[UnityEngine.Random.Range(0, alternatives.Count)];
        if (logStartingElements || chosen.logStartingElements)
            Debug.Log($"[VOID] Diversity safeguard: {chosen.name} starts with {chosen.layers[0].id} instead of {first.id}.", chosen);
    }

    private List<ElementData> AlternativeElements(ElementId excluded)
    {
        var result = new List<ElementData>();
        if (allowedRandomElements != null)
            foreach (var e in allowedRandomElements)
                if (e != null && e.id != excluded) result.Add(e);
        return result;
    }

    private void PrepareOwnStartingLayers()
    {
        startingLayersPrepared = true;
        if (!randomizeOnStart || allowedRandomElements == null) return;
        var pool = new List<ElementData>();
        foreach (var e in allowedRandomElements) if (e != null) pool.Add(e);
        if (pool.Count == 0) return;
        int min = Mathf.Clamp(randomMinLayers, 1, 5);
        int max = Mathf.Clamp(randomMaxLayers, min, 5);
        layers = new ElementData[UnityEngine.Random.Range(min, max + 1)];
        for (int i = 0; i < layers.Length; i++)
            layers[i] = pool[UnityEngine.Random.Range(0, pool.Count)];
    }

    private void BindWeather()
    {
        var manager = WeatherManager.Instance;
        if (manager == subscribedWeather) return;
        if (subscribedWeather != null) subscribedWeather.WeatherChanged -= OnWeatherChanged;
        subscribedWeather = manager;
        if (subscribedWeather != null)
        {
            subscribedWeather.WeatherChanged += OnWeatherChanged;
            OnWeatherChanged(subscribedWeather.Current);
        }
        else OnWeatherChanged(WeatherType.Clear);
    }

    // Optional staggerSeconds = -1 preserves all existing projectile/skill callers.
    public bool TakeHit(float damage, ElementData attacker, bool isElemental,
                        float staggerSeconds = -1f)
    {
        if (defeated || CurrentLayer == null) return false;

        if (damage > 0f)
        {
            ElementalVoidSiphon siphon = GetComponent<ElementalVoidSiphon>();
            if (siphon != null)
            {
                if (staggerSeconds >= 0f) siphon.InterruptAbsorption(staggerSeconds);
                else siphon.InterruptAbsorption();
            }
        }

        float matchup = ElementMatchups.Advantage(attacker, CurrentLayer);
        float weight = isElemental ? 0.85f : 0.35f;
        float power = attacker != null ? attacker.attackMultiplier : 1f;
        health -= damage * Mathf.Lerp(1f, matchup, weight) * power;

        if (health <= 0f) AdvanceLayer();
        else LayerChanged?.Invoke(this);
        return true;
    }

    public bool TryAddOuterLayer(ElementData element, int maximumLayers)
    {
        if (defeated || element == null || CurrentLayer == null) return false;
        if (RemainingLayers >= Mathf.Max(1, maximumLayers)) return false;

        ElementData[] updated = new ElementData[RemainingLayers + 1];
        updated[0] = element;
        for (int i = 0; i < RemainingLayers; i++)
            updated[i + 1] = layers[currentIndex + i];

        layers = updated;
        currentIndex = 0;
        UpdateVisualSize();
        RefreshLayer();
        return true;
    }

    private void AdvanceLayer()
    {
        if (defeated) return;
        currentIndex++;
        if (RemainingLayers <= 0)
        {
            defeated = true;
            Defeated?.Invoke(this);
            Destroy(gameObject);
            return;
        }
        UpdateVisualSize();
        RefreshLayer();
    }

    private void UpdateVisualSize()
    {
        float multiplier = 1f + extraSizePerLayer * Mathf.Max(0, RemainingLayers - 1);
        if (visualRoot != null)
        {
            transform.localScale = initialRootScale;
            visualRoot.localScale = initialVisualScale * multiplier;
        }
        else
        {
            // Legacy behavior: if VisualRoot has not been assigned, preserve
            // the original scaling so existing prefab visuals do not change.
            transform.localScale = initialRootScale * multiplier;
        }
    }

    private void RefreshLayer()
    {
        layerMaxHealth = CurrentLayer != null
            ? CurrentLayer.enemyLayerHealth : defaultHealthPerLayer;
        layerMaxHealth = Mathf.Max(1f, layerMaxHealth);
        health = layerMaxHealth;
        wetFireElapsed = 0f;
        wetReactionApplied = false;
        if (bodyRenderer != null && CurrentLayer != null &&
            CurrentLayer.appearanceMaterial != null)
            bodyRenderer.sharedMaterial = CurrentLayer.appearanceMaterial;
        LayerChanged?.Invoke(this);
    }

    private void OnWeatherChanged(WeatherType weather)
    {
        bool wet = weather == WeatherType.Rain || weather == WeatherType.Snow || weather == WeatherType.Storm;
        if (wetWeather != wet)
        {
            wetFireElapsed = 0f;
            wetReactionApplied = false;
        }
        wetWeather = wet;
    }

    private void Update()
    {
        if (!started || defeated) return;
        BindWeather();
        if (!wetWeather || wetReactionApplied || CurrentLayer == null ||
            CurrentLayer.primaryFamily != ElementFamily.Fire) return;
        wetFireElapsed += Time.deltaTime;
        if (wetFireElapsed < Mathf.Max(.1f, wetFireLayerSeconds)) return;
        if (RemainingLayers == 1 && protectFinalLayerFromWeather)
        {
            // Weather still weakens Fire, but cannot cause an effortless victory.
            // Clamp instead of assigning HP so this never heals an injured enemy.
            health = Mathf.Min(health, Mathf.Max(.01f, layerMaxHealth * Mathf.Clamp(wetFinalFireHealthFraction, .05f, 1f)));
            wetReactionApplied = true;
            LayerChanged?.Invoke(this);
        }
        else AdvanceLayer();
    }

    private void OnDestroy()
    {
        if (subscribedWeather != null) subscribedWeather.WeatherChanged -= OnWeatherChanged;
    }
}
