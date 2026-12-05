using UnityEngine;

// Attach to a scene object in the Dionysus level, NOT to a source prefab.
// Assign the same material used by the URP Full Screen Pass Renderer Feature.
public class DionysusFullscreenController : MonoBehaviour
{
    [Header("References")]
    public DionysusDrunkManager drunkManager;
    public Material fullscreenMaterial;

    [Header("Toxicity Response")]
    [Range(0f, 1f)] public float startAtToxicity = 0.12f;
    [Range(0.1f, 4f)] public float intensityCurve = 1.6f;
    [Min(0f)] public float smoothingSpeed = 1.8f;
    public bool useUnscaledTime = false;

    [Header("Test Without Fake Sources")]
    public bool testOverride = false;
    [Range(0f, 100f)] public float testToxicity = 65f;

    [Header("Debug")]
    [Range(0f, 1f)] public float currentIntensity;

    private static readonly int IntensityProperty = Shader.PropertyToID("_Intensity");

    void OnEnable()
    {
        if (drunkManager == null)
            drunkManager = FindFirstObjectByType<DionysusDrunkManager>();
        currentIntensity = 0f;
        ApplyIntensity(0f);
    }

    void Update()
    {
        if (drunkManager == null && !testOverride)
            drunkManager = FindFirstObjectByType<DionysusDrunkManager>();

        float normalizedToxicity = testOverride
            ? testToxicity / 100f
            : drunkManager != null ? drunkManager.Drunkenness01 : 0f;

        float x = Mathf.InverseLerp(startAtToxicity, 1f, normalizedToxicity);
        float target = Mathf.Pow(Mathf.Clamp01(x), intensityCurve);
        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        currentIntensity = smoothingSpeed <= 0f
            ? target
            : Mathf.MoveTowards(currentIntensity, target, smoothingSpeed * dt);
        ApplyIntensity(currentIntensity);
    }

    void OnDisable() => ApplyIntensity(0f);
    void OnDestroy() => ApplyIntensity(0f);

    private void ApplyIntensity(float value)
    {
        if (fullscreenMaterial != null && fullscreenMaterial.HasProperty(IntensityProperty))
            fullscreenMaterial.SetFloat(IntensityProperty, Mathf.Clamp01(value));
    }
}
