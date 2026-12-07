using System;
using System.Collections;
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
    public bool RunFinished => finished || defeatPending;
    bool defeatPending;
    string pendingDefeatReason;
    PlayerDeathCauseTracker deathCause;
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

    public static string LastDefeatReason { get; private set; } = "";
    public static string LastDefeatGod { get; private set; } = "";

    void Start()
    {
        LastDefeatReason = "";
        LastDefeatGod = "";
        Time.timeScale = 1f;
        startedAt = Time.unscaledTime;
        EnsurePauseMenu();
        var codex = FindFirstObjectByType<MythicPauseCodex>(FindObjectsInactive.Include);
        if (codex == null) codex = gameObject.AddComponent<MythicPauseCodex>();
        if (codex.catalog == null) codex.catalog = catalog;
        var health = FindFirstObjectByType<PlayerDurability>();
        if (health != null)
        {
            deathCause = health.GetComponent<PlayerDeathCauseTracker>();
            if (deathCause == null) deathCause = health.gameObject.AddComponent<PlayerDeathCauseTracker>();
        }
        collectedEvent = typeof(ElementSource).GetEvent("CollectedByPlayer", BindingFlags.Instance | BindingFlags.Public);
        if (collectedEvent == null)
            Debug.LogWarning("[THEMIS] ElementSource.CollectedByPlayer not found. Water-source-only challenge requires the optional ElementSource event hook (see README).", this);
        SubscribeSources();
        ScanVoids();
        player = FindFirstObjectByType<PlayerElements>();
        if (player != null) player.ElementChanged += OnElementChanged;
        forest = FindFirstObjectByType<ForestWrathDirector>();
        if (forest != null) { forest.GameWon += ReportVictory; forest.GameLost += OnForestLost; forest.WrathBegan += NotifyWrathStarted; }
        environment = FindFirstObjectByType<EnvironmentWrathDirector>();
        if (environment != null) { environment.GameWon += ReportVictory; environment.GameLost += OnEnvironmentLost; }
        PrepareLocalPanels(forest);
        PrepareLocalPanels(environment);
    }
    void PrepareLocalPanels(MonoBehaviour director)
    {
        if (director == null || returnToHubAfterResults) return;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (string name in new[] { "gameOverPanel", "voidDeathPanel", "godWrathPanel", "sourcesDepletedPanel", "victoryPanel" })
        {
            var field = director.GetType().GetField(name, flags);
            if (field != null && field.GetValue(director) is GameObject panel)
                MythicResultFade.Prepare(panel);
        }
    }
    void EnsurePauseMenu()
    {
        // Never add a duplicate or overwrite an already configured pause menu.
        var existing = FindFirstObjectByType<MythicInGamePauseMenu>(FindObjectsInactive.Include);
        if (existing != null)
        {
            if (!existing.isActiveAndEnabled)
                Debug.LogWarning("[HUB] Existing pause menu is inactive or disabled. Enable it in the scene.", existing);
            return;
        }
        // The tracker is the natural host, including for a menu that uses GetComponent.
        var pause = gameObject.AddComponent<MythicInGamePauseMenu>();
        // Support the catalog/tracker references if the installed version exposes them.
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var field in pause.GetType().GetFields(flags))
        {
            if (field.IsInitOnly || field.IsLiteral) continue;
            if (field.FieldType == typeof(MythicHubCatalog) && field.GetValue(pause) == null)
                field.SetValue(pause, catalog);
            if (field.FieldType == typeof(MythicHubRunTracker) && field.GetValue(pause) == null)
                field.SetValue(pause, this);
        }
        Debug.Log("[HUB] Restored missing in-game pause menu component.", this);
    }
    void Update()
    {
        if (RunFinished) return;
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
        if (RunFinished || amount <= 0) return;
        obolsCollected += amount;
        MythicHubSave.AdjustObols(amount); // bank immediately; do not lose collected coins on death.
    }
    public void ReportVictory() { if (!defeatPending) CompleteRun(true); }
    public void ReportDefeat() => ReportDefeatWithReason("ELEMENTAL CONNECTION LOST");

    static bool GenericReason(string reason)
    {
        string r = (reason ?? "").Trim().ToUpperInvariant();
        return r == "" || r == "THE TRIAL ENDED." || r == "ELEMENTAL CONNECTION LOST" || r == "DEFEAT";
    }
    public void ReportDefeatWithReason(string reason)
    {
        if (finished) return;
        // Preserve explicit director reasons. Only look at a recorded damage source
        // when the original reason is generic, and only on this damage frame.
        if (GenericReason(reason) && deathCause != null)
        {
            if (deathCause.WasJustDamagedByGod()) reason = deathCause.GetGodDefeatReason();
            else if (deathCause.WasJustDamagedByVoid()) reason = "DEFEATED BY AN ELEMENTAL VOID";
        }
        if (!defeatPending || (GenericReason(pendingDefeatReason) && !GenericReason(reason)))
            pendingDefeatReason = reason;
        if (defeatPending) return;
        defeatPending = true;
        StartCoroutine(FinishDefeatNextFrame());
    }
    IEnumerator FinishDefeatNextFrame()
    {
        // Let all listeners finish processing this death before changing scenes.
        yield return null;
        if (finished) yield break;
        // Dionysus has a separate death presentation, which may resolve the cause
        // after the level director's callback. Use its explicit flag, not WrathActive.
        if (GenericReason(pendingDefeatReason))
        {
            foreach (var component in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (component.GetType().Name != "DionysusDivineDeath") continue;
                var property = component.GetType().GetProperty("IsDivineDeath");
                if (property != null && property.GetValue(component) is bool divine && divine)
                    pendingDefeatReason = "DIONYSUS'S WRATH";
            }
        }
        LastDefeatReason = GenericReason(pendingDefeatReason) ? "ELEMENTAL CONNECTION LOST" : pendingDefeatReason;
        var level = catalog != null ? catalog.Level(chapter) : null;
        LastDefeatGod = level != null ? level.godName : "";
        Debug.Log("[HUB] Defeat reason: " + LastDefeatReason, this);
        CompleteRun(false);
    }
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
            collectedObols = obolsCollected,
            defeatReason = won ? "" : LastDefeatReason,
            clearReward = clear,
            challengeBonus = bonus,
            challengePenalty = penalty,
            durationSeconds = Time.unscaledTime - startedAt,
            defeatedVoids = defeatedVoids,
            transformations = transformations,
            depletedSources = depletedSources,
            survivedWrath = witnessedWrath && won,
            challengeSummary = report.Count == 0 ? "No Themis challenges accepted" : string.Join("\n", report)
        };
        MythicHubSession.showResults = true;
        MythicHubSession.showEpilogue = won && chapter == 10;
        MythicHubSession.lastAcceptedRuleIds = new List<string>(MythicHubSession.acceptedRuleIds);
        MythicHubSession.acceptedRuleIds.Clear();
        if (logEvents) Debug.Log("[HUB] Run ended. Chapter " + chapter + ", won=" + won, this);
        if (returnToHubAfterResults)
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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
            case ThemisRuleKind.FinishUnderSeconds: return (Time.unscaledTime - startedAt) <= rule.timeLimitSeconds;
            default: return false;
        }
    }
}

