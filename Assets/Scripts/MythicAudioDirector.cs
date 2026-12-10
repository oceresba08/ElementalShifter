using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Created automatically when a MythicAudioCatalog is in Resources.
// Does not replace combat, pickup, save, or pause scripts.
[DisallowMultipleComponent]
public class MythicAudioDirector : MonoBehaviour
{
    public static MythicAudioDirector Instance { get; private set; }
    private MythicAudioCatalog catalog;
    private AudioSource music, nextMusic, ambience, effects;
    private MythicLevelSoundscape soundscape;
    private PlayerCombat combat;
    private PlayerElements elements;
    private PlayerDurability health;
    private MythicHubRunTracker tracker;
    private ForestWrathDirector forest;
    private EnvironmentWrathDirector environment;
    private ErisVictoryDirector eris;
    private int previousObols, chapter = -1;
    private bool wrath, ended, fading;
    private float fade, nextBind, nextVolume;
    private float musicSetting = 1f, effectsSetting = 1f;
    private Scene activeScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var asset = Resources.Load<MythicAudioCatalog>("MythicAudioCatalog");
        if (asset == null) return;
        var root = new GameObject("MythicAudioDirector (Runtime)");
        var director = root.AddComponent<MythicAudioDirector>();
        director.Initialize(asset);
    }

    void Initialize(MythicAudioCatalog asset)
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        catalog = asset;
        DontDestroyOnLoad(gameObject);
        music = MakeSource(true, true);
        nextMusic = MakeSource(true, true);
        ambience = MakeSource(true, true);
        effects = MakeSource(false, true);
        SceneManager.activeSceneChanged += SceneChanged;
        ChangeScene(SceneManager.GetActiveScene());
    }

    AudioSource MakeSource(bool looping, bool ignorePause)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = looping;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = ignorePause;
        source.volume = 0f;
        return source;
    }

    void SceneChanged(Scene oldScene, Scene newScene) => ChangeScene(newScene);

    void ChangeScene(Scene scene)
    {
        Unbind();
        effects.Stop();
        activeScene = scene;
        wrath = ended = false;
        previousObols = 0;
        nextBind = nextVolume = 0f;
        chapter = ChapterFromName(scene.name);
        SelectSoundscape();
        Bind();
        ApplySettings();
    }

    static int ChapterFromName(string sceneName)
    {
        if (sceneName.IndexOf("MainMenu", StringComparison.OrdinalIgnoreCase) >= 0 ||
            sceneName.IndexOf("Hub", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
        if (!sceneName.StartsWith("Level", StringComparison.OrdinalIgnoreCase)) return -1;
        int start = 5, end = start;
        while (end < sceneName.Length && char.IsDigit(sceneName[end])) end++;
        return int.TryParse(sceneName.Substring(start, end - start), out int n) && n >= 1 && n <= 10 ? n : -1;
    }

    T FindInScene<T>() where T : MonoBehaviour
    {
        foreach (var item in FindObjectsByType<T>(FindObjectsSortMode.None))
            if (item != null && item.isActiveAndEnabled && item.gameObject.scene == activeScene) return item;
        return null;
    }

    void SelectSoundscape()
    {
        soundscape = catalog.ForChapter(chapter);
        ChangeMusic(soundscape != null ? soundscape.music : null);
        SetLoop(ambience, soundscape != null ? soundscape.ambience : null);
        if (catalog.logEvents) Debug.Log("[AUDIO] " + activeScene.name + " -> chapter " + chapter, this);
    }

    void Bind()
    {
        if (tracker == null)
        {
            tracker = FindInScene<MythicHubRunTracker>();
            if (tracker != null)
            {
                previousObols = tracker.CollectedThisRun;
                if (tracker.chapter >= 1 && tracker.chapter <= 10 && chapter < 1)
                { chapter = tracker.chapter; SelectSoundscape(); }
            }
        }
        if (chapter < 1) return;
        if (combat == null)
        {
            combat = FindInScene<PlayerCombat>();
            if (combat != null) combat.AttackFeedback += OnAttack;
        }
        if (elements == null)
        {
            elements = FindInScene<PlayerElements>();
            if (elements != null) elements.ElementChanged += OnElement;
        }
        if (health == null)
        {
            health = FindInScene<PlayerDurability>();
            if (health != null) health.PlayerDefeated += OnPlayerDefeated;
        }
        if (forest == null)
        {
            forest = FindInScene<ForestWrathDirector>();
            if (forest != null) { forest.WrathBegan += BeginWrath; forest.GameWon += OnVictory; forest.GameLost += OnDefeat; }
        }
        if (environment == null)
        {
            environment = FindInScene<EnvironmentWrathDirector>();
            if (environment != null) { environment.GameWon += OnVictory; environment.GameLost += OnDefeat; }
        }
        if (eris == null)
        {
            eris = FindInScene<ErisVictoryDirector>();
            if (eris != null && eris.onVictory != null) eris.onVictory.AddListener(OnVictory);
        }
    }

    void Unbind()
    {
        if (combat != null) combat.AttackFeedback -= OnAttack;
        if (elements != null) elements.ElementChanged -= OnElement;
        if (health != null) health.PlayerDefeated -= OnPlayerDefeated;
        if (forest != null) { forest.WrathBegan -= BeginWrath; forest.GameWon -= OnVictory; forest.GameLost -= OnDefeat; }
        if (environment != null) { environment.GameWon -= OnVictory; environment.GameLost -= OnDefeat; }
        if (eris != null && eris.onVictory != null) eris.onVictory.RemoveListener(OnVictory);
        combat = null; elements = null; health = null; tracker = null; forest = null; environment = null; eris = null;
    }

    void Update()
    {
        if (catalog == null) return;
        if (Time.unscaledTime >= nextBind)
        { nextBind = Time.unscaledTime + .5f; Bind(); }
        if (Time.unscaledTime >= nextVolume)
        { nextVolume = Time.unscaledTime + .15f; ApplySettings(); }
        if (tracker != null)
        {
            int count = tracker.CollectedThisRun;
            if (count > previousObols) Play(catalog.obol, catalog.obolVolume, "obol");
            previousObols = count;
        }
        if (!wrath && !ended && environment != null && environment.WrathActive) BeginWrath();
        if (fading)
        {
            fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / Mathf.Max(.05f, catalog.musicFadeSeconds));
            if (fade >= 1f)
            {
                music.Stop();
                var old = music; music = nextMusic; nextMusic = old;
                nextMusic.clip = null;
                fading = false;
            }
        }
        RefreshVolumes();
    }

    void ApplySettings()
    {
        var settings = MythicHubSave.Data;
        AudioListener.volume = Mathf.Clamp01(settings.masterVolume);
        musicSetting = Mathf.Clamp01(settings.musicVolume);
        effectsSetting = Mathf.Clamp01(settings.sfxVolume);
        RefreshVolumes();
    }

    void RefreshVolumes()
    {
        float mv = (soundscape != null ? soundscape.musicVolume : 0f) * musicSetting * (ended ? .2f : 1f);
        music.volume = mv * (fading ? 1f - fade : 1f);
        nextMusic.volume = fading ? mv * fade : 0f;
        ambience.volume = (soundscape != null ? soundscape.ambienceVolume : 0f) * effectsSetting * (ended ? .3f : 1f);
        effects.volume = Mathf.Clamp01(catalog.effectsVolume) * effectsSetting;
    }

    static void SetLoop(AudioSource source, AudioClip clip)
    {
        if (source.clip == clip && (clip == null || source.isPlaying)) return;
        source.Stop(); source.clip = clip;
        if (clip != null) source.Play();
    }

    void ChangeMusic(AudioClip clip)
    {
        if (fading && nextMusic.clip == clip) return;
        if (!fading && music.clip == clip) return;
        if (fading)
        {
            // Keep the louder track if a scene changes during a crossfade.
            if (fade >= .5f) { var old = music; music = nextMusic; nextMusic = old; }
            nextMusic.Stop(); nextMusic.clip = null;
        }
        if (music.clip == clip) { fading = false; return; }
        SetLoop(nextMusic, clip);
        fade = 0f; fading = true;
        RefreshVolumes();
    }

    void Play(AudioClip[] clips, float gain, string label)
    {
        if (clips == null || clips.Length == 0 || effects == null) return;
        int start = UnityEngine.Random.Range(0, clips.Length);
        for (int i = 0; i < clips.Length; i++)
        {
            var clip = clips[(start + i) % clips.Length];
            if (clip == null) continue;
            effects.PlayOneShot(clip, Mathf.Clamp01(gain));
            if (catalog.logEvents) Debug.Log("[AUDIO] " + label + ": " + clip.name, this);
            return;
        }
    }

    void OnAttack(string message)
    {
        if (ended || string.IsNullOrEmpty(message)) return;
        string text = message.Trim().ToUpperInvariant();
        if (text == "CHARGING!") return; // one sound on actual launch
        if (text.Contains("CURVE SPIN")) Play(catalog.spin, catalog.attackVolume, "spin");
        else if (text.Contains("HEAVY CHARGE")) Play(catalog.charge, catalog.attackVolume, "charge");
        else if (text == "SLAM!") Play(catalog.slamLaunch, catalog.attackVolume, "slam launch");
        else if (text.Contains("SMASH")) Play(catalog.slamImpact, catalog.attackVolume, "slam impact");
        else if (elements != null && elements.Current != null &&
                 string.Equals(text, elements.Current.ultimateName, StringComparison.OrdinalIgnoreCase)) PlayUltimate();
        else PlaySkill();
    }

    void OnElement(ElementData element) { if (!ended && element != null) Play(catalog.transformElement, 1f, "element change"); }
    public void PlaySkill() { if (!ended) Play(catalog.skill, catalog.attackVolume, "skill"); }
    public void PlayUltimate() { if (!ended) Play(catalog.ultimate, catalog.attackVolume, "ultimate"); }
    public void PlayUIClick() => Play(catalog.uiClick, 1f, "UI click");
    public void BeginWrath()
    {
        if (wrath || ended) return;
        wrath = true;
        Play(catalog.wrathStinger, 1f, "wrath");
        if (soundscape != null && soundscape.wrathMusic != null) ChangeMusic(soundscape.wrathMusic);
    }
    public void OnVictory()
    {
        if (ended) return;
        ended = true; Play(catalog.victory, 1f, "victory");
    }
    void OnPlayerDefeated() => OnDefeat("");
    public void OnDefeat(string reason)
    {
        if (ended) return;
        ended = true; Play(catalog.defeat, 1f, "defeat");
    }

    // Optional direct hooks for separate ability controllers or custom directors.
    public static void SkillSound() => Instance?.PlaySkill();
    public static void UltimateSound() => Instance?.PlayUltimate();
    public static void WrathSound() => Instance?.BeginWrath();
    public static void VictorySound() => Instance?.OnVictory();
    public static void DefeatSound() => Instance?.OnDefeat("");
    public static void ClickSound() => Instance?.PlayUIClick();

    void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.activeSceneChanged -= SceneChanged;
        Unbind(); Instance = null;
    }
}
