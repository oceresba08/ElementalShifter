using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// V5.4: replace the previous MythicUILayoutFix, do not install both.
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
    [Min(.1f)] public float checkInterval = .2f;
    public bool logResults = true;

    static MythicUILayoutFix manualInstance;
    bool autoInstance;
    float nextCheck;
    RectTransform lastShop, lastPause;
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
        if (manualInstance == this) manualInstance = null;
    }
    void LateUpdate()
    {
        if (autoInstance && manualInstance != null) return;
        if (fixShop) SyncWheelVisibility();
        else SetWheelVisibility(true);
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + Mathf.Max(.1f, checkInterval);
        ApplyLayouts();
    }
    [ContextMenu("Apply Layouts Now")]
    public void ApplyLayouts()
    {
        if (!Application.isPlaying) return;
        Canvas.ForceUpdateCanvases();
        if (fixShop) FixShop();
        if (fixPauseArtifacts) FixPause();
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

    void FixPause()
    {
        var sceneLabels = FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Cast<Graphic>()
            .Concat(FindObjectsByType<Text>(FindObjectsSortMode.None)).ToArray();
        var title = FindLabel(sceneLabels, s => s == "YOUR DIVINE RELICS" || s == "YOUR CURRENT ARTIFACTS");
        if (!Visible(title)) return;
        var panel = title.parent as RectTransform;
        Graphic[] labels = null;
        RectTransform first = null, stats = null;
        while (panel != null)
        {
            labels = Labels(panel);
            first = FindLabel(labels, s => s.StartsWith("SLOT 1"));
            stats = FindLabel(labels, s => s.Contains("BASE STATS") || s.StartsWith("CURRENT STATS"));
            if (first != null && stats != null) break;
            if (panel.GetComponent<Canvas>() != null) return;
            panel = panel.parent as RectTransform;
        }
        if (panel == null || first == null || stats == null) return;
        var sub = FindLabel(labels, s => s.Contains("READ ONLY DURING A TRIAL") || s.Contains("EQUIP RELICS BEFORE PLAYING"));
        var bonus = FindLabel(labels, s => s.Contains("SET BONUS"));
        var back = ButtonFor(labels, "BACK", true);
        TextAt(title, panel, B(.05f, .865f, .95f, .97f), 42, 0, Gold);
        TextAt(sub, panel, B(.05f, .79f, .95f, .855f), 23, 0, Muted);
        bool combined = Plain(first.GetComponent<Graphic>()).Contains("SLOT 2");
        if (combined)
        {
            Card(panel, panel, "Slots", B(.04f, .14f, .57f, .77f));
            TextAt(first, panel, B(.06f, .16f, .55f, .75f), 25, 1, Ivory);
        }
        else
        {
            for (int i = 1; i <= 5; i++)
            {
                float top = .77f - (i - 1) * .126f;
                Card(panel, panel, "Slot" + i, B(.04f, top - .112f, .57f, top));
                var slot = FindLabel(labels, s => s.StartsWith("SLOT " + i));
                TextAt(slot, panel, B(.06f, top - .105f, .55f, top - .007f), 25, 1, Ivory);
            }
        }
        Card(panel, panel, "Stats", B(.60f, .14f, .96f, .77f));
        bool separate = bonus != null && bonus != stats;
        TextAt(stats, panel, B(.625f, separate ? .37f : .17f, .935f, .74f), 29, 1, Gold);
        if (separate) TextAt(bonus, panel, B(.625f, .17f, .935f, .34f), 24, 1, Ivory);
        ButtonAt(back, panel, B(.36f, .025f, .64f, .115f));
        if (lastPause != panel)
        {
            lastPause = panel;
            if (logResults) Debug.Log("[Mythic V5.4] Relic cards and stats applied.", panel);
        }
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
