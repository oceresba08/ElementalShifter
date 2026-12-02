
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class ZeusWrathController : MonoBehaviour
{
    [Header("Level Director")]
    public MountainWrathDirector levelDirector;

    [Header("Early Wrath")]
    [Min(1)]
    public int lightningSourcesToTriggerWrath = 2;

    [Header("Timed Wrath")]
    public bool triggerFromTime = true;

    [Min(0f)]
    public float wrathAtSecondsRemaining = 60f;

    [Header("Storm Effects")]
    [Tooltip("Clouds, rain, storm particles, etc.")]
    public GameObject[] stormObjects;

    public Light directionalLight;

    [Range(0f, 2f)]
    public float stormLightIntensity = 0.35f;

    public Color stormLightColor =
        new Color(0.6f, 0.65f, 0.9f);

    [Header("Optional Storm Skybox")]
    public Material stormSkybox;

    [Header("God Statue")]
    public GodStatueVisual godStatue;

    [Header("Optional Weather Integration")]
    public UnityEvent onWrathStarted;

    [Header("Debug")]
    public bool logEvents = true;

    public bool WrathActive { get; private set; }

    public int DepletedLightningSources
    {
        get;
        private set;
    }

    public int TotalLightningSources =>
        lightningSources.Count;

    public float Anger01
    {
        get
        {
            if (WrathActive)
                return 1f;

            float sourceAnger = Mathf.Clamp01(
                (float)DepletedLightningSources /
                Mathf.Max(
                    1,
                    lightningSourcesToTriggerWrath
                )
            );

            if (!triggerFromTime ||
                levelDirector == null)
            {
                return sourceAnger;
            }

            float totalTime =
                levelDirector.levelSeconds;

            float remaining =
                levelDirector.SecondsRemaining;

            float timeWindow =
                totalTime - wrathAtSecondsRemaining;

            float timeAnger =
                timeWindow > 0f
                    ? Mathf.Clamp01(
                        (totalTime - remaining) /
                        timeWindow
                    )
                    : 0f;

            return Mathf.Max(
                sourceAnger,
                timeAnger
            );
        }
    }

    public event Action WrathBegan;

    private readonly List<ElementSource>
        lightningSources =
            new List<ElementSource>();

    private float originalLightIntensity;
    private Color originalLightColor;
    private Material originalSkybox;

    private void Start()
    {
        if (levelDirector == null)
        {
            levelDirector =
    FindFirstObjectByType<MountainWrathDirector>();
        }

        if (godStatue == null)
        {
            godStatue =
                FindFirstObjectByType<GodStatueVisual>();
        }

        WrathActive = false;

        if (directionalLight != null)
        {
            originalLightIntensity =
                directionalLight.intensity;

            originalLightColor =
                directionalLight.color;
        }

        originalSkybox = RenderSettings.skybox;

        foreach (GameObject obj in stormObjects)
        {
            if (obj != null)
                obj.SetActive(false);
        }

        CollectLightningSources();
        UpdateStatue();
    }

    private void CollectLightningSources()
    {
        lightningSources.Clear();

        ElementSource[] sources =
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None
            );

        foreach (ElementSource source in sources)
        {
            if (source == null)
                continue;

            // Use the original element type,
            // not a weather-transformed element.
            ElementData data =
                source.DefaultElement != null
                    ? source.DefaultElement
                    : source.grantsElement;

            if (data != null &&
                data.id == ElementId.Lightning)
            {
                lightningSources.Add(source);
            }
        }

        if (logEvents)
        {
            Debug.Log(
                "Zeus: Tracking " +
                lightningSources.Count +
                " Lightning sources.",
                this
            );
        }
    }

    private void Update()
    {
        if (levelDirector != null &&
            levelDirector.Finished)
        {
            return;
        }

        if (WrathActive)
            return;

        UpdateLightningDepletion();
        UpdateStatue();

        bool enoughSourcesDepleted =
            DepletedLightningSources >=
            lightningSourcesToTriggerWrath;

        bool timeExpired =
            triggerFromTime &&
            levelDirector != null &&
            levelDirector.SecondsRemaining <=
                wrathAtSecondsRemaining;

        if (enoughSourcesDepleted || timeExpired)
        {
            BeginWrath();
        }
    }

    private void UpdateLightningDepletion()
    {
        int depleted = 0;

        foreach (ElementSource source in lightningSources)
        {
            if (source == null || source.IsDepleted)
                depleted++;
        }

        DepletedLightningSources = depleted;
    }

    private void UpdateStatue()
    {
        if (godStatue != null)
        {
            godStatue.SetAnger(
                Anger01,
                WrathActive
            );
        }
    }

    public void BeginWrath()
    {
        if (WrathActive)
            return;

        if (levelDirector != null &&
            levelDirector.Finished)
        {
            return;
        }

        WrathActive = true;

        // Enable storm clouds and particles.
        foreach (GameObject obj in stormObjects)
        {
            if (obj != null)
                obj.SetActive(true);
        }

        // Darken the scene.
        if (directionalLight != null)
        {
            directionalLight.intensity =
                stormLightIntensity;

            directionalLight.color =
                stormLightColor;
        }

        if (stormSkybox != null)
        {
            RenderSettings.skybox = stormSkybox;
            DynamicGI.UpdateEnvironment();
        }

        UpdateStatue();

        WrathBegan?.Invoke();
        onWrathStarted?.Invoke();

        if (logEvents)
        {
            Debug.Log(
                "ZEUS'S WRATH HAS BEGUN! " +
                "Lightning sources depleted: " +
                DepletedLightningSources,
                this
            );
        }
    }

    [ContextMenu("TEST: Activate Zeus Wrath")]
    public void TestWrath()
    {
        if (!Application.isPlaying)
            return;

        BeginWrath();
    }

    [ContextMenu("DEBUG: Lightning Source Count")]
    public void DebugLightningCount()
    {
        UpdateLightningDepletion();

        Debug.Log(
            "Zeus Lightning Sources: " +
            DepletedLightningSources + "/" +
            lightningSources.Count +
            " fully depleted.",
            this
        );
    }
}
