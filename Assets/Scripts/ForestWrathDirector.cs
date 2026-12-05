
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ForestWrathDirector : MonoBehaviour
{
    [Header("Clock")]
    [Min(1f)] public float levelSeconds = 360f;
    [Min(0f)] public float wrathAtSecondsRemaining = 60f;
    public bool earlyWrathStartsFinalMinute = true;

    [Header("Demeter's Wrath")]
    public DemeterWrathSpawner wrathSpawner;
    [Min(1)] public int natureOrEarthDepletionThreshold = 3;
    [Min(0f)] public float approachingWrathTimeLead = 30f;
    public bool lossWhenAllSourcesDepleted = true;

    [Header("God Statue Visual")]
    public GodStatueVisual godStatue;
    public bool useTimeForStatueAnger = true;

    [Header("Warnings: Game HUD")]
    public GameHUDController hud;

    [TextArea]
    public string resourceWarningMessage =
        "Demeter senses the loss of her forest...";

    [TextArea]
    public string timeWarningMessage =
        "Demeter's patience is running out!";

    [TextArea]
    public string wrathWarningMessage =
        "DEMETER'S WRATH HAS AWAKENED!";

    [Header("Legacy HUD (optional)")]
    public TMP_Text timerText;
    public TMP_Text warningText;
    public TMP_Text remainingEnemiesText;
    public TMP_Text remainingSourcesText;
    public TMP_Text resultText;

    [Header("End Screens")]
    public GameObject gameOverPanel;
    public GameObject victoryPanel;
    public bool pauseOnFinish = true;

    [Header("Debug")]
    public bool logWrathEvents = true;

    public bool WrathActive { get; private set; }
    public bool Finished { get; private set; }
    public float SecondsRemaining { get; private set; }
    public float TimeRemaining => SecondsRemaining;
    public int NatureEarthDepleted { get; private set; }

    public int TotalSources => sources.Count;
    public int RemainingSources => CountRemainingSources();
    public int RemainingEnemies { get; private set; }

    public float StatueAnger01
    {
        get
        {
            if (WrathActive)
                return 1f;

            float sourceAnger = Mathf.Clamp01(
                (float)NatureEarthDepleted /
                Mathf.Max(1, natureOrEarthDepletionThreshold)
            );

            if (!useTimeForStatueAnger)
                return sourceAnger;

            float timeWindow =
                levelSeconds - wrathAtSecondsRemaining;

            float timeAnger = timeWindow > 0f
                ? Mathf.Clamp01(
                    (levelSeconds - SecondsRemaining) /
                    timeWindow)
                : 0f;

            return Mathf.Max(sourceAnger, timeAnger);
        }
    }

    public event Action WrathBegan;
    public event Action<string> GameLost;
    public event Action GameWon;

    private readonly List<ElementSource> sources =
        new List<ElementSource>();

    private readonly HashSet<ElementSource> countedDepletions =
        new HashSet<ElementSource>();

    private readonly List<PlayerDurability> players =
        new List<PlayerDurability>();

    private Coroutine legacyWarningRoutine;

    private float nextEnemyCheck;
    private bool foundEnemiesAtStart;
    private bool warnedTwoMinutes;
    private bool warnedThirtySeconds;
    private bool warnedResources;
    private bool warnedApproachingTime;
    private bool warnedWrath;

    private void Start()
    {
        Time.timeScale = 1f;
        SecondsRemaining = Mathf.Max(1f, levelSeconds);

        WrathActive = false;
        Finished = false;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (victoryPanel != null)
            victoryPanel.SetActive(false);

        if (warningText != null)
            warningText.text = "";

        if (hud == null)
            hud = FindFirstObjectByType<GameHUDController>();

        if (godStatue == null)
            godStatue = FindFirstObjectByType<GodStatueVisual>();

        if (wrathSpawner == null)
            wrathSpawner =
                FindFirstObjectByType<DemeterWrathSpawner>();

        foreach (ElementSource source in
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None))
        {
            if (source == null)
                continue;

            sources.Add(source);
            source.Depleted += OnSourceDepleted;
        }

        foreach (PlayerDurability player in
            FindObjectsByType<PlayerDurability>(
                FindObjectsSortMode.None))
        {
            if (player == null)
                continue;

            players.Add(player);
            player.PlayerDefeated += OnPlayerDefeated;
        }

        RemainingEnemies = CountAliveEnemies();
        foundEnemiesAtStart = RemainingEnemies > 0;

        if (!foundEnemiesAtStart)
        {
            Debug.LogWarning(
                "ForestWrathDirector: No Void enemies found at start.",
                this);
        }

        if (sources.Count == 0)
        {
            Debug.LogWarning(
                "ForestWrathDirector: No elemental sources found.",
                this);
        }

        foreach (ElementSource source in sources)
        {
            if (source != null && source.IsDepleted)
                RegisterDepletion(source);
        }

        RefreshHud();
    }

    private void Update()
    {
        if (Finished)
            return;

        SecondsRemaining = Mathf.Max(
            0f,
            SecondsRemaining - Time.deltaTime
        );

        foreach (ElementSource source in sources)
        {
            if (source != null && source.IsDepleted)
                RegisterDepletion(source);
        }

        // Two-minute warning.
        if (!warnedTwoMinutes &&
            levelSeconds > 120f &&
            SecondsRemaining <= 120f)
        {
            warnedTwoMinutes = true;
            ShowClockWarning("TWO MINUTES REMAIN!", 2f);
        }

        // Warning before timed Wrath.
        if (!WrathActive &&
            !warnedApproachingTime &&
            approachingWrathTimeLead > 0f &&
            SecondsRemaining <=
                wrathAtSecondsRemaining +
                approachingWrathTimeLead &&
            SecondsRemaining > wrathAtSecondsRemaining)
        {
            warnedApproachingTime = true;

            ShowWarning(timeWarningMessage);

            if (wrathSpawner != null)
                wrathSpawner.ShowApproachingWarning();
        }

        // Begin timed Wrath.
        if (!WrathActive &&
            SecondsRemaining <= wrathAtSecondsRemaining)
        {
            BeginWrath();
        }

        if (!warnedThirtySeconds &&
            SecondsRemaining <= 30f)
        {
            warnedThirtySeconds = true;

            ShowClockWarning(
                "30 SECONDS REMAIN!",
                3f
            );
        }

        // Time-based defeat.
        if (SecondsRemaining <= 0f)
        {
            Lose("TIME'S UP - DEMETER'S JUDGMENT");
            return;
        }

        // Source depletion defeat.
        if (lossWhenAllSourcesDepleted &&
            sources.Count > 0 &&
            RemainingSources == 0)
        {
            Lose("ALL ELEMENT SOURCES EXHAUSTED");
            return;
        }

        // Victory detection.
        if (Time.time >= nextEnemyCheck)
        {
            nextEnemyCheck = Time.time + 0.25f;
            RemainingEnemies = CountAliveEnemies();

            if (RemainingEnemies > 0)
                foundEnemiesAtStart = true;

            if (foundEnemiesAtStart &&
                RemainingEnemies == 0)
            {
                Win();
                return;
            }
        }

        RefreshHud();
    }

    private int CountAliveEnemies()
    {
        return FindObjectsByType<EnemyLayers>(
            FindObjectsSortMode.None
        ).Length;
    }

    private int CountRemainingSources()
    {
        int count = 0;

        foreach (ElementSource source in sources)
        {
            if (source != null && !source.IsDepleted)
                count++;
        }

        return count;
    }

    private void OnSourceDepleted(ElementSource source)
    {
        RegisterDepletion(source);

        if (!Finished &&
            lossWhenAllSourcesDepleted &&
            sources.Count > 0 &&
            RemainingSources == 0)
        {
            Lose("ALL ELEMENT SOURCES EXHAUSTED");
        }
    }

    private void RegisterDepletion(ElementSource source)
    {
        if (Finished ||
            source == null ||
            !source.IsDepleted ||
            !countedDepletions.Add(source))
        {
            return;
        }

        // Track the original element type,
        // even when weather changes the source.
        ElementData element =
            source.DefaultElement != null
                ? source.DefaultElement
                : source.grantsElement;

        if (element == null || !source.countsForWrath)
            return;

        bool countsForDemeter =
            element.primaryFamily == ElementFamily.Nature ||
            element.primaryFamily == ElementFamily.Earth;

        if (!countsForDemeter)
            return;

        NatureEarthDepleted++;

        if (logWrathEvents)
        {
            Debug.Log(
                $"Demeter: {NatureEarthDepleted}/" +
                $"{natureOrEarthDepletionThreshold} " +
                "qualifying sources depleted.",
                this
            );
        }

        int warningAt = Mathf.Max(
            1,
            natureOrEarthDepletionThreshold - 1
        );

        if (!WrathActive &&
            !warnedResources &&
            NatureEarthDepleted >= warningAt &&
            NatureEarthDepleted <
                natureOrEarthDepletionThreshold)
        {
            warnedResources = true;

            ShowWarning(resourceWarningMessage);

            if (wrathSpawner != null)
                wrathSpawner.ShowApproachingWarning();
        }

        // Trigger Wrath from source depletion.
        if (!WrathActive &&
            NatureEarthDepleted >=
                natureOrEarthDepletionThreshold)
        {
            if (earlyWrathStartsFinalMinute)
            {
                SecondsRemaining = Mathf.Min(
                    SecondsRemaining,
                    wrathAtSecondsRemaining
                );
            }

            BeginWrath();
        }

        RefreshHud();
    }

    private void BeginWrath()
    {
        if (Finished || WrathActive)
            return;

        WrathActive = true;

        // Immediately show the ruined statue.
        RefreshGodStatue();

        if (legacyWarningRoutine != null)
        {
            StopCoroutine(legacyWarningRoutine);
            legacyWarningRoutine = null;
        }

        if (!warnedWrath)
        {
            warnedWrath = true;
            ShowWarning(wrathWarningMessage);
        }

        WrathBegan?.Invoke();

        if (logWrathEvents)
        {
            Debug.Log(
                "DEMETER'S WRATH ACTIVE!",
                this
            );
        }

        if (wrathSpawner != null)
        {
            wrathSpawner.BeginWrath();
        }
        else
        {
            Debug.LogError(
                "ForestWrathDirector: Wrath Spawner " +
                "is unassigned; flowers cannot spawn.",
                this
            );
        }
    }

    // ==========================================
    // WARNINGS
    // ==========================================

    private void ShowWarning(string message)
    {
        if (hud == null)
            hud = FindFirstObjectByType<GameHUDController>();

        if (hud != null)
        {
            hud.demeterWarningMessage = message;
            hud.ShowDemeterWarning();
        }
        else
        {
            ShowClockWarning(message, 4f);
        }
    }

    private void ShowClockWarning(
        string message,
        float duration)
    {
        if (warningText == null)
            return;

        warningText.gameObject.SetActive(true);
        warningText.text = message;

        if (legacyWarningRoutine != null)
            StopCoroutine(legacyWarningRoutine);

        legacyWarningRoutine = StartCoroutine(
            ClearClockWarningAfter(duration)
        );
    }

    private IEnumerator ClearClockWarningAfter(
        float duration)
    {
        yield return new WaitForSecondsRealtime(
            Mathf.Max(0.1f, duration)
        );

        if (!Finished && warningText != null)
            warningText.text = "";

        legacyWarningRoutine = null;
    }

    // ==========================================
    // GOD STATUE
    // ==========================================

    private void RefreshGodStatue()
    {
        if (godStatue != null)
        {
            godStatue.SetAnger(
                StatueAnger01,
                WrathActive
            );
        }
    }

    // ==========================================
    // HUD
    // ==========================================

    private void RefreshHud()
    {
        RefreshGodStatue();

        if (timerText != null)
        {
            int seconds =
                Mathf.CeilToInt(SecondsRemaining);

            timerText.text = string.Format(
                "{0:00}:{1:00}",
                seconds / 60,
                seconds % 60
            );
        }

        if (remainingEnemiesText != null)
        {
            remainingEnemiesText.text =
                "VOIDS: " + RemainingEnemies;
        }

        if (remainingSourcesText != null)
        {
            remainingSourcesText.text =
                "SOURCES: " +
                RemainingSources + "/" + TotalSources;
        }
    }

    // ==========================================
    // DEFEAT DETECTION
    // ==========================================

    private void OnPlayerDefeated()
    {
        PlayerDeathCauseTracker tracker =
            FindFirstObjectByType<PlayerDeathCauseTracker>();

        if (tracker != null &&
            tracker.WasJustDamagedByGod())
        {
            Lose(tracker.GetGodDefeatReason());
        }
        else
        {
            Lose("ELEMENTAL CONNECTION LOST");
        }
    }

    // ==========================================
    // GAME OVER
    // ==========================================

    public void Lose(string reason)
    {
        if (Finished)
            return;

        Finished = true;
        StopWrathAndWarnings();

        if (resultText != null)
            resultText.text = reason;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        EndPlayerControl();

        GameLost?.Invoke(reason);
    }

    // ==========================================
    // VICTORY
    // ==========================================

    public void Win()
    {
        if (Finished)
            return;

        Finished = true;
        RemainingEnemies = 0;

        StopWrathAndWarnings();

        if (resultText != null)
            resultText.text = "FORESTttttttt RESTORED!";

        if (victoryPanel != null)
            victoryPanel.SetActive(true);

        EndPlayerControl();

        GameWon?.Invoke();
    }

    private void StopWrathAndWarnings()
    {
        if (wrathSpawner != null)
            wrathSpawner.StopWrath();

        if (legacyWarningRoutine != null)
        {
            StopCoroutine(legacyWarningRoutine);
            legacyWarningRoutine = null;
        }

        if (warningText != null)
            warningText.text = "";
    }

    private void EndPlayerControl()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (pauseOnFinish)
            Time.timeScale = 0f;
    }

    // ==========================================
    // SCENE CONTROLS
    // ==========================================

    public void RestartLevel()
    {
        Time.timeScale = 1f;

        SceneManager.LoadScene(
            SceneManager.GetActiveScene().buildIndex
        );
    }

    public void LoadLevel(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    private void OnDestroy()
    {
        foreach (ElementSource source in sources)
        {
            if (source != null)
                source.Depleted -= OnSourceDepleted;
        }

        foreach (PlayerDurability player in players)
        {
            if (player != null)
                player.PlayerDefeated -= OnPlayerDefeated;
        }

        if (Finished && pauseOnFinish)
            Time.timeScale = 1f;
    }
}
