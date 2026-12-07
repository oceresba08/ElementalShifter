using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// V5.8: replace the previous MythicUILayoutFix, do not install both.
// Changes layout only. All original controls, wheel graphics, text and events remain.
[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public class MythicUILayoutFix : MonoBehaviour
{
    [Header("Optional references (auto-detected when empty)")]
    public RectTransform shopPanel, wheelDisc, wheelPointer, wheelDetails, wheelHint;
    public RectTransform spinButton, refreshButton, priceLabel, statusLabel;
    [Header("Runtime")]
    public bool fixShop = true, fixPauseArtifacts = true;
    public bool fixPreviewArtifacts = true, addStoryReplay = true, fixHubCursor = true, fixDefeatScreen = true;
    public bool escapeOpensHubSettings = true;
    [Header("Optional chapter preview overrides")]
    public RectTransform previewArtifactsPanel, previewBall, previewStats, previewInventory, previewDetails, previewGodFilter;
    private MythicHubUI cachedHub;
    private RectTransform lastPreview;
    [Min(.1f)] public float checkInterval = .2f;
    public bool logResults = true;

    static MythicUILayoutFix manualInstance;
    bool autoInstance;
    float nextCheck;
    RectTransform lastShop, lastPause;
    RectTransform relicOverlay, relicOriginalTitle;
    Button relicOriginalBack;
    RectTransform measuredWheel;
    Vector2 wheelDesignSize;
    // Wheel-only controls can be siblings of the rotating-relic panel.
    // Hide their rendering and input without overriding the hub's SetActive calls.
    RectTransform trackedWheel, trackedShop;
    readonly Dictionary<RectTransform, WheelVisibility> wheelOnly = new();
    sealed class WheelVisibility
    {
        public CanvasGroup group;
        public float alpha;
        public bool interactable, blocksRaycasts, hidden;
    }

    void RememberWheelOnly(RectTransform item)
    {
        if (item == null || item == trackedWheel ||
            (trackedWheel != null && item.IsChildOf(trackedWheel)) ||
            (trackedWheel != null && trackedWheel.IsChildOf(item)) ||
            wheelOnly.ContainsKey(item)) return;
        var group = item.GetComponent<CanvasGroup>();
        if (group == null) group = item.gameObject.AddComponent<CanvasGroup>();
        wheelOnly.Add(item, new WheelVisibility { group = group });
    }

    void SetWheelVisibility(bool show)
    {
        foreach (var entry in wheelOnly.Values)
        {
            if (entry.group == null) continue;
            if (!show && !entry.hidden)
            {
                entry.alpha = entry.group.alpha;
                entry.interactable = entry.group.interactable;
                entry.blocksRaycasts = entry.group.blocksRaycasts;
                entry.group.alpha = 0f;
                entry.group.interactable = false;
                entry.group.blocksRaycasts = false;
                entry.hidden = true;
            }
            else if (show && entry.hidden)
            {
                entry.group.alpha = entry.alpha;
                entry.group.interactable = entry.interactable;
                entry.group.blocksRaycasts = entry.blocksRaycasts;
                entry.hidden = false;
            }
        }
    }

    void SyncWheelVisibility()
    {
        if (trackedWheel == null || trackedShop == null) return;
        SetWheelVisibility(Visible(trackedWheel) && Visible(trackedShop));
    }

    const string Prefix = "V53_";
    static readonly Color Ink = new Color(.09f, .115f, .15f, .98f);
    static readonly Color Gold = new Color(.87f, .72f, .43f, 1f);
    static readonly Color Ivory = new Color(.95f, .92f, .84f, 1f);
    static readonly Color Muted = new Color(.72f, .75f, .79f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        var go = new GameObject("MythicUILayoutFix (Runtime)");
        go.SetActive(false);
        DontDestroyOnLoad(go);
        go.AddComponent<MythicUILayoutFix>().autoInstance = true;
        go.SetActive(true);
    }
    void OnEnable() { if (!autoInstance) manualInstance = this; }
    void OnDisable()
    {
        SetWheelVisibility(true);
        if (relicOverlay != null) relicOverlay.gameObject.SetActive(false);
        if (manualInstance == this) manualInstance = null;
    }
    void LateUpdate()
    {
        if (autoInstance && manualInstance != null) return;
        if (cachedHub == null) cachedHub = FindFirstObjectByType<MythicHubUI>();
        if (fixHubCursor && cachedHub != null && cachedHub.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
        {
            // MainMenu only: never unlock the cursor during combat.
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
            if (Time.timeScale == 0f) Time.timeScale = 1f;
        }
        if (cachedHub != null)
        {
            var resultRoot = Ref(cachedHub, "resultsPanel");
            if (resultRoot != null) MythicResultFade.Prepare(resultRoot.gameObject);
            // Resolve the heading before the first visible frame of the fade.
            if (fixDefeatScreen && Visible(resultRoot)) FixDefeat();
        }
        if (escapeOpensHubSettings) HandleHubEscape();
        // The original pause controller still owns visibility and Escape.
        if (relicOverlay != null && (!fixPauseArtifacts || !Visible(relicOriginalTitle)))
            relicOverlay.gameObject.SetActive(false);
        if (fixShop) SyncWheelVisibility();
        else SetWheelVisibility(true);
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + Mathf.Max(.1f, checkInterval);
        ApplyLayouts();
    }
    void HandleHubEscape()
    {
        // In-game Escape stays owned by MythicInGamePauseMenu, not this layout patch.
        if (cachedHub == null || cachedHub.gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
        bool pressed = false;
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null) pressed = keyboard.escapeKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        pressed |= Input.GetKeyDown(KeyCode.Escape);
#endif
        if (!pressed || Visible(Ref(cachedHub, "settingsPanel"))) return;
        var settings = Ref(cachedHub, "settingsButton");
        if (settings != null && settings.TryGetComponent(out Button button) && button.interactable)
            button.onClick.Invoke();
    }
    [ContextMenu("Apply Layouts Now")]
    public void ApplyLayouts()
    {
        if (!Application.isPlaying) return;
        Canvas.ForceUpdateCanvases();
        if (fixShop) FixShop();
        if (fixPauseArtifacts) FixPause();
        if (fixPreviewArtifacts || addStoryReplay) FixPreview();
        // Defeat heading is resolved each LateUpdate before the result fade.
    }

    void FixShop()
    {
        var hub = FindFirstObjectByType<MythicHubUI>();
        RectTransform panel = shopPanel != null ? shopPanel : Ref(hub, "shopPanel");
        if (!Visible(panel) || panel.rect.width < 1 || panel.rect.height < 1) return;
        var labels = Labels(panel);
        RectTransform wheel = wheelDisc != null ? wheelDisc : Ref(hub, "wheelDisc");
        if (wheel == null)
        {
            var inspector = panel.GetComponentsInChildren<MonoBehaviour>(true)
                .FirstOrDefault(c => c != null && c.GetType().Name == "MythicWheelSliceInspector");
            if (inspector != null) wheel = inspector.transform as RectTransform;
        }
        if (wheel == null && trackedShop == panel && trackedWheel != null && trackedWheel.IsChildOf(panel))
            wheel = trackedWheel;
        if (wheel == null) wheel = Named(panel, "V2_WheelDisc", "wheelDisc", "wheelDisk");
        if (trackedShop != panel || trackedWheel != wheel)
        {
            SetWheelVisibility(true);
            wheelOnly.Clear();
            trackedShop = panel;
            trackedWheel = wheel;
        }
        // Hide wheel-only siblings before returning on the other tabs.
        SyncWheelVisibility();
        if (!Visible(wheel)) return;
        var spin = First(spinButton, Ref(hub, "spinWheelButton"), Named(panel, "V2_SpinButton"), ButtonFor(labels, "SPIN FOR AN ARTIFACT"));
        var refresh = First(refreshButton, Ref(hub, "refreshWheelButton", "wheelRefreshButton"), ButtonFor(labels, "REFRESH OPTIONS"));
        if (!Visible(spin) || !Visible(refresh)) return;
        var external = labels.Where(g => !g.transform.IsChildOf(wheel) && !g.name.StartsWith(Prefix)).ToArray();
        var detail = First(wheelDetails, Ref(hub, "wheelDetailsText", "wheelDetailText", "wheelDetails"),
            Named(panel, "V5_WheelDetails", "V5_WheelDetailText", "V5_WheelDetailsText", "wheelDetails"),
            FindLabel(external, s => s.Contains("POSSIBLE MAIN STAT") || s.Contains("WEIGHT:") || s.Contains("CLICK ANY WHEEL WEDGE")));
        var hint = First(wheelHint, Ref(hub, "wheelOddsText"), Named(panel, "V2_WheelOdds"),
            FindLabel(external, s => s.Contains("CLICK A WEDGE TO INSPECT") || s.Contains("DRAW ONLY FROM THE EIGHT")));
        var price = First(priceLabel, Ref(hub, "wheelSpinCostText"), Named(panel, "V2_SpinCost"),
            FindLabel(external, s => s.Contains("ONE SPIN") && s.Contains("OBOLS")));
        var status = First(statusLabel, Ref(hub, "wheelResultText"), Named(panel, "V2_WheelResult"),
            FindLabel(external, s => s.Contains("AWAITS YOUR OFFERING")));
        var pointer = First(wheelPointer, Named(panel, "V2_WheelPointer", "wheelPointer", "wheelArrow", "wheelIndicator"),
            FindLabel(external, s => s == "▼" || s == "▾"));
        var portrait = Ref(hub, "tychePortrait");
        var portraitHint = Ref(hub, "tychePortraitHint");
        var heading = FindLabel(external, s => s.Contains("TYCHE'S EMPORIUM"));
        var balance = First(Ref(hub, "shopBalance"), FindLabel(external, s => s.Contains("YOUR OBOLS")));
        var cosmetics = First(Ref(hub, "shopCosmeticsTabButton"), ButtonFor(external, "COSMETICS", true));
        var artifacts = First(Ref(hub, "shopArtifactsTabButton"), ButtonFor(external, "ARTIFACTS", true));
        var wheelTab = ButtonFor(external, "WHEEL OF FORTUNE", true);
        var rotating = ButtonFor(external, "ROTATING RELICS", true);
        var back = First(Ref(hub, "shopBackButton"), ButtonFor(external, "BACK", true));

        // Shared top and left areas. Leave their original parents intact.
        TextAt(heading, panel, B(.04f, .90f, .67f, .97f), 44, 0, Gold);
        TextAt(balance, panel, B(.69f, .84f, .96f, .90f), 29, 2, Gold);
        ButtonAt(cosmetics, panel, B(.30f, .75f, .62f, .83f));
        ButtonAt(artifacts, panel, B(.64f, .75f, .96f, .83f));
        ButtonAt(wheelTab, panel, B(.30f, .675f, .62f, .735f));
        ButtonAt(rotating, panel, B(.64f, .675f, .96f, .735f));
        if (Visible(portrait)) Place(portrait, panel, B(.04f, .22f, .265f, .83f));
        // Hint is commonly a child of the portrait. Don't move it independently
        // unless it is a separate sibling.
        if (Visible(portraitHint) && portrait != null)
        {
            if (portraitHint.IsChildOf(portrait))
                Style(portraitHint, 23, 0, Muted);
            else TextAt(portraitHint, panel, B(.055f, .29f, .25f, .53f), 23, 0, Muted);
        }
        ButtonAt(back, panel, B(.04f, .045f, .22f, .13f));

        // Original AspectRatioFitter used FitInParent on the whole artifacts tab.
        // Give that wheel its own square host and remove the conflicting fitter.
        Rect wheelBox = B(.285f, .22f, .635f, .645f);
        Rect actual = Square(wheel, panel, wheelBox);
        if (Visible(pointer) && !pointer.IsChildOf(wheel))
        {
            TextAt(pointer, panel, B(actual.center.x - .021f, actual.yMax - .005f, actual.center.x + .021f, actual.yMax + .04f), 32, 0, Gold);
            var graphic = pointer.GetComponent<Graphic>();
            if (graphic != null) graphic.raycastTarget = false;
        }

        // These cards are noninteractive and share the wheel-only parent, so they
        // disappear when another tab opens. They never cover buttons or raycasts.
        RectTransform mode = wheel.parent != null ? wheel.parent.parent as RectTransform : null;
        if (mode != null)
        {
            var detailCard = Card(mode, panel, "DetailCard", B(.655f, .225f, .96f, .65f));
            RememberWheelOnly(detailCard);
            var cap = Caption(mode, "DetailHeading", "SELECTED RELIC", Gold);
            TextAt(cap, panel, B(.673f, .585f, .943f, .635f), 23, 1, Gold);
            RememberWheelOnly(cap);
        }
        if (detail != null)
        {
            var t = detail.GetComponent<TMP_Text>();
            if (t != null && t.text.IndexOf("possible main stat", StringComparison.OrdinalIgnoreCase) >= 0)
                t.text = Regex.Replace(t.text, @"(?im)possible main stat[^\r\n]*", "Main stat: random (all seven types)");
        }
        bool detailOK = Outside(detail, wheel, spin, refresh);
        bool hintOK = Outside(hint, wheel, spin, refresh) && hint != detail;
        if (detailOK) RememberWheelOnly(detail);
        if (hintOK) RememberWheelOnly(hint);
        if (Outside(pointer, wheel, spin, refresh)) RememberWheelOnly(pointer);
        if (Outside(price, wheel, spin, refresh)) RememberWheelOnly(price);
        if (Outside(status, wheel, spin, refresh)) RememberWheelOnly(status);
        RememberWheelOnly(spin);
        RememberWheelOnly(refresh);
        if (detailOK)
        {
            TextAt(detail, panel, B(.673f, hintOK ? .35f : .25f, .943f, .575f), 27, 1, Ivory);
            if (hintOK) TextAt(hint, panel, B(.673f, .25f, .943f, .335f), 21, 1, Muted);
        }
        else if (hintOK) TextAt(hint, panel, B(.673f, .26f, .943f, .575f), 25, 1, Ivory);
        // Some V5 builds have a third instruction label. Give it its own space
        // rather than leaving the old label on top of the wheel/description.
        var extras = external.Where(g => g != null && g.rectTransform != detail && g.rectTransform != hint &&
            Outside(g.rectTransform, wheel, spin, refresh) &&
            (Plain(g).Contains("CLICK A WEDGE TO INSPECT") || Plain(g).Contains("CLICK ANY WHEEL WEDGE") ||
             Plain(g).Contains("DRAW ONLY FROM THE EIGHT") || Plain(g).Contains("SEE ITS GOD"))).ToArray();
        if (extras.Length > 0)
        {
            if (detailOK) TextAt(detail, panel, B(.673f, .39f, .943f, .575f), 26, 1, Ivory);
            if (hintOK) TextAt(hint, panel, B(.673f, .315f, .943f, .385f), 20, 1, Muted);
            for (int i = 0; i < extras.Length; i++)
            {
                float h = .06f / extras.Length;
                TextAt(extras[i].rectTransform, panel, new Rect(.673f, .245f + i * h, .27f, h), 18, 1, Muted);
                RememberWheelOnly(extras[i].rectTransform);
            }
        }
        if (Outside(price, wheel, spin, refresh)) TextAt(price, panel, B(.30f, .183f, .62f, .22f), 23, 0, Muted);
        ButtonAt(spin, panel, B(.30f, .105f, .62f, .177f));
        ButtonAt(refresh, panel, B(.64f, .105f, .96f, .177f));
        if (Outside(status, wheel, spin, refresh)) TextAt(status, panel, B(.30f, .035f, .96f, .095f), 22, 0, Gold);
        if (lastShop != panel)
        {
            lastShop = panel;
            if (logResults) Debug.Log("[Mythic V5.4] Shop columns + dedicated wheel frame applied.", panel);
            if (!detailOK && !hintOK) Debug.LogWarning("[Mythic V5.4] Assign Wheel Details on MythicUILayoutFix if your custom details were not found.", panel);
        }
    }

    // Build an independent, bounded modal instead of repositioning the old
    // generated labels. The old controller remains in charge of pause/back.
    void FixPause()
    {
        var sceneLabels = FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Cast<Graphic>()
            .Concat(FindObjectsByType<Text>(FindObjectsSortMode.None)).ToArray();
        var title = FindLabel(sceneLabels, t => t == "YOUR DIVINE RELICS" || t == "YOUR CURRENT ARTIFACTS");
        if (!Visible(title)) return;
        if (relicOverlay != null && relicOriginalTitle == title)
        {
            if (!relicOverlay.gameObject.activeSelf) relicOverlay.gameObject.SetActive(true);
            relicOverlay.SetAsLastSibling();
            return;
        }
        var panel = title.parent as RectTransform;
        RectTransform back = null, stats = null;
        while (panel != null)
        {
            var labels = Labels(panel);
            back = ButtonFor(labels, "BACK", true);
            stats = FindLabel(labels, t => t.Contains("BALL STATS") || t.Contains("BASE STATS") || t.Contains("CURRENT STATS"));
            if (back != null && stats != null) break;
            if (panel.GetComponent<Canvas>() != null) return;
            panel = panel.parent as RectTransform;
        }
        var tracker = FindFirstObjectByType<MythicHubRunTracker>();
        var catalog = tracker != null ? tracker.catalog : null;
        if (back == null || stats == null || catalog == null) return;
        var canvas = title.GetComponentInParent<Canvas>();
        if (canvas == null || !(canvas.rootCanvas.transform is RectTransform root)) return;
        if (relicOverlay != null)
        {
            relicOverlay.gameObject.SetActive(false);
            relicOverlay.name = Prefix + "OldRelicOverlay";
            Destroy(relicOverlay.gameObject);
        }
        relicOriginalTitle = title;
        relicOriginalBack = back.GetComponent<Button>();
        if (relicOriginalBack == null) return;

        relicOverlay = NewRect(root, "RelicOverlay");
        Stretch(relicOverlay, 0, 0, 1, 1);
        var overlayCanvas = relicOverlay.gameObject.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingLayerID = canvas.sortingLayerID;
        overlayCanvas.sortingOrder = Mathf.Clamp(Mathf.Max(canvas.sortingOrder, canvas.rootCanvas.sortingOrder) + 20, -32768, 32767);
        relicOverlay.gameObject.AddComponent<GraphicRaycaster>();
        var shade = relicOverlay.gameObject.AddComponent<Image>();
        shade.color = new Color(.045f, .052f, .075f, 1f);
        shade.raycastTarget = true;
        relicOverlay.SetAsLastSibling();
        // One independent panel, all children contained within it.
        var modal = RelicBox(relicOverlay, "RelicModal", .055f, .055f, .945f, .945f, new Color(.105f, .125f, .16f, 1));
        RelicLabel(modal, "RelicTitle", "YOUR DIVINE RELICS", .04f, .88f, .96f, .98f, 40, Gold, TextAlignmentOptions.Center);
        RelicLabel(modal, "RelicSubtitle", "Read only during a trial. Equip relics before playing.", .04f, .82f, .96f, .88f, 23, Muted, TextAlignmentOptions.Center);
        RelicLabel(modal, "RelicSlotsHeading", "EQUIPPED RELICS  |  Scroll to view all five slots", .035f, .755f, .60f, .815f, 24, Gold, TextAlignmentOptions.MidlineLeft);
        var list = RelicBox(modal, "RelicViewport", .035f, .13f, .60f, .75f, new Color(.065f, .08f, .105f, 1));
        list.GetComponent<Image>().raycastTarget = true;
        list.gameObject.AddComponent<RectMask2D>();
        var sc = list.gameObject.AddComponent<ScrollRect>();
        sc.viewport = list; sc.horizontal = false; sc.vertical = true; sc.movementType = ScrollRect.MovementType.Clamped;
        var content = NewRect(list, "RelicContent");
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(.5f, 1); content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
        sc.content = content;
        var group = content.gameObject.AddComponent<VerticalLayoutGroup>();
        group.padding = new RectOffset(12, 12, 12, 12); group.spacing = 10; group.childControlWidth = true; group.childControlHeight = true;
        group.childForceExpandWidth = true; group.childForceExpandHeight = false;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        MythicHubSave.MigrateLegacyArtifacts(catalog);
        var slots = MythicHubSave.Data.equippedArtifactSlots;
        for (int i = 0; i < 5; i++)
        {
            var copy = MythicHubSave.FindOwnedInstance(slots[i]);
            var def = copy != null ? catalog.FindArtifact(copy.definitionId) : null;
            var card = NewRect(content, "RelicSlot" + i);
            var img = card.gameObject.AddComponent<Image>(); img.color = new Color(.14f, .18f, .23f, 1); img.raycastTarget = false;
            var size = card.gameObject.AddComponent<LayoutElement>();
            int count = copy != null && copy.rolls != null ? copy.rolls.Count : 0;
            size.preferredHeight = def != null ? Mathf.Max(164, 76 + count * 29) : 76;
            size.minHeight = size.preferredHeight;
            string name = def != null ? def.displayName : "Empty slot";
            string header = "SLOT " + (i + 1) + "   |   " + name;
            if (def == null)
                RelicLabel(card, "Empty", header, .025f, .08f, .975f, .92f, 25, Muted, TextAlignmentOptions.MidlineLeft);
            else
            {
                float h = size.preferredHeight;
                RelicLabel(card, "Name", header, .025f, 1 - 43 / h, .975f, 1 - 7 / h, 27, Gold, TextAlignmentOptions.MidlineLeft);
                RelicLabel(card, "God", def.godName + "  |  Tier " + copy.rarity, .025f, 1 - 70 / h, .975f, 1 - 43 / h, 20, Muted, TextAlignmentOptions.MidlineLeft);
                string rolled = MythicArtifactMath.RollsText(copy);
                RelicLabel(card, "Rolls", rolled, .025f, 8 / h, .975f, 1 - 73 / h, 23, Ivory, TextAlignmentOptions.TopLeft);
            }
        }
        var statCard = RelicBox(modal, "RelicStatCard", .62f, .13f, .965f, .815f, new Color(.14f, .18f, .23f, 1));
        RelicLabel(statCard, "RelicStatsTitle", "CURRENT BALL STATS", .055f, .86f, .945f, .97f, 26, Gold, TextAlignmentOptions.MidlineLeft);
        string summary = MythicArtifactMath.Summary(catalog);
        int newline = summary.IndexOf('\n');
        if (newline >= 0) summary = summary.Substring(newline + 1);
        RelicLabel(statCard, "RelicStats", summary, .055f, .04f, .945f, .85f, 28, Ivory, TextAlignmentOptions.TopLeft);
        var backRect = RelicBox(modal, "RelicBack", .36f, .025f, .64f, .105f, new Color(.22f, .27f, .34f, 1));
        var btn = backRect.gameObject.AddComponent<Button>(); btn.targetGraphic = backRect.GetComponent<Image>();
        btn.onClick.AddListener(() => {
            if (relicOverlay != null) relicOverlay.gameObject.SetActive(false);
            if (relicOriginalBack != null) relicOriginalBack.onClick.Invoke();
        });
        RelicLabel(backRect, "RelicBackLabel", "BACK TO SETTINGS", 0, 0, 1, 1, 25, Ivory, TextAlignmentOptions.Center);
        Canvas.ForceUpdateCanvases(); sc.verticalNormalizedPosition = 1;
        if (logResults) Debug.Log("[Mythic V5.8] Independent relic modal created.", root);
    }

    static void Stretch(RectTransform r, float x1, float y1, float x2, float y2)
    {
        r.anchorMin = new Vector2(x1, y1); r.anchorMax = new Vector2(x2, y2);
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        r.localScale = Vector3.one; r.localRotation = Quaternion.identity;
    }
    static RectTransform RelicBox(RectTransform parent, string name, float x1, float y1, float x2, float y2, Color color)
    {
        var r = NewRect(parent, name); Stretch(r, x1, y1, x2, y2);
        var image = r.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = true; return r;
    }
    static void RelicLabel(RectTransform parent, string name, string value, float x1, float y1, float x2, float y2, int max, Color color, TextAlignmentOptions align)
    {
        var r = Caption(parent, name, value, color); Stretch(r, x1, y1, x2, y2);
        Style(r, max, 1, color); var t = r.GetComponent<TMP_Text>(); t.alignment = align;
        t.overflowMode = TextOverflowModes.Truncate;
    }

    void FixPreview()
    {
        var hub = cachedHub != null ? cachedHub : FindFirstObjectByType<MythicHubUI>();
        var panel = Ref(hub, "previewPanel");
        if (!Visible(panel)) return;
        // Shared chrome must be the same on Story, Artifacts and Themis tabs.
        var portrait = Ref(hub, "godPortrait");
        if (Visible(portrait)) Place(portrait, panel, B(.045f, .18f, .30f, .88f));
        var portraitHint = Ref(hub, "portraitHint");
        if (Visible(portraitHint) && portrait != null && !portraitHint.IsChildOf(portrait))
            TextAt(portraitHint, panel, B(.055f, .36f, .29f, .59f), 22, 0, Muted);
        TextAt(Ref(hub, "previewChapterTitle"), panel, B(.34f, .89f, .81f, .97f), 37, 1, Gold);
        TextAt(Ref(hub, "previewGodName"), panel, B(.34f, .82f, .96f, .88f), 26, 1, Muted);
        ButtonAt(Ref(hub, "previewStoryTabButton"), panel, B(.34f, .74f, .53f, .81f));
        ButtonAt(Ref(hub, "previewArtifactTabButton"), panel, B(.55f, .74f, .74f, .81f));
        ButtonAt(Ref(hub, "previewThemisTabButton"), panel, B(.76f, .74f, .96f, .81f));
        ButtonAt(Ref(hub, "previewBackButton"), panel, B(.045f, .045f, .20f, .12f));
        ButtonAt(Ref(hub, "previewPlayButton"), panel, B(.82f, .045f, .96f, .12f));
        var storyTab = Ref(hub, "previewStoryTab");
        if (Visible(storyTab)) Place(storyTab, panel, B(.34f, .19f, .96f, .72f));
        var rulesTab = Ref(hub, "previewThemisTab");
        if (Visible(rulesTab)) Place(rulesTab, panel, B(.34f, .19f, .96f, .72f));
        if (addStoryReplay) EnsureStoryButton(hub, panel);
        if (!fixPreviewArtifacts) return;
        var tab = previewArtifactsPanel != null ? previewArtifactsPanel : Ref(hub, "previewArtifactsTab");
        if (tab == null) tab = Named(panel, "V2_ArtifactTab", "V4_ArtifactTab", "PreviewArtifactsTab");
        if (!Visible(tab)) return;
        var labels = Labels(tab);
        var summary = First(Ref(hub, "loadoutSummary"), FindLabel(labels, t => t.Contains("EQUIPPED") && t.Contains("/5")), FindLabel(labels, t => t.Contains("EQUIPPED") && t.Contains("/ 5")));
        var stats = First(previewStats, FindLabel(labels, t => t.Contains("BALL STATS") || t.Contains("BASE STATS") || t.Contains("CURRENT STATS")));
        var visit = First(Ref(hub, "previewVisitShopButton"), ButtonFor(labels, "VISIT TYCHE"));
        var filter = First(previewGodFilter, ButtonFor(labels, "GOD:"));
        if (filter == null)
        {
            var dropdown = tab.GetComponentInChildren<TMP_Dropdown>(false);
            if (dropdown != null) filter = dropdown.transform as RectTransform;
        }
        var scroll = previewInventory;
        if (scroll == null)
        {
            var list = Ref(hub, "artifactLoadoutList");
            var sc = list != null ? list.GetComponentInParent<ScrollRect>() : null;
            if (sc == null) sc = tab.GetComponentInChildren<ScrollRect>(false);
            if (sc != null) scroll = sc.transform as RectTransform;
        }
        var ball = First(previewBall, Ref(hub, "ballPreview", "artifactBallPreview", "previewBall", "ballPreviewImage"), Named(tab, "V4_BallPreview", "V4_BallPreviewImage", "V3_BallPreview", "BallPreview"));
        if (ball == null)
        {
            var raw = tab.GetComponentsInChildren<RawImage>(false).FirstOrDefault();
            if (raw != null) ball = raw.rectTransform;
        }
        // Exclude ALL inventory/button text before choosing the standalone details.
        bool IsDetails(RectTransform r) => Visible(r) && (r.GetComponent<TMP_Text>() != null || r.GetComponent<Text>() != null) &&
            r.GetComponentInParent<Button>() == null &&
            (scroll == null || (r != scroll && !r.IsChildOf(scroll))) && r != stats && r != summary;
        var details = First(previewDetails, Ref(hub, "artifactDetailText", "artifactDetailsText", "artifactDetail", "artifactSelectionDetails", "selectedArtifactDetails"));
        if (!IsDetails(details))
            details = labels.Where(g => g != null && IsDetails(g.rectTransform))
                .Where(g => { string t = Plain(g); return !t.Contains("BALL STATS") && !t.Contains("BASE STATS") && !t.Contains("CURRENT STATS") && (t.Contains("MAIN") && (t.Contains("SUB") || t.Contains("STAT"))); })
                .Select(g => g.rectTransform).FirstOrDefault();
        if (!IsDetails(details))
            details = Named(tab, "V3_ArtifactDetail", "V3_ArtifactDetails", "V4_ArtifactDetail", "V4_ArtifactDetails", "V4_ArtifactDetailText", "V3_ArtifactDetailText");
        if (!IsDetails(details))
            details = Labels(panel).Where(g => g != null && IsDetails(g.rectTransform))
                .Where(g => { string t = Plain(g); return !t.Contains("BALL STATS") && !t.Contains("BASE STATS") && !t.Contains("CURRENT STATS") && t.Contains("MAIN") && t.Contains("SUB"); })
                .Select(g => g.rectTransform).FirstOrDefault();
        if (!IsDetails(details)) details = null;
        var slots = new RectTransform[5];
        foreach (var g in labels)
        {
            var b = g.GetComponentInParent<Button>();
            if (b == null) continue;
            var match = Regex.Match(Plain(g), @"^(?:SLOT\s*)?([1-5])(?:\s|$)");
            if (match.Success) slots[int.Parse(match.Groups[1].Value) - 1] = b.transform as RectTransform;
        }
        // Do not disturb a different/custom preview implementation.
        if (stats == null || scroll == null || slots.Any(r => r == null))
        {
            if (lastPreview != tab && logResults) Debug.LogWarning("[Mythic V5.5] Preview layout needs the existing stats, inventory scroll and five slot buttons. Assign optional references or inspect the V4 UI generator.", tab);
            lastPreview = tab; return;
        }
        Place(tab, panel, B(.34f, .145f, .96f, .72f));
        TextAt(summary, tab, B(.01f, .91f, .99f, .995f), 24, 1, Gold);
        for (int i = 0; i < 5; i++)
        {
            float x = .01f + i * .198f;
            ButtonAt(slots[i], tab, B(x, .76f, x + .185f, .90f));
            var bg = slots[i].GetComponent<Image>();
            bool bright = bg != null && (.299f * bg.color.r + .587f * bg.color.g + .114f * bg.color.b) > .58f;
            foreach (var t in slots[i].GetComponentsInChildren<TMP_Text>(true))
            { t.textWrappingMode = TextWrappingModes.NoWrap; t.fontSizeMax = 21; t.fontSizeMin = 10; t.color = bright ? new Color(.12f, .10f, .08f, 1f) : Ivory; }
        }
        Card(tab, tab, "PreviewStats", B(.01f, .08f, .39f, .74f));
        Card(tab, tab, "PreviewInventory", B(.41f, .08f, .99f, .74f));
        if (Visible(ball))
        {
            // Square image in its own upper-left area. Preserve a true circle.
            Rect box = B(.055f, .48f, .345f, .72f);
            float side = Mathf.Min(tab.rect.width * box.width, tab.rect.height * box.height);
            if (side > 0f)
            {
                var sz = new Vector2(side / tab.rect.width, side / tab.rect.height);
                Place(ball, tab, new Rect(box.center - sz * .5f, sz));
            }
        }
        TextAt(stats, tab, B(.035f, .105f, .365f, Visible(ball) ? .47f : .72f), 26, 1, Ivory);
        // Fixed non-overlapping regions. The detail area is always reserved, even
        // when no artifact is selected or the original label cannot be identified.
        if (Visible(filter)) ButtonAt(filter, tab, B(.43f, .65f, .97f, .73f));
        Place(scroll, tab, B(.43f, .36f, .97f, Visible(filter) ? .64f : .73f));
        var inventoryScroll = scroll.GetComponent<ScrollRect>();
        if (inventoryScroll != null)
        {
            var viewport = inventoryScroll.viewport != null ? inventoryScroll.viewport : scroll;
            if (inventoryScroll.viewport == null) inventoryScroll.viewport = viewport;
            if (viewport.GetComponent<RectMask2D>() == null && viewport.GetComponent<Mask>() == null)
                viewport.gameObject.AddComponent<RectMask2D>();
            FormatInventoryRows(inventoryScroll);
        }
        if (Visible(details))
        {
            RewriteArtifactText(details, false);
            TextAt(details, tab, B(.435f, .18f, .965f, .345f), 22, 1, Gold);
            // Explicitly keep it outside the list and the Visit Shop button.
        }
        ButtonAt(visit, tab, B(.43f, .085f, .97f, .165f));
        if (details == null && lastPreview != tab && logResults)
            Debug.LogWarning("[Mythic V5.6] Standalone details label not detected. Assign Preview Details in the optional layout component.", tab);
        lastPreview = tab;
    }

    void EnsureStoryButton(MythicHubUI hub, RectTransform panel)
    {
        var rt = NewRect(panel, "ReplayStory");
        var img = rt.GetComponent<Image>(); if (img == null) img = rt.gameObject.AddComponent<Image>();
        img.color = Ink;
        var btn = rt.GetComponent<Button>();
        if (btn == null)
        {
            btn = rt.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
            btn.onClick.AddListener(() => ReplayStory(hub));
        }
        var cap = Caption(rt, "ReplayText", "REPLAY STORY", Gold);
        Place(rt, panel, B(.215f, .045f, .375f, .12f));
        Place(cap, rt, B(.03f, .05f, .97f, .95f)); Style(cap, 23, 0, Gold);
    }

    void ReplayStory(MythicHubUI hub)
    {
        if (hub == null) return;
        var method = hub.GetType().GetMethod("ShowStory", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(string), typeof(Action) }, null);
        var story = Ref(hub, "storyPanel"); var preview = Ref(hub, "previewPanel");
        var body = Ref(hub, "previewStory"); var heading = Ref(hub, "previewChapterTitle");
        string Read(RectTransform r) => r == null ? "" : r.GetComponent<TMP_Text>() is TMP_Text t ? t.text : r.GetComponent<Text>() is Text old ? old.text : "";
        int chapter = MythicHubSession.selectedChapter;
        var level = hub.catalog != null ? hub.catalog.Level(chapter) : null;
        string bodyText = level != null ? level.story : Read(body);
        string titleText = Read(heading);
        // Demeter replays the ORIGINAL opening prologue, not its short chapter summary.
        if (chapter == 1 && hub.catalog != null && !string.IsNullOrWhiteSpace(hub.catalog.prologue))
        { titleText = "BEFORE THE GODS"; bodyText = hub.catalog.prologue; }
        if (method == null || story == null || preview == null || string.IsNullOrWhiteSpace(bodyText))
        { Debug.LogWarning("[Mythic V5.6] Could not find the chapter story or ShowStory method."); return; }
        Action back = () => { story.gameObject.SetActive(false); preview.gameObject.SetActive(true); };
        method.Invoke(hub, new object[] { titleText, bodyText, back });
    }

    void FixDefeat()
    {
        var hub = cachedHub;
        var root = Ref(hub, "resultsPanel");
        if (!Visible(root) || MythicHubSession.lastResult == null || MythicHubSession.lastResult.victory) return;
        var panel = Ref(hub, "defeatResultsPanel");
        if (!Visible(panel)) panel = Named(root, "V2_DefeatResults");
        if (!Visible(panel)) panel = root;
        var labels = Labels(panel);
        var title = First(Named(panel, "V2_DefeatHeading", "V4_DefeatHeading", "DefeatHeading"),
            FindLabel(labels, t => t == "THE TRIAL ENDURES" || t == "TRIAL FAILED" || t == "DEFEAT" || t == "CONSUMED BY THE VOID"), Ref(hub, "resultsHeading"));
        var reason = First(Ref(hub, "defeatReasonText"), Named(panel, "V2_DefeatReason", "V4_DefeatReason", "DefeatReason"), Named(panel, Prefix + "DefeatReason"));
        string raw = MythicHubSession.lastResult.defeatReason;
        if (string.IsNullOrWhiteSpace(raw)) raw = MythicHubRunTracker.LastDefeatReason;
        string upper = (raw ?? "").ToUpperInvariant();
        string text = "ELEMENTAL CONNECTION LOST";
        if (upper.Contains("SOURCE") && (upper.Contains("EXHAUST") || upper.Contains("DEPLET"))) text = "THE WORLD RUNS DRY";
        else if (upper.Contains("TIME'S UP") || upper.Contains("TIME LIMIT") || upper.Contains("TIME EXPIRED") || upper.Contains("TIME OUT") || upper.Contains("TIMEOUT") || upper.Contains("TIME HAS RUN OUT")) text = "TIME HAS RUN OUT";
        else if (upper.Contains("WRATH") || upper.Contains("DIVINE JUDGMENT"))
        {
            text = "STRUCK BY DIVINE WRATH";
            foreach (string god in new[] { "DEMETER", "ZEUS", "POSEIDON", "HADES", "ARTEMIS", "APOLLO", "ATHENA", "NYX", "DIONYSUS", "ERIS" })
                if (upper.Contains(god)) { text = god + "'S WRATH"; break; }
        }
        else if (upper.Contains("VOID")) text = "CONSUMED BY THE VOID";
        else if (!string.IsNullOrWhiteSpace(raw) && upper != "ELEMENTAL CONNECTION LOST" && upper != "THE TRIAL ENDED.") text = "THE TRIAL ENDS";
        SetText(title, text);
        if (!string.IsNullOrWhiteSpace(raw))
        {
            if (reason == null)
            {
                reason = Caption(panel, "DefeatReason", raw, Ivory);
                TextAt(reason, panel, B(.08f, .73f, .92f, .81f), 23, 0, Ivory);
            }
            SetText(reason, raw);
        }
    }
    static void SetText(RectTransform r, string value)
    {
        if (r == null) return;
        if (r.TryGetComponent(out TMP_Text tmp)) { if (tmp.text != value) tmp.text = value; }
        else if (r.TryGetComponent(out Text old)) { if (old.text != value) old.text = value; }
    }

    static void RewriteArtifactText(RectTransform r, bool includeSlotHeader)
    {
        if (r == null) return;
        string current = GetText(r);
        if (string.IsNullOrWhiteSpace(current)) return;
        string formatted = FormatArtifactText(current, includeSlotHeader);
        if (!string.IsNullOrWhiteSpace(formatted) && formatted != current)
            SetText(r, formatted);
    }

    static string GetText(RectTransform r)
    {
        if (r == null) return "";
        if (r.TryGetComponent(out TMP_Text tmp)) return tmp.text ?? "";
        if (r.TryGetComponent(out Text old)) return old.text ?? "";
        return "";
    }

    static string FormatArtifactText(string raw, bool includeSlotHeader)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw;
        // Keep the original title, god, rarity and status. Split on the actual
        // stat markers, not on a particular separator or god name.
        string clean = Regex.Replace(raw, @"<[^>]*>", "");
        var matches = Regex.Matches(clean, @"\b(MAIN|SUB)\b\s*[:•]?\s*(.*?)(?=\b(?:MAIN|SUB)\b|\z)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (matches.Count == 0) return raw;
        string heading = clean.Substring(0, matches[0].Index).Trim(' ', '\r', '\n', '|', '/', '•');
        // Inventory status is metadata, not part of the artifact title.
        var status = Regex.Match(heading, @"^\s*(\[[^\]\r\n]+\])\s*");
        string prefix = status.Success ? status.Groups[1].Value : "";
        if (status.Success) heading = heading.Substring(status.Length).Trim();
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(heading)) lines.Add(heading);
        if (!string.IsNullOrWhiteSpace(prefix)) lines.Add(prefix);
        foreach (Match match in matches)
        {
            string stat = Regex.Replace(match.Groups[2].Value, @"\s+", " ").Trim(' ', '|', '/', '•');
            if (stat.Length > 0) lines.Add(match.Groups[1].Value.ToUpperInvariant() + "  " + stat);
        }
        return string.Join("\n", lines);
    }

    static void FormatInventoryRows(ScrollRect scroll)
    {
        if (scroll == null || scroll.content == null) return;
        var content = scroll.content;
        var group = content.GetComponent<VerticalLayoutGroup>();
        if (group != null)
        {
            group.childControlHeight = true; group.childForceExpandHeight = false;
            group.childControlWidth = true; group.childForceExpandWidth = true;
            group.spacing = Mathf.Max(8, group.spacing);
        }
        bool changed = false;
        // Each row keeps the existing Button and its equip/unequip callback.
        foreach (Transform row in content)
        {
            var button = row.GetComponent<Button>();
            if (button == null || !button.gameObject.activeInHierarchy) continue;
            foreach (var label in button.GetComponentsInChildren<TMP_Text>(false))
            {
                string raw = label.text;
                if (!Regex.IsMatch(raw ?? "", @"\bMAIN\b", RegexOptions.IgnoreCase)) continue;
                string text = FormatArtifactText(raw, false);
                if (label.text != text) { label.text = text; changed = true; }
                var rt = label.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(15, 10); rt.offsetMax = new Vector2(-15, -10);
                label.enableAutoSizing = false; label.fontSize = 23;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Truncate;
                label.alignment = TextAlignmentOptions.TopLeft;
                label.raycastTarget = false;
                var size = row.GetComponent<LayoutElement>();
                if (size == null) size = row.gameObject.AddComponent<LayoutElement>();
                float width = Mathf.Max(100, content.rect.width - 60);
                float needed = Mathf.Ceil(label.GetPreferredValues(text, width, 0).y + 26);
                needed = Mathf.Max(needed, 28 * (text.Count(c => c == '\n') + 1) + 22);
                if (!Mathf.Approximately(size.preferredHeight, needed) || !Mathf.Approximately(size.minHeight, needed)) { size.preferredHeight = needed; size.minHeight = needed; changed = true; }
                if (group == null && row is RectTransform rowRect) rowRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, needed);
            }
        }
        if (changed) LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    Rect Square(RectTransform wheel, RectTransform panel, Rect box)
    {
        var parent = wheel.parent as RectTransform;
        if (parent == null) return box;
        if (measuredWheel != wheel || wheelDesignSize.x < 1 || wheelDesignSize.y < 1)
        {
            measuredWheel = wheel;
            wheelDesignSize = wheel.rect.size;
            if (wheelDesignSize.x < 1 || wheelDesignSize.y < 1)
                wheelDesignSize = new Vector2(500f, 500f);
            // The original V2/V5 wheel is square; preserve its design-space size.
            float designSide = Mathf.Max(wheelDesignSize.x, wheelDesignSize.y);
            wheelDesignSize = new Vector2(designSide, designSide);
        }
        RectTransform frame;
        if (parent.name == Prefix + "WheelFrame") frame = parent;
        else
        {
            frame = NewRect(parent, "WheelFrame");
            frame.SetSiblingIndex(wheel.GetSiblingIndex());
            wheel.SetParent(frame, false);
        }
        // Disable FitInParent so it can no longer overwrite the wheel anchors.
        foreach (var fitter in wheel.GetComponents<AspectRatioFitter>()) fitter.enabled = false;
        foreach (var fitter in wheel.GetComponents<ContentSizeFitter>()) fitter.enabled = false;
        float side = Mathf.Min(panel.rect.width * box.width, panel.rect.height * box.height);
        if (side <= 0f) return box;
        Vector2 size = new Vector2(side / panel.rect.width, side / panel.rect.height);
        Rect actual = new Rect(box.center - size * .5f, size);
        Place(frame, panel, actual);
        // Keep original rotation: spin animation owns it.
        wheel.anchorMin = wheel.anchorMax = new Vector2(.5f, .5f);
        wheel.pivot = new Vector2(.5f, .5f);
        wheel.sizeDelta = wheelDesignSize;
        wheel.anchoredPosition = Vector2.zero;
        float scale = Mathf.Min(frame.rect.width / wheelDesignSize.x, frame.rect.height / wheelDesignSize.y);
        wheel.localScale = new Vector3(scale, scale, 1f);
        return actual;
    }
    static bool Visible(RectTransform r) => r != null && r.gameObject.activeInHierarchy;
    static Rect B(float x1, float y1, float x2, float y2) => Rect.MinMaxRect(x1, y1, x2, y2);
    static RectTransform First(params RectTransform[] refs) => refs.FirstOrDefault(Visible);
    static bool Outside(RectTransform r, params RectTransform[] others) => Visible(r) && !others.Any(o => o != null && (r == o || r.IsChildOf(o) || o.IsChildOf(r)));
    static Graphic[] Labels(RectTransform r) => r.GetComponentsInChildren<TMP_Text>(false).Cast<Graphic>().Concat(r.GetComponentsInChildren<Text>(false)).ToArray();
    static string Plain(Graphic g)
    {
        string s = g is TMP_Text t ? t.text : g is Text old ? old.text : "";
        return Regex.Replace(s ?? "", "<[^>]*>", "").Trim().ToUpperInvariant();
    }
    static RectTransform FindLabel(IEnumerable<Graphic> labels, Func<string, bool> test)
    {
        var label = labels.FirstOrDefault(g => g != null && g.isActiveAndEnabled && !g.name.StartsWith(Prefix) && test(Plain(g)));
        return label == null ? null : label.rectTransform;
    }
    static RectTransform ButtonFor(IEnumerable<Graphic> labels, string caption, bool exact = false)
    {
        foreach (var g in labels)
        {
            if (g == null) continue;
            if (exact ? Plain(g) != caption : !Plain(g).Contains(caption)) continue;
            var b = g.GetComponentInParent<Button>();
            if (b != null) return b.transform as RectTransform;
        }
        return null;
    }
    static RectTransform Named(RectTransform root, params string[] names) => root.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r => names.Any(n => string.Equals(n, r.name, StringComparison.OrdinalIgnoreCase)));
    // Optional V2-V5 members: avoid a compile dependency on specific versions.
    static RectTransform Ref(object hub, params string[] names)
    {
        if (hub == null) return null;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (string name in names)
        {
            var f = hub.GetType().GetField(name, flags);
            object v = f == null ? null : f.GetValue(hub);
            if (v is GameObject go && go != null) return go.transform as RectTransform;
            if (v is Component c && c != null) return c.transform as RectTransform;
        }
        return null;
    }
    static void IgnoreLayout(RectTransform r)
    {
        if (r.parent == null || r.parent.GetComponent<LayoutGroup>() == null) return;
        var element = r.GetComponent<LayoutElement>();
        if (element == null) element = r.gameObject.AddComponent<LayoutElement>();
        element.ignoreLayout = true;
    }
    static void Place(RectTransform r, RectTransform panel, Rect box)
    {
        if (!Visible(r) || r == panel || !(r.parent is RectTransform parent)) return;
        IgnoreLayout(r);
        foreach (var f in r.GetComponents<AspectRatioFitter>()) f.enabled = false;
        foreach (var f in r.GetComponents<ContentSizeFitter>()) f.enabled = false;
        Vector2 a = (Vector2)parent.InverseTransformPoint(panel.TransformPoint(panel.rect.min + Vector2.Scale(panel.rect.size, box.min))) - parent.rect.min;
        Vector2 b = (Vector2)parent.InverseTransformPoint(panel.TransformPoint(panel.rect.min + Vector2.Scale(panel.rect.size, box.max))) - parent.rect.min;
        r.localScale = Vector3.one;
        r.localRotation = Quaternion.identity;
        r.anchorMin = r.anchorMax = Vector2.zero;
        r.pivot = new Vector2(.5f, .5f);
        r.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
        r.anchoredPosition = (a + b) * .5f;
    }
    static void Style(RectTransform r, int max, int align, Color color)
    {
        if (r == null) return;
        if (r.TryGetComponent(out TMP_Text tmp))
        {
            tmp.enableAutoSizing = true; tmp.fontSizeMin = 12; tmp.fontSizeMax = max;
            tmp.textWrappingMode = TextWrappingModes.Normal; tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.alignment = align == 1 ? TextAlignmentOptions.TopLeft : align == 2 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Center;
            tmp.color = color; tmp.raycastTarget = false;
        }
        else if (r.TryGetComponent(out Text old))
        {
            old.resizeTextForBestFit = true; old.resizeTextMinSize = 12; old.resizeTextMaxSize = max;
            old.horizontalOverflow = HorizontalWrapMode.Wrap; old.verticalOverflow = VerticalWrapMode.Truncate;
            old.alignment = align == 1 ? TextAnchor.UpperLeft : align == 2 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            old.color = color; old.raycastTarget = false;
        }
    }
    static void TextAt(RectTransform r, RectTransform panel, Rect box, int font, int align, Color color)
    { if (!Visible(r)) return; Place(r, panel, box); Style(r, font, align, color); }
    static void ButtonAt(RectTransform r, RectTransform panel, Rect box)
    {
        if (!Visible(r)) return;
        Place(r, panel, box);
        foreach (var t in r.GetComponentsInChildren<TMP_Text>(true)) Style(t.rectTransform, 25, 0, Ivory);
        foreach (var t in r.GetComponentsInChildren<Text>(true)) Style(t.rectTransform, 25, 0, Ivory);
    }
    static RectTransform NewRect(RectTransform parent, string name)
    {
        var old = parent.Find(Prefix + name) as RectTransform;
        if (old != null) return old;
        var go = new GameObject(Prefix + name, typeof(RectTransform));
        var r = go.GetComponent<RectTransform>(); r.SetParent(parent, false); return r;
    }
    static RectTransform Card(RectTransform parent, RectTransform panel, string name, Rect box)
    {
        var r = NewRect(parent, name);
        var img = r.GetComponent<Image>(); if (img == null) img = r.gameObject.AddComponent<Image>();
        img.color = Ink; img.raycastTarget = false;
        r.SetAsFirstSibling(); Place(r, panel, box); return r;
    }
    static RectTransform Caption(RectTransform parent, string name, string caption, Color color)
    {
        var r = NewRect(parent, name);
        var t = r.GetComponent<TextMeshProUGUI>(); if (t == null) t = r.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = caption; t.color = color; t.raycastTarget = false; return r;
    }
}