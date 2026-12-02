using UnityEngine;

public class GodStatueVisual : MonoBehaviour
{
    [Header("Stage Objects")]
    public GameObject intactVisual;
    public GameObject crackedVisual;
    public GameObject ruinedVisual;

    [Header("Tinted Renderers (optional)")]
    public Renderer[] tintRenderers;

    [Header("Coloring")]
    public Color calmColor = new Color(0.85f, 0.85f, 0.8f);
    public Color uneasyColor = new Color(0.65f, 0.6f, 0.55f);
    public Color wrathColor = new Color(0.25f, 0.22f, 0.22f);

    [Header("Optional FX")]
    public ParticleSystem dustFX;
    public Light wrathLight;

    [Header("Thresholds")]
    [Range(0f, 1f)] public float crackedThreshold = 0.35f;
    [Range(0f, 1f)] public float ruinedThreshold = 0.75f;

    [Header("Optional small shake")]
    public bool shakeWhenWrathActive = true;
    public float shakeAmount = 0.05f;
    public float shakeSpeed = 8f;

    private Vector3 startLocalPosition;
    private float currentAnger;
    private bool wrathActive;

    void Awake()
    {
        startLocalPosition = transform.localPosition;
        ApplyVisuals(0f, false);
    }

    void Update()
    {
        if (shakeWhenWrathActive && wrathActive)
        {
            float x = Mathf.Sin(Time.time * shakeSpeed) * shakeAmount;
            float z = Mathf.Cos(Time.time * shakeSpeed * 0.8f) * shakeAmount;
            transform.localPosition = startLocalPosition + new Vector3(x, 0f, z);
        }
        else
        {
            transform.localPosition = startLocalPosition;
        }
    }

    public void SetAnger(float anger01, bool isWrathActive)
    {
        currentAnger = Mathf.Clamp01(anger01);
        wrathActive = isWrathActive;
        ApplyVisuals(currentAnger, wrathActive);
    }

    void ApplyVisuals(float anger01, bool isWrathActive)
    {
        // Stage switching
        bool showIntact = anger01 < crackedThreshold;
        bool showCracked = anger01 >= crackedThreshold && anger01 < ruinedThreshold && !isWrathActive;
        bool showRuined = anger01 >= ruinedThreshold || isWrathActive;

        if (intactVisual != null) intactVisual.SetActive(showIntact);
        if (crackedVisual != null) crackedVisual.SetActive(showCracked);
        if (ruinedVisual != null) ruinedVisual.SetActive(showRuined);

        // Color tint
        Color targetColor;
        if (isWrathActive) targetColor = wrathColor;
        else if (anger01 >= crackedThreshold) targetColor = Color.Lerp(uneasyColor, wrathColor, Mathf.InverseLerp(crackedThreshold, 1f, anger01));
        else targetColor = Color.Lerp(calmColor, uneasyColor, Mathf.InverseLerp(0f, crackedThreshold, anger01));

        if (tintRenderers != null)
        {
            foreach (Renderer r in tintRenderers)
            {
                if (r == null) continue;

                foreach (Material mat in r.materials)
                {
                    if (mat.HasProperty("_BaseColor"))
                        mat.SetColor("_BaseColor", targetColor);
                    else if (mat.HasProperty("_Color"))
                        mat.SetColor("_Color", targetColor);

                    if (mat.HasProperty("_EmissionColor"))
                    {
                        Color emission = Color.Lerp(Color.black, new Color(0.25f, 0.1f, 0.1f), anger01);
                        if (isWrathActive) emission = new Color(0.45f, 0.15f, 0.15f);
                        mat.SetColor("_EmissionColor", emission);
                    }
                }
            }
        }

        // Dust / crumble FX
        if (dustFX != null)
        {
            var emission = dustFX.emission;
            emission.enabled = anger01 >= crackedThreshold;

            float rate = Mathf.Lerp(0f, 25f, anger01);
            if (isWrathActive) rate = 40f;
            emission.rateOverTime = rate;

            if (!dustFX.isPlaying && anger01 >= crackedThreshold)
                dustFX.Play();
            else if (dustFX.isPlaying && anger01 < crackedThreshold)
                dustFX.Stop();
        }

        // Optional light
        if (wrathLight != null)
        {
            wrathLight.intensity = Mathf.Lerp(0f, 3f, anger01);
            wrathLight.color = isWrathActive ? new Color(1f, 0.35f, 0.35f) : new Color(1f, 0.75f, 0.45f);
        }
    }
}