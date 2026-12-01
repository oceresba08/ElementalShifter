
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

    [Header("PLAYER UI")]
    public TMP_Text currentElementText;
    public TMP_Text healthText;
    public Image healthFill;

    [Header("ULTIMATE UI")]
    public PlayerCombat playerCombat;
    public TMP_Text ultimateNameText;
    public TMP_Text ultimateChargeText;
    public Image ultimateFill;
    public ElementalAbilityController abilities;

    [Header("ELEMENTAL CHARGE UI")]
    public TMP_Text elementalChargeCountText;
    public Image elementalChargeFill;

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

    public float warningDuration = 4f;

    [Header("SETTINGS")]
    public bool autoFindPlayer = true;
    public bool detectWrathFromDirector = true;
    public float refreshInterval = 0.2f;

    private float nextRefresh;
    private Coroutine warningRoutine;
    private bool previousWrathActive;
    private bool wrathInitialized;

    private void Awake()
    {
        HideDemeterWarning();

        if (autoFindPlayer)
            FindPlayerReferences();
    }

    private void Update()
    {
        if (Time.time < nextRefresh)
            return;

        nextRefresh = Time.time +
            Mathf.Max(0.05f, refreshInterval);

        if (autoFindPlayer &&
            (playerElements == null || playerHealth == null))
        {
            FindPlayerReferences();
        }

        UpdateCurrentElement();
        UpdateHealth();
        UpdateWeather();
        UpdateLevelTimer();
        UpdateSourceCount();
        UpdateVoidCount();
        UpdateUltimateUI();
        CheckDemeterWrath();
    }

    private void FindPlayerReferences()
    {
        if (playerElements == null)
        {
            playerElements =
                FindFirstObjectByType<PlayerElements>();
        }

        if (playerHealth == null && playerElements != null)
        {
            playerHealth =
                playerElements.GetComponent<PlayerDurability>();
        }
    }

    private void UpdateCurrentElement()
    {
        if (currentElementText == null)
            return;

        if (playerElements == null ||
            playerElements.Current == null)
        {
            currentElementText.text = "FORM: NEUTRAL";
            return;
        }

        currentElementText.text =
            "FORM: " +
            playerElements.Current.id.ToString()
                .ToUpperInvariant();
    }

    private void UpdateElementalChargeUI(
    float currentCharge,
    float maxCharge)
    {
        if (elementalChargeCountText != null)
        {
            elementalChargeCountText.text =
                Mathf.CeilToInt(currentCharge) + "/" +
                Mathf.CeilToInt(maxCharge);
        }

        if (elementalChargeFill != null)
        {
            elementalChargeFill.fillAmount =
                Mathf.Clamp01(
                    currentCharge / Mathf.Max(1f, maxCharge)
                );
        }
    }


    private void RefreshElementalCharge()
    {
        if (playerElements == null)
            return;

        float current;
        float maximum;

        bool hasCurrent = ReadNumber(
            playerElements,
            out current,
            "CurrentCharge",
            "CurrentElementalCharge",
            "ElementalCharge",
            "currentCharge",
            "elementalCharge",
            "TotalCharges"
        );

        bool hasMaximum = ReadNumber(
            playerElements,
            out maximum,
            "MaxCharge",
            "MaxElementalCharge",
            "MaximumCharge",
            "maxCharge",
            "maxElementalCharge",
            "MaxCharges"
        );

        if (hasCurrent && hasMaximum)
        {
            UpdateElementalChargeUI(
                current,
                maximum
            );
        }
        else
        {
            if (elementalChargeCountText != null)
                elementalChargeCountText.text = "--/--";

            if (elementalChargeFill != null)
                elementalChargeFill.fillAmount = 0f;
        }
    }

    private void UpdateUltimateUI()
    {
        if (playerCombat == null)
            return;

        float charge = Mathf.Clamp(
            playerCombat.UltimateCharge, 0f, 100f
        );

        if (ultimateChargeText != null)
        {
            ultimateChargeText.text = charge >= 100f
                ? "READY 100%"
                : Mathf.RoundToInt(charge) + "%";
        }

        if (ultimateFill != null)
            ultimateFill.fillAmount = charge / 100f;

        if (ultimateNameText != null && abilities != null)
            ultimateNameText.text = abilities.UltimateLabel;
    }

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
            playerHealth, out current,
            "CurrentHealth", "Health", "currentHealth",
            "health", "_currentHealth", "_health",
            "hp", "currentHP"
        );

        bool hasMaximum = ReadNumber(
            playerHealth, out maximum,
            "MaxHealth", "maxHealth", "MaximumHealth",
            "maximumHealth", "_maxHealth", "maxHP"
        );

        if (!hasCurrent || !hasMaximum)
        {
            if (healthText != null)
                healthText.text = "HP: --";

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
            healthFill.fillAmount =
                Mathf.Clamp01(
                    current / Mathf.Max(1f, maximum)
                );
        }
    }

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

    private void UpdateLevelTimer()
    {
        if (timerText == null)
            return;

        float seconds;

        if (ReadNumber(
            forestDirector, out seconds,
            "TimeRemaining", "RemainingTime",
            "timeRemaining", "remainingTime",
            "remainingSeconds", "secondsRemaining",
            "timerRemaining", "levelTimeRemaining"))
        {
            seconds = Mathf.Max(0f, seconds);

            int minutes = Mathf.FloorToInt(seconds / 60f);
            int secs = Mathf.FloorToInt(seconds % 60f);

            timerText.text =
                string.Format("TIME: {0:00}:{1:00}",
                    minutes, secs);
        }
        else
        {
            timerText.text = "TIME: --:--";
        }
    }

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

    private void CheckDemeterWrath()
    {
        if (!detectWrathFromDirector ||
            forestDirector == null)
            return;

        bool active;

        bool found = ReadBool(
            forestDirector, out active,
            "WrathActive", "IsWrathActive",
            "wrathActive", "isWrathActive",
            "wrathTriggered", "WrathTriggered",
            "hasWrathStarted", "HasWrathStarted"
        );

        if (!found)
            return;

        if (!wrathInitialized)
        {
            previousWrathActive = active;
            wrathInitialized = true;

            if (active)
                ShowDemeterWarning();

            return;
        }

        if (active && !previousWrathActive)
            ShowDemeterWarning();

        previousWrathActive = active;
    }

    [ContextMenu("TEST: Show Demeter Warning")]
    public void TestDemeterWarning()
    {
        ShowDemeterWarning();
    }

    public void ShowDemeterWarning()
    {
        if (!isActiveAndEnabled)
            return;

        if (warningRoutine != null)
            StopCoroutine(warningRoutine);

        warningRoutine =
            StartCoroutine(DemeterWarningRoutine());
    }

    public void ShowDemeterWarning(string message)
    {
        demeterWarningMessage = message;
        ShowDemeterWarning();
    }

    private IEnumerator DemeterWarningRoutine()
    {
        if (demeterWarningText != null)
            demeterWarningText.text =
                demeterWarningMessage;

        if (demeterWarningGroup != null)
        {
            demeterWarningGroup.alpha = 1f;
            demeterWarningGroup.interactable = false;
            demeterWarningGroup.blocksRaycasts = false;
        }

        yield return new WaitForSecondsRealtime(
            Mathf.Max(0.1f, warningDuration)
        );

        HideDemeterWarning();
        warningRoutine = null;
    }

    public void HideDemeterWarning()
    {
        if (demeterWarningGroup != null)
        {
            demeterWarningGroup.alpha = 0f;
            demeterWarningGroup.interactable = false;
            demeterWarningGroup.blocksRaycasts = false;
        }
    }

    // These helpers let the HUD read values from
    // existing gameplay scripts without requiring
    // their exact public property names.

    private static object ReadMember(
        Component component, string memberName)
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
                    // Try other candidate members.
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
                    // Try other candidate members.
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
                // Not a numeric member.
            }
        }

        return false;
    }

    private static bool ReadBool(
        Component component,
        out bool result,
        params string[] names)
    {
        result = false;

        if (component == null)
            return false;

        foreach (string name in names)
        {
            object value = ReadMember(component, name);

            if (value is bool)
            {
                result = (bool)value;
                return true;
            }
        }

        return false;
    }
}
