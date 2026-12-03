
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class IslandWrathDirector : MonoBehaviour
{
    [Header("Level Clock")]
    [Min(1f)] public float levelSeconds = 360f;

    [Header("Rules")]
    public bool lossWhenAllSourcesDepleted = true;
    public bool victoryWhenAllVoidsDefeated = true;

    [Header("Poseidon's Wrath")]
    public PoseidonWrathController poseidonWrath;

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

    public float SecondsRemaining { get; private set; }
    public float TimeRemaining => SecondsRemaining;
    public bool Finished { get; private set; }

    public bool WrathActive =>
        poseidonWrath != null &&
        poseidonWrath.WrathActive;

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

        SecondsRemaining = Mathf.Max(1f, levelSeconds);
        Finished = false;

        if (poseidonWrath == null)
        {
            poseidonWrath =
                FindFirstObjectByType<
                    PoseidonWrathController>();
        }

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (victoryPanel != null)
            victoryPanel.SetActive(false);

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

        if (SecondsRemaining <= 0f)
        {
            Lose("TIME'S UP - POSEIDON'S JUDGMENT");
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

    private void OnSourceDepleted(ElementSource source)
    {
        if (Finished)
            return;

        if (lossWhenAllSourcesDepleted &&
            sources.Count > 0 &&
            RemainingSources == 0)
        {
            Lose("ALL ELEMENT SOURCES EXHAUSTED");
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

    public void Lose(string reason)
    {
        if (Finished)
            return;

        Finished = true;

        if (poseidonWrath != null)
            poseidonWrath.StopWrath();

        if (resultText != null)
            resultText.text = reason;

        GameLost?.Invoke(reason);

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        if (logEvents)
            Debug.Log("ISLAND GAME OVER: " + reason, this);

        FinishLevel();
    }

    public void Win()
    {
        if (Finished)
            return;

        Finished = true;
        RemainingEnemies = 0;

        if (poseidonWrath != null)
            poseidonWrath.StopWrath();

        if (resultText != null)
            resultText.text = "THE TIDES HAVE CALMED!";

        GameWon?.Invoke();

        if (victoryPanel != null)
            victoryPanel.SetActive(true);

        if (logEvents)
            Debug.Log("ISLAND VICTORY!", this);

        FinishLevel();
    }

    private void FinishLevel()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (pauseOnFinish)
            Time.timeScale = 0f;
    }

    private void RefreshHUD()
    {
        if (timerText != null)
        {
            int remaining =
                Mathf.CeilToInt(SecondsRemaining);

            timerText.text = string.Format(
                "{0:00}:{1:00}",
                remaining / 60,
                remaining % 60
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
