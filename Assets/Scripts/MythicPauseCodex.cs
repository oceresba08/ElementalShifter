using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Read-only codex. Does not own pause, Escape, scene loading or save state.
[DisallowMultipleComponent]
public class MythicPauseCodex : MonoBehaviour
{
    public MythicHubCatalog catalog;
    [Tooltip("Optional: drag a GameObject visible only on the pause/settings page here.")]
    public GameObject settingsAnchor;
    public int sortingOrder = 30000;
    public Vector2 buttonOffset = new Vector2(-28, -28);
    static readonly Color Ink = new Color(.065f, .08f, .115f, 1);
    static readonly Color Card = new Color(.13f, .17f, .23f, 1);
    static readonly Color Gold = new Color(.87f, .72f, .43f, 1);
    static readonly Color Ivory = new Color(.94f, .91f, .84f, 1);
    RectTransform root, dock, modal, content;
    ScrollRect scroll;
    TMP_InputField search;
    CodexEntryType category = CodexEntryType.Element;
    Button[] tabs;
    bool open;
    float nextScan;
    MythicHubRunTracker tracker;

    void Start()
    {
        tracker = GetComponent<MythicHubRunTracker>();
        if (tracker == null) tracker = FindFirstObjectByType<MythicHubRunTracker>();
        if (catalog == null && tracker != null) catalog = tracker.catalog;
        Build();
    }
    void LateUpdate()
    {
        if (root == null) return;
        if (tracker == null || tracker.RunFinished || Time.timeScale > 0f)
        {
            Close(); dock.gameObject.SetActive(false); return;
        }
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + .15f;
        bool visible = settingsAnchor != null ? settingsAnchor.activeInHierarchy : HasPauseButtons();
        if (!visible) Close();
        dock.gameObject.SetActive(visible && !open);
    }
    bool HasPauseButtons()
    {
        foreach (Button b in FindObjectsByType<Button>(FindObjectsSortMode.None))
        {
            if (b == null || !b.isActiveAndEnabled || b.transform.IsChildOf(root)) continue;
            TMP_Text tmp = b.GetComponentInChildren<TMP_Text>();
            Text old = b.GetComponentInChildren<Text>();
            string s = (tmp != null ? tmp.text : old != null ? old.text : "").Trim().ToUpperInvariant();
            if (s == "RESUME" || s == "RESUME TRIAL" || s == "RESUME GAME" ||
                s.Contains("CURRENT ARTIFACTS") || s.Contains("CHECK ARTIFACTS") ||
                s.Contains("DIVINE RELICS") || s == "VIEW ARTIFACTS") return true;
        }
        foreach (TMP_Text label in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
        {
            if (label.transform.IsChildOf(root)) continue;
            string s = (label.text ?? "").Trim().ToUpperInvariant();
            if (s == "SETTINGS" || s == "GAME PAUSED" || s == "PAUSED" || s == "TRIAL PAUSED") return true;
        }
        return false;
    }
    void Build()
    {
        var go = new GameObject("Mythic_InGameCodex", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        root = (RectTransform)go.transform;
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;
        dock = MakeButton(root, "CodexButton", "OPEN CODEX", Open, Gold).transform as RectTransform;
        dock.anchorMin = dock.anchorMax = Vector2.one;
        dock.pivot = Vector2.one;
        dock.sizeDelta = new Vector2(205, 54);
        dock.anchoredPosition = buttonOffset;
        modal = Box(root, "CodexModal", Ink); Stretch(modal, 0, 0, 1, 1);
        Label(modal, "Title", "ELEMENTAL CODEX", 32, Gold, .05f, .89f, .95f, .98f);
        Label(modal, "Hint", "Read only during a trial. Your game remains paused.", 18, Ivory, .05f, .84f, .95f, .89f);
        tabs = new Button[3];
        string[] captions = { "ELEMENTS", "FUSIONS", "OBJECTS & SOURCES" };
        CodexEntryType[] types = { CodexEntryType.Element, CodexEntryType.Fusion, CodexEntryType.ObjectSource };
        for (int i = 0; i < 3; i++)
        {
            CodexEntryType type = types[i];
            tabs[i] = MakeButton(modal, "Tab" + i, captions[i], () => { category = type; Refresh(); }, Ivory);
            Stretch((RectTransform)tabs[i].transform, .05f + i * .305f, .755f, .34f + i * .305f, .825f);
        }
        var field = Box(modal, "Search", Card); Stretch(field, .05f, .675f, .95f, .74f);
        search = field.gameObject.AddComponent<TMP_InputField>();
        search.targetGraphic = field.GetComponent<Image>();
        var viewport = Rect(field, "Text Area"); Stretch(viewport, .02f, .05f, .98f, .95f);
        viewport.gameObject.AddComponent<RectMask2D>();
        search.textViewport = viewport;
        TMP_Text text = Label(viewport, "Text", "", 22, Ivory, 0, 0, 1, 1, TextAlignmentOptions.MidlineLeft);
        TMP_Text placeholder = Label(viewport, "Placeholder", "Search names, elements, recipes...", 22, new Color(.65f, .69f, .76f), 0, 0, 1, 1, TextAlignmentOptions.MidlineLeft);
        search.textComponent = text; search.placeholder = placeholder;
        search.lineType = TMP_InputField.LineType.SingleLine;
        search.onValueChanged.AddListener(_ => Refresh());
        var list = Box(modal, "Viewport", new Color(.045f, .055f, .08f, 1)); Stretch(list, .05f, .13f, .95f, .66f);
        list.gameObject.AddComponent<RectMask2D>();
        scroll = list.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = list; scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
        content = Rect(list, "Content");
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
        content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
        scroll.content = content;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12); layout.spacing = 10;
        layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var back = MakeButton(modal, "Back", "BACK TO SETTINGS", Close, Gold);
        Stretch((RectTransform)back.transform, .34f, .035f, .66f, .105f);
        modal.gameObject.SetActive(false); dock.gameObject.SetActive(false);
    }
    public void Open()
    {
        if (modal == null || tracker == null || tracker.RunFinished || Time.timeScale > 0f) return;
        open = true; modal.gameObject.SetActive(true); dock.gameObject.SetActive(false);
        search.SetTextWithoutNotify(""); Refresh();
    }
    public void Close()
    {
        if (!open) return;
        open = false;
        if (search != null) search.DeactivateInputField();
        if (modal != null) modal.gameObject.SetActive(false);
        if (dock != null) dock.gameObject.SetActive(true);
    }
    void Refresh()
    {
        if (content == null) return;
        foreach (Transform child in content) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        for (int i = 0; i < tabs.Length; i++)
        {
            bool selected = i == 0 ? category == CodexEntryType.Element : i == 1 ? category == CodexEntryType.Fusion : category == CodexEntryType.ObjectSource;
            tabs[i].GetComponent<Image>().color = selected ? new Color(.27f, .37f, .42f, 1) : Card;
        }
        string query = search.text.Trim(); int count = 0;
        if (catalog != null && catalog.codex != null)
            foreach (var entry in catalog.codex)
            {
                if (entry == null || entry.type != category) continue;
                string detail = entry.description ?? "";
                if (category == CodexEntryType.Fusion)
                    detail = "COMBINE: " + (entry.ingredientA != null ? entry.ingredientA.id.ToString() : "?") + " + " + (entry.ingredientB != null ? entry.ingredientB.id.ToString() : "?") + " → " + (entry.resultElement != null ? entry.resultElement.id.ToString() : entry.displayName) + "\n" + detail;
                if (!string.IsNullOrWhiteSpace(entry.foundInObjects)) detail += "\nFOUND IN: " + entry.foundInObjects;
                if (query.Length > 0 && ((entry.displayName ?? "") + " " + detail).IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                AddEntry(entry.displayName, detail); count++;
            }
        if (count == 0) AddEntry(catalog == null ? "CODEX NOT ASSIGNED" : "NO MATCHES", catalog == null ? "Assign your MythicHubCatalog to the run tracker." : "Try another search or category.");
        Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(content); scroll.verticalNormalizedPosition = 1f;
    }
    void AddEntry(string title, string detail)
    {
        var row = Box(content, "Entry", Card);
        var layout = row.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 12, 12); layout.spacing = 6;
        layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        // The parent layout reads the row's preferred height from its child texts.
        var head = Label(row, "Name", title, 25, Gold, 0, 0, 1, 1, TextAlignmentOptions.TopLeft);
        var body = Label(row, "Details", detail, 20, Ivory, 0, 0, 1, 1, TextAlignmentOptions.TopLeft);
        head.textWrappingMode = TextWrappingModes.Normal; body.textWrappingMode = TextWrappingModes.Normal;
    }
    static RectTransform Rect(Transform parent, string name)
    { var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return (RectTransform)go.transform; }
    static void Stretch(RectTransform rt, float x0, float y0, float x1, float y1)
    { rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.offsetMin = rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one; }
    static RectTransform Box(Transform parent, string name, Color color)
    { var rt = Rect(parent, name); rt.gameObject.AddComponent<Image>().color = color; return rt; }
    static TMP_Text Label(Transform parent, string name, string value, int font, Color color, float x0, float y0, float x1, float y1, TextAlignmentOptions align = TextAlignmentOptions.Center)
    { var rt = Rect(parent, name); Stretch(rt, x0, y0, x1, y1); var t = rt.gameObject.AddComponent<TextMeshProUGUI>(); t.text = value; t.fontSize = font; t.color = color; t.alignment = align; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; return t; }
    static Button MakeButton(Transform parent, string name, string caption, Action click, Color color)
    { var rt = Box(parent, name, Card); var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = rt.GetComponent<Image>(); b.onClick.AddListener(() => click()); Label(rt, "Label", caption, 21, color, 0, 0, 1, 1); return b; }
    void OnDisable() { Close(); if (root != null) root.gameObject.SetActive(false); }
    void OnEnable() { if (root != null) root.gameObject.SetActive(true); }
    void OnDestroy() { if (root != null) Destroy(root.gameObject); }
}
