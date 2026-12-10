using System;
using System.Collections.Generic;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class MythicHubUI : MonoBehaviour
{
    [Header("Game data")]
    public MythicHubCatalog catalog;
    [Header("Screen roots")]
    public GameObject mainPanel, levelPanel, previewPanel, settingsPanel, codexPanel, shopPanel, storyPanel, resultsPanel;
    [Header("Main navigation buttons")]
    public Button continueButton, levelSelectButton, codexButton, shopButton, settingsButton, quitButton;
    [Header("Back / tab / action buttons")]
    public Button levelBackButton, previewBackButton, settingsBackButton, codexBackButton, shopBackButton, resultBackButton;
    public Button previewStoryTabButton, previewThemisTabButton, previewPlayButton;
    public Button codexElementsButton, codexFusionButton, codexObjectsButton, storyContinueButton;
    [Header("Dynamic lists")]
    public Transform levelList, themisList, codexList, shopList;
    [Header("God preview")]
    public Image godPortrait;
    public TMP_Text portraitHint;
    public TMP_Text previewChapterTitle, previewGodName, previewStory, previewElements, previewWrath, previewLockNotice;
    public GameObject previewStoryTab, previewThemisTab;
    [Header("Codex and shop")]
    public TMP_Text codexTitle, shopBalance;
    public Image tychePortrait;
    public TMP_Text tychePortraitHint;
    [Header("Story / results")]
    public TMP_Text storyHeading, storyBody, resultsHeading, resultsBody;
    [Header("V2: Preview artifact loadout tab")]
    public Button previewArtifactTabButton, previewVisitShopButton;
    public GameObject previewArtifactsTab;
    public Transform artifactLoadoutList;
    public TMP_Text loadoutSummary;
    [Header("V2: Tyche's wheel")]
    public Button shopCosmeticsTabButton, shopArtifactsTabButton, spinWheelButton;
    public GameObject shopCosmeticsTab, shopArtifactsTab;
    public Transform artifactWheelList;
    public RectTransform wheelDisc;
    public TMP_Text wheelResultText, wheelOddsText, wheelSpinCostText;
    [Header("V2: Distinct results")]
    public GameObject victoryResultsPanel, defeatResultsPanel;
    public TMP_Text victoryStatsText, victoryRewardsText, victoryChallengeText;
    public TMP_Text defeatStatsText, defeatRewardsText, defeatChallengeText, defeatReasonText;
    public Button victoryRetryButton, defeatRetryButton, victoryNextButton;
    [Header("Settings")]
    public AudioMixer audioMixer;
    public string masterMixerParameter = "MasterVol", musicMixerParameter = "MusicVol", sfxMixerParameter = "SFXVol";
    public Slider masterSlider, musicSlider, sfxSlider;
    public Toggle fullscreenToggle;
    public TMP_Text qualityText;
    public Button qualityDownButton, qualityUpButton;

    readonly List<GameObject> allPanels = new List<GameObject>();
    Action afterStory;
    int selectedChapter = 1;
    CodexEntryType shownCodex = CodexEntryType.Element;
    GameObject settingsReturnPanel;
    bool spinningWheel;
    int previewTabIndex;
    bool showingArtifactsShop;

    void Awake()
    {
        allPanels.AddRange(new[] { mainPanel, levelPanel, previewPanel, settingsPanel, codexPanel, shopPanel, storyPanel, resultsPanel });
        Bind(continueButton, ContinueGame);
        Bind(levelSelectButton, OpenLevels);
        Bind(codexButton, () => OpenCodex(CodexEntryType.Element));
        Bind(shopButton, OpenShop);
        Bind(settingsButton, OpenSettings);
        Bind(quitButton, QuitGame);
        Bind(levelBackButton, ShowMain);
        Bind(previewBackButton, OpenLevels);
        Bind(settingsBackButton, CloseSettings);
        Bind(codexBackButton, ShowMain);
        Bind(shopBackButton, ShowMain);
        Bind(resultBackButton, OpenLevels);
        Bind(previewStoryTabButton, () => SwitchPreviewTab(0));
        Bind(previewArtifactTabButton, () => SwitchPreviewTab(1));
        Bind(previewVisitShopButton, OpenShop);
        Bind(previewThemisTabButton, () => SwitchPreviewTab(2));
        Bind(shopCosmeticsTabButton, () => SetShopTab(false));
        Bind(shopArtifactsTabButton, () => SetShopTab(true));
        Bind(spinWheelButton, SpinWheel);
        Bind(victoryRetryButton, RetryLastLevel);
        Bind(defeatRetryButton, RetryLastLevel);
        Bind(victoryNextButton, ContinueAfterVictory);
        Bind(previewPlayButton, PlaySelected);
        Bind(codexElementsButton, () => OpenCodex(CodexEntryType.Element));
        Bind(codexFusionButton, () => OpenCodex(CodexEntryType.Fusion));
        Bind(codexObjectsButton, () => OpenCodex(CodexEntryType.ObjectSource));
        Bind(storyContinueButton, ContinueStory);
        Bind(qualityDownButton, () => ChangeQuality(-1));
        Bind(qualityUpButton, () => ChangeQuality(+1));
        if (masterSlider != null) masterSlider.onValueChanged.AddListener(ChangeMaster);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(ChangeMusic);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(ChangeSFX);
        if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(ChangeFullscreen);
        BindV3Controls();
        BindV4Controls();
    }
    static void Bind(Button button, UnityAction listener) { if (button != null) button.onClick.AddListener(listener); }
    void Start()
    {
        Time.timeScale = 1f;
        if (audioMixer == null && catalog != null) audioMixer = catalog.sharedAudioMixer;
        ApplySavedSettings();
        MythicHubSave.MigrateLegacyArtifacts(catalog);
        if (MythicHubSession.showResults && MythicHubSession.lastResult != null)
        {
            if (MythicHubSession.showEpilogue && catalog != null)
                ShowStory("THE LAST DIVINE TRIAL", catalog.epilogue, () => {
                    MythicHubSave.Data.epilogueSeen = true;
                    MythicHubSave.Save();
                    MythicHubSession.showEpilogue = false;
                    OpenResults();
                });
            else OpenResults();
        }
        else ShowMain();
    }
    void Show(GameObject active)
    {
        foreach (GameObject panel in allPanels) if (panel != null) panel.SetActive(panel == active);
    }
    public void ShowMain() { Show(mainPanel); }
    public void ContinueGame() { OpenPreview(Mathf.Clamp(MythicHubSave.Data.unlockedChapter, 1, 10)); }
    public void OpenLevels()
    {
        Show(levelPanel);
        Clear(levelList);
        if (catalog == null) return;
        for (int i = 1; i <= 10; i++)
        {
            MythicLevelDefinition level = catalog.Level(i);
            if (level == null) continue;
            int chapter = i;
            bool open = MythicHubSave.ChapterUnlocked(i);
            string label = (open ? (MythicHubSave.HasCleared(i) ? "✓  " : "◈  ") : "🔒  ") +
                           "CHAPTER " + i + "\n" + level.chapterTitle + "\n" + level.godName;
            MakeListButton(levelList, label, () => OpenPreview(chapter), open);
        }
    }
    public void OpenPreview(int chapter)
    {
        MythicLevelDefinition level = catalog != null ? catalog.Level(chapter) : null;
        if (level == null) return;
        if (selectedChapter != chapter) MythicHubSession.acceptedRuleIds.Clear();
        selectedChapter = chapter;
        MythicHubSession.selectedChapter = chapter;
        Show(previewPanel);
        if (previewChapterTitle != null) previewChapterTitle.text = "CHAPTER " + chapter + "  •  " + level.chapterTitle.ToUpperInvariant();
        if (previewGodName != null) previewGodName.text = level.godName;
        if (previewStory != null) previewStory.text = level.story;
        if (previewWrath != null) previewWrath.text = level.godsWrath;
        ApplyPreviewPortrait(false);
        if (previewElements != null)
        {
            List<string> names = new List<string>();
            if (level.availableElements != null) foreach (var el in level.availableElements) if (el != null) names.Add(el.id.ToString());
            previewElements.text = names.Count > 0 ? string.Join("   •   ", names) : "Set available ElementData in the catalog";
        }
        bool unlocked = MythicHubSave.ChapterUnlocked(chapter);
        if (previewPlayButton != null) previewPlayButton.interactable = unlocked;
        if (previewLockNotice != null) previewLockNotice.text = unlocked ? "" : "LOCKED • Complete Chapter " + (chapter - 1) + " first.";
        SwitchPreviewTab(0);
    }
    void SwitchPreviewTab(int tab)
    {
        previewTabIndex = tab;
        if (previewStoryTab != null) previewStoryTab.SetActive(tab == 0);
        if (previewArtifactsTab != null) previewArtifactsTab.SetActive(tab == 1);
        if (previewThemisTab != null) previewThemisTab.SetActive(tab == 2);
        ApplyPreviewPortrait(tab == 2);
        if (tab == 1) { DrawLoadout(); return; }
        if (tab != 2) return;
        Clear(themisList);
        var level = catalog != null ? catalog.Level(selectedChapter) : null;
        if (level == null || level.rules == null) return;
        foreach (var rule in level.rules)
        {
            if (rule == null) continue;
            ThemisRuleDefinition capture = rule;
            bool selected = MythicHubSession.acceptedRuleIds.Contains(capture.id);
            string label = (selected ? "[ ACCEPTED ] " : "[ OPTIONAL ] ") + capture.title + "\n" + capture.description +
                "\n+" + capture.bonusObols + " obols on success   •   -" + capture.failurePenaltyObols + " if broken";
            MakeListButton(themisList, label, () => {
                if (MythicHubSession.acceptedRuleIds.Contains(capture.id)) MythicHubSession.acceptedRuleIds.Remove(capture.id);
                else MythicHubSession.acceptedRuleIds.Add(capture.id);
                SwitchPreviewTab(2);
            }, true);
        }
    }
    void DrawLoadout()
    {
        DrawV3Loadout();
    }
    void ApplyPreviewPortrait(bool rulesTab)
    {
        var level = catalog != null ? catalog.Level(selectedChapter) : null;
        Sprite portrait = rulesTab ? (catalog != null ? catalog.themisPortrait : null) : (level != null ? level.godPortrait : null);
        if (godPortrait != null) { godPortrait.sprite = portrait; godPortrait.color = portrait == null ? new Color(.23f, .25f, .3f, 1) : Color.white; }
        if (portraitHint != null) { portraitHint.gameObject.SetActive(portrait == null); portraitHint.text = rulesTab ? "THEMIS\nASSIGN PORTRAIT IN CATALOG" : "GOD PORTRAIT\nASSIGN SPRITE IN CATALOG"; }
        if (previewGodName != null) previewGodName.text = rulesTab ? "THEMIS • DIVINE LAW" : (level != null ? level.godName : "");
    }
    void PlaySelected()
    {
        if (!MythicHubSave.ChapterUnlocked(selectedChapter) || catalog == null) return;
        if (!MythicHubSave.Data.prologueSeen)
        {
            ShowStory("BEFORE THE GODS", catalog.prologue, () => {
                MythicHubSave.Data.prologueSeen = true;
                MythicHubSave.Save();
                LoadSelected();
            });
        }
        else LoadSelected();
    }
    void LoadSelected()
    {
        MythicLevelDefinition level = catalog.Level(selectedChapter);
        if (level == null || string.IsNullOrWhiteSpace(level.sceneName)) return;
        MythicHubSession.selectedChapter = selectedChapter;
        Time.timeScale = 1f;
        SceneManager.LoadScene(level.sceneName);
    }
    void ShowStory(string heading, string body, Action next)
    {
        afterStory = next;
        Show(storyPanel);
        if (storyHeading != null) storyHeading.text = heading;
        if (storyBody != null) storyBody.text = body;
    }
    void ContinueStory() { Action next = afterStory; afterStory = null; if (next != null) next(); else ShowMain(); }
    void OpenResults()
    {
        Show(resultsPanel);
        MythicRunResult r = MythicHubSession.lastResult;
        if (r == null) return;
        MythicHubSession.showResults = false;
        if (victoryResultsPanel != null) victoryResultsPanel.SetActive(r.victory);
        if (defeatResultsPanel != null) defeatResultsPanel.SetActive(!r.victory);
        string minutes = Mathf.FloorToInt(r.durationSeconds / 60f).ToString("00") + ":" + Mathf.FloorToInt(r.durationSeconds % 60f).ToString("00");
        int net = r.collectedObols + r.clearReward + r.challengeBonus - r.challengePenalty;
        string stats = "TIME IN TRIAL\n" + minutes + "\n\nVOIDS DEFEATED\n" + r.defeatedVoids +
                       "\n\nELEMENT SHIFTS\n" + r.transformations + "\n\nSOURCES DEPLETED\n" + r.depletedSources;
        string rewards = "PICKED UP     +" + r.collectedObols + "\nCLEAR REWARD     +" + r.clearReward +
                         "\nTHEMIS BONUS     +" + r.challengeBonus + "\nPENALTIES     -" + r.challengePenalty +
                         "\n\nNET GAIN     " + (net >= 0 ? "+" : "") + net +
                         "\nTOTAL OBOLS     " + MythicHubSave.Data.obols;
        if (r.victory)
        {
            if (victoryStatsText != null) victoryStatsText.text = stats;
            if (victoryRewardsText != null) victoryRewardsText.text = rewards;
            if (victoryChallengeText != null) victoryChallengeText.text = "THEMIS'S VERDICT\n" + r.challengeSummary;
            if (victoryNextButton != null) victoryNextButton.interactable = r.chapter < 10 && MythicHubSave.ChapterUnlocked(r.chapter + 1);
        }
        else
        {
            if (defeatReasonText != null)
                defeatReasonText.text = string.IsNullOrWhiteSpace(r.defeatReason)
                    ? "The trial is lost. Your next attempt can begin immediately."
                    : "CAUSE OF DEFEAT: " + r.defeatReason;
            if (defeatStatsText != null) defeatStatsText.text = stats;
            if (defeatRewardsText != null) defeatRewardsText.text = "OBOLS RECOVERED     +" + r.collectedObols +
                "\nBALANCE     " + MythicHubSave.Data.obols + "\n\nTry again or change your artifact loadout.";
            if (defeatChallengeText != null) defeatChallengeText.text = "THEMIS'S VERDICT\n" + r.challengeSummary;
        }
        // Legacy text fields remain optional in older scenes.
        if (resultsHeading != null) resultsHeading.text = r.victory ? "TRIAL CONQUERED" : "THE TRIAL ENDURES";
        if (resultsBody != null) resultsBody.text = stats + "\n\n" + rewards + "\n\n" + r.challengeSummary;
    }
    public void RetryLastLevel()
    {
        var last = MythicHubSession.lastResult;
        if (last == null || catalog == null) { OpenLevels(); return; }
        MythicLevelDefinition level = catalog.Level(last.chapter);
        if (level == null || !MythicHubSave.ChapterUnlocked(last.chapter)) { OpenLevels(); return; }
        MythicHubSession.selectedChapter = last.chapter;
        MythicHubSession.acceptedRuleIds = new List<string>(MythicHubSession.lastAcceptedRuleIds);
        MythicHubSession.showResults = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(level.sceneName);
    }
    public void ContinueAfterVictory()
    {
        var last = MythicHubSession.lastResult;
        if (last == null) { OpenLevels(); return; }
        OpenPreview(Mathf.Min(10, last.chapter + 1));
    }
    public void OpenCodex(CodexEntryType type)
    {
        shownCodex = type;
        if (codexSearchInput != null) codexSearchInput.SetTextWithoutNotify("");
        codexFilterIndex = 0;
        RenderV4Codex();
    }
    public void OpenShop()
    {
        Show(shopPanel);
        if (tychePortrait != null && catalog != null) { tychePortrait.sprite = catalog.tychePortrait; tychePortrait.color = catalog.tychePortrait == null ? new Color(.23f, .25f, .3f, 1) : Color.white; }
        if (tychePortraitHint != null) tychePortraitHint.gameObject.SetActive(catalog == null || catalog.tychePortrait == null);
        RefreshShopBalance();
        SetShopTab(showingArtifactsShop);
    }
    void RefreshShopBalance()
    {
        if (shopBalance != null) shopBalance.text = "YOUR OBOLS   " + MythicHubSave.Data.obols;
    }
    void SetShopTab(bool artifacts)
    {
        showingArtifactsShop = artifacts;
        if (shopCosmeticsTab != null) shopCosmeticsTab.SetActive(!artifacts);
        if (shopArtifactsTab != null) shopArtifactsTab.SetActive(artifacts);
        if (artifacts) ShowV3TycheMode(showingDirectMarket);
        else RefreshCosmeticShop();
    }
    void RefreshCosmeticShop()
    {
        Clear(shopList);
        if (catalog == null || catalog.shopItems == null) return;
        foreach (var item in catalog.shopItems)
        {
            if (item == null) continue;
            TycheShopItem capture = item;
            bool owned = MythicHubSave.Owns(item.id);
            bool equipped = MythicHubSave.Equipped(item.slot) == item.id;
            string state = equipped ? "EQUIPPED / UNEQUIP" : owned ? "EQUIP" : item.priceObols + " OBOLS";
            MakeListButton(shopList, item.displayName + "   •   " + state + "\n" + item.description, () => {
                if (MythicHubSave.Owns(capture.id)) MythicHubSave.ToggleCosmetic(capture);
                else MythicHubSave.Purchase(capture);
                RefreshShopBalance(); RefreshCosmeticShop();
            }, true);
        }
    }
    void RefreshArtifactWheel()
    {
        RefreshV3Wheel();
    }
    void SpinWheel()
    {
        SpinV3Wheel();
    }
    IEnumerator AnimateWheel(MythicArtifactDefinition prize)
    {
        spinningWheel = true;
        if (spinWheelButton != null) spinWheelButton.interactable = false;
        if (wheelResultText != null) wheelResultText.text = "TYCHE TURNS THE WHEEL...";
        float elapsed = 0f; const float duration = 2.3f;
        float initial = wheelDisc != null ? wheelDisc.localEulerAngles.z : 0f;
        float finish = initial - 1440f - UnityEngine.Random.Range(30f, 320f);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            if (wheelDisc != null) wheelDisc.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(initial, finish, eased));
            yield return null;
        }
        if (wheelResultText != null) wheelResultText.text = "FORTUNE GRANTS: " + prize.displayName + "\n" + prize.StatLabel +
            "\nEquip this relic in the ARTIFACTS tab before your next trial.";
        spinningWheel = false;
        RefreshArtifactWheel();
    }
    public void OpenSettings()
    {
        settingsReturnPanel = CurrentActivePanel();
        Show(settingsPanel);
        var s = MythicHubSave.Data;
        if (masterSlider != null) masterSlider.SetValueWithoutNotify(s.masterVolume);
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(s.musicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(s.sfxVolume);
        if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(s.fullscreen);
        UpdateQualityLabel();
    }
    GameObject CurrentActivePanel()
    {
        foreach (GameObject panel in allPanels)
            if (panel != null && panel.activeSelf) return panel;
        return mainPanel;
    }
    public void CloseSettings() { Show(settingsReturnPanel != null ? settingsReturnPanel : mainPanel); settingsReturnPanel = null; }
    void ChangeMaster(float v) { MythicHubSave.Data.masterVolume = v; ApplySavedSettings(); MythicHubSave.Save(); }
    void ChangeMusic(float v) { MythicHubSave.Data.musicVolume = v; ApplySavedSettings(); MythicHubSave.Save(); }
    void ChangeSFX(float v) { MythicHubSave.Data.sfxVolume = v; ApplySavedSettings(); MythicHubSave.Save(); }
    void ChangeFullscreen(bool value) { MythicHubSave.Data.fullscreen = value; Screen.fullScreen = value; MythicHubSave.Save(); }
    void ChangeQuality(int delta)
    {
        int quality = QualitySettings.GetQualityLevel() + delta;
        quality = Mathf.Clamp(quality, 0, QualitySettings.names.Length - 1);
        QualitySettings.SetQualityLevel(quality, true);
        MythicHubSave.Data.qualityLevel = quality;
        MythicHubSave.Save();
        UpdateQualityLabel();
    }
    void UpdateQualityLabel() { if (qualityText != null) qualityText.text = "QUALITY: " + QualitySettings.names[QualitySettings.GetQualityLevel()]; }
    void ApplySavedSettings()
    {
        var s = MythicHubSave.Data;
        Screen.fullScreen = s.fullscreen;
        if (s.qualityLevel >= 0 && s.qualityLevel < QualitySettings.names.Length)
            QualitySettings.SetQualityLevel(s.qualityLevel, false);
        if (audioMixer == null) AudioListener.volume = Mathf.Clamp01(s.masterVolume);
        else
        {
            MixerVolume(masterMixerParameter, s.masterVolume);
            MixerVolume(musicMixerParameter, s.musicVolume);
            MixerVolume(sfxMixerParameter, s.sfxVolume);
        }
    }
    void MixerVolume(string param, float volume)
    {
        if (audioMixer != null && !string.IsNullOrWhiteSpace(param))
            audioMixer.SetFloat(param, volume < 0.001f ? -80f : Mathf.Log10(Mathf.Max(.001f, volume)) * 20f);
    }
    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    static void Clear(Transform root)
    {
        if (root == null) return;
        for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
    }
    static void MakeListButton(Transform parent, string label, UnityAction action, bool clickable)
    {
        if (parent == null) return;
        GameObject item = new GameObject("Entry", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        item.transform.SetParent(parent, false);
        Image bg = item.GetComponent<Image>(); bg.color = new Color(.16f, .19f, .24f, .97f);
        Button button = item.GetComponent<Button>(); button.interactable = clickable;
        if (action != null) button.onClick.AddListener(action);
        else button.interactable = false;
        LayoutElement size = item.GetComponent<LayoutElement>(); size.preferredHeight = label.Length > 115 ? 162f : 119f;
        GameObject textObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(item.transform, false);
        RectTransform rect = (RectTransform)textObj.transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(18f, 8f); rect.offsetMax = new Vector2(-16f, -7f);
        TextMeshProUGUI txt = textObj.GetComponent<TextMeshProUGUI>();
        txt.text = label; txt.fontSize = 23f; txt.color = new Color(.96f, .92f, .83f);
        txt.alignment = TextAlignmentOptions.Left; txt.textWrappingMode = TextWrappingModes.Normal; txt.overflowMode = TextOverflowModes.Ellipsis;
        txt.raycastTarget = false;
    }
}
