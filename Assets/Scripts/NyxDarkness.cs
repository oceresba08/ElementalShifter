using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Arena-safe Nyx blackout. Uses a dedicated high-priority URP Volume instead
/// of modifying scene lighting/skybox or another god's PostProcessing profile.
/// Optional player-centered Point Light helps navigate. UI remains separately rendered.
/// </summary>
public class ErisNyxArenaDarkness : MonoBehaviour
{
    [Header("References")]
    public Transform player;

    [Header("Blackout")]
    [Min(0f)] public float fadeInSeconds = 2.2f;
    [Min(0f)] public float fadeOutSeconds = 2f;
    [Range(-10f, 0f)] public float darknessExposure = -1.7f;
    [Range(-100f, 0f)] public float darknessSaturation = -70f;
    [Range(0f, 1f)] public float vignetteIntensity = 0.58f;
    public Color darknessFilter = new Color(0.72f, 0.78f, 0.94f, 1f);
    [Range(0f, 1f)] public float maximumVolumeWeight = 1f;
    [Tooltip("Higher than Dionysus' color-volume priority (normally 200).")]
    public float volumePriority = 350f;
    [Range(0, 31)] public int volumeLayer = 0;

    [Header("Player Halo")]
    public bool createPlayerHalo = true;
    public Color haloColor = new Color(0.72f, 0.83f, 1f);
    [Min(0f)] public float haloIntensity = 13f;
    [Min(0.1f)] public float haloRange = 17f;
    public Vector3 haloLocalOffset = new Vector3(0f, 2.1f, 0f);

    [Header("Test")]
    public bool testWrathOnStart;
    public bool wrathActive;

    private Volume runtimeVolume;
    private VolumeProfile profile;
    private GameObject haloRoot;
    private Light halo;
    private Coroutine fadeRoutine;

    private void Start() { if (testWrathOnStart) BeginWrath(); }

    [ContextMenu("TEST: Begin Nyx Darkness")]
    public void BeginWrath()
    {
        if (!Application.isPlaying) return;
        wrathActive = true;
        EnsureVolume();
        EnsureHalo();
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeTo(maximumVolumeWeight, fadeInSeconds));
    }

    [ContextMenu("TEST: Stop Nyx Darkness")]
    public void StopWrath()
    {
        if (!Application.isPlaying) return;
        wrathActive = false;
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeTo(0f, fadeOutSeconds));
    }

    private void EnsureVolume()
    {
        if (runtimeVolume != null) return;
        GameObject go = new GameObject("Eris_Nyx_Darkness_Volume_Runtime");
        go.transform.SetParent(transform, false);
        go.layer = volumeLayer;
        runtimeVolume = go.AddComponent<Volume>();
        runtimeVolume.isGlobal = true;
        runtimeVolume.priority = volumePriority;
        runtimeVolume.weight = 0f;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        runtimeVolume.profile = profile;
        ColorAdjustments color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(darknessExposure);
        color.saturation.Override(darknessSaturation);
        color.colorFilter.Override(darknessFilter);
        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(vignetteIntensity);
        vignette.color.Override(new Color(0.015f, 0.012f, 0.03f));
        vignette.smoothness.Override(0.65f);
    }

    private void EnsureHalo()
    {
        if (!createPlayerHalo) return;
        if (player == null)
        {
            PlayerDurability health = FindFirstObjectByType<PlayerDurability>();
            if (health != null) player = health.transform;
        }
        if (player == null)
        {
            Debug.LogWarning("[ERIS NYX] Assign Player to get a local halo.", this);
            return;
        }
        if (haloRoot == null)
        {
            haloRoot = new GameObject("Eris_Nyx_PlayerHalo_Runtime");
            haloRoot.transform.SetParent(player, false);
            haloRoot.transform.localPosition = haloLocalOffset;
            halo = haloRoot.AddComponent<Light>();
            halo.type = LightType.Point;
            halo.shadows = LightShadows.None;
        }
        halo.color = haloColor;
        halo.range = haloRange;
        halo.intensity = 0f;
        haloRoot.SetActive(true);
    }

    private IEnumerator FadeTo(float target, float duration)
    {
        if (runtimeVolume == null) yield break;
        float start = runtimeVolume.weight;
        float startHalo = halo != null ? halo.intensity : 0f;
        float endHalo = target > 0f ? haloIntensity : 0f;
        if (duration <= 0f)
        {
            runtimeVolume.weight = target;
            if (halo != null) halo.intensity = endHalo;
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                runtimeVolume.weight = Mathf.Lerp(start, target, p);
                if (halo != null) halo.intensity = Mathf.Lerp(startHalo, endHalo, p);
                yield return null;
            }
            runtimeVolume.weight = target;
            if (halo != null) halo.intensity = endHalo;
        }
        if (!wrathActive && runtimeVolume.weight <= 0.001f && haloRoot != null)
            haloRoot.SetActive(false);
        fadeRoutine = null;
    }

    private void OnDisable()
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        if (runtimeVolume != null) runtimeVolume.weight = 0f;
        if (haloRoot != null) haloRoot.SetActive(false);
        wrathActive = false;
    }

    private void OnDestroy()
    {
        if (haloRoot != null) Destroy(haloRoot);
        if (runtimeVolume != null) Destroy(runtimeVolume.gameObject);
        if (profile != null) Destroy(profile);
    }
}
