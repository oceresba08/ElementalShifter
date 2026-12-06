using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Small non-interactive on-screen counter for banked and run obols.
/// Attach once to ObolSpawnSystem or your HUD root in each level.</summary>
public class MythicObolHUD : MonoBehaviour
{
    public bool showOnStart = true;
    public Vector2 screenAnchor = new Vector2(.59f, .96f);
    public Vector2 panelSize = new Vector2(270, 45);
    public float refreshSeconds = .2f;
    private TextMeshProUGUI label;
    private MythicHubRunTracker tracker;
    private float nextRefresh;
    private void Start()
    {
        tracker = FindFirstObjectByType<MythicHubRunTracker>();
        GameObject canvasGO = new GameObject("ObolHUDOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        GameObject bgGO = new GameObject("ObolPlate", typeof(RectTransform), typeof(Image));
        bgGO.transform.SetParent(canvasGO.transform, false);
        RectTransform rect = (RectTransform)bgGO.transform;
        rect.anchorMin = rect.anchorMax = screenAnchor;
        rect.pivot = new Vector2(.5f, 1f);
        rect.sizeDelta = panelSize;
        rect.anchoredPosition = Vector2.zero;
        Image image = bgGO.GetComponent<Image>();
        image.color = new Color(.045f, .065f, .08f, .73f);
        image.raycastTarget = false;
        GameObject textGO = new GameObject("ObolCount", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGO.transform.SetParent(bgGO.transform, false);
        RectTransform textRect = (RectTransform)textGO.transform;
        textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(12, 3); textRect.offsetMax = new Vector2(-10, -2);
        label = textGO.GetComponent<TextMeshProUGUI>();
        label.color = new Color(.95f, .82f, .52f, 1f);
        label.fontSize = 22; label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;
        canvasGO.SetActive(showOnStart);
        Refresh();
    }
    void Update()
    {
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + Mathf.Max(.05f, refreshSeconds);
        Refresh();
    }
    private void Refresh()
    {
        if (label == null) return;
        int run = tracker != null ? tracker.CollectedThisRun : 0;
        label.text = "OBOLS  " + MythicHubSave.Data.obols + "   |   RUN +" + run;
    }
}
