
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
    public ForestWrathDirector forestDirector;
    public PlayerCombat playerCombat;
    public ElementalAbilityController abilities;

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

    [Header("DEMETER WARNING")]
    public CanvasGroup demeterWarningGroup;
    public TMP_Text demeterWarningText;

    [TextArea]
    public string demeterWarningMessage =
        "DEMETER'S WRATH HAS AWAKENED!";

    [Min(0.1f)]
    public float warningDuration = 4f;

    [Header("SETTINGS")]
    public bool autoFindPlayer = true;

    // Keep unchecked when ForestWrathDirector
    // sends the warning messages directly.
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

        if (autoFindPlayer)
            FindReferences();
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

        if (autoFindPlayer)
            FindReferences();

        RefreshAll();
    }

    private void RefreshAll()
    {
        UpdateCurrentElement();
        UpdateHealth();
        UpdateElementalCharge();
        UpdateUltimateUI();
        UpdateWeather();
        UpdateLevelTimer();
        UpdateSourceCount();
        UpdateVoidCount();
        CheckDemeterWrath();
    }

    private void FindReferences()
    {
        if (playerElements == null)
            playerElements =
                FindFirstObjectByType<PlayerElements>();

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

        if (forestDirector == null)
            forestDirector =
                FindFirstObjectByType<ForestWrathDirector>();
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
    // PLAYER HEALTH
    // ==========================================

    private void UpdateHealth()
    {
        if (playerHealth == null)
        {
            if (healthText != null)
                healthText.text = "HP: --";

            if (healthFill != null)
                healthFill.fillAmount = 0f;

            return;
        }

        float current;
        float maximum;

        bool hasCurrent = ReadNumber(
            playerHealth,
            out current,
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
            out maximum,
            "MaxHealth",
            "maxHealth",
            "MaximumHealth",
            "maximumHealth",
            "_maxHealth",
            "maxHP"
        );

        if (!hasCurrent || !hasMaximum)
        {
            if (healthText != null)
                healthText.text = "HP: --";

            if (healthFill != null)
                healthFill.fillAmount = 0f;

            return;
        }

        if (healthText != null)
        {
            healthText.text =
                "HP: " + Mathf.CeilToInt(current) +
                " / " + Mathf.CeilToInt(maximum);
        }

        if (healthFill != null)
        {
            healthFill.fillAmount = Mathf.Clamp01(
                current / Mathf.Max(1f, maximum)
            );
        }
    }

    // ==========================================
    // ELEMENTAL / DIVINE CHARGE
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
                    (float)current / Mathf.Max(1, maximum)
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
    // LEVEL TIMER
    // ==========================================

    private void UpdateLevelTimer()
    {
        if (timerText == null)
            return;

        if (forestDirector == null)
        {
            timerText.text = "TIME: --:--";
            return;
        }

        float seconds =
            Mathf.Max(0f, forestDirector.SecondsRemaining);

        int totalSeconds = Mathf.CeilToInt(seconds);
        int minutes = totalSeconds / 60;
        int remainder = totalSeconds % 60;

        timerText.text = string.Format(
            "TIME: {0:00}:{1:00}",
            minutes,
            remainder
        );
    }

    // ==========================================
    // ELEMENT SOURCES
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
            "SOURCES REMAINING: " + remaining;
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
    // DEMETER WARNINGS
    // ==========================================

    private void CheckDemeterWrath()
    {
        if (!detectWrathFromDirector ||
            forestDirector == null)
        {
            return;
        }

        bool active = forestDirector.WrathActive;

        if (!wrathInitialized)
        {
            wrathInitialized = true;
            previousWrathActive = active;

            if (active)
                ShowDemeterWarning();

            return;
        }

        if (active && !previousWrathActive)
        {
            ShowDemeterWarning(
                "DEMETER'S WRATH HAS AWAKENED!"
            );
        }

        previousWrathActive = active;
    }

    [ContextMenu("TEST: Show Demeter Warning")]
    public void TestDemeterWarning()
    {
        ShowDemeterWarning();
    }

    public void ShowDemeterWarning()
    {
        ShowDemeterWarning(demeterWarningMessage);
    }

    public void ShowDemeterWarning(string message)
    {
        if (!isActiveAndEnabled)
            return;

        // Avoid restarting an identical active warning.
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
            DemeterWarningRoutine(message)
        );
    }

    private IEnumerator DemeterWarningRoutine(
        string message)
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
    // OPTIONAL HEALTH REFLECTION HELPER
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
