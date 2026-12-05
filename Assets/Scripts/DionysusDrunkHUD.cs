
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class DionysusDrunkHUD : MonoBehaviour
{
    [Header("References")]
    public DionysusDrunkManager drunkManager;

    [Header("Drunkenness UI")]
    public Image drunkFill;
    public TMP_Text drunkPercentText;
    public TMP_Text drunkStatusText;
    public TMP_Text drunkDescriptionText;

    [Header("Bar Colors")]
    public Color soberColor =
        new Color(0.35f, 0.8f, 0.7f);

    public Color tipsyColor =
        new Color(0.7f, 0.45f, 0.85f);

    public Color disorientedColor =
        new Color(0.95f, 0.35f, 0.75f);

    public Color deliriousColor =
        new Color(0.9f, 0.15f, 0.4f);

    public Color maxDrunkColor =
        new Color(1f, 0.2f, 0.65f);

    [Header("Animation")]
    public float fillSpeed = 5f;
    public bool animateFill = true;

    [Header("Description Settings")]
    public bool showDescriptions = true;

    [Header("Debug")]
    public bool logStatusChanges = false;

    private float displayedFill;
    private string previousStatus = "";

    void OnEnable()
    {
        FindManager();

        if (drunkManager != null)
        {
            drunkManager.DrunkennessChanged +=
                OnDrunkennessChanged;

            displayedFill =
                drunkManager.Drunkenness01;

            RefreshUI();
        }
    }

    void OnDisable()
    {
        if (drunkManager != null)
        {
            drunkManager.DrunkennessChanged -=
                OnDrunkennessChanged;
        }
    }

    void Start()
    {
        FindManager();
        RefreshUI();
    }

    void Update()
    {
        if (drunkManager == null)
        {
            FindManager();

            if (drunkManager == null)
                return;

            drunkManager.DrunkennessChanged -=
                OnDrunkennessChanged;

            drunkManager.DrunkennessChanged +=
                OnDrunkennessChanged;

            RefreshUI();
        }

        float targetFill =
            Mathf.Clamp01(
                drunkManager.Drunkenness01);

        if (animateFill)
        {
            displayedFill = Mathf.MoveTowards(
                displayedFill,
                targetFill,
                fillSpeed * Time.deltaTime);
        }
        else
        {
            displayedFill = targetFill;
        }

        if (drunkFill != null)
        {
            drunkFill.type = Image.Type.Filled;
            drunkFill.fillMethod =
                Image.FillMethod.Horizontal;
            drunkFill.fillOrigin = 0;

            drunkFill.fillAmount =
                displayedFill;

            drunkFill.color =
                GetBarColor();
        }
    }

    void FindManager()
    {
        if (drunkManager == null)
        {
            drunkManager =
                FindFirstObjectByType<
                    DionysusDrunkManager>();
        }
    }

    void OnDrunkennessChanged(float value)
    {
        RefreshUI();
    }

    void RefreshUI()
    {
        if (drunkManager == null)
            return;

        float drunkLevel =
            drunkManager.Drunkenness;

        // Percentage
        if (drunkPercentText != null)
        {
            drunkPercentText.text =
                Mathf.RoundToInt(drunkLevel)
                + "%";
        }

        // Status
        string status =
            GetDrunkStatus(drunkLevel);

        if (drunkStatusText != null)
        {
            drunkStatusText.text =
                status;
        }

        // Description
        if (drunkDescriptionText != null)
        {
            drunkDescriptionText.text =
                showDescriptions
                ? GetDrunkDescription(drunkLevel)
                : "";
        }

        // Change status text color.
        if (drunkStatusText != null)
        {
            drunkStatusText.color =
                GetBarColor();
        }

        if (logStatusChanges &&
            previousStatus != status)
        {
            Debug.Log(
                "[DIONYSUS] Drunkenness status: "
                + status,
                this);
        }

        previousStatus = status;
    }

    string GetDrunkStatus(float value)
    {
        if (value >= 100f)
            return "LOST IN REVELRY";

        if (value >= 75f)
            return "DELIRIOUS";

        if (value >= 50f)
            return "DISORIENTED";

        if (value >= 25f)
            return "TIPSY";

        return "SOBER";
    }

    string GetDrunkDescription(float value)
    {
        if (value >= 100f)
            return "Dionysus has clouded your senses.";

        if (value >= 75f)
            return "Nothing is quite what it seems.";

        if (value >= 50f)
            return "Reality slips out of focus.";

        if (value >= 25f)
            return "The vineyard begins to sway...";

        return "Your senses remain clear.";
    }

    Color GetBarColor()
    {
        if (drunkManager == null)
            return soberColor;

        float value =
            drunkManager.Drunkenness;

        if (value >= 100f)
            return maxDrunkColor;

        if (value >= 75f)
            return deliriousColor;

        if (value >= 50f)
            return disorientedColor;

        if (value >= 25f)
            return tipsyColor;

        return soberColor;
    }
}
