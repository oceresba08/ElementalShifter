
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DionysusEyeFloaters : MonoBehaviour
{
    private enum Shape
    {
        Blob,
        Streak,
        Halo
    }

    [Header("References")]
    public DionysusDrunkManager drunkManager;

    [Header("Toxicity (0 - 100)")]
    [Range(0f, 100f)]
    public float startAtToxicity = 15f;

    [Range(0f, 100f)]
    public float fullAtToxicity = 95f;

    [Header("Population")]
    [Min(1)]
    public int maxFloaters = 42;

    [Range(0f, 1f)]
    public float blobShare = 0.65f;

    [Range(0f, 1f)]
    public float streakShare = 0.05f;

    [Header("Appearance")]
    public Vector2 sizeRange = new Vector2(55f, 165f);

    [Range(0f, 1f)]
    public float maxOpacity = 0.32f;

    public Color inkA = new Color(
        0.025f, 0.018f, 0.045f, 1f
    );

    public Color inkB = new Color(
        0.11f, 0.055f, 0.16f, 1f
    );

    public Color inkC = new Color(
        0.12f, 0.10f, 0.14f, 1f
    );

    [Range(0.1f, 2f)]
    public float opacityRampExponent = 1.35f;

    [Header("Rounded Shape Settings")]
    [Range(0f, 0.15f)]
    public float shapeIrregularity = 0.045f;

    [Range(0.05f, 0.5f)]
    public float edgeSoftness = 0.28f;

    [Range(0f, 1f)]
    public float haloCenterOpacity = 0.06f;

    [Range(64, 256)]
    public int textureResolution = 128;

    [Header("Motion")]
    public Vector2 driftSpeedRange =
        new Vector2(3f, 11f);

    [Min(0f)]
    public float wobblePixels = 12f;

    [Min(0f)]
    public float wobbleSpeed = 0.55f;

    [Min(0f)]
    public float pulseSpeed = 0.75f;

    [Range(0f, 0.5f)]
    public float pulseAmount = 0.11f;

    [Header("High Toxicity Clustering")]
    [Range(0f, 100f)]
    public float clusterStartsAt = 70f;

    [Range(0f, 1f)]
    public float maximumCenterBias = 0.65f;

    [Min(0f)]
    public float centerPullSpeed = 0.5f;

    [Header("Overlay")]
    public int sortingOrder = 50;
    public bool ignoreTimescale = true;
    public bool blockRaycasts = false;

    [Header("Testing")]
    public bool testOverride = false;

    [Range(0f, 100f)]
    public float testToxicity = 80f;

    private readonly List<Floater> floaters =
        new List<Floater>();

    private readonly List<Texture2D> createdTextures =
        new List<Texture2D>();

    private readonly List<Sprite> createdSprites =
        new List<Sprite>();

    private GameObject canvasObject;
    private RectTransform canvasRect;

    private class Floater
    {
        public RectTransform rect;
        public Image image;

        public Vector2 position;
        public Vector2 drift;
        public Vector2 centerDestination;

        public float size;
        public float phase;
        public float opacityFactor;
        public float aspect;

        public Color tint;
    }

    private void OnEnable()
    {
        if (canvasObject == null)
            Build();
        else
            canvasObject.SetActive(true);
    }

    private void Start()
    {
        if (drunkManager == null)
        {
            drunkManager =
                FindFirstObjectByType<
                    DionysusDrunkManager>();
        }
    }

    private void Update()
    {
        if (drunkManager == null && !testOverride)
        {
            drunkManager =
                FindFirstObjectByType<
                    DionysusDrunkManager>();
        }

        if (floaters.Count != Mathf.Max(1, maxFloaters))
            Build();

        float toxicity = testOverride
            ? testToxicity
            : drunkManager != null
                ? drunkManager.Drunkenness
                : 0f;

        float intensity = Mathf.InverseLerp(
            startAtToxicity,
            Mathf.Max(
                startAtToxicity + 0.01f,
                fullAtToxicity
            ),
            toxicity
        );

        if (toxicity <= startAtToxicity)
            intensity = 0f;

        float clustered = Mathf.InverseLerp(
            clusterStartsAt,
            100f,
            toxicity
        );

        float centerBias =
            clustered * maximumCenterBias;

        int visibleCount = Mathf.RoundToInt(
            maxFloaters * intensity * intensity
        );

        float dt = ignoreTimescale
            ? Time.unscaledDeltaTime
            : Time.deltaTime;

        float clock = ignoreTimescale
            ? Time.unscaledTime
            : Time.time;

        Vector2 bounds = canvasRect != null
            ? canvasRect.rect.size * 0.5f
            : new Vector2(
                Screen.width,
                Screen.height
            ) * 0.5f;

        for (int i = 0; i < floaters.Count; i++)
        {
            Floater f = floaters[i];

            if (f.rect == null || f.image == null)
                continue;

            // Slowly drift across the screen.

            f.position += f.drift * dt;

            float padding = f.size * 1.5f;

            if (f.position.x > bounds.x + padding)
                f.position.x = -bounds.x - padding;

            if (f.position.x < -bounds.x - padding)
                f.position.x = bounds.x + padding;

            if (f.position.y > bounds.y + padding)
                f.position.y = -bounds.y - padding;

            if (f.position.y < -bounds.y - padding)
                f.position.y = bounds.y + padding;

            // Cluster closer to the center
            // at higher toxicity.

            Vector2 desired = Vector2.Lerp(
                f.position,
                f.centerDestination,
                centerBias
            );

            f.position = Vector2.Lerp(
                f.position,
                desired,
                Mathf.Clamp01(centerPullSpeed * dt)
            );

            Vector2 wobble = new Vector2(
                Mathf.Sin(
                    clock * wobbleSpeed + f.phase
                ),
                Mathf.Cos(
                    clock * wobbleSpeed * 0.79f
                    + f.phase * 1.4f
                )
            ) * wobblePixels;

            f.rect.anchoredPosition =
                f.position + wobble;

            // Gentle organic pulsing.

            float pulse = 1f + pulseAmount *
                Mathf.Sin(
                    clock * pulseSpeed + f.phase
                );

            f.rect.localScale = new Vector3(
                pulse,
                pulse,
                1f
            );

            // Fade floaters based on toxicity.

            float alphaTarget = i < visibleCount
                ? maxOpacity *
                  Mathf.Pow(
                      intensity,
                      opacityRampExponent
                  ) *
                  f.opacityFactor
                : 0f;

            float alphaPulse = 1f + 0.12f *
                Mathf.Sin(
                    clock * pulseSpeed + f.phase
                );

            Color c = f.tint;

            c.a = Mathf.MoveTowards(
                f.image.color.a,
                Mathf.Clamp01(
                    alphaTarget * alphaPulse
                ),
                dt * 0.3f
            );

            f.image.color = c;
        }
    }

    // ==========================================
    // BUILD OVERLAY
    // ==========================================

    private void Build()
    {
        ReleaseObjects();

        canvasObject = new GameObject(
            "Dionysus_EntopticOverlay",
            typeof(RectTransform),
            typeof(Canvas)
        );

        canvasObject.transform.SetParent(
            transform,
            false
        );

        Canvas canvas =
            canvasObject.GetComponent<Canvas>();

        canvas.renderMode =
            RenderMode.ScreenSpaceOverlay;

        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;

        canvasRect =
            (RectTransform)canvasObject.transform;

        float width = Mathf.Max(1f, Screen.width);
        float height = Mathf.Max(1f, Screen.height);

        for (
            int i = 0;
            i < Mathf.Max(1, maxFloaters);
            i++
        )
        {
            Shape shape = SelectShape();

            Sprite sprite = CreateSprite(
                shape,
                textureResolution
            );

            GameObject go = new GameObject(
                "Floater_" + shape + "_" + i,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image)
            );

            go.transform.SetParent(
                canvasObject.transform,
                false
            );

            Image image = go.GetComponent<Image>();

            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.raycastTarget = blockRaycasts;

            RectTransform rect =
                (RectTransform)go.transform;

            rect.anchorMin =
                new Vector2(0.5f, 0.5f);

            rect.anchorMax =
                new Vector2(0.5f, 0.5f);

            rect.pivot =
                new Vector2(0.5f, 0.5f);

            float size = Random.Range(
                Mathf.Min(sizeRange.x, sizeRange.y),
                Mathf.Max(sizeRange.x, sizeRange.y)
            );

            // Nearly circular shapes.
            // Streaks are now gentle ovals.

            float aspect = shape == Shape.Streak
                ? Random.Range(1.05f, 1.35f)
                : Random.Range(0.9f, 1.1f);

            rect.sizeDelta = new Vector2(
                size * aspect,
                size
            );

            rect.localRotation = Quaternion.Euler(
                0f,
                0f,
                Random.Range(0f, 360f)
            );

            Floater f = new Floater();

            f.rect = rect;
            f.image = image;
            f.size = size;
            f.aspect = aspect;

            f.position = new Vector2(
                Random.Range(-width / 2f, width / 2f),
                Random.Range(-height / 2f, height / 2f)
            );

            f.centerDestination = new Vector2(
                Random.Range(
                    -width * 0.18f,
                    width * 0.18f
                ),
                Random.Range(
                    -height * 0.18f,
                    height * 0.18f
                )
            );

            f.drift =
                Random.insideUnitCircle.normalized *
                Random.Range(
                    Mathf.Min(
                        driftSpeedRange.x,
                        driftSpeedRange.y
                    ),
                    Mathf.Max(
                        driftSpeedRange.x,
                        driftSpeedRange.y
                    )
                );

            f.phase = Random.Range(
                0f,
                Mathf.PI * 2f
            );

            f.opacityFactor =
                Random.Range(0.45f, 1f);

            f.tint = i % 3 == 0
                ? inkA
                : i % 3 == 1
                    ? inkB
                    : inkC;

            f.tint.a = 0f;

            image.color = f.tint;

            floaters.Add(f);
        }
    }

    // ==========================================
    // CHOOSE FLOATER SHAPE
    // ==========================================

    private Shape SelectShape()
    {
        float b = Mathf.Clamp01(blobShare);
        float s = Mathf.Clamp01(streakShare);

        float total = Mathf.Max(1f, b + s);

        float roll = Random.value;

        if (roll < b / total)
            return Shape.Blob;

        if (roll < (b + s) / total)
            return Shape.Streak;

        return Shape.Halo;
    }

    // ==========================================
    // GENERATE ROUNDED TRANSPARENT SPRITES
    // ==========================================

    private Sprite CreateSprite(
        Shape shape,
        int resolution)
    {
        resolution = Mathf.Clamp(
            resolution,
            64,
            256
        );

        Texture2D tex = new Texture2D(
            resolution,
            resolution,
            TextureFormat.RGBA32,
            false
        );

        tex.name =
            "Dionysus_" + shape + "_Generated";

        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float seed1 = Random.Range(0f, 100f);
        float seed2 = Random.Range(0f, 100f);

        float lobes = Random.Range(3, 7);

        Color[] pixels = new Color[
            resolution * resolution
        ];

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float px =
                    (x + 0.5f) /
                    resolution * 2f - 1f;

                float py =
                    (y + 0.5f) /
                    resolution * 2f - 1f;

                float radius = Mathf.Sqrt(
                    px * px + py * py
                );

                float angle = Mathf.Atan2(
                    py,
                    px
                );

                float noise = Mathf.PerlinNoise(
                    px * 3f + seed1,
                    py * 3f + seed2
                );

                float alpha = 0f;

                // ------------------------------
                // ROUND, SOFT BLOB
                // ------------------------------

                if (shape == Shape.Blob)
                {
                    float boundary = 0.58f
                        + Mathf.Sin(
                            angle * lobes + seed1
                        ) * shapeIrregularity
                        + (noise - 0.5f) * 0.04f;

                    alpha = 1f - SmoothMask(
                        boundary - edgeSoftness,
                        boundary + 0.18f,
                        radius
                    );

                    alpha *= Mathf.Lerp(
                        0.65f,
                        1f,
                        noise
                    );
                }

                // ------------------------------
                // ROUNDED OVAL
                // ------------------------------

                else if (shape == Shape.Streak)
                {
                    float ovalRadius = Mathf.Sqrt(
                        px * px * 1.2f +
                        py * py * 0.85f
                    );

                    alpha = 1f - SmoothMask(
                        0.20f,
                        0.78f,
                        ovalRadius
                    );

                    alpha *= Mathf.Lerp(
                        0.75f,
                        1f,
                        noise
                    );
                }

                // ------------------------------
                // SOFT HOLLOW RING
                // ------------------------------

                else
                {
                    float ringRadius = 0.48f
                        + Mathf.Sin(
                            angle * lobes + seed2
                        ) * shapeIrregularity;

                    float distanceFromRing =
                        Mathf.Abs(radius - ringRadius);

                    alpha = 1f - SmoothMask(
                        0.025f,
                        0.22f,
                        distanceFromRing
                    );

                    alpha *= 0.8f;

                    // Subtle transparent center.

                    alpha += haloCenterOpacity *
                        (1f - SmoothMask(
                            0.1f,
                            0.5f,
                            radius
                        ));
                }

                // IMPORTANT:
                // Force the outside of every sprite
                // to be completely transparent.
                // This removes square borders.

                float edgeMask =
                    1f - SmoothMask(
                        0.75f,
                        0.96f,
                        radius
                    );

                alpha *= edgeMask;

                if (radius >= 0.96f)
                    alpha = 0f;

                pixels[y * resolution + x] =
                    new Color(
                        1f,
                        1f,
                        1f,
                        Mathf.Clamp01(alpha)
                    );
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);

        Sprite sprite = Sprite.Create(
            tex,
            new Rect(
                0,
                0,
                resolution,
                resolution
            ),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect
        );

        createdTextures.Add(tex);
        createdSprites.Add(sprite);

        return sprite;
    }

    // ==========================================
    // CORRECT SMOOTH TRANSPARENCY MASK
    // ==========================================

    private static float SmoothMask(
        float edge0,
        float edge1,
        float value)
    {
        float t = Mathf.InverseLerp(
            edge0,
            edge1,
            value
        );

        return t * t * (3f - 2f * t);
    }

    // ==========================================
    // REBUILD FOR TESTING
    // ==========================================

    [ContextMenu("TEST: Rebuild Rounded Floaters")]
    public void RebuildFloaters()
    {
        if (!Application.isPlaying)
            return;

        Build();
    }

    // ==========================================
    // CLEANUP
    // ==========================================

    private void ReleaseObjects()
    {
        if (canvasObject != null)
        {
            canvasObject.SetActive(false);
            Destroy(canvasObject);
        }

        canvasObject = null;
        canvasRect = null;

        floaters.Clear();

        foreach (Sprite sprite in createdSprites)
        {
            if (sprite != null)
                Destroy(sprite);
        }

        foreach (Texture2D texture in createdTextures)
        {
            if (texture != null)
                Destroy(texture);
        }

        createdTextures.Clear();
        createdSprites.Clear();
    }

    private void OnDisable()
    {
        if (canvasObject != null)
            canvasObject.SetActive(false);
    }

    private void OnDestroy()
    {
        ReleaseObjects();
    }
}
