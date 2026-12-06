using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

// Add to every gameplay scene. Existing level directors keep owning win/loss logic.
// Forest and EnvironmentWrathDirector are detected automatically; other scenes may
// use their victory UnityEvent to call ReportVictory() on this component.
public class MythicHubRunTracker : MonoBehaviour
{
    public MythicHubCatalog catalog;
    [Range(1, 10)] public int chapter = 1;
    public bool returnToHubAfterResults = true;
    [Header("Optional event diagnostics")]
    public bool logEvents = false;
    [SerializeField] int obolsCollected;
    public int CollectedThisRun => obolsCollected;
    [SerializeField] bool witnessedWrath;
    [SerializeField] bool waterSourceCollected;
    [SerializeField] bool playerWasDamaged;
    [SerializeField] int transformations;
    [SerializeField] int depletedSources;
    [SerializeField] int defeatedVoids;
    PlayerElements player;
    readonly HashSet<EnemyLayers> seenVoids = new HashSet<EnemyLayers>();
    float nextEnemyScan;

    float startedAt;
    bool finished;
    string defeatReason = "";
    readonly Dictionary<ElementSource, Delegate> sourceHandlers = new Dictionary<ElementSource, Delegate>();
    EventInfo collectedEvent;
    // Each event delegate carries its source identity. This distinguishes an
    // actual WaterSource frozen into Ice from an unrelated IceSource.
    private sealed class SourceCollectedRelay
    {
        public MythicHubRunTracker owner;
        public ElementSource source;
        public void OnCollected(PlayerElements collector, ElementData granted)
        {
            if (owner != null) owner.OnRealSourceCollected(source, collector, granted);
        }
    }
    float nextSearch;
    ForestWrathDirector forest;
    EnvironmentWrathDirector environment;

    void Start()
    {
        Time.timeScale = 1f;
        startedAt = Time.time;
        collectedEvent = typeof(ElementSource).GetEvent("CollectedByPlayer", BindingFlags.Instance | BindingFlags.Public);
        if (collectedEvent == null)
            Debug.LogWarning("[THEMIS] ElementSource.CollectedByPlayer not found. Water-source-only challenge requires the optional ElementSource event hook (see README).", this);
        SubscribeSources();
        ScanVoids();
        player = FindFirstObjectByType<PlayerElements>();
        if (player != null)
        {
            player.ElementChanged += OnElementChanged;
            MythicArtifactEffects artifacts = player.GetComponent<MythicArtifactEffects>();
            if (artifacts == null) artifacts = player.gameObject.AddComponent<MythicArtifactEffects>();
            artifacts.catalog = catalog;
            artifacts.ApplyOnce();
        }
        MythicInGamePauseMenu pause = GetComponent<MythicInGamePauseMenu>();
        if (pause == null) pause = gameObject.AddComponent<MythicInGamePauseMenu>();
        if (catalog != null) pause.ConfigureAudio(catalog.sharedAudioMixer);
        forest = FindFirstObjectByType<ForestWrathDirector>();
        if (forest != null) { forest.GameWon += ReportVictory; forest.GameLost += OnForestLost; forest.WrathBegan += NotifyWrathStarted; }
        environment = FindFirstObjectByType<EnvironmentWrathDirector>();
        if (environment != null) { environment.GameWon += ReportVictory; environment.GameLost += OnEnvironmentLost; }
    }
    void Update()
    {
        if (finished) return;
        // EnvironmentWrathDirector exposes WrathActive, not a WrathBegan event.
        // Detect the first active frame so Themis's wrath challenge still works.
        if (environment != null && environment.WrathActive && !witnessedWrath)
            NotifyWrathStarted();
        if (Time.unscaledTime >= nextEnemyScan) { nextEnemyScan = Time.unscaledTime + 0.5f; ScanVoids(); }
        if (Time.unscaledTime >= nextSearch) { nextSearch = Time.unscaledTime + 3f; SubscribeSources(); }
    }
    void SubscribeSources()
    {
        foreach (var source in FindObjectsByType<ElementSource>(FindObjectsSortMode.None))
        {
            if (source == null || sourceHandlers.ContainsKey(source)) continue;
            source.Depleted += OnSourceDepleted;
            if (collectedEvent == null) { sourceHandlers.Add(source, null); continue; }
            var relay = new SourceCollectedRelay { owner = this, source = source };
            MethodInfo method = typeof(SourceCollectedRelay).GetMethod(nameof(SourceCollectedRelay.OnCollected));
            Delegate handler = Delegate.CreateDelegate(collectedEvent.EventHandlerType, relay, method, false);
            if (handler == null) { sourceHandlers.Add(source, null); continue; }
            collectedEvent.AddEventHandler(source, handler);
            sourceHandlers.Add(source, handler);
        }
    }
    void OnElementChanged(ElementData element) { transformations++; }
    void OnSourceDepleted(ElementSource source) { depletedSources++; }
    void ScanVoids()
    {
        foreach (var enemy in FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None)) if (enemy != null) seenVoids.Add(enemy);
    }
    void TallyDefeatedVoids()
    {
        defeatedVoids = 0;
        foreach (var enemy in seenVoids) if (enemy == null) defeatedVoids++;
    }
    void OnDestroy()
    {
        if (player != null) player.ElementChanged -= OnElementChanged;
        if (forest != null) { forest.GameWon -= ReportVictory; forest.GameLost -= OnForestLost; forest.WrathBegan -= NotifyWrathStarted; }
        if (environment != null) { environment.GameWon -= ReportVictory; environment.GameLost -= OnEnvironmentLost; }
        foreach (var pair in sourceHandlers)
        {
            if (pair.Key == null) continue;
            pair.Key.Depleted -= OnSourceDepleted;
            if (collectedEvent != null && pair.Value != null) collectedEvent.RemoveEventHandler(pair.Key, pair.Value);
        }
    }
    void OnRealSourceCollected(ElementSource source, PlayerElements collector, ElementData granted)
    {
        if (source == null || collector == null) return;
        ElementData original = source.DefaultElement != null ? source.DefaultElement : granted;
        if (original != null && original.id == ElementId.Water) waterSourceCollected = true;
    }
    void OnForestLost(string reason) => ReportDefeatWithReason(reason);
    void OnEnvironmentLost(string reason) => ReportDefeatWithReason(reason);
    public void NotifyWrathStarted() { witnessedWrath = true; if (logEvents) Debug.Log("[THEMIS] Wrath started", this); }
    public void NotifyPlayerDamaged() => playerWasDamaged = true;
    public void NotifyWaterSourceCollected() => waterSourceCollected = true; // Manual fallback if old ElementSource lacks CollectedByPlayer.
    public void RegisterObols(int amount)
    {
        if (finished || amount <= 0) return;
        obolsCollected += amount;
        MythicHubSave.AdjustObols(amount); // bank immediately; do not lose collected coins on death.
    }
    public void ReportVictory() => CompleteRun(true);
    public void ReportDefeat() => CompleteRun(false);
    public void ReportDefeatWithReason(string reason) { defeatReason = reason; CompleteRun(false); }
    void CompleteRun(bool won)
    {
        if (finished) return;
        finished = true;
        TallyDefeatedVoids();
        bool firstClear = !MythicHubSave.HasCleared(chapter);
        MythicLevelDefinition level = catalog != null ? catalog.Level(chapter) : null;
        int clear = won && level != null ? (firstClear ? level.firstClearObols : level.replayClearObols) : 0;
        int bonus = 0, penalty = 0;
        List<string> report = new List<string>();
        if (level != null)
        {
            foreach (string id in MythicHubSession.acceptedRuleIds)
            {
                ThemisRuleDefinition rule = catalog.FindRule(chapter, id);
                if (rule == null) continue;
                bool passed = won && Satisfies(rule);
                if (passed) bonus += rule.bonusObols;
                else if (won) penalty += rule.failurePenaltyObols;
                report.Add((passed ? "PASSED: " : "FAILED: ") + rule.title);
            }
        }
        if (won) MythicHubSave.Complete(chapter);
        MythicHubSave.AdjustObols(clear + bonus - penalty);
        MythicHubSession.lastResult = new MythicRunResult
        {
            chapter = chapter,
            victory = won,
            defeatReason = defeatReason,
            collectedObols = obolsCollected,
            clearReward = clear,
            challengeBonus = bonus,
            challengePenalty = penalty,
            durationSeconds = Time.time - startedAt,
            defeatedVoids = defeatedVoids,
            transformations = transformations,
            depletedSources = depletedSources,
            survivedWrath = witnessedWrath && won,
            challengeSummary = report.Count == 0 ? "No Themis challenges accepted" : string.Join("\n", report)
        };
        MythicHubSession.showResults = true;
        MythicHubSession.showEpilogue = won && chapter == 10 && !MythicHubSave.Data.epilogueSeen;
        MythicHubSession.lastAcceptedRuleIds = new List<string>(MythicHubSession.acceptedRuleIds);
        MythicHubSession.acceptedRuleIds.Clear();
        if (logEvents) Debug.Log("[HUB] Run ended. Chapter " + chapter + ", won=" + won, this);
        if (returnToHubAfterResults)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(catalog != null ? catalog.mainMenuScene : "MainMenu");
        }
    }
    bool Satisfies(ThemisRuleDefinition rule)
    {
        switch (rule.kind)
        {
            case ThemisRuleKind.AvoidWaterSources: return collectedEvent != null && !waterSourceCollected;
            case ThemisRuleKind.SurviveGodsWrath: return witnessedWrath;
            case ThemisRuleKind.NoPlayerDamage: return !playerWasDamaged;
            case ThemisRuleKind.FinishUnderSeconds: return (Time.time - startedAt) <= rule.timeLimitSeconds;
            case ThemisRuleKind.CollectMinimumObols: return obolsCollected >= rule.targetCount;
            case ThemisRuleKind.MaximumTransformations: return transformations <= rule.targetCount;
            case ThemisRuleKind.MinimumVoidsDefeated: return defeatedVoids >= rule.targetCount;
            case ThemisRuleKind.MaximumSourcesDepleted: return depletedSources <= rule.targetCount;
            default: return false;
        }
    }
}

