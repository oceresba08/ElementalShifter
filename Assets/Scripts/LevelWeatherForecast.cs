using UnityEngine;

// Drives the existing real weather manager, not just visual skyboxes.
[DefaultExecutionOrder(250)]
[DisallowMultipleComponent]
public class LevelWeatherForecast : MonoBehaviour
{
    [System.Serializable]
    public class WeatherWeights
    {
        [Min(0)] public float clear = 35;
        [Min(0)] public float rain = 15;
        [Min(0)] public float storm = 50;
        [Min(0)] public float snow = 0;
        public WeatherWeights() { }
        public WeatherWeights(float c, float r, float t, float s) { clear = c; rain = r; storm = t; snow = s; }
        public float Weight(WeatherType type)
        {
            switch (type) { case WeatherType.Clear: return clear; case WeatherType.Rain: return rain; case WeatherType.Storm: return storm; case WeatherType.Snow: return snow; default: return 0; }
        }
    }
    [Header("References")]
    public GodWrathController godWrath;
    public EnvironmentWrathDirector levelDirector;
    public bool runForecast = true;
    [Header("Initial weather weights (use values totaling 100 for percentages)")]
    public WeatherWeights startingWeather = new WeatherWeights(35, 15, 50, 0);
    [Header("Mid-level weather")]
    public WeatherWeights laterWeather = new WeatherWeights(45, 30, 20, 5);
    [Range(0, 100)] public float changeChancePercent = 35;
    [Min(1)] public float minSecondsBetweenChecks = 60;
    [Min(1)] public float maxSecondsBetweenChecks = 100;
    [Header("Wrath priority")]
    public bool forceStormDuringZeusWrath = true;
    public bool pauseForecastDuringOtherWrath = true;
    public bool logForecast = true;
    [SerializeField] private WeatherType lastForecast;
    [SerializeField] private float secondsUntilNextCheck;
    private static readonly WeatherType[] types = { WeatherType.Clear, WeatherType.Rain, WeatherType.Storm, WeatherType.Snow };
    private bool initialized, warnedNoManager, ownsZeusOverride;
    private bool forecastWasPaused;
    private WeatherManager manager;
    private float nextCheck;
    [Header("Temporary cloud overrides (runtime)")]
    [SerializeField] private bool cloudOverrideActive;
    [SerializeField] private float cloudSecondsRemaining;
    [Min(0.1f)] public float defaultCloudSeconds = 15f;

    public bool CloudOverrideActive => manager != null && manager.CloudOverrideActive;
    public WeatherType BackgroundWeather => manager != null ? manager.BackgroundWeather : lastForecast;

    // Retained for callers that used the V2 forecast API.
    public static bool TryCloudOverride(Component caller, WeatherType weather, float duration)
    {
        WeatherManager current = WeatherManager.Instance;
        if (caller == null || !Application.isPlaying || current == null ||
            current.gameObject.scene != caller.gameObject.scene) return false;
        current.SetCloudOverride(weather, duration > 0f ? duration : 15f);
        return true;
    }

    public bool OverrideWeather(WeatherType weather, float duration)
    {
        return TryCloudOverride(this, weather, duration > 0f ? duration : defaultCloudSeconds);
    }

    [ContextMenu("TEST: Rain Cloud Override (Play Mode)")]
    public void TestRainCloud() => OverrideWeather(WeatherType.Rain, defaultCloudSeconds);
    [ContextMenu("TEST: Snow Cloud Override (Play Mode)")]
    public void TestSnowCloud() => OverrideWeather(WeatherType.Snow, defaultCloudSeconds);
    [ContextMenu("TEST: Storm Cloud Override (Play Mode)")]
    public void TestStormCloud() => OverrideWeather(WeatherType.Storm, defaultCloudSeconds);

    private void Start() { FindReferences(); InitializeForecast(); }
    private void FindReferences()
    {
        if (godWrath == null)
            foreach (var g in FindObjectsByType<GodWrathController>(FindObjectsSortMode.None))
                if (g.gameObject.scene == gameObject.scene) { godWrath = g; break; }
        if (levelDirector == null && godWrath != null) levelDirector = godWrath.levelDirector;
        if (levelDirector == null)
            foreach (var d in FindObjectsByType<EnvironmentWrathDirector>(FindObjectsSortMode.None))
                if (d.gameObject.scene == gameObject.scene) { levelDirector = d; break; }
    }
    private void InitializeForecast()
    {
        if (!runForecast || initialized) return;
        manager = WeatherManager.Instance;
        if (manager == null)
        { if (!warnedNoManager) { warnedNoManager = true; Debug.LogWarning("[FORECAST] Waiting for WeatherManager.", this); } return; }
        initialized = true;
        Apply(Pick(startingWeather, null, manager.Current), "Starting forecast");
        Schedule();
    }
    private void Update()
    {
        if (!runForecast || (levelDirector != null && levelDirector.Finished))
        {
            ReleaseZeusOverride();
            return;
        }
        if (manager != WeatherManager.Instance)
        {
            ReleaseZeusOverride();
            manager = WeatherManager.Instance;
            initialized = false;
        }
        if (!initialized) InitializeForecast();
        if (!initialized || manager == null) return;

        bool wrath = godWrath != null && godWrath.WrathActive;
        bool zeus = wrath && godWrath.god == GodWrathController.GreekGod.Zeus && forceStormDuringZeusWrath;
        // Set the Wrath layer even during a cloud. It will become visible after the cloud expires.
        if (zeus && !ownsZeusOverride)
        {
            manager.SetWrathWeather(this, WeatherType.Storm);
            ownsZeusOverride = true;
        }
        else if (!zeus) ReleaseZeusOverride();

        cloudOverrideActive = manager.CloudOverrideActive;
        cloudSecondsRemaining = manager.CloudSecondsRemaining;
        lastForecast = manager.BackgroundWeather;
        bool paused = cloudOverrideActive || zeus || (wrath && pauseForecastDuringOtherWrath);
        if (paused)
        {
            // Freeze the time remaining, rather than rerolling the next check every frame.
            if (!forecastWasPaused) secondsUntilNextCheck = Mathf.Max(0f, nextCheck - Time.time);
            forecastWasPaused = true;
            return;
        }
        if (forecastWasPaused)
        {
            nextCheck = Time.time + secondsUntilNextCheck;
            forecastWasPaused = false;
        }
        secondsUntilNextCheck = Mathf.Max(0f, nextCheck - Time.time);
        if (Time.time < nextCheck) return;
        Schedule();
        if (changeChancePercent <= 0f || (changeChancePercent < 100f && Random.value * 100f >= changeChancePercent)) return;
        WeatherType next = Pick(laterWeather, manager.BackgroundWeather, manager.BackgroundWeather);
        if (next != manager.BackgroundWeather) Apply(next, "Mid-level forecast");
    }

    private void ReleaseZeusOverride()
    {
        if (!ownsZeusOverride) return;
        if (manager != null) manager.ClearWrathWeather(this);
        ownsZeusOverride = false;
    }

    private void OnDisable() => ReleaseZeusOverride();

    private void Schedule()
    {
        float low = Mathf.Max(1, Mathf.Min(minSecondsBetweenChecks, maxSecondsBetweenChecks));
        float high = Mathf.Max(low, Mathf.Max(minSecondsBetweenChecks, maxSecondsBetweenChecks));
        secondsUntilNextCheck = Random.Range(low, high); nextCheck = Time.time + secondsUntilNextCheck;
    }
    private WeatherType Pick(WeatherWeights weights, WeatherType? excluded, WeatherType fallback)
    {
        if (weights == null) return fallback;
        float sum = 0; foreach (var t in types) if (!excluded.HasValue || t != excluded.Value) sum += Mathf.Max(0, weights.Weight(t));
        if (sum <= 0) return fallback;
        float roll = Random.value * sum;
        WeatherType last = fallback;
        foreach (var t in types)
        {
            if (excluded.HasValue && t == excluded.Value) continue;
            float w = Mathf.Max(0, weights.Weight(t)); if (w <= 0) continue;
            last = t; roll -= w; if (roll <= 0) return t;
        }
        return last;
    }
    private void Apply(WeatherType weather, string reason)
    {
        if (manager == null) return;
        lastForecast = weather;
        manager.SetBackgroundWeather(weather);
        if (logForecast) Debug.Log($"[FORECAST] {reason}: {weather}", this);
    }
    [ContextMenu("TEST: Roll Mid-Level Weather Now (Play Mode)")]
    public void TestRoll()
    {
        if (!Application.isPlaying || !runForecast || WeatherManager.Instance == null || (levelDirector != null && levelDirector.Finished)) return;
        manager = WeatherManager.Instance;
        if (manager.CloudOverrideActive || (godWrath != null && godWrath.WrathActive)) return;
        InitializeForecast();
        Apply(Pick(laterWeather, manager.BackgroundWeather, manager.BackgroundWeather), "Test forecast"); Schedule();
    }
    [ContextMenu("PRESET: Apply Assigned God's Forecast (Edit Mode)")]
    public void ApplyGodPreset()
    {
        if (Application.isPlaying) return;
        FindReferences();
        if (godWrath == null) { Debug.LogWarning("[FORECAST] Assign God Wrath Controller first.", this); return; }
        runForecast = true;
        switch (godWrath.god)
        {
            case GodWrathController.GreekGod.Demeter: Set(35, 15, 50, 0, 45, 30, 20, 5, 35); break;
            case GodWrathController.GreekGod.Zeus: Set(15, 15, 65, 5, 15, 20, 60, 5, 50); break;
            case GodWrathController.GreekGod.Poseidon: Set(0, 0, 100, 0, 10, 30, 60, 0, 25); break;
            case GodWrathController.GreekGod.Hades: Set(90, 0, 10, 0, 85, 0, 15, 0, 15); break;
            case GodWrathController.GreekGod.Artemis: Set(60, 25, 10, 5, 45, 25, 15, 15, 35); break;
            case GodWrathController.GreekGod.Athena: Set(70, 15, 15, 0, 55, 20, 20, 5, 25); break;
            case GodWrathController.GreekGod.Apollo: Set(90, 0, 10, 0, 75, 5, 20, 0, 20); break;
            case GodWrathController.GreekGod.Nyx: Set(55, 20, 20, 5, 45, 20, 25, 10, 25); break;
            case GodWrathController.GreekGod.Dionysus: Set(50, 30, 15, 5, 40, 30, 20, 10, 35); break;
            case GodWrathController.GreekGod.Eris: Set(25, 25, 25, 25, 25, 25, 25, 25, 65); runForecast = false; break;
            default: Set(40, 25, 25, 10, 40, 25, 25, 10, 35); break;
        }
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        Debug.Log("[FORECAST] Applied preset for " + godWrath.GodName + ". All values remain editable.", this);
    }
    private void Set(float c, float r, float t, float s, float mc, float mr, float mt, float ms, float chance)
    { startingWeather = new WeatherWeights(c, r, t, s); laterWeather = new WeatherWeights(mc, mr, mt, ms); changeChancePercent = chance; }
}
