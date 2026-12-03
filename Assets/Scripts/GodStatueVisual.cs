
using UnityEngine;

public class GodStatueVisual : MonoBehaviour
{
    [Header("Stage Objects")]
    public GameObject intactVisual;
    public GameObject crackedVisual;
    public GameObject ruinedVisual;

    [Header("Statue Colors")]
    public Color calmColor =
        new Color(0.88f, 0.85f, 0.79f);

    public Color uneasyColor =
        new Color(0.42f, 0.37f, 0.38f);

    public Color wrathColor =
        new Color(0.08f, 0.06f, 0.09f);

    [Header("Stage Thresholds")]
    [Range(0f, 1f)]
    public float crackedThreshold = 0.35f;

    [Range(0f, 1f)]
    public float ruinedThreshold = 0.75f;

    [Header("Wrath Shake")]
    public bool shakeWhenWrathActive = true;

    [Min(0f)]
    public float shakeAmount = 0.05f;

    [Min(0f)]
    public float shakeSpeed = 8f;

    [Header("Optional Effects")]
    public ParticleSystem dustFX;
    public Light wrathLight;

    [Header("Debug")]
    public bool logStageChanges = false;

    private float currentAnger;
    private bool wrathActive;
    private Vector3 originalLocalPosition;
    private int lastStage = -1;

    private MaterialPropertyBlock propertyBlock;

    private void Awake()
    {
        originalLocalPosition = transform.localPosition;
        propertyBlock = new MaterialPropertyBlock();
    }

    private void Start()
    {
        ApplyVisuals();
    }

    private void Update()
    {
        UpdateShake();
    }

    public void SetAnger(
        float anger01,
        bool isWrathActive)
    {
        currentAnger = Mathf.Clamp01(anger01);
        wrathActive = isWrathActive;

        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        // Stage 0: Calm
        // Stage 1: Angry
        // Stage 2: Wrath

        int stage = 0;

        if (wrathActive ||
            currentAnger >= ruinedThreshold)
        {
            stage = 2;
        }
        else if (currentAnger >= crackedThreshold)
        {
            stage = 1;
        }

        if (intactVisual != null)
            intactVisual.SetActive(stage == 0);

        if (crackedVisual != null)
            crackedVisual.SetActive(stage == 1);

        if (ruinedVisual != null)
            ruinedVisual.SetActive(stage == 2);

        // Recolor all three stage meshes.
        // This works even when the material assets
        // originally have the same color.
        ApplyColor(intactVisual, calmColor);

        ApplyColor(crackedVisual, uneasyColor);

        ApplyColor(ruinedVisual, wrathColor);

        // Apply progressive darkness within
        // the currently active stage.
        if (stage == 0)
        {
            float t = Mathf.InverseLerp(
                0f,
                Mathf.Max(0.01f, crackedThreshold),
                currentAnger
            );

            ApplyColor(
                intactVisual,
                Color.Lerp(
                    calmColor,
                    uneasyColor,
                    t * 0.5f
                )
            );
        }
        else if (stage == 1)
        {
            float t = Mathf.InverseLerp(
                crackedThreshold,
                Mathf.Max(
                    crackedThreshold + 0.01f,
                    ruinedThreshold
                ),
                currentAnger
            );

            ApplyColor(
                crackedVisual,
                Color.Lerp(
                    uneasyColor,
                    wrathColor,
                    t * 0.6f
                )
            );
        }

        UpdateEffects(stage);

        if (logStageChanges && stage != lastStage)
        {
            Debug.Log(
                "God statue stage changed to " +
                stage +
                " | Anger: " +
                currentAnger +
                " | Wrath: " +
                wrathActive,
                this
            );
        }

        lastStage = stage;
    }

    private void ApplyColor(
        GameObject visual,
        Color color)
    {
        if (visual == null)
            return;

        Renderer[] renderers =
            visual.GetComponentsInChildren<Renderer>(true);

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null ||
                renderer is ParticleSystemRenderer)
            {
                continue;
            }

            // Use property blocks so shared material
            // assets are not permanently modified.
            int materialCount =
                renderer.sharedMaterials.Length;

            for (int i = 0; i < materialCount; i++)
            {
                Material material =
                    renderer.sharedMaterials[i];

                if (material == null)
                    continue;

                renderer.GetPropertyBlock(
                    propertyBlock,
                    i
                );

                if (material.HasProperty("_BaseColor"))
                {
                    propertyBlock.SetColor(
                        "_BaseColor",
                        color
                    );
                }

                if (material.HasProperty("_Color"))
                {
                    propertyBlock.SetColor(
                        "_Color",
                        color
                    );
                }

                renderer.SetPropertyBlock(
                    propertyBlock,
                    i
                );
            }
        }
    }

    private void UpdateShake()
    {
        if (!shakeWhenWrathActive ||
            !wrathActive)
        {
            transform.localPosition =
                originalLocalPosition;

            return;
        }

        float x =
            Mathf.Sin(Time.time * shakeSpeed) *
            shakeAmount;

        float z =
            Mathf.Cos(
                Time.time * shakeSpeed * 1.3f
            ) * shakeAmount;

        transform.localPosition =
            originalLocalPosition +
            new Vector3(x, 0f, z);
    }

    private void UpdateEffects(int stage)
    {
        if (dustFX != null)
        {
            if (stage >= 1)
            {
                if (!dustFX.isPlaying)
                    dustFX.Play();
            }
            else if (dustFX.isPlaying)
            {
                dustFX.Stop();
            }
        }

        if (wrathLight != null)
        {
            wrathLight.intensity =
                wrathActive ? 3f :
                Mathf.Lerp(
                    0f,
                    1.5f,
                    currentAnger
                );

            wrathLight.color =
                new Color(
                    1f,
                    0.65f,
                    0.2f
                );
        }
    }

    [ContextMenu("TEST: Calm Statue")]
    public void TestCalm()
    {
        SetAnger(0f, false);
    }

    [ContextMenu("TEST: Angry Statue")]
    public void TestAngry()
    {
        SetAnger(0.5f, false);
    }

    [ContextMenu("TEST: Zeus Wrath Statue")]
    public void TestWrath()
    {
        SetAnger(1f, true);
    }

    private void OnDisable()
    {
        transform.localPosition =
            originalLocalPosition;
    }
}
