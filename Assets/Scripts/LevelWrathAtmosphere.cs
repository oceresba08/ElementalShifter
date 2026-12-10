using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Visual-only layer. Never starts Wrath or changes game rules, lighting hazards, or weather.
[DisallowMultipleComponent]
[DefaultExecutionOrder(300)]
public class LevelWrathAtmosphere : MonoBehaviour
{
    public enum GodTheme { AutoFromScene, Demeter, Zeus, Poseidon, Hades, Artemis, Apollo, Athena, Nyx, Dionysus, Eris }

    [Header("Wrath detection")]
    public GodTheme theme = GodTheme.AutoFromScene;
    public EnvironmentWrathDirector levelDirector;
    public GodWrathController godWrath;
    public DionysusWrathController dionysus;
    public ErisWrathRegistry erisRegistry;
    public bool autoFindReferences = true;
    public bool autoDetectWrath = true;
    public bool testWrathOnStart = false;

    [Header("Post Processing")]
    public bool useLevelPreset = true;
    [Range(0f, 1f)] public float intensity = 1f;
    [Min(.05f)] public float fadeInSeconds = 2f;
    [Min(.05f)] public float fadeOutSeconds = 1.5f;
    [Tooltip("Higher than ordinary scene volumes; lower than Dionysus's color-cycling volume (200).")]
    public float volumePriority = 150f;
    [Range(0, 31)] public int volumeLayer = 0;
    public bool enableCameraPostProcessing = true;
    public bool addVolumeLayerToCamera = true;

    [Header("Custom profile values (uncheck Use Level Preset to edit)")]
    public Color colorFilter = new Color(.75f, .48f, .53f);
    [Range(-5f, 5f)] public float exposure = -.65f;
    [Range(-100f, 100f)] public float contrast = 30f;
    [Range(-100f, 100f)] public float saturation = -30f;
    [Range(0f, 1f)] public float vignetteIntensity = .36f;
    [Range(0f, 1f)] public float vignetteSmoothness = .55f;
    public Color vignetteColor = new Color(.08f, .015f, .035f);
    [Range(0f, 3f)] public float bloomIntensity = .28f;
    public float bloomThreshold = 1.2f;
    [Range(0f, 1f)] public float filmGrainIntensity = .12f;

    [Header("Optional Wrath Skybox")]
    public bool changeSkybox = true;
    [Tooltip("Best option for a custom level-specific sky. Leave empty to tint the current sky if its shader supports it.")]
    public Material wrathSkybox;
    [Tooltip("Use a procedural fallback only if the current skybox cannot be tinted. Leave off for indoor levels.")]
    public bool allowProceduralFallback = false;
    [Tooltip("Assign a material using Skybox/Procedural if Shader.Find is stripped in a player build.")]
    public Material proceduralFallbackTemplate;
    public Color skyTint = new Color(.40f, .20f, .27f);
    [Range(.05f, 2f)] public float skyExposureMultiplier = .55f;
    [Tooltip("Avoid expensive real-time GI updates by default. Skybox appearance changes regardless.")]
    public bool refreshEnvironmentLighting = false;

    [Header("Debug")]
    public bool logEvents = true;
    [SerializeField] private GodTheme resolvedTheme;
    [SerializeField] private bool active;
    [SerializeField, Range(0f, 1f)] private float currentWeight;
    public bool WrathVisualsActive => active;

    private Volume volume;
    private VolumeProfile runtimeProfile;
    private Material originalSky, ownedSky, appliedSky;
    private bool skyApplied;
    private bool manualWrath;
    private bool initialized;
    private bool hasWarnedSky;
    private float nextFind, nextCamera, nextSkyCheck;
    private Scene ownerScene;

    private void Start()
    {
        ownerScene = gameObject.scene;
        resolvedTheme = theme == GodTheme.AutoFromScene ? DetectTheme(ownerScene.name) : theme;
        if (useLevelPreset) ApplyPreset(resolvedTheme);
        CreateVolume();
        if (autoFindReferences) FindReferences();
        EnsureCamera();
        manualWrath = testWrathOnStart;
        initialized = true;
    }

    private void Update()
    {
        if (!initialized) return;
        if (autoFindReferences && Time.unscaledTime >= nextFind)
        {
            nextFind = Time.unscaledTime + 1f;
            FindReferences();
        }
        if (Time.unscaledTime >= nextCamera)
        {
            nextCamera = Time.unscaledTime + 1f;
            EnsureCamera();
        }
        bool shouldBeActive = manualWrath || (autoDetectWrath && ReadWrath());
        if (shouldBeActive != active)
        {
            active = shouldBeActive;
            if (logEvents) Debug.Log("[WRATH ATMOSPHERE] " + resolvedTheme + (active ? " activated" : " ended"), this);
        }
        float desired = active ? Mathf.Clamp01(intensity) : 0f;
        float seconds = active ? fadeInSeconds : fadeOutSeconds;
        currentWeight = Mathf.MoveTowards(currentWeight, desired, Time.unscaledDeltaTime / Mathf.Max(.05f, seconds));
        if (volume != null) volume.weight = currentWeight;
        if (active && changeSkybox && currentWeight >= .2f && Time.unscaledTime >= nextSkyCheck)
        {
            nextSkyCheck = Time.unscaledTime + .25f;
            // Some weather controllers replace the sky mid-Wrath. Remember the newest normal sky and reapply our visual override.
            if (!skyApplied || RenderSettings.skybox != appliedSky) ApplyWrathSky();
        }
        else if ((!active && currentWeight <= .001f) || !changeSkybox) RestoreSky();
    }

    private void FindReferences()
    {
        if (levelDirector == null) levelDirector = FindFirstObjectByType<EnvironmentWrathDirector>();
        if (godWrath == null && levelDirector != null) godWrath = levelDirector.godWrath;
        if (godWrath == null) godWrath = FindFirstObjectByType<GodWrathController>();
        if (resolvedTheme == GodTheme.Dionysus && dionysus == null) dionysus = FindFirstObjectByType<DionysusWrathController>();
        if (resolvedTheme == GodTheme.Eris && erisRegistry == null) erisRegistry = FindFirstObjectByType<ErisWrathRegistry>();
    }

    private bool ReadWrath()
    {
        // Eris can have multiple simultaneous copied Wraths, not just the shared director flag.
        if (resolvedTheme == GodTheme.Eris && erisRegistry != null && erisRegistry.wrathAdapters != null)
        {
            foreach (ErisArenaWrath adapter in erisRegistry.wrathAdapters)
                if (adapter != null && adapter.isActiveAndEnabled && adapter.active) return true;
        }
        if (levelDirector != null && levelDirector.WrathActive) return true;
        if (godWrath != null && godWrath.WrathActive) return true;
        // Supports the local toxicity-triggered Wrath even if an older director has not been updated.
        return resolvedTheme == GodTheme.Dionysus && dionysus != null && dionysus.isActiveAndEnabled && dionysus.wrathActive;
    }

    private void CreateVolume()
    {
        GameObject child = new GameObject("Runtime Wrath Global Volume");
        child.transform.SetParent(transform, false);
        child.layer = volumeLayer;
        volume = child.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = volumePriority;
        volume.weight = 0f;
        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        runtimeProfile.name = resolvedTheme + " Runtime Wrath";
        volume.sharedProfile = runtimeProfile;

        ColorAdjustments grading = runtimeProfile.Add<ColorAdjustments>(false);
        grading.colorFilter.Override(colorFilter);
        grading.postExposure.Override(exposure);
        grading.contrast.Override(contrast);
        grading.saturation.Override(saturation);
        Vignette vignette = runtimeProfile.Add<Vignette>(false);
        vignette.color.Override(vignetteColor);
        vignette.intensity.Override(vignetteIntensity);
        vignette.smoothness.Override(vignetteSmoothness);
        Bloom bloom = runtimeProfile.Add<UnityEngine.Rendering.Universal.Bloom>(false);
        bloom.intensity.Override(bloomIntensity);
        bloom.threshold.Override(bloomThreshold);
        FilmGrain grain = runtimeProfile.Add<FilmGrain>(false);
        grain.intensity.Override(filmGrainIntensity);
    }

    private void EnsureCamera()
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.gameObject.TryGetComponent<UniversalAdditionalCameraData>(out var data)) return;
        if (enableCameraPostProcessing) data.renderPostProcessing = true;
        if (addVolumeLayerToCamera) data.volumeLayerMask = data.volumeLayerMask.value | (1 << volumeLayer);
    }

    private void ApplyWrathSky()
    {
        if (SceneManager.GetActiveScene() != ownerScene) return;
        Material current = RenderSettings.skybox;
        if (skyApplied && current == appliedSky) return;
        originalSky = current;
        ReleaseOwnedSky();
        skyApplied = false;
        appliedSky = null;
        if (wrathSkybox != null) appliedSky = wrathSkybox;
        else
        {
            bool tintable = originalSky != null && (originalSky.HasProperty("_Tint") || originalSky.HasProperty("_SkyTint") || originalSky.HasProperty("_Exposure"));
            if (tintable) ownedSky = new Material(originalSky);
            else if (allowProceduralFallback)
            {
                if (proceduralFallbackTemplate != null) ownedSky = new Material(proceduralFallbackTemplate);
                else
                {
                    Shader shader = Shader.Find("Skybox/Procedural");
                    if (shader != null) ownedSky = new Material(shader);
                }
            }
            if (ownedSky != null)
            {
                ownedSky.name = resolvedTheme + " Wrath Sky (Runtime)";
                if (ownedSky.HasProperty("_Tint")) ownedSky.SetColor("_Tint", skyTint);
                if (ownedSky.HasProperty("_SkyTint")) ownedSky.SetColor("_SkyTint", skyTint);
                if (ownedSky.HasProperty("_Exposure")) ownedSky.SetFloat("_Exposure", Mathf.Max(.03f, ownedSky.GetFloat("_Exposure") * skyExposureMultiplier));
                appliedSky = ownedSky;
            }
        }
        if (appliedSky == null)
        {
            if (!hasWarnedSky && logEvents)
            {
                Debug.Log("[WRATH ATMOSPHERE] Sky shader cannot be tinted. Assign Wrath Skybox, or use post processing only.", this);
                hasWarnedSky = true;
            }
            return;
        }
        RenderSettings.skybox = appliedSky;
        skyApplied = true;
        if (refreshEnvironmentLighting) DynamicGI.UpdateEnvironment();
    }

    private void RestoreSky()
    {
        if (!skyApplied && ownedSky == null) return;
        // Don't overwrite a new scene or another controller's latest legitimate sky.
        if (SceneManager.GetActiveScene() == ownerScene && skyApplied && RenderSettings.skybox == appliedSky)
        {
            RenderSettings.skybox = originalSky;
            if (refreshEnvironmentLighting) DynamicGI.UpdateEnvironment();
        }
        skyApplied = false;
        originalSky = null;
        appliedSky = null;
        ReleaseOwnedSky();
    }

    private void ReleaseOwnedSky()
    {
        if (ownedSky != null) Destroy(ownedSky);
        ownedSky = null;
    }

    // These optional hooks affect visuals only, useful for custom level events.
    [ContextMenu("TEST: Begin Wrath Atmosphere (visuals only)")]
    public void BeginWrath() { if (Application.isPlaying) manualWrath = true; }
    [ContextMenu("TEST: Stop Wrath Atmosphere (visuals only)")]
    public void StopWrath() { manualWrath = false; }

    private void OnDisable()
    {
        manualWrath = false;
        active = false;
        currentWeight = 0f;
        if (volume != null) volume.weight = 0f;
        RestoreSky();
    }

    private void OnDestroy()
    {
        RestoreSky();
        if (volume != null) Destroy(volume.gameObject);
        if (runtimeProfile != null) Destroy(runtimeProfile);
    }

    private static GodTheme DetectTheme(string scene)
    {
        string s = scene.ToLowerInvariant();
        if (s.StartsWith("level10") || s.Contains("colosseum") || s.Contains("eris")) return GodTheme.Eris;
        if (s.StartsWith("level1") || s.Contains("forest") || s.Contains("demeter")) return GodTheme.Demeter;
        if (s.StartsWith("level2") || s.Contains("mountain") || s.Contains("zeus")) return GodTheme.Zeus;
        if (s.StartsWith("level3") || s.Contains("island") || s.Contains("beach") || s.Contains("poseidon")) return GodTheme.Poseidon;
        if (s.StartsWith("level4") || s.Contains("underworld") || s.Contains("hades")) return GodTheme.Hades;
        if (s.StartsWith("level5") || s.Contains("field") || s.Contains("artemis")) return GodTheme.Artemis;
        if (s.StartsWith("level6") || s.Contains("abode") || s.Contains("desert") || s.Contains("apollo")) return GodTheme.Apollo;
        if (s.StartsWith("level7") || s.Contains("labyrinth") || s.Contains("athena")) return GodTheme.Athena;
        if (s.StartsWith("level8") || s.Contains("town") || s.Contains("nyx")) return GodTheme.Nyx;
        if (s.StartsWith("level9") || s.Contains("vineyard") || s.Contains("dionysus")) return GodTheme.Dionysus;
        return GodTheme.Eris;
    }

    [ContextMenu("Load Level Theme Into Inspector")]
    public void LoadLevelThemeIntoInspector()
    {
        resolvedTheme = theme == GodTheme.AutoFromScene ? DetectTheme(gameObject.scene.name) : theme;
        ApplyPreset(resolvedTheme);
        useLevelPreset = false;
    }

    private void ApplyPreset(GodTheme god)
    {
        // Moderate exposure changes keep hazards and elemental silhouettes readable.
        switch (god)
        {
            case GodTheme.Demeter: Set(.67f, .77f, .49f, -.50f, 26f, -27f, .32f, .14f, .09f, .54f, .42f, .20f, .42f, .65f); break;
            case GodTheme.Zeus: Set(.65f, .76f, 1f, -.65f, 32f, -26f, .36f, .34f, .10f, .23f, .33f, .64f, .40f, .50f); break;
            case GodTheme.Poseidon: Set(.50f, .78f, .92f, -.63f, 30f, -22f, .38f, .30f, .08f, .12f, .34f, .49f, .36f, .52f); break;
            case GodTheme.Hades: Set(.62f, .89f, .69f, -.70f, 33f, -35f, .40f, .37f, .11f, .17f, .33f, .23f, .33f, .48f); break;
            case GodTheme.Artemis: Set(.77f, .86f, 1f, -.45f, 27f, -37f, .32f, .22f, .07f, .36f, .44f, .66f, .30f, .65f); break;
            case GodTheme.Apollo: Set(1f, .68f, .40f, .14f, 36f, -13f, .30f, .60f, .08f, .93f, .38f, .15f, .38f, .78f); break;
            case GodTheme.Athena: Set(.78f, .70f, .55f, -.35f, 39f, -38f, .30f, .18f, .12f, .45f, .34f, .23f, .34f, .65f); break;
            case GodTheme.Nyx: Set(.69f, .74f, 1f, -.18f, 18f, -33f, .22f, .40f, .07f, .15f, .16f, .35f, .20f, .40f); break;
            case GodTheme.Dionysus: Set(.97f, .53f, .80f, -.35f, 28f, 10f, .40f, .43f, .15f, .53f, .19f, .42f, .42f, .65f); break;
            default: Set(.86f, .46f, .64f, -.60f, 40f, -20f, .43f, .40f, .15f, .45f, .13f, .32f, .45f, .52f); break;
        }
    }

    private void Set(float r, float g, float b, float ev, float con, float sat, float vig, float bloom, float grain,
        float sr, float sg, float sb, float vignetteDarkness, float skyEv)
    {
        colorFilter = new Color(r, g, b, 1f);
        exposure = ev; contrast = con; saturation = sat;
        vignetteIntensity = vig; bloomIntensity = bloom; filmGrainIntensity = grain;
        skyTint = new Color(sr, sg, sb, 1f); skyExposureMultiplier = skyEv;
        vignetteColor = new Color(sr * vignetteDarkness, sg * vignetteDarkness, sb * vignetteDarkness, 1f);
    }
}
