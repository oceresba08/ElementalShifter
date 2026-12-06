using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Self-building pause/settings overlay, intended for all ten gameplay scenes.
/// Escape toggles the pause panel. Settings are available from this screen at any time.
/// </summary>
public sealed class MythicInGamePauseMenu : MonoBehaviour
{
    [Header("Optional Audio Mixer (expose MasterVol, MusicVol, SFXVol)")]
    public AudioMixer mixer;
    public string masterParameter = "MasterVol", musicParameter = "MusicVol", effectsParameter = "SFXVol";

    private Canvas canvas;
    private GameObject pausePage, settingsPage, artifactsPage;
    private TextMeshProUGUI artifactsSummary;
    private TextMeshProUGUI[] equippedArtifactLabels = new TextMeshProUGUI[5];
    private Slider masterSlider, musicSlider, effectsSlider;
    private Toggle fullscreenToggle;
    private TextMeshProUGUI qualityLabel;
    private float priorTimeScale = 1f;
    private bool showing;
    private bool artifactsOpenedFromSettings;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private OrbitCombatCamera pausedCamera;
    private bool cameraWasEnabled;

    private static readonly Color Night = new Color(.055f, .064f, .085f, .985f);
    private static readonly Color Stone = new Color(.125f, .14f, .18f, 1f);
    private static readonly Color Gold = new Color(.8f, .65f, .34f, 1f);
    private static readonly Color Ivory = new Color(.94f, .89f, .78f, 1f);

    private void Awake()
    {
        Build();
        ApplySettings();
    }
    public void ConfigureAudio(AudioMixer assigned)
    {
        mixer = assigned;
        ApplySettings();
    }
    private void OnDisable() { if (showing) Resume(); }
    // Some camera scripts lock the cursor in Update. Keep it free for UI clicks.
    private void LateUpdate()
    {
        if (!showing) return;
        if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
        if (!Cursor.visible) Cursor.visible = true;
    }
    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (!showing) Pause();
            else if (artifactsPage != null && artifactsPage.activeSelf) CloseArtifactsPage();
            else if (settingsPage != null && settingsPage.activeSelf) OpenPausePage();
            else Resume();
        }
    }
    public void Pause()
    {
        if (showing) return;
        showing = true;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        pausedCamera = FindFirstObjectByType<OrbitCombatCamera>();
        cameraWasEnabled = pausedCamera != null && pausedCamera.enabled;
        if (cameraWasEnabled) pausedCamera.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        priorTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        canvas.gameObject.SetActive(true);
        OpenPausePage();
    }
    public void Resume()
    {
        if (!showing) return;
        showing = false;
        if (canvas != null) canvas.gameObject.SetActive(false);
        Time.timeScale = priorTimeScale;
        if (pausedCamera != null && cameraWasEnabled) pausedCamera.enabled = true;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }
    private void OpenPausePage()
    {
        pausePage.SetActive(true); settingsPage.SetActive(false);
        if (artifactsPage != null) artifactsPage.SetActive(false);
    }
    private void OpenSettingsPage()
    {
        pausePage.SetActive(false); settingsPage.SetActive(true);
        if (artifactsPage != null) artifactsPage.SetActive(false);
        var save = MythicHubSave.Data;
        masterSlider.SetValueWithoutNotify(save.masterVolume);
        musicSlider.SetValueWithoutNotify(save.musicVolume);
        effectsSlider.SetValueWithoutNotify(save.sfxVolume);
        fullscreenToggle.SetIsOnWithoutNotify(save.fullscreen);
        UpdateQuality();
    }
    private void OpenArtifactsPage()
    {
        artifactsOpenedFromSettings = settingsPage != null && settingsPage.activeSelf;
        pausePage.SetActive(false);
        settingsPage.SetActive(false);
        artifactsPage.SetActive(true);
        MythicHubRunTracker tracker = GetComponent<MythicHubRunTracker>();
        MythicHubCatalog catalog = tracker != null ? tracker.catalog : null;
        if (catalog == null)
        {
            if (artifactsSummary != null) artifactsSummary.text = "ARTIFACT CATALOG NOT ASSIGNED";
            return;
        }
        MythicHubSave.MigrateLegacyArtifacts(catalog);
        if (artifactsSummary != null) artifactsSummary.text = MythicArtifactMath.Summary(catalog);
        for (int i = 0; i < 5; i++)
        {
            string id = MythicHubSave.Data.equippedArtifactSlots[i];
            MythicArtifactInstance copy = MythicHubSave.FindOwnedInstance(id);
            MythicArtifactDefinition def = copy != null ? catalog.FindArtifact(copy.definitionId) : null;
            if (equippedArtifactLabels[i] != null)
                equippedArtifactLabels[i].text = def == null ? "SLOT " + (i + 1) + "     EMPTY" :
                    "SLOT " + (i + 1) + "     " + def.displayName.ToUpperInvariant() + "  [" + def.godName + "]\n" +
                    MythicArtifactMath.RollsText(copy).Replace("\n", "   |   ");
        }
    }
    private void CloseArtifactsPage()
    {
        if (artifactsOpenedFromSettings) OpenSettingsPage();
        else OpenPausePage();
    }
    private void Restart()
    {
        Resume();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
    private void ReturnToMenu()
    {
        Resume();
        SceneManager.LoadScene("MainMenu");
    }
    private void ApplySettings()
    {
        var save = MythicHubSave.Data;
        Screen.fullScreen = save.fullscreen;
        if (save.qualityLevel >= 0 && save.qualityLevel < QualitySettings.names.Length)
            QualitySettings.SetQualityLevel(save.qualityLevel, true);
        // Always set the fallback master volume when no mixer is assigned.
        AudioListener.volume = mixer == null ? Mathf.Clamp01(save.masterVolume) : 1f;
        if (mixer != null)
        {
            SetMixer(masterParameter, save.masterVolume);
            SetMixer(musicParameter, save.musicVolume);
            SetMixer(effectsParameter, save.sfxVolume);
        }
    }
    private void SetMixer(string parameter, float value)
    {
        if (string.IsNullOrEmpty(parameter)) return;
        mixer.SetFloat(parameter, value < .0001f ? -80f : 20f * Mathf.Log10(Mathf.Max(.001f, value)));
    }
    private void SetVolume(int channel, float value)
    {
        var save = MythicHubSave.Data;
        switch (channel)
        {
            case 0: save.masterVolume = value; break;
            case 1: save.musicVolume = value; break;
            case 2: save.sfxVolume = value; break;
        }
        ApplySettings(); MythicHubSave.Save();
    }
    private void ChangeQuality(int amount)
    {
        var levels = QualitySettings.names;
        if (levels.Length == 0) return;
        int value = Mathf.Clamp(QualitySettings.GetQualityLevel() + amount, 0, levels.Length - 1);
        QualitySettings.SetQualityLevel(value, true);
        MythicHubSave.Data.qualityLevel = value;
        MythicHubSave.Save(); UpdateQuality();
    }
    private void UpdateQuality()
    {
        if (qualityLabel != null) qualityLabel.text = "GRAPHICS: " + QualitySettings.names[QualitySettings.GetQualityLevel()];
    }
    private void Build()
    {
        EventSystem eventSystem = FindFirstObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject input = new GameObject("MythicPauseEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(transform, false);
        }
        else if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
        {
            // Unity 6 Input System: a legacy StandaloneInputModule can block mouse clicks.
            StandaloneInputModule legacy = eventSystem.GetComponent<StandaloneInputModule>();
            if (legacy != null) legacy.enabled = false;
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }
        GameObject root = new GameObject("MythicPauseOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 2000;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        pausePage = Panel(root.transform, "PausePage", Night, Vector2.zero, Vector2.one);
        Panel(pausePage.transform, "StoneCard", Stone, new Vector2(.27f, .13f), new Vector2(.73f, .88f));
        Label(pausePage.transform, "DIVINE INTERMISSION", 58, new Vector2(.30f, .68f), new Vector2(.70f, .80f), Gold);
        Label(pausePage.transform, "Press ESC to resume", 22, new Vector2(.33f, .60f), new Vector2(.67f, .66f), Ivory);
        MakeButton(pausePage.transform, "RESUME", new Vector2(.39f, .50f), new Vector2(.61f, .57f), Resume);
        MakeButton(pausePage.transform, "SETTINGS", new Vector2(.39f, .41f), new Vector2(.61f, .48f), OpenSettingsPage);
        MakeButton(pausePage.transform, "CURRENT ARTIFACTS", new Vector2(.36f, .32f), new Vector2(.64f, .39f), OpenArtifactsPage);
        MakeButton(pausePage.transform, "RETRY LEVEL", new Vector2(.39f, .23f), new Vector2(.61f, .30f), Restart);
        MakeButton(pausePage.transform, "MAIN MENU", new Vector2(.39f, .14f), new Vector2(.61f, .21f), ReturnToMenu);
        settingsPage = Panel(root.transform, "SettingsPage", Night, Vector2.zero, Vector2.one);
        Panel(settingsPage.transform, "SettingsCard", Stone, new Vector2(.23f, .13f), new Vector2(.77f, .88f));
        Label(settingsPage.transform, "DIVINE SETTINGS", 56, new Vector2(.28f, .73f), new Vector2(.72f, .84f), Gold);
        masterSlider = MakeSlider(settingsPage.transform, "MASTER", .65f, 0);
        musicSlider = MakeSlider(settingsPage.transform, "MUSIC", .56f, 1);
        effectsSlider = MakeSlider(settingsPage.transform, "EFFECTS", .47f, 2);
        Label(settingsPage.transform, "FULLSCREEN", 25, new Vector2(.33f, .35f), new Vector2(.51f, .40f), Ivory);
        GameObject toggleObj = Panel(settingsPage.transform, "FullscreenToggle", Stone, new Vector2(.54f, .355f), new Vector2(.57f, .40f));
        fullscreenToggle = toggleObj.AddComponent<Toggle>();
        Image check = Panel(toggleObj.transform, "Check", Gold, new Vector2(.2f, .2f), new Vector2(.8f, .8f)).GetComponent<Image>();
        fullscreenToggle.targetGraphic = toggleObj.GetComponent<Image>(); fullscreenToggle.graphic = check;
        fullscreenToggle.onValueChanged.AddListener(value => { MythicHubSave.Data.fullscreen = value; ApplySettings(); MythicHubSave.Save(); });
        qualityLabel = Label(settingsPage.transform, "GRAPHICS", 24, new Vector2(.36f, .245f), new Vector2(.64f, .31f), Ivory);
        MakeButton(settingsPage.transform, "<", new Vector2(.30f, .25f), new Vector2(.35f, .31f), () => ChangeQuality(-1));
        MakeButton(settingsPage.transform, ">", new Vector2(.65f, .25f), new Vector2(.70f, .31f), () => ChangeQuality(1));
        MakeButton(settingsPage.transform, "BACK", new Vector2(.28f, .155f), new Vector2(.47f, .22f), OpenPausePage);
        MakeButton(settingsPage.transform, "VIEW ARTIFACTS", new Vector2(.52f, .155f), new Vector2(.73f, .22f), OpenArtifactsPage);
        artifactsPage = Panel(root.transform, "ArtifactsPage", Night, Vector2.zero, Vector2.one);
        Panel(artifactsPage.transform, "RelicCard", Stone, new Vector2(.17f, .06f), new Vector2(.83f, .94f));
        Label(artifactsPage.transform, "YOUR DIVINE RELICS", 50, new Vector2(.26f, .84f), new Vector2(.74f, .92f), Gold);
        Label(artifactsPage.transform, "READ ONLY DURING A TRIAL. EQUIP RELICS BEFORE PLAYING.", 19,
            new Vector2(.24f, .775f), new Vector2(.76f, .82f), Ivory);
        for (int i = 0; i < 5; i++)
            equippedArtifactLabels[i] = Label(artifactsPage.transform, "SLOT " + (i + 1) + "    EMPTY", 20,
                new Vector2(.22f, .67f - i * .105f), new Vector2(.78f, .76f - i * .105f), Ivory);
        artifactsSummary = Label(artifactsPage.transform, "STAT TOTALS", 20,
            new Vector2(.25f, .12f), new Vector2(.75f, .31f), Gold);
        MakeButton(artifactsPage.transform, "BACK", new Vector2(.41f, .065f), new Vector2(.59f, .115f), CloseArtifactsPage);
        pausePage.SetActive(false); settingsPage.SetActive(false); artifactsPage.SetActive(false); root.SetActive(false);
    }
    private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
    {
        GameObject go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)go.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        return r;
    }
    private static GameObject Panel(Transform parent, string name, Color color, Vector2 min, Vector2 max)
    {
        var rt = Rect(parent, name, min, max); Image bg = rt.gameObject.AddComponent<Image>(); bg.color = color; return rt.gameObject;
    }
    private static TextMeshProUGUI Label(Transform parent, string txt, float size, Vector2 min, Vector2 max, Color color)
    {
        var rt = Rect(parent, "Text_" + txt, min, max);
        TextMeshProUGUI label = rt.gameObject.AddComponent<TextMeshProUGUI>(); label.text = txt; label.fontSize = size;
        label.color = color; label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false; return label;
    }
    private static void MakeButton(Transform parent, string label, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
    {
        var go = Panel(parent, "Button_" + label, Stone, min, max); Button b = go.AddComponent<Button>();
        ColorBlock color = b.colors; color.highlightedColor = new Color(.7f, .65f, .55f, 1); b.colors = color;
        Label(go.transform, label, 26, Vector2.zero, Vector2.one, Ivory); b.onClick.AddListener(action);
    }
    private Slider MakeSlider(Transform parent, string name, float y, int channel)
    {
        Label(parent, name, 23, new Vector2(.29f, y), new Vector2(.46f, y + .055f), Ivory);
        GameObject go = Panel(parent, "Slider_" + name, Stone, new Vector2(.48f, y + .015f), new Vector2(.68f, y + .055f));
        Slider s = go.AddComponent<Slider>(); s.minValue = 0; s.maxValue = 1; s.value = .8f;
        var fill = Panel(go.transform, "Fill", Gold, new Vector2(0, .18f), new Vector2(1, .82f)); s.fillRect = fill.GetComponent<RectTransform>();
        var handle = Panel(go.transform, "Handle", Ivory, new Vector2(.46f, -.12f), new Vector2(.54f, 1.12f)); s.handleRect = handle.GetComponent<RectTransform>();
        s.targetGraphic = handle.GetComponent<Image>(); s.onValueChanged.AddListener(value => SetVolume(channel, value)); return s;
    }
}
