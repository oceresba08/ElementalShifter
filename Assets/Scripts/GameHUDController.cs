
using System;
using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameHUDController : MonoBehaviour
{
    [Header("PLAYER REFERENCES")]
    public PlayerElements playerElements;
    public PlayerDurability playerHealth;
    public PlayerCombat playerCombat;
    public ElementalAbilityController abilities;

    [Header("LEVEL DIRECTOR")]
    [Tooltip("Assign EnvironmentWrathDirector or an older level director.")]
    public MonoBehaviour levelDirector;
    public bool autoFindLevelDirector = true;

    [Header("LEGACY FOREST REFERENCE")]
    [Tooltip("Kept so existing Forest scene assignments remain compatible.")]
    public ForestWrathDirector forestDirector;

    [Header("GOD REFERENCES")]
    [Tooltip("Optional. Assign GodWrathController for the new shared system.")]
    public GodWrathController godWrathController;

    [Header("LEVEL CUSTOMIZATION")]
    public string levelDisplayName = "DIVINE DOMAIN";
    public string godName = "ARTEMIS";

    public bool useDirectorLevelName = true;
    public bool useControllerGodName = true;

    public TMP_Text levelTitleText;
    public TMP_Text godEmotionTitleText;
    public TMP_Text godEmotionStatusText;
    public Image godEmotionFill;
    public TMP_Text godEmotionPercentText;

    [Header("PLAYER UI")]
    public TMP_Text currentElementText;
    public TMP_Text healthText;
    public Image healthFill;

    [Header("ELEMENTAL CHARGE UI")]
    public TMP_Text elementalChargeCountText;
    public Image elementalChargeFill;

    [Header("ULTIMATE UI")]
    public TMP_Text ultimateNameText;
    public TMP_Text ultimateChargeText;
    public Image ultimateFill;

    [Header("LEVEL UI")]
    public TMP_Text weatherText;
    public TMP_Text timerText;
    public TMP_Text sourcesText;
    public TMP_Text voidsText;

    [Header("GOD WARNING UI")]
    [Tooltip("Existing CenterWarningPanel CanvasGroup.")]
    public CanvasGroup demeterWarningGroup;

    [Tooltip("Existing warning TextMeshPro.")]
    public TMP_Text demeterWarningText;

    [TextArea]
    public string demeterWarningMessage =
        "THE GOD'S WRATH HAS AWAKENED!";

    [Min(0.1f)]
    public float warningDuration = 4f;

    [Header("SETTINGS")]
    public bool autoFindPlayer = true;

    [Tooltip("Show a warning when Wrath changes from inactive to active.")]
    public bool detectWrathFromDirector = true;

    [Min(0.05f)]
    public float refreshInterval = 0.2f;

    private float nextRefresh;
    private Coroutine warningRoutine;

    private bool previousWrathActive;
    private bool wrathInitialized;

    private bool referencesInitialized;

    private void Awake()
    {
        HideDemeterWarning();
    }

    private void Start()
    {
        FindReferences();
        RefreshAll();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefresh)
            return;

        nextRefresh =
            Time.unscaledTime +
            Mathf.Max(0.05f, refreshInterval);

        FindReferences();
        RefreshAll();
    }

    // ==========================================
    // FIND REFERENCES
    // ==========================================

    private void FindReferences()
    {
        if (autoFindPlayer && playerElements == null)
        {
            playerElements =
                FindFirstObjectByType<PlayerElements>();
        }

        if (playerElements != null)
        {
            if (playerHealth == null)
            {
                playerHealth =
                    playerElements.GetComponent<PlayerDurability>();
            }

            if (playerCombat == null)
            {
                playerCombat =
                    playerElements.GetComponent<PlayerCombat>();
            }

            if (abilities == null)
            {
                abilities =
                    playerElements.GetComponent<
                        ElementalAbilityController>();
            }
        }

        if (autoFindLevelDirector && levelDirector == null)
            FindLevelDirector();

        if (godWrathController == null)
        {
            // Prefer the shared GodWrathController
            // referenced by the level director.
            Component director = GetCurrentDirector();

            if (director != null)
            {
                godWrathController =
                    ReadMember(director, "godWrath")
                        as GodWrathController;
            }

            if (godWrathController == null)
            {
                godWrathController =
                    FindFirstObjectByType<GodWrathController>();
            }
        }

        referencesInitialized = true;
    }

    private void FindLevelDirector()
    {
        // The shared director takes priority.
        EnvironmentWrathDirector shared =
            FindFirstObjectByType<
                EnvironmentWrathDirector>();

        if (shared != null)
        {
            SetLevelDirector(shared);
            return;
        }

        // Fall back to your previous systems.
        ForestWrathDirector forest =
            FindFirstObjectByType<ForestWrathDirector>();

        MountainWrathDirector mountain =
            FindFirstObjectByType<MountainWrathDirector>();

        IslandWrathDirector island =
            FindFirstObjectByType<IslandWrathDirector>();

        UnderworldWrathDirector underworld =
            FindFirstObjectByType<UnderworldWrathDirector>();

        if (underworld != null)
            SetLevelDirector(underworld);
        else if (island != null)
            SetLevelDirector(island);
        else if (mountain != null)
            SetLevelDirector(mountain);
        else if (forest != null)
            SetLevelDirector(forest);
    }

    private void SetLevelDirector(MonoBehaviour director)
    {
        if (levelDirector == director)
            return;

        levelDirector = director;
        wrathInitialized = false;
    }

    private Component GetCurrentDirector()
    {
        if (levelDirector != null)
            return levelDirector;

        if (forestDirector != null)
            return forestDirector;

        return null;
    }

    // ==========================================
    // SHARED DIRECTOR DATA
    // ==========================================

    private float GetLevelSecondsRemaining()
    {
        Component director = GetCurrentDirector();

        if (director == null)
            return -1f;

        if (ReadNumber(
            director,
            out float seconds,
            "SecondsRemaining",
            "TimeRemaining"))
        {
            return Mathf.Max(0f, seconds);
        }

        return -1f;
    }

    private bool GetWrathActive()
    {
        if (godWrathController != null)
            return godWrathController.WrathActive;

        Component director = GetCurrentDirector();

        if (director != null)
        {
            object value =
                ReadMember(director, "WrathActive");

            if (value is bool active)
                return active;
        }

        return false;
    }

    private float GetWrathProgress()
    {
        // New shared system.
        if (godWrathController != null)
            return Mathf.Clamp01(
                godWrathController.Anger01
            );

        if (GetWrathActive())
            return 1f;

        Component director = GetCurrentDirector();

        if (director == null)
            return 0f;

        // Forest supports its own progress.
        if (ReadNumber(
            director,
            out float forestAnger,
            "StatueAnger01"))
        {
            return Mathf.Clamp01(forestAnger);
        }

        // Legacy god-specific controllers.
        string[] controllerNames =
        {
            "godWrath",
            "zeusWrath",
            "poseidonWrath",
            "hadesWrath"
        };

        foreach (string name in controllerNames)
        {
            Component controller =
                ReadMember(director, name) as Component;

            if (controller != null &&
                ReadNumber(
                    controller,
                    out float anger,
                    "Anger01"))
            {
                return Mathf.Clamp01(anger);
            }
        }

        // Older Forest depletion fallback.
        if (ReadNumber(
            director,
            out float depleted,
            "NatureEarthDepleted") &&
            ReadNumber(
                director,
                out float threshold,
                "natureOrEarthDepletionThreshold"))
        {
            return Mathf.Clamp01(
                depleted / Mathf.Max(1f, threshold)
            );
        }

        return 0f;
    }

    private string GetGodName()
    {
        if (useControllerGodName &&
            godWrathController != null)
        {
            return godWrathController.GodName
                .ToUpperInvariant();
        }

        return string.IsNullOrWhiteSpace(godName)
            ? "UNKNOWN GOD"
            : godName.ToUpperInvariant();
    }

    private string GetLevelName()
    {
        Component director = GetCurrentDirector();

        if (useDirectorLevelName &&
            director != null)
        {
            object name =
                ReadMember(director, "levelName");

            if (name is string title &&
                !string.IsNullOrWhiteSpace(title))
            {
                return title.ToUpperInvariant();
            }
        }

        return string.IsNullOrWhiteSpace(levelDisplayName)
            ? "DIVINE DOMAIN"
            : levelDisplayName.ToUpperInvariant();
    }

    // ==========================================
    // REFRESH HUD
    // ==========================================

    private void RefreshAll()
    {
        UpdateLevelIdentity();
        UpdateCurrentElement();
        UpdateHealth();
        UpdateElementalCharge();
        UpdateUltimateUI();
        UpdateWeather();
        UpdateLevelTimer();
        UpdateSourceCount();
        UpdateVoidCount();
        CheckGodWrath();
    }

    // ==========================================
    // LEVEL TITLE + GOD EMOTION
    // ==========================================

    private void UpdateLevelIdentity()
    {
        if (levelTitleText != null)
        {
            levelTitleText.text = GetLevelName();
        }

        if (godEmotionTitleText != null)
        {
            godEmotionTitleText.text =
                GetGodName() + "'S EMOTION";
        }

        float anger = GetWrathProgress();

        if (godEmotionFill != null)
        {
            godEmotionFill.fillAmount =
                Mathf.Clamp01(anger);
        }

        if (godEmotionPercentText != null)
        {
            godEmotionPercentText.text =
                Mathf.RoundToInt(anger * 100f) + "%";
        }

        if (godEmotionStatusText != null)
        {
            if (GetWrathActive())
            {
                godEmotionStatusText.text =
                    "WRATH ACTIVE";
            }
            else if (anger >= 0.75f)
            {
                godEmotionStatusText.text = "FURIOUS";
            }
            else if (anger >= 0.35f)
            {
                godEmotionStatusText.text =
                    "GROWING ANGRY";
            }
            else
            {
                godEmotionStatusText.text = "CALM";
            }
        }
    }

    // ==========================================
    // CURRENT ELEMENT + ELEMENT COLORS
    // ==========================================

    private void UpdateCurrentElement()
    {
        if (currentElementText == null)
            return;

        if (playerElements == null ||
            playerElements.Current == null)
        {
            currentElementText.text = "FORM: NEUTRAL";
            currentElementText.color = Color.white;
            return;
        }

        ElementId id = playerElements.Current.id;

        currentElementText.text =
            "FORM: " +
            id.ToString().ToUpperInvariant();

        currentElementText.color =
            GetElementColor(id);
    }

    private Color GetElementColor(ElementId id)
    {
        switch (id)
        {
            case ElementId.Fire:
                return new Color32(255, 112, 67, 255);

            case ElementId.Water:
                return new Color32(85, 191, 255, 255);

            case ElementId.Earth:
                return new Color32(196, 155, 101, 255);

            case ElementId.Nature:
                return new Color32(121, 219, 121, 255);

            case ElementId.Wind:
                return new Color32(144, 229, 206, 255);

            case ElementId.Paper:
                return new Color32(242, 228, 187, 255);

            case ElementId.Mud:
                return new Color32(167, 121, 85, 255);

            case ElementId.Steam:
                return new Color32(200, 215, 222, 255);

            case ElementId.Bloom:
                return new Color32(243, 160, 200, 255);

            case ElementId.Lightning:
                return new Color32(255, 229, 106, 255);

            case ElementId.Ice:
                return new Color32(166, 233, 255, 255);

            default:
                return Color.white;
        }
    }

    // ==========================================
    // PLAYER HEALTH
    // ==========================================

    private void UpdateHealth()
    {
        if (playerHealth == null)
            return;

        bool hasCurrent = ReadNumber(
            playerHealth,
            out float current,
            "CurrentHealth",
            "currentHealth",
            "Health",
            "health",
            "_currentHealth",
            "_health",
            "currentHP",
            "hp"
        );

        bool hasMaximum = ReadNumber(
            playerHealth,
            out float maximum,
            "MaxHealth",
            "maxHealth",
            "MaximumHealth",
            "maximumHealth",
            "_maxHealth",
            "maxHP"
        );

        if (!hasCurrent || !hasMaximum)
            return;

        if (healthText != null)
        {
            healthText.text =
                "HP: " + Mathf.CeilToInt(current) +
                " / " + Mathf.CeilToInt(maximum);
        }

        if (healthFill != null)
        {
            healthFill.fillAmount =
                Mathf.Clamp01(
                    current / Mathf.Max(1f, maximum)
                );
        }
    }

    // ==========================================
    // ELEMENTAL CHARGE
    // ==========================================

    private void UpdateElementalCharge()
    {
        if (playerElements == null)
            return;

        int current =
            playerElements.CurrentElementalCharge;

        int maximum =
            playerElements.MaxElementalCharge;

        if (elementalChargeCountText != null)
        {
            elementalChargeCountText.text =
                current + "/" + maximum;
        }

        if (elementalChargeFill != null)
        {
            elementalChargeFill.fillAmount =
                Mathf.Clamp01(
                    (float)current /
                    Mathf.Max(1, maximum)
                );
        }
    }

    // ==========================================
    // ULTIMATE
    // ==========================================

    private void UpdateUltimateUI()
    {
        if (playerCombat == null)
            return;

        float charge = Mathf.Clamp(
            playerCombat.UltimateCharge,
            0f,
            100f
        );

        if (ultimateChargeText != null)
        {
            ultimateChargeText.text =
                charge >= 100f
                    ? "READY 100%"
                    : Mathf.RoundToInt(charge) + "%";
        }

        if (ultimateFill != null)
        {
            ultimateFill.fillAmount =
                charge / 100f;
        }

        if (ultimateNameText != null &&
            abilities != null)
        {
            ultimateNameText.text =
                abilities.UltimateLabel;
        }
    }

    // ==========================================
    // WEATHER
    // ==========================================

    private void UpdateWeather()
    {
        if (weatherText == null)
            return;

        if (WeatherManager.Instance == null)
        {
            weatherText.text = "WEATHER: CLEAR";
            return;
        }

        weatherText.text =
            "WEATHER: " +
            WeatherManager.Instance.Current
                .ToString().ToUpperInvariant();
    }

    // ==========================================
    // LEVEL TIMER
    // ==========================================

    private void UpdateLevelTimer()
    {
        if (timerText == null)
            return;

        float seconds = GetLevelSecondsRemaining();

        if (seconds < 0f)
        {
            timerText.text = "TIME: --:--";
            return;
        }

        int total = Mathf.CeilToInt(seconds);

        timerText.text = string.Format(
            "TIME: {0:00}:{1:00}",
            total / 60,
            total % 60
        );
    }

    // ==========================================
    // ELEMENT SOURCES
    // ==========================================

    private void UpdateSourceCount()
    {
        if (sourcesText == null)
            return;

        // Prefer the director's original source
        // tracking when available.
        Component director = GetCurrentDirector();

        if (director != null &&
            ReadNumber(
                director,
                out float remaining,
                "RemainingSources") &&
            ReadNumber(
                director,
                out float total,
                "TotalSources"))
        {
            sourcesText.text =
                "SOURCES REMAINING: " +
                Mathf.RoundToInt(remaining) +
                "/" + Mathf.RoundToInt(total);

            return;
        }

        ElementSource[] sources =
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None
            );

        int count = 0;

        foreach (ElementSource source in sources)
        {
            if (source != null && !source.IsDepleted)
                count++;
        }

        sourcesText.text =
            "SOURCES REMAINING: " +
            count + "/" + sources.Length;
    }

    // ==========================================
    // VOID ENEMIES
    // ==========================================

    private void UpdateVoidCount()
    {
        if (voidsText == null)
            return;

        Component director = GetCurrentDirector();

        if (director != null &&
            ReadNumber(
                director,
                out float count,
                "RemainingEnemies"))
        {
            voidsText.text =
                "VOIDS REMAINING: " +
                Mathf.RoundToInt(count);

            return;
        }

        EnemyLayers[] enemies =
            FindObjectsByType<EnemyLayers>(
                FindObjectsSortMode.None
            );

        int remaining = 0;

        foreach (EnemyLayers enemy in enemies)
        {
            if (enemy != null &&
                enemy.RemainingLayers > 0)
            {
                remaining++;
            }
        }

        voidsText.text =
            "VOIDS REMAINING: " + remaining;
    }

    // ==========================================
    // UNIVERSAL GOD WRATH WARNING
    // ==========================================

    private void CheckGodWrath()
    {
        if (!detectWrathFromDirector ||
            GetCurrentDirector() == null)
        {
            return;
        }

        bool active = GetWrathActive();

        if (!wrathInitialized)
        {
            wrathInitialized = true;
            previousWrathActive = active;

            if (active)
                ShowGodWarning();

            return;
        }

        if (active && !previousWrathActive)
        {
            ShowGodWarning(
                GetGodName() +
                "'S WRATH HAS AWAKENED!"
            );
        }

        previousWrathActive = active;
    }

    public void ShowGodWarning()
    {
        ShowGodWarning(demeterWarningMessage);
    }

    public void ShowGodWarning(string message)
    {
        if (!isActiveAndEnabled)
            return;

        if (string.IsNullOrWhiteSpace(message))
            return;

        if (warningRoutine != null &&
            demeterWarningText != null &&
            demeterWarningText.text == message)
        {
            return;
        }

        demeterWarningMessage = message;

        if (warningRoutine != null)
        {
            StopCoroutine(warningRoutine);
            warningRoutine = null;
        }

        warningRoutine = StartCoroutine(
            WarningRoutine(message)
        );
    }

    private IEnumerator WarningRoutine(string message)
    {
        if (demeterWarningText != null)
        {
            demeterWarningText.text = message;

            demeterWarningText.gameObject.SetActive(true);
        }

        if (demeterWarningGroup != null)
        {
            demeterWarningGroup.alpha = 1f;
            demeterWarningGroup.interactable = false;
            demeterWarningGroup.blocksRaycasts = false;
        }

        yield return new WaitForSecondsRealtime(
            Mathf.Max(0.1f, warningDuration)
        );

        warningRoutine = null;
        HideDemeterWarning();
    }

    // ==========================================
    // LEGACY FOREST METHODS
    // ==========================================

    public void ShowDemeterWarning()
    {
        ShowGodWarning(demeterWarningMessage);
    }

    public void ShowDemeterWarning(string message)
    {
        ShowGodWarning(message);
    }

    public void HideDemeterWarning()
    {
        if (demeterWarningGroup != null)
        {
            demeterWarningGroup.alpha = 0f;
            demeterWarningGroup.interactable = false;
            demeterWarningGroup.blocksRaycasts = false;
        }

        if (demeterWarningText != null)
            demeterWarningText.text = "";
    }

    [ContextMenu("TEST: Show God Warning")]
    public void TestGodWarning()
    {
        ShowGodWarning(
            GetGodName() +
            "'S WRATH HAS AWAKENED!"
        );
    }

    [ContextMenu("DEBUG: HUD Director")]
    public void DebugHUDDirector()
    {
        Component director = GetCurrentDirector();

        Debug.Log(
            "HUD Director: " +
            (director != null
                ? director.GetType().Name
                : "NONE") +
            "\nGod: " + GetGodName() +
            "\nWrath Active: " + GetWrathActive() +
            "\nAnger: " +
            Mathf.RoundToInt(GetWrathProgress() * 100f) +
            "%",
            this
        );
    }

    private void OnDisable()
    {
        if (warningRoutine != null)
        {
            StopCoroutine(warningRoutine);
            warningRoutine = null;
        }

        HideDemeterWarning();
    }

    // ==========================================
    // REFLECTION HELPERS
    // ==========================================

    private static object ReadMember(
        Component component,
        string memberName)
    {
        if (component == null)
            return null;

        Type type = component.GetType();

        while (type != null)
        {
            BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly;

            PropertyInfo property =
                type.GetProperty(memberName, flags);

            if (property != null &&
                property.GetIndexParameters().Length == 0)
            {
                try
                {
                    return property.GetValue(component);
                }
                catch
                {
                }
            }

            FieldInfo field =
                type.GetField(memberName, flags);

            if (field != null)
            {
                try
                {
                    return field.GetValue(component);
                }
                catch
                {
                }
            }

            type = type.BaseType;
        }

        return null;
    }

    private static bool ReadNumber(
        Component component,
        out float result,
        params string[] names)
    {
        result = 0f;

        if (component == null)
            return false;

        foreach (string name in names)
        {
            object value =
                ReadMember(component, name);

            if (value == null)
                continue;

            try
            {
                result = Convert.ToSingle(value);
                return true;
            }
            catch
            {
            }
        }

        return false;
    }
}
