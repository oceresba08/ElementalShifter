using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class EnvironmentWrathDirector : MonoBehaviour
{
    [Header("Level Settings")]
    public string levelName = "DIVINE DOMAIN";
    [Min(1f)] public float levelSeconds = 360f;

    [Header("Level Rules")]
    public bool loseWhenAllSourcesDepleted = true;
    public bool winWhenAllVoidsDefeated = true;

    [Header("Weighted resources (land and water)")]
    public ResourceDepletionLedger resourceLedger;

    [Header("God Controller")]
    public GodWrathController godWrath;

    [Header("Optional Level UI")]
    public TMP_Text timerText;
    public TMP_Text sourcesText;
    public TMP_Text voidsText;
    public TMP_Text resultText;

    [Header("Ending Panels")]
    public GameObject voidDeathPanel;
    public GameObject godWrathPanel;
    public GameObject sourcesDepletedPanel;
    public GameObject victoryPanel;

    [Header("Ending Text")]
    public TMP_Text godWrathReasonText;

    [Header("Settings")]
    public bool pauseOnFinish = true;
    public bool logEvents = true;

    public float SecondsRemaining { get; private set; }
    public float TimeRemaining => SecondsRemaining;

    public bool Finished { get; private set; }

    public bool WrathActive =>
        godWrath != null && godWrath.WrathActive;

    public int TotalSources => resourceLedger != null && resourceLedger.Ready ? resourceLedger.TotalSources : sources.Count;
    public int RemainingSources => resourceLedger != null && resourceLedger.Ready ? resourceLedger.RemainingSources : CountRemainingSources();

    public int RemainingEnemies { get; private set; }

    public event Action<string> GameLost;
    public event Action GameWon;

    private readonly List<ElementSource> sources =
        new List<ElementSource>();

    private readonly List<PlayerDurability> players =
        new List<PlayerDurability>();

    private bool hadEnemies;
    private float nextEnemyCheck;

    private void Awake()
    {
        // Initialize before GodWrathController.Start()
        // reads the remaining time.
        SecondsRemaining = Mathf.Max(1f, levelSeconds);
        Finished = false;
    }

    private void Start()
    {
        Time.timeScale = 1f;

        HideAllEndingPanels();

        if (godWrath == null)
            godWrath =
                FindFirstObjectByType<GodWrathController>();

        if (godWrath != null && godWrath.levelDirector == null) godWrath.levelDirector = this;

        RegisterSources();
        RegisterPlayers();
        if (resourceLedger == null) resourceLedger = GetComponent<ResourceDepletionLedger>();
        if (resourceLedger == null) resourceLedger = gameObject.AddComponent<ResourceDepletionLedger>();

        RemainingEnemies = CountAliveEnemies();
        hadEnemies = RemainingEnemies > 0;

        RefreshHUD();
    }

    private void Update()
    {
        if (Finished)
            return;

        SecondsRemaining = Mathf.Max(
            0f,
            SecondsRemaining - Time.deltaTime
        );
        SecondsRemaining = WrathFinalMinute.Limit(
    SecondsRemaining,
    WrathActive,
    this
);
        if (SecondsRemaining <= 0f)
        {
            string god =
                godWrath != null
                    ? godWrath.GodName
                    : "THE GOD";

            Lose("TIME'S UP - " + god + "'S JUDGMENT");
            return;
        }


        if (Time.time >= nextEnemyCheck)
        {
            nextEnemyCheck = Time.time + 0.25f;
            RemainingEnemies = CountAliveEnemies();

            if (RemainingEnemies > 0)
                hadEnemies = true;

            if (winWhenAllVoidsDefeated &&
                hadEnemies &&
                RemainingEnemies == 0)
            {
                Win();
                return;
            }
        }

        RefreshHUD();
    }

    // ==================================
    // ELEMENT SOURCES
    // ==================================

    private void RegisterSources()
    {
        sources.Clear();

        foreach (ElementSource source in
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None))
        {
            if (source == null)
                continue;

            sources.Add(source);
            source.Depleted += OnSourceDepleted;
        }

        if (logEvents)
            Debug.Log(
                levelName + ": Tracking " +
                sources.Count + " sources.",
                this
            );
    }

    private int CountRemainingSources()
    {
        int count = 0;

        foreach (ElementSource source in sources)
        {
            if (source != null &&
                !source.IsDepleted)
            {
                count++;
            }
        }

        return count;
    }

    private void OnSourceDepleted(ElementSource source)
    {
        // LateUpdate checks both water and land, including partial ocean depletion.
        // Do not end the trial using the old land-only list.
    }

    private void LateUpdate()
    {
        if (Finished || resourceLedger == null) return;
        resourceLedger.RefreshCounts();
        if (loseWhenAllSourcesDepleted && TotalSources > 0 && RemainingSources == 0)
        {
            Lose("ALL ELEMENT SOURCES EXHAUSTED");
            return;
        }
        if (godWrath != null) godWrath.EvaluateResourceWrath();
        RefreshHUD();
    }

    // ==================================
    // PLAYER DEFEAT
    // ==================================

    private void RegisterPlayers()
    {
        players.Clear();

        foreach (PlayerDurability player in
            FindObjectsByType<PlayerDurability>(
                FindObjectsSortMode.None))
        {
            if (player == null)
                continue;

            players.Add(player);
            player.PlayerDefeated += OnPlayerDefeated;
        }
    }

    private void OnPlayerDefeated()
    {
        if (Finished)
            return;

        PlayerDeathCauseTracker tracker =
            FindFirstObjectByType<
                PlayerDeathCauseTracker>();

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

    // ==================================
    // VOID ENEMIES
    // ==================================

    private int CountAliveEnemies()
    {
        int count = 0;

        foreach (EnemyLayers enemy in
            FindObjectsByType<EnemyLayers>(
                FindObjectsSortMode.None))
        {
            if (enemy != null &&
                enemy.RemainingLayers > 0)
            {
                count++;
            }
        }

        return count;
    }

    // ==================================
    // ENDING PANELS
    // ==================================

    private void HideAllEndingPanels()
    {
        if (voidDeathPanel != null)
            voidDeathPanel.SetActive(false);

        if (godWrathPanel != null)
            godWrathPanel.SetActive(false);

        if (sourcesDepletedPanel != null)
            sourcesDepletedPanel.SetActive(false);

        if (victoryPanel != null)
            victoryPanel.SetActive(false);
    }

    public void Lose(string reason)
    {
        if (Finished)
            return;

        Finished = true;

        if (godWrath != null)
            godWrath.StopWrath();

        HideAllEndingPanels();

        if (resultText != null)
            resultText.text = reason;

        string upper = string.IsNullOrEmpty(reason)
            ? ""
            : reason.ToUpperInvariant();

        string godName = godWrath != null
            ? godWrath.GodName.ToUpperInvariant()
            : "";

        bool godDeath =
            (!string.IsNullOrEmpty(godName) &&
             upper.Contains(godName)) ||
            upper.Contains("DIVINE JUDGMENT");

        bool sourceDeath =
            upper.Contains("SOURCES EXHAUSTED") ||
            upper.Contains("SOURCES DEPLETED");

        if (godDeath)
        {
            if (godWrathPanel != null)
                godWrathPanel.SetActive(true);

            if (godWrathReasonText != null)
                godWrathReasonText.text = reason;
        }
        else if (sourceDeath)
        {
            if (sourcesDepletedPanel != null)
                sourcesDepletedPanel.SetActive(true);
        }
        else
        {
            if (voidDeathPanel != null)
                voidDeathPanel.SetActive(true);
        }

        if (logEvents)
            Debug.Log(
                levelName + " DEFEAT: " + reason,
                this
            );

        GameLost?.Invoke(reason);

        FinishLevel();
    }

    public void Win()
    {
        if (Finished)
            return;

        Finished = true;
        RemainingEnemies = 0;

        if (godWrath != null)
            godWrath.StopWrath();

        HideAllEndingPanels();

        if (victoryPanel != null)
            victoryPanel.SetActive(true);

        if (resultText != null)
            resultText.text = levelName + " COMPLETE!";

        if (logEvents)
            Debug.Log(
                levelName + " VICTORY!",
                this
            );

        GameWon?.Invoke();

        FinishLevel();
    }

    private void FinishLevel()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (pauseOnFinish)
            Time.timeScale = 0f;
    }

    // ==================================
    // OPTIONAL HUD
    // ==================================

    private void RefreshHUD()
    {
        if (timerText != null)
        {
            int seconds = Mathf.CeilToInt(
                SecondsRemaining
            );

            timerText.text = string.Format(
                "TIME: {0:00}:{1:00}",
                seconds / 60,
                seconds % 60
            );
        }

        if (sourcesText != null)
        {
            sourcesText.text =
                "SOURCES REMAINING: " +
                RemainingSources + "/" + TotalSources;
        }

        if (voidsText != null)
        {
            voidsText.text =
                "VOIDS REMAINING: " +
                RemainingEnemies;
        }
    }

    // ==================================
    // SCENE CONTROLS
    // ==================================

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

    [ContextMenu("TEST: God Wrath Game Over")]
    public void TestGodDeath()
    {
        if (!Application.isPlaying)
            return;

        string god = godWrath != null
            ? godWrath.GodName
            : "GOD";

        Lose(god.ToUpperInvariant() + "'S WRATH");
    }

    [ContextMenu("TEST: Void Game Over")]
    public void TestVoidDeath()
    {
        if (Application.isPlaying)
            Lose("ELEMENTAL CONNECTION LOST");
    }

    [ContextMenu("TEST: Sources Game Over")]
    public void TestSourcesDeath()
    {
        if (Application.isPlaying)
            Lose("ALL ELEMENT SOURCES EXHAUSTED");
    }

    [ContextMenu("TEST: Victory")]
    public void TestVictory()
    {
        if (Application.isPlaying)
            Win();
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
