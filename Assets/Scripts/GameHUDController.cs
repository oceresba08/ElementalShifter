
using System;
using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameHUDController : MonoBehaviour
{
    [Header("PLAYER REFERENCES")]
    public PlayerElements playerElements;
    public PlayerDurability playerHealth;
    public PlayerCombat playerCombat;
    public ElementalAbilityController abilities;

    [Header("LEVEL DIRECTOR")]
    [Tooltip("Assign the current level director here.")]
    public MonoBehaviour levelDirector;

    [Tooltip("Automatically locate the correct level director.")]
    public bool autoFindLevelDirector = true;

    [Header("LEGACY FOREST REFERENCE")]
    [Tooltip("Kept for compatibility with your Forest scene.")]
    public ForestWrathDirector forestDirector;

    [Header("LEVEL CUSTOMIZATION")]
    public string levelDisplayName = "FOREST OF DEMETER";
    public string godName = "DEMETER";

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

    [Tooltip("Existing warning TextMeshPro label.")]
    public TMP_Text demeterWarningText;

    [TextArea]
    public string demeterWarningMessage =
        "THE GOD'S WRATH HAS AWAKENED!";

    [Min(0.1f)]
    public float warningDuration = 4f;

    [Header("SETTINGS")]
    public bool autoFindPlayer = true;

    [Tooltip("Enable if the level director does not show its own Wrath warning.")]
    public bool detectWrathFromDirector = false;

    [Min(0.05f)]
    public float refreshInterval = 0.2f;

    private float nextRefresh;
    private Coroutine warningRoutine;
    private bool previousWrathActive;
    private bool wrathInitialized;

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

        nextRefresh = Time.unscaledTime +
            Mathf.Max(0.05f, refreshInterval);

        if (autoFindPlayer ||
            autoFindLevelDirector)
        {
            FindReferences();
        }

        RefreshAll();
    }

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
                playerHealth =
                    playerElements.GetComponent<PlayerDurability>();

            if (playerCombat == null)
                playerCombat =
                    playerElements.GetComponent<PlayerCombat>();

            if (abilities == null)
                abilities =
                    playerElements.GetComponent<
                        ElementalAbilityController>();
        }

        if (autoFindLevelDirector &&
            levelDirector == null)
        {
            FindLevelDirector();
        }
    }

    // ==========================================
    // UNIVERSAL LEVEL DIRECTOR
    // ==========================================

    private void FindLevelDirector()
    {
        string sceneName =
            SceneManager.GetActiveScene().name.ToLowerInvariant();

        string preferred = "";

        if (sceneName.Contains("forest"))
            preferred = "ForestWrathDirector";
        else if (sceneName.Contains("mountain") ||
                 sceneName.Contains("zeus"))
            preferred = "MountainWrathDirector";
        else if (sceneName.Contains("island") ||
                 sceneName.Contains("poseidon"))
            preferred = "IslandWrathDirector";
        else if (sceneName.Contains("underworld") ||
                 sceneName.Contains("hades"))
            preferred = "UnderworldWrathDirector";

        MonoBehaviour[] components =
            FindObjectsByType<MonoBehaviour>(
                FindObjectsSortMode.None
            );

        // First look for the level-specific director.
        foreach (MonoBehaviour component in components)
        {
            if (component == null ||
                !component.isActiveAndEnabled)
                continue;

            if (component.GetType().Name == preferred)
            {
                levelDirector = component;
                wrathInitialized = false;
                return;
            }
        }

        // Otherwise find any supported director.
        foreach (MonoBehaviour component in components)
        {
            if (component == null ||
                !component.isActiveAndEnabled)
                continue;

            string typeName = component.GetType().Name;

            if (typeName == "ForestWrathDirector" ||
                typeName == "MountainWrathDirector" ||
                typeName == "IslandWrathDirector" ||
                typeName == "UnderworldWrathDirector")
            {
                levelDirector = component;
                wrathInitialized = false;
                return;
            }
        }
    }

    private Component GetCurrentDirector()
    {
        if (levelDirector != null)
            return levelDirector;

        if (forestDirector != null)
            return forestDirector;

        return null;
    }

    private float GetLevelSecondsRemaining()
    {
        Component director = GetCurrentDirector();

        if (director == null)
            return -1f;

        if (ReadNumber(
            director,
            out float value,
            "SecondsRemaining",
            "TimeRemaining"))
        {
            return Mathf.Max(0f, value);
        }

        return -1f;
    }

    private bool GetWrathActive()
    {
        Component director = GetCurrentDirector();

        if (director == null)
            return false;

        object value =
            ReadMember(director, "WrathActive");

        if (value is bool active)
            return active;

        return false;
    }

    private float GetWrathProgress()
    {
        Component director = GetCurrentDirector();

        if (director == null)
            return 0f;

        if (GetWrathActive())
            return 1f;

        // Forest director tracks source depletion.
        if (ReadNumber(
            director,
            out float depleted,
            "NatureEarthDepleted"))
        {
            if (ReadNumber(
                director,
                out float threshold,
                "natureOrEarthDepletionThreshold"))
            {
                return Mathf.Clamp01(
                    depleted / Mathf.Max(1f, threshold)
                );
            }
        }

        // Other directors expose a god controller
        // that may provide Anger01.
        string[] godControllerNames =
        {
            "zeusWrath",
            "poseidonWrath",
            "hadesWrath"
        };

        foreach (string name in godControllerNames)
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

        return 0f;
    }

    // ==========================================
    // LEVEL TITLE AND GOD EMOTION
    // ==========================================

    private void UpdateLevelIdentity()
    {
        if (levelTitleText != null)
            levelTitleText.text =
                levelDisplayName.ToUpperInvariant();

        if (godEmotionTitleText != null)
            godEmotionTitleText.text =
                godName.ToUpperInvariant() + "'S EMOTION";

        float anger = GetWrathProgress();

        if (godEmotionFill != null)
            godEmotionFill.fillAmount = anger;

        if (godEmotionPercentText != null)
        {
            godEmotionPercentText.text =
                Mathf.RoundToInt(anger * 100f) + "%";
        }

        if (godEmotionStatusText != null)
        {
            if (GetWrathActive())
                godEmotionStatusText.text = "WRATH ACTIVE";
            else if (anger >= 0.75f)
                godEmotionStatusText.text = "FURIOUS";
            else if (anger >= 0.35f)
                godEmotionStatusText.text = "GROWING ANGRY";
            else
                godEmotionStatusText.text = "CALM";
        }
    }

    // ==========================================
    // ALL HUD UPDATES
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
    // CURRENT ELEMENT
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
            "FORM: " + id.ToString().ToUpperInvariant();

        currentElementText.color = GetElementColor(id);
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
    // HEALTH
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

        bool hasMax = ReadNumber(
            playerHealth,
            out float maximum,
            "MaxHealth",
            "maxHealth",
            "MaximumHealth",
            "maximumHealth",
            "_maxHealth",
            "maxHP"
        );

        if (!hasCurrent || !hasMax)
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
            ultimateFill.fillAmount = charge / 100f;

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
    // TIMER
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
    // SOURCES
    // ==========================================

    private void UpdateSourceCount()
    {
        if (sourcesText == null)
            return;

        ElementSource[] sources =
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None
            );

        int remaining = 0;

        foreach (ElementSource source in sources)
        {
            if (source != null && !source.IsDepleted)
                remaining++;
        }

        sourcesText.text =
            "SOURCES REMAINING: " + remaining +
            " / " + sources.Length;
    }

    // ==========================================
    // VOID ENEMIES
    // ==========================================

    private void UpdateVoidCount()
    {
        if (voidsText == null)
            return;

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
    // UNIVERSAL GOD WARNINGS
    // ==========================================

    private void CheckGodWrath()
    {
        if (!detectWrathFromDirector ||
            GetCurrentDirector() == null)
            return;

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
                godName.ToUpperInvariant() +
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

    // Old method names preserved for Forest scripts.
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
            godName.ToUpperInvariant() +
            "'S WRATH HAS AWAKENED!"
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
            object value = ReadMember(component, name);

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
