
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

    [Min(1)]
    public int natureOrEarthDepletionThreshold = 3;

    [Min(0f)]
    public float approachingWrathTimeLead = 30f;

    public bool lossWhenAllSourcesDepleted = true;

    [Header("HUD")]
    public TMP_Text timerText;
    public TMP_Text warningText;
    public TMP_Text remainingEnemiesText;
    public TMP_Text remainingSourcesText;
    public TMP_Text resultText;

    public GameObject gameOverPanel;
    public GameObject victoryPanel;
    public bool pauseOnFinish = true;

    [Header("Debug")]
    public bool logWrathEvents = true;

    public bool WrathActive { get; private set; }
    public bool Finished { get; private set; }
    public float SecondsRemaining { get; private set; }
    public int NatureEarthDepleted { get; private set; }

    public int TotalSources => sources.Count;
    public int RemainingSources => CountRemainingSources();
    public int RemainingEnemies { get; private set; }

    public event Action WrathBegan;
    public event Action<string> GameLost;
    public event Action GameWon;

    private readonly List<ElementSource> sources =
        new List<ElementSource>();

    private readonly HashSet<ElementSource> countedDepletions =
        new HashSet<ElementSource>();

    private readonly List<PlayerDurability> players =
        new List<PlayerDurability>();

    private Coroutine clockWarningRoutine;
    private float nextEnemyCheck;
    private bool foundEnemiesAtStart;
    private bool warnedTwoMinutes;
    private bool warnedThirtySeconds;
    private bool warnedApproachingWrath;

    private void Start()
    {
        Time.timeScale = 1f;
        SecondsRemaining = levelSeconds;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (victoryPanel != null)
            victoryPanel.SetActive(false);

        if (warningText != null)
            warningText.text = "";

        if (wrathSpawner == null)
        {
            wrathSpawner =
                FindFirstObjectByType<DemeterWrathSpawner>();
        }

        foreach (ElementSource source in
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None))
        {
            sources.Add(source);
            source.Depleted += OnSourceDepleted;
        }

        foreach (PlayerDurability player in
            FindObjectsByType<PlayerDurability>(
                FindObjectsSortMode.None))
        {
            players.Add(player);
            player.PlayerDefeated += OnPlayerDefeated;
        }

        RemainingEnemies = CountAliveEnemies();
        foundEnemiesAtStart = RemainingEnemies > 0;

        if (!foundEnemiesAtStart)
        {
            Debug.LogWarning(
                "ForestWrathDirector: No active Void enemies found.",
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

        // Two-minute countdown announcement.
        if (!warnedTwoMinutes &&
            levelSeconds > 120f &&
            SecondsRemaining <= 120f)
        {
            warnedTwoMinutes = true;

            if (!WrathActive)
                ShowClockWarning("TWO MINUTES REMAIN!", 2f);
        }

        // Early warning before time-based Wrath.
        if (!WrathActive &&
            !warnedApproachingWrath &&
            SecondsRemaining <=
                wrathAtSecondsRemaining + approachingWrathTimeLead &&
            SecondsRemaining > wrathAtSecondsRemaining)
        {
            WarnApproachingWrath();
        }

        // Activate Wrath when time runs low.
        if (!WrathActive &&
            SecondsRemaining <= wrathAtSecondsRemaining)
        {
            BeginWrath();
        }

        if (!warnedThirtySeconds &&
            SecondsRemaining <= 30f)
        {
            warnedThirtySeconds = true;

            if (!WrathActive)
            {
                ShowClockWarning(
                    "30 SECONDS REMAIN!",
                    3f);
            }
        }

        if (SecondsRemaining <= 0f)
        {
            Lose("TIME'S UP - DEMETER'S JUDGMENT");
            return;
        }

        if (lossWhenAllSourcesDepleted &&
            sources.Count > 0 &&
            RemainingSources == 0)
        {
            Lose("ALL ELEMENT SOURCES EXHAUSTED");
            return;
        }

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
        int remaining = 0;

        foreach (ElementSource source in sources)
        {
            if (source != null && !source.IsDepleted)
                remaining++;
        }

        return remaining;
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

        // Count the original element so weather
        // transformations don't break the Wrath trigger.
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
                "Demeter: depleted " +
                NatureEarthDepleted + "/" +
                natureOrEarthDepletionThreshold +
                " Nature/Earth sources.",
                this);
        }

        // Required number of sources depleted:
        // immediately activate Wrath.
        if (!WrathActive &&
            NatureEarthDepleted >=
                natureOrEarthDepletionThreshold)
        {
            if (earlyWrathStartsFinalMinute)
            {
                SecondsRemaining = Mathf.Min(
                    SecondsRemaining,
                    wrathAtSecondsRemaining);
            }

            BeginWrath();
        }

        // One depleted source away from Wrath:
        // show the early anger warning.
        else if (!WrathActive &&
            !warnedApproachingWrath &&
            NatureEarthDepleted >=
                natureOrEarthDepletionThreshold - 1 &&
            NatureEarthDepleted > 0)
        {
            WarnApproachingWrath();
        }

        RefreshHud();
    }

    private void WarnApproachingWrath()
    {
        if (warnedApproachingWrath ||
            WrathActive ||
            Finished)
        {
            return;
        }

        warnedApproachingWrath = true;

        if (wrathSpawner != null)
        {
            wrathSpawner.ShowApproachingWarning();
        }
        else
        {
            ShowClockWarning(
                "Demeter's getting angry...",
                3f);
        }

        if (logWrathEvents)
        {
            Debug.Log(
                "Demeter is getting angry.",
                this);
        }
    }

    private void BeginWrath()
    {
        if (Finished || WrathActive)
            return;

        WrathActive = true;

        if (clockWarningRoutine != null)
        {
            StopCoroutine(clockWarningRoutine);
            clockWarningRoutine = null;
        }

        if (warningText != null)
            warningText.text = "";

        WrathBegan?.Invoke();

        if (logWrathEvents)
        {
            Debug.Log(
                "DEMETER'S WRATH ACTIVE!",
                this);
        }

        if (wrathSpawner != null)
        {
            wrathSpawner.BeginWrath();
        }
        else
        {
            Debug.LogError(
                "ForestWrathDirector: " +
                "Wrath Spawner is unassigned. " +
                "Flowers cannot spawn.",
                this);

            ShowClockWarning(
                "Demeter's furies are rising...",
                3.5f);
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

        if (clockWarningRoutine != null)
            StopCoroutine(clockWarningRoutine);

        clockWarningRoutine = StartCoroutine(
            ClearClockWarningAfter(duration));
    }

    private IEnumerator ClearClockWarningAfter(
        float duration)
    {
        yield return new WaitForSeconds(
            Mathf.Max(0f, duration));

        if (!Finished && warningText != null)
            warningText.text = "";

        clockWarningRoutine = null;
    }

    private void RefreshHud()
    {
        if (timerText != null)
        {
            int t = Mathf.CeilToInt(SecondsRemaining);

            timerText.text = string.Format(
                "{0:00}:{1:00}",
                t / 60,
                t % 60);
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

    private void OnPlayerDefeated()
    {
        Lose("ELEMENTAL CONNECTION LOST");
    }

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

    public void Win()
    {
        if (Finished)
            return;

        Finished = true;
        RemainingEnemies = 0;

        StopWrathAndWarnings();

        if (resultText != null)
            resultText.text = "FOREST RESTORED!";

        if (victoryPanel != null)
            victoryPanel.SetActive(true);

        EndPlayerControl();
        GameWon?.Invoke();
    }

    private void StopWrathAndWarnings()
    {
        if (wrathSpawner != null)
            wrathSpawner.StopWrath();

        if (clockWarningRoutine != null)
        {
            StopCoroutine(clockWarningRoutine);
            clockWarningRoutine = null;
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

    public void RestartLevel()
    {
        Time.timeScale = 1f;

        SceneManager.LoadScene(
            SceneManager.GetActiveScene().buildIndex);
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
