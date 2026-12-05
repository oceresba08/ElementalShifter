using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Add to a scene GameObject in the Dionysus level. Does not change the
/// camera follow controller or other level-specific Volume profiles.
/// Requires URP. Drunkenness Manager remains the source of truth.
/// </summary>
public class DionysusToxicityVFX : MonoBehaviour
{
    [Header("References (optional: auto-find player)")]
    public DionysusDrunkManager drunkManager;
    public Transform player;

    [Header("Toxicity Effects")]
    public bool enablePostProcessing = true;
    [Range(0f, 1f)] public float maximumChromaticAberration = 0.65f;
    [Range(0f, 1f)] public float maximumFilmGrain = 0.65f;
    [Range(0f, 1f)] public float maximumVignette = 0.36f;
    [Range(-1f, 1f)] public float maximumLensDistortion = -0.24f;
    [Range(-100f, 100f)] public float maximumSaturationLoss = 28f;
    [Range(0f, 1f)] public float maximumBlur = 0.65f;
    [Range(0f, 1f)] public float visualEffectStart = 0.08f;
    public float transitionSpeed = 1.3f;
    public bool animateLensDistortion = true;
    public float wobbleSpeed = 1.2f;

    [Header("Optional Hallucination Prefabs (visual only)")]
    public GameObject[] hallucinationPrefabs;
    public float hallucinationThreshold = 40f;
    public float secondsBetweenHallucinations = 12f;
    public float hallucinationDuration = 6f;
    public float spawnRadiusMin = 6f;
    public float spawnRadiusMax = 14f;
    public float spawnHeightAboveGround = 0.2f;
    public LayerMask hallucinationGroundMask = ~0;
    public int maximumSimultaneousHallucinations = 2;
    public bool disableCollisionOnHallucinations = true;
    public bool rotateHallucinationsTowardPlayer = true;

    [Header("Debug")]
    public bool logHallucinations = false;

    private Volume runtimeVolume;
    private VolumeProfile runtimeProfile;
    private ChromaticAberration chromatic;
    private FilmGrain grain;
    private Vignette vignette;
    private LensDistortion distortion;
    private ColorAdjustments colorAdjustments;
    private DepthOfField depthOfField;
    private float visualLevel;
    private float nextHallucinationTime;
    private readonly List<GameObject> hallucinations = new List<GameObject>();

    void Awake()
    {
        if (drunkManager == null) drunkManager = FindFirstObjectByType<DionysusDrunkManager>();
        if (player == null && drunkManager != null) player = drunkManager.transform;
        if (enablePostProcessing) CreateRuntimeVolume();
    }

    void Start()
    {
        nextHallucinationTime = Time.time + Mathf.Max(1f, secondsBetweenHallucinations);
    }

    void Update()
    {
        if (drunkManager == null)
        {
            drunkManager = FindFirstObjectByType<DionysusDrunkManager>();
            if (drunkManager == null) return;
        }
        if (player == null) player = drunkManager.transform;

        float toxicity = drunkManager.Drunkenness01;
        float target = Mathf.InverseLerp(visualEffectStart, 1f, toxicity);
        target = Mathf.SmoothStep(0f, 1f, target);
        visualLevel = Mathf.MoveTowards(visualLevel, target,
            Mathf.Max(.01f, transitionSpeed) * Time.deltaTime);

        if (enablePostProcessing && runtimeVolume == null) CreateRuntimeVolume();
        ApplyVisuals();
        UpdateHallucinations();
    }

    void CreateRuntimeVolume()
    {
        // Separate high-priority local runtime profile: no edits to your
        // existing scene/weather Volume assets.
        GameObject volumeObject = new GameObject("Dionysus_Runtime_ToxicityVolume");
        volumeObject.transform.SetParent(transform, false);
        runtimeVolume = volumeObject.AddComponent<Volume>();
        runtimeVolume.isGlobal = true;
        runtimeVolume.priority = 100f;
        runtimeVolume.weight = 1f;

        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        runtimeProfile.name = "Dionysus_Runtime_Profile";
        runtimeVolume.profile = runtimeProfile;

        chromatic = runtimeProfile.Add<ChromaticAberration>(true);
        grain = runtimeProfile.Add<FilmGrain>(true);
        vignette = runtimeProfile.Add<Vignette>(true);
        distortion = runtimeProfile.Add<LensDistortion>(true);
        colorAdjustments = runtimeProfile.Add<ColorAdjustments>(true);
        depthOfField = runtimeProfile.Add<DepthOfField>(true);

        chromatic.intensity.Override(0f);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0f);
        grain.response.Override(0.8f);
        vignette.intensity.Override(0f);
        vignette.smoothness.Override(0.45f);
        vignette.color.Override(new Color(0.24f, 0.04f, 0.28f));
        distortion.intensity.Override(0f);
        distortion.scale.Override(1f);
        colorAdjustments.saturation.Override(0f);
        colorAdjustments.colorFilter.Override(Color.white);
        // Gaussian blur affects distant parts of the world. It is NOT
        // full-screen blur; FilmGrain is the fuzzy overlay.
        depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
        depthOfField.gaussianStart.Override(2f);
        depthOfField.gaussianEnd.Override(12f);
        depthOfField.gaussianMaxRadius.Override(0f);
    }

    void ApplyVisuals()
    {
        if (runtimeVolume == null) return;
        float x = visualLevel;
        chromatic.intensity.Override(maximumChromaticAberration * x);
        grain.intensity.Override(maximumFilmGrain * x);
        vignette.intensity.Override(maximumVignette * x);
        colorAdjustments.saturation.Override(-Mathf.Abs(maximumSaturationLoss) * x);
        colorAdjustments.colorFilter.Override(Color.Lerp(Color.white,
            new Color(.95f, .78f, 1f), x * .55f));

        float wave = animateLensDistortion ?
            (0.8f + 0.2f * Mathf.Sin(Time.time * Mathf.Max(0f, wobbleSpeed) * 2f)) : 1f;
        distortion.intensity.Override(maximumLensDistortion * x * wave);

        // Blur grows more strongly after the 50% threshold.
        float blur = Mathf.Clamp01((drunkManager.Drunkenness01 - 0.5f) * 2f);
        depthOfField.gaussianMaxRadius.Override(maximumBlur * blur);
        depthOfField.gaussianStart.Override(Mathf.Lerp(9f, 1f, blur));
        depthOfField.gaussianEnd.Override(Mathf.Lerp(18f, 5f, blur));
    }

    void UpdateHallucinations()
    {
        for (int i = hallucinations.Count - 1; i >= 0; --i)
            if (hallucinations[i] == null) hallucinations.RemoveAt(i);

        if (player == null || hallucinationPrefabs == null || hallucinationPrefabs.Length == 0)
            return;
        if (drunkManager.Drunkenness < hallucinationThreshold) return;
        if (Time.time < nextHallucinationTime) return;
        if (hallucinations.Count >= maximumSimultaneousHallucinations) return;

        float intensity = Mathf.InverseLerp(hallucinationThreshold, 100f,
            drunkManager.Drunkenness);
        nextHallucinationTime = Time.time + Mathf.Max(2f,
            secondsBetweenHallucinations * Mathf.Lerp(1f, .35f, intensity));

        GameObject choice = hallucinationPrefabs[Random.Range(0, hallucinationPrefabs.Length)];
        if (choice == null) return;

        Vector2 circle = Random.insideUnitCircle.normalized *
                         Random.Range(spawnRadiusMin, Mathf.Max(spawnRadiusMin, spawnRadiusMax));
        Vector3 spot = player.position + new Vector3(circle.x, 0f, circle.y);
        Vector3 origin = spot + Vector3.up * 80f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 200f,
            hallucinationGroundMask, QueryTriggerInteraction.Ignore))
            spot = hit.point + Vector3.up * spawnHeightAboveGround;
        else
            spot.y = player.position.y + spawnHeightAboveGround;

        GameObject hallucination = Instantiate(choice, spot, Quaternion.identity);
        if (disableCollisionOnHallucinations)
        {
            foreach (Collider c in hallucination.GetComponentsInChildren<Collider>(true))
                c.enabled = false;
        }
        // A hallucination is visual only; never grant elements or attack.
        foreach (ElementSource s in hallucination.GetComponentsInChildren<ElementSource>(true))
            s.enabled = false;
        foreach (DionysusFakeSource s in hallucination.GetComponentsInChildren<DionysusFakeSource>(true))
            s.enabled = false;

        if (rotateHallucinationsTowardPlayer)
        {
            Vector3 direction = player.position - spot;
            direction.y = 0f;
            if (direction.sqrMagnitude > .001f)
                hallucination.transform.rotation = Quaternion.LookRotation(direction);
        }

        hallucinations.Add(hallucination);
        StartCoroutine(AnimateHallucination(hallucination));
        if (logHallucinations) Debug.Log("[DIONYSUS] Hallucination appeared.", hallucination);
    }

    IEnumerator AnimateHallucination(GameObject hallucination)
    {
        if (hallucination == null) yield break;
        Transform t = hallucination.transform;
        Vector3 originalScale = t.localScale;
        float duration = Mathf.Max(.5f, hallucinationDuration);
        float elapsed = 0f;
        while (hallucination != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            float scale = Mathf.Min(1f, p * 4f, (1f - p) * 4f);
            t.localScale = originalScale * Mathf.Max(.001f, scale);
            t.position += Vector3.up * (.07f * Time.deltaTime);
            yield return null;
        }
        if (hallucination != null) Destroy(hallucination);
    }

    void OnDestroy()
    {
        foreach (GameObject hallucination in hallucinations)
            if (hallucination != null) Destroy(hallucination);
        if (runtimeVolume != null) Destroy(runtimeVolume.gameObject);
        if (runtimeProfile != null) Destroy(runtimeProfile);
    }
}
