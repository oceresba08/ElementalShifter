
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class UnderworldWrathDirector : MonoBehaviour
{
    [Header("Level Clock")]
    [Min(1f)]
    public float levelSeconds = 360f;

    [Header("Level Rules")]
    public bool lossWhenAllSourcesDepleted = true;
    public bool victoryWhenAllVoidsDefeated = true;

    [Header("Hades Wrath")]
    public HadesWrathController hadesWrath;

    [Header("HUD")]
    public TMP_Text timerText;
    public TMP_Text remainingEnemiesText;
    public TMP_Text remainingSourcesText;

    [Header("Existing Ending Panels")]
    public GameObject voidDeathPanel;
    public GameObject godWrathPanel;
    public GameObject sourcesDepletedPanel;
    public GameObject victoryPanel;

    [Header("Optional Ending Text")]
    public TMP_Text resultText;
    public TMP_Text godWrathReasonText;

    [Header("Ending Behavior")]
    public bool pauseOnFinish = true;

    [Header("Debug")]
    public bool logEvents = true;

    public float SecondsRemaining { get; private set; }
    public float TimeRemaining => SecondsRemaining;
    public bool Finished { get; private set; }

    public bool WrathActive =>
        hadesWrath != null && hadesWrath.WrathActive;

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

        if (hadesWrath == null)
        {
            hadesWrath =
                FindFirstObjectByType<HadesWrathController>();
        }

        HideEndingPanels();
        RegisterSources();
        RegisterPlayers();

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
            Lose("TIME'S UP - HADES'S JUDGMENT");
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

    // =====================================
    // SOURCES
    // =====================================

    private void RegisterSources()
    {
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
        {
            Debug.Log(
                "Underworld tracking " +
                sources.Count + " sources.",
                this
            );
        }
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
        if (Finished)
            return;

        if (lossWhenAllSourcesDepleted &&
            sources.Count > 0 &&
            RemainingSources == 0)
        {
            Lose("ALL ELEMENT SOURCES EXHAUSTED");
        }
    }

    // =====================================
    // PLAYER DEFEAT
    // =====================================

    private void RegisterPlayers()
    {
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

    // =====================================
    // VOID ENEMIES
    // =====================================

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

    // =====================================
    // ENDINGS
    // =====================================

    private void HideEndingPanels()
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

        StopHadesHazards();
        HideEndingPanels();

        if (resultText != null)
            resultText.text = reason;

        string upper = reason.ToUpperInvariant();

        if (upper.Contains("HADES") ||
            upper.Contains("JUDGMENT"))
        {
            if (godWrathPanel != null)
                godWrathPanel.SetActive(true);

            if (godWrathReasonText != null)
                godWrathReasonText.text = reason;
        }
        else if (upper.Contains("SOURCES"))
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
            Debug.Log("UNDERWORLD DEFEAT: " + reason, this);

        GameLost?.Invoke(reason);
        FinishLevel();
    }

    public void Win()
    {
        if (Finished)
            return;

        Finished = true;
        RemainingEnemies = 0;

        StopHadesHazards();
        HideEndingPanels();

        if (resultText != null)
            resultText.text = "THE UNDERWORLD HAS BEEN FREED!";

        if (victoryPanel != null)
            victoryPanel.SetActive(true);

        if (logEvents)
            Debug.Log("UNDERWORLD VICTORY!", this);

        GameWon?.Invoke();
        FinishLevel();
    }

    private void StopHadesHazards()
    {
        if (hadesWrath != null)
            hadesWrath.StopWrath();
    }

    private void FinishLevel()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (pauseOnFinish)
            Time.timeScale = 0f;
    }

    // =====================================
    // HUD
    // =====================================

    private void RefreshHUD()
    {
        if (timerText != null)
        {
            int time = Mathf.CeilToInt(
                SecondsRemaining
            );

            timerText.text = string.Format(
                "{0:00}:{1:00}",
                time / 60,
                time % 60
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

    // =====================================
    // SCENE BUTTONS
    // =====================================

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

    // =====================================
    // DEBUG
    // =====================================

    [ContextMenu("TEST: Hades Game Over")]
    public void TestHadesGameOver()
    {
        if (Application.isPlaying)
            Lose("HADES'S WRATH");
    }

    [ContextMenu("TEST: Void Game Over")]
    public void TestVoidGameOver()
    {
        if (Application.isPlaying)
            Lose("ELEMENTAL CONNECTION LOST");
    }

    [ContextMenu("TEST: Sources Game Over")]
    public void TestSourcesGameOver()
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
