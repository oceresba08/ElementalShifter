
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MountainWrathDirector : MonoBehaviour
{
    [Header("Level Clock")]
    [Min(1f)]
    public float levelSeconds = 360f;

    [Header("Level Rules")]
    public bool lossWhenAllSourcesDepleted = true;
    public bool victoryWhenAllVoidsDefeated = true;

    [Header("Zeus System")]
    public ZeusWrathController zeusWrath;

    [Header("Optional HUD")]
    public TMP_Text timerText;
    public TMP_Text remainingEnemiesText;
    public TMP_Text remainingSourcesText;
    public TMP_Text resultText;

    [Header("End Screens")]
    public GameObject gameOverPanel;
    public GameObject victoryPanel;
    public bool pauseOnFinish = true;

    [Header("Debug")]
    public bool logEvents = true;

    public bool Finished { get; private set; }
    public float SecondsRemaining { get; private set; }
    public float TimeRemaining => SecondsRemaining;

    public bool WrathActive =>
        zeusWrath != null && zeusWrath.WrathActive;

    public int TotalSources => sources.Count;
    public int RemainingSources => CountRemainingSources();

    public int RemainingEnemies { get; private set; }

    public event Action<string> GameLost;
    public event Action GameWon;

    private readonly List<ElementSource> sources =
        new List<ElementSource>();

    private readonly List<PlayerDurability> players =
        new List<PlayerDurability>();

    private bool foundEnemiesAtStart;
    private float nextEnemyCheck;

    private void Start()
    {
        Time.timeScale = 1f;

        Finished = false;
        SecondsRemaining = Mathf.Max(1f, levelSeconds);

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (victoryPanel != null)
            victoryPanel.SetActive(false);

        if (zeusWrath == null)
        {
            zeusWrath =
                FindFirstObjectByType<ZeusWrathController>();
        }

        RegisterSources();
        RegisterPlayers();

        RemainingEnemies = CountAliveEnemies();
        foundEnemiesAtStart = RemainingEnemies > 0;

        if (sources.Count == 0)
        {
            Debug.LogWarning(
                "MountainWrathDirector: " +
                "No elemental sources found.",
                this
            );
        }

        if (!foundEnemiesAtStart)
        {
            Debug.LogWarning(
                "MountainWrathDirector: " +
                "No Void enemies found at start.",
                this
            );
        }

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

        // Ending conditions take priority
        // over the normal HUD refresh.
        if (SecondsRemaining <= 0f)
        {
            Lose("TIME'S UP - ZEUS'S JUDGMENT");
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

            if (victoryWhenAllVoidsDefeated &&
                foundEnemiesAtStart &&
                RemainingEnemies == 0)
            {
                Win();
                return;
            }
        }

        RefreshHUD();
    }

    // =========================================
    // ELEMENT SOURCES
    // =========================================

    private void RegisterSources()
    {
        sources.Clear();

        ElementSource[] found =
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None
            );

        foreach (ElementSource source in found)
        {
            if (source == null)
                continue;

            sources.Add(source);
            source.Depleted += OnSourceDepleted;
        }

        if (logEvents)
        {
            Debug.Log(
                "Mountain: Tracking " +
                sources.Count + " elemental sources.",
                this
            );
        }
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
        if (Finished)
            return;

        if (logEvents && source != null)
        {
            Debug.Log(
                "Mountain source depleted: " +
                source.name,
                this
            );
        }

        if (lossWhenAllSourcesDepleted &&
            sources.Count > 0 &&
            RemainingSources == 0)
        {
            Lose("ALL ELEMENT SOURCES EXHAUSTED");
        }
    }

    // =========================================
    // PLAYER DEFEAT
    // =========================================

    private void RegisterPlayers()
    {
        players.Clear();

        PlayerDurability[] found =
            FindObjectsByType<PlayerDurability>(
                FindObjectsSortMode.None
            );

        foreach (PlayerDurability player in found)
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

    // =========================================
    // VOID ENEMIES
    // =========================================

    private int CountAliveEnemies()
    {
        EnemyLayers[] enemies =
            FindObjectsByType<EnemyLayers>(
                FindObjectsSortMode.None
            );

        int alive = 0;

        foreach (EnemyLayers enemy in enemies)
        {
            if (enemy != null &&
                enemy.RemainingLayers > 0)
            {
                alive++;
            }
        }

        return alive;
    }

    // =========================================
    // GAME OVER
    // =========================================

    public void Lose(string reason)
    {
        if (Finished)
            return;

        Finished = true;

        if (logEvents)
        {
            Debug.Log(
                "MOUNTAIN GAME OVER: " + reason,
                this
            );
        }

        if (resultText != null)
            resultText.text = reason;

        // Notify existing ending systems.
        GameLost?.Invoke(reason);

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        EndPlayerControl();
    }

    // =========================================
    // VICTORY
    // =========================================

    public void Win()
    {
        if (Finished)
            return;

        Finished = true;
        RemainingEnemies = 0;

        if (logEvents)
        {
            Debug.Log(
                "MOUNTAIN LEVEL COMPLETE!",
                this
            );
        }

        if (resultText != null)
            resultText.text =
                "THE STORM HAS BEEN CONQUERED!";

        GameWon?.Invoke();

        if (victoryPanel != null)
            victoryPanel.SetActive(true);

        EndPlayerControl();
    }

    // =========================================
    // HUD
    // =========================================

    private void RefreshHUD()
    {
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

    // =========================================
    // PAUSE AND SCENE CONTROLS
    // =========================================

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
            SceneManager.GetActiveScene().buildIndex
        );
    }

    public void LoadLevel(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    // =========================================
    // CLEANUP
    // =========================================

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
