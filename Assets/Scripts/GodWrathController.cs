using System;
using UnityEngine;
using UnityEngine.Events;

public class GodWrathController : MonoBehaviour
{
    public enum GreekGod { Demeter, Zeus, Poseidon, Hades, Artemis, Athena, Apollo, Nyx, Eris, Dionysus, Custom }
    [Header("God Identity")]
    public GreekGod god = GreekGod.Artemis;
    [Tooltip("Only used when God is Custom.")]
    public string customGodName = "UNKNOWN GOD";
    public string GodName => god == GreekGod.Custom ? customGodName : god.ToString().ToUpperInvariant();
    [Header("Level Director")]
    public EnvironmentWrathDirector levelDirector;
    [Header("Early Wrath - Preferred Element Sources")]
    public bool triggerFromSourceDepletion = true;
    [Tooltip("Original source IDs, even when transformed by weather.")]
    public ElementId[] wrathSourceTypes = { ElementId.Nature };
    [Min(1)] public int sourcesToTriggerWrath = 2;
    [Header("Early Wrath - Overall Depletion")]
    public bool triggerFromOverallDepletion = true;
    [Range(.01f, 1f)] public float overallDepletionFraction = .5f;
    [Header("Timed Wrath")]
    public bool triggerFromTime = true;
    [Min(0f)] public float wrathAtSecondsRemaining = 60f;
    [Header("God Statue")]
    public GodStatueVisual godStatue;
    [Header("Wrath Atmosphere")]
    public GameObject[] wrathEffects;
    public Light directionalLight;
    [Range(0f, 2f)] public float wrathLightIntensity = .45f;
    public Color wrathLightColor = new Color(.65f, .7f, .9f);
    [Header("Skybox")]
    public bool changeSkyboxOnWrath = false;
    public Material wrathSkybox;
    [Header("Wrath Events")]
    public UnityEvent onWrathStarted;
    public UnityEvent onWrathStopped;
    [Header("Debug")]
    public bool logEvents = true;
    [SerializeField] private int totalTrackedSources;
    [SerializeField] private int depletedWrathSources;
    [SerializeField] private int totalLevelSources;
    [SerializeField] private int depletedLevelSources;
    [SerializeField] private int overallWrathThreshold;
    [SerializeField] private string wrathTriggerReason = "None";
    public bool WrathActive { get; private set; }
    public int DepletedWrathSources => depletedWrathSources;
    public int TotalTrackedSources => totalTrackedSources;
    public int TotalLevelSources => totalLevelSources;
    public int DepletedLevelSources => depletedLevelSources;
    public int OverallWrathThreshold => overallWrathThreshold;
    public float Anger01
    {
        get
        {
            if (WrathActive) return 1f;
            float preferred = triggerFromSourceDepletion && totalTrackedSources > 0 ?
                Mathf.Clamp01((float)depletedWrathSources / Mathf.Max(1, sourcesToTriggerWrath)) : 0f;
            float overall = triggerFromOverallDepletion && overallWrathThreshold > 0 ?
                Mathf.Clamp01((float)depletedLevelSources / overallWrathThreshold) : 0f;
            float time = 0f;
            if (triggerFromTime && levelDirector != null)
            {
                float window = levelDirector.levelSeconds - wrathAtSecondsRemaining;
                if (window > 0f) time = Mathf.Clamp01((levelDirector.levelSeconds - levelDirector.SecondsRemaining) / window);
            }
            return Mathf.Max(preferred, Mathf.Max(overall, time));
        }
    }
    public event Action WrathBegan;
    private float originalLightIntensity;
    private Color originalLightColor;
    private Material originalSkybox;
    private bool initialized, eventsRunning;

    private void Start()
    {
        if (levelDirector == null) levelDirector = FindFirstObjectByType<EnvironmentWrathDirector>();
        WrathActive = false; eventsRunning = false;
        if (directionalLight != null)
        { originalLightIntensity = directionalLight.intensity; originalLightColor = directionalLight.color; }
        originalSkybox = RenderSettings.skybox;
        if (wrathEffects != null) foreach (var effect in wrathEffects) if (effect != null) effect.SetActive(false);
        initialized = true; UpdateStatue();
    }

    // Called after the director has refreshed the scene-local resource ledger, including runtime ponds.
    public void EvaluateResourceWrath()
    {
        if (!initialized || !isActiveAndEnabled || levelDirector == null || levelDirector.Finished) return;
        ResourceDepletionLedger ledger = levelDirector.resourceLedger;
        if (ledger == null || !ledger.Ready) return;
        ledger.GetPreferredCounts(wrathSourceTypes, out totalTrackedSources, out depletedWrathSources);
        totalLevelSources = ledger.TotalSources;
        depletedLevelSources = ledger.DepletedSources;
        overallWrathThreshold = totalLevelSources > 0 ? Mathf.CeilToInt(totalLevelSources * Mathf.Clamp(overallDepletionFraction, .01f, 1f)) : 0;
        if (!WrathActive)
        {
            bool preferred = triggerFromSourceDepletion && totalTrackedSources > 0 && depletedWrathSources >= Mathf.Max(1, sourcesToTriggerWrath);
            bool overall = triggerFromOverallDepletion && overallWrathThreshold > 0 && depletedLevelSources >= overallWrathThreshold;
            if (preferred || overall)
            {
                wrathTriggerReason = preferred ? "Preferred element depletion" : "Overall resource depletion";
                BeginWrath();
            }
        }
        UpdateStatue();
    }

    private void Update()
    {
        if (!initialized || (levelDirector != null && levelDirector.Finished)) return;
        if (!WrathActive && triggerFromTime && levelDirector != null && levelDirector.SecondsRemaining <= wrathAtSecondsRemaining)
        { wrathTriggerReason = "Time"; BeginWrath(); }
        UpdateStatue();
    }
    private void UpdateStatue() { if (godStatue != null) godStatue.SetAnger(Anger01, WrathActive); }
    public void BeginWrath()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !initialized || WrathActive || (levelDirector != null && levelDirector.Finished)) return;
        if (wrathTriggerReason == "None") wrathTriggerReason = "External / manual";
        WrathActive = true;
        if (wrathEffects != null) foreach (var effect in wrathEffects) if (effect != null) effect.SetActive(true);
        if (directionalLight != null) { directionalLight.intensity = wrathLightIntensity; directionalLight.color = wrathLightColor; }
        if (changeSkyboxOnWrath && wrathSkybox != null) { RenderSettings.skybox = wrathSkybox; DynamicGI.UpdateEnvironment(); }
        UpdateStatue();
        eventsRunning = true; onWrathStarted?.Invoke(); WrathBegan?.Invoke();
        if (logEvents) Debug.Log($"[WRATH] {GodName}: {wrathTriggerReason}. Preferred {depletedWrathSources}/{totalTrackedSources} (threshold {sourcesToTriggerWrath}); overall {depletedLevelSources}/{totalLevelSources} (threshold {overallWrathThreshold}).", this);
    }
    public void StopWrath()
    {
        if (!eventsRunning) return;
        eventsRunning = false; onWrathStopped?.Invoke();
        // Keep WrathActive true until scene end, as in the original controller.
    }
    [ContextMenu("TEST: Begin God Wrath")]
    public void TestBeginWrath() { if (Application.isPlaying) BeginWrath(); }
    [ContextMenu("DEBUG: Source Depletion")]
    public void DebugSourceCount()
    {
        if (!Application.isPlaying) return;
        Debug.Log($"[WRATH DEBUG] {GodName}: overall {depletedLevelSources}/{totalLevelSources} depleted; trigger {overallWrathThreshold} (enabled={triggerFromOverallDepletion}); preferred {depletedWrathSources}/{totalTrackedSources}; trigger {sourcesToTriggerWrath} (enabled={triggerFromSourceDepletion}); active={WrathActive}; reason={wrathTriggerReason}.", this);
    }
    private void OnDestroy()
    {
        if (eventsRunning) StopWrath();
        if (!initialized) return;
        if (directionalLight != null) { directionalLight.intensity = originalLightIntensity; directionalLight.color = originalLightColor; }
        if (changeSkyboxOnWrath) RenderSettings.skybox = originalSkybox;
    }
}
