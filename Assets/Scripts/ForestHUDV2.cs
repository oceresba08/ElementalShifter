
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ForestHUDV2 : MonoBehaviour
{
    [Header("Forest Director")]
    public ForestWrathDirector director;

    [Header("Source Bar")]
    public Image sourcesBarFill;
    public TMP_Text sourcesCountText;

    [Header("Demeter Emotion")]
    public Image emotionBarFill;
    public TMP_Text demeterMoodText;
    public TMP_Text demeterPercentText;
    public TMP_Text demeterDescriptionText;

    [Header("Three Game Over Screens")]
    public GameObject sourcesDepletedPanel;
    public GameObject voidDeathPanel;
    public GameObject godWrathPanel;

    [Header("Victory Screen")]
    public GameObject victoryPanel;

    [Header("Optional Defeat Reason Text")]
    public TMP_Text sourcesDefeatText;
    public TMP_Text voidDefeatText;
    public TMP_Text wrathDefeatText;

    [Header("Emotion Colors")]
    public Color calmColor =
        new Color(0.55f, 0.85f, 0.65f);

    public Color uneasyColor =
        new Color(0.95f, 0.80f, 0.35f);

    public Color angryColor =
        new Color(0.95f, 0.50f, 0.30f);

    public Color wrathColor =
        new Color(0.90f, 0.25f, 0.40f);

    private void Awake()
    {
        HideAllResults();
    }

    private void Start()
    {
        if (director == null)
            director =
                FindFirstObjectByType<ForestWrathDirector>();

        if (director == null)
        {
            Debug.LogError(
                "ForestHUDV2: ForestWrathDirector is missing!",
                this);
            enabled = false;
            return;
        }

        director.GameLost += OnGameLost;
        director.GameWon += OnGameWon;

        RefreshHUD();
    }

    private void Update()
    {
        if (director == null)
            return;

        RefreshHUD();
    }

    private void RefreshHUD()
    {
        UpdateSources();
        UpdateDemeterEmotion();
    }

    private void UpdateSources()
    {
        int total = director.TotalSources;
        int remaining = director.RemainingSources;

        float percent = total > 0
            ? Mathf.Clamp01((float)remaining / total)
            : 0f;

        if (sourcesBarFill != null)
            sourcesBarFill.fillAmount = percent;

        if (sourcesCountText != null)
            sourcesCountText.text =
                remaining + " / " + total;
    }

    private void UpdateDemeterEmotion()
    {
        float progress = 0f;

        // Progress toward Wrath from Nature/Earth
        // source depletion.
        float sourceProgress =
            director.natureOrEarthDepletionThreshold > 0
                ? (float)director.NatureEarthDepleted /
                  director.natureOrEarthDepletionThreshold
                : 0f;

        // Progress toward Wrath from the timer.
        float startingWindow =
            Mathf.Max(
                director.levelSeconds,
                director.wrathAtSecondsRemaining
            );

        float timerRange = Mathf.Max(
            0.01f,
            startingWindow -
            director.wrathAtSecondsRemaining
        );

        float timeProgress = Mathf.Clamp01(
            (startingWindow - director.SecondsRemaining)
            / timerRange
        );

        // Either depleted sources or the timer
        // can push Demeter toward Wrath.
        progress = Mathf.Clamp01(
            Mathf.Max(sourceProgress, timeProgress)
        );

        if (director.WrathActive)
            progress = 1f;

        if (emotionBarFill != null)
            emotionBarFill.fillAmount = progress;

        if (demeterPercentText != null)
            demeterPercentText.text =
                Mathf.RoundToInt(progress * 100f) + "%";

        string mood;
        string description;
        Color moodColor;

        if (director.WrathActive)
        {
            mood = "WRATH ACTIVE";
            description = "The forest is fighting back!";
            moodColor = wrathColor;
        }
        else if (progress >= 0.50f)
        {
            mood = "GROWING ANGRY";
            description = "Her patience is fading...";
            moodColor = angryColor;
        }
        else if (progress >= 0.25f)
        {
            mood = "UNEASY";
            description = "Demeter senses the disturbance.";
            moodColor = uneasyColor;
        }
        else
        {
            mood = "CALM";
            description = "The forest is peaceful.";
            moodColor = calmColor;
        }

        if (demeterMoodText != null)
        {
            demeterMoodText.text = mood;
            demeterMoodText.color = moodColor;
        }

        if (demeterDescriptionText != null)
            demeterDescriptionText.text = description;

        if (emotionBarFill != null)
            emotionBarFill.color = moodColor;
    }

    private void OnGameLost(string reason)
    {
        HideAllResults();

        string normalized = string.IsNullOrEmpty(reason)
            ? ""
            : reason.ToUpperInvariant();

        if (normalized.Contains("SOURCE") ||
            normalized.Contains("EXHAUST"))
        {
            if (sourcesDepletedPanel != null)
                sourcesDepletedPanel.SetActive(true);

            if (sourcesDefeatText != null)
                sourcesDefeatText.text =
                    "Every elemental source has been drained.";
        }
        else if (normalized.Contains("TIME") ||
                 normalized.Contains("JUDGMENT") ||
                 normalized.Contains("WRATH"))
        {
            if (godWrathPanel != null)
                godWrathPanel.SetActive(true);

            if (wrathDefeatText != null)
                wrathDefeatText.text =
                    "Time has run out. Demeter's wrath " +
                    "has claimed the forest.";
        }
        else
        {
            if (voidDeathPanel != null)
                voidDeathPanel.SetActive(true);

            if (voidDefeatText != null)
                voidDefeatText.text =
                    "Your elemental vessel has fallen.";
        }
    }

    private void OnGameWon()
    {
        HideAllResults();

        if (victoryPanel != null)
            victoryPanel.SetActive(true);
    }

    private void HideAllResults()
    {
        if (sourcesDepletedPanel != null)
            sourcesDepletedPanel.SetActive(false);

        if (voidDeathPanel != null)
            voidDeathPanel.SetActive(false);

        if (godWrathPanel != null)
            godWrathPanel.SetActive(false);

        if (victoryPanel != null)
            victoryPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (director != null)
        {
            director.GameLost -= OnGameLost;
            director.GameWon -= OnGameWon;
        }
    }
}
