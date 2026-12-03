
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class GodWrathController : MonoBehaviour
{
    public enum GreekGod
    {
        Demeter,
        Zeus,
        Poseidon,
        Hades,
        Artemis,
        Athena,
        Apollo,
        Ares,
        Hephaestus,
        Dionysus,
        Custom
    }

    [Header("God Identity")]
    public GreekGod god = GreekGod.Artemis;

    [Tooltip("Only used when God is Custom.")]
    public string customGodName = "UNKNOWN GOD";

    public string GodName =>
        god == GreekGod.Custom
            ? customGodName
            : god.ToString().ToUpperInvariant();

    [Header("Level Director")]
    public EnvironmentWrathDirector levelDirector;

    [Header("Early Wrath - Element Sources")]
    public bool triggerFromSourceDepletion = true;

    [Tooltip("Source element IDs that anger this god.")]
    public ElementId[] wrathSourceTypes =
    {
        ElementId.Nature
    };

    [Min(1)]
    public int sourcesToTriggerWrath = 2;

    [Header("Timed Wrath")]
    public bool triggerFromTime = true;

    [Min(0f)]
    public float wrathAtSecondsRemaining = 60f;

    [Header("God Statue")]
    public GodStatueVisual godStatue;

    [Header("Wrath Atmosphere")]
    public GameObject[] wrathEffects;

    public Light directionalLight;

    [Range(0f, 2f)]
    public float wrathLightIntensity = 0.45f;

    public Color wrathLightColor =
        new Color(0.65f, 0.7f, 0.9f);

    [Header("Skybox")]
    public bool changeSkyboxOnWrath = false;
    public Material wrathSkybox;

    [Header("Wrath Events")]
    [Tooltip("Connect your god's spawner start method.")]
    public UnityEvent onWrathStarted;

    [Tooltip("Connect your god's spawner stop method.")]
    public UnityEvent onWrathStopped;

    [Header("Debug")]
    public bool logEvents = true;

    public bool WrathActive { get; private set; }

    public int DepletedWrathSources { get; private set; }

    public int TotalTrackedSources =>
        trackedSources.Count;

    public float Anger01
    {
        get
        {
            if (WrathActive)
                return 1f;

            float sourceAnger = 0f;

            if (triggerFromSourceDepletion &&
                trackedSources.Count > 0)
            {
                sourceAnger = Mathf.Clamp01(
                    (float)DepletedWrathSources /
                    Mathf.Max(1, sourcesToTriggerWrath)
                );
            }

            float timeAnger = 0f;

            if (triggerFromTime &&
                levelDirector != null)
            {
                float window =
                    levelDirector.levelSeconds -
                    wrathAtSecondsRemaining;

                if (window > 0f)
                {
                    timeAnger = Mathf.Clamp01(
                        (levelDirector.levelSeconds -
                         levelDirector.SecondsRemaining) /
                        window
                    );
                }
            }

            return Mathf.Max(sourceAnger, timeAnger);
        }
    }

    public event Action WrathBegan;

    private readonly List<ElementSource> trackedSources =
        new List<ElementSource>();

    private float originalLightIntensity;
    private Color originalLightColor;
    private Material originalSkybox;

    private bool initialized;
    private bool eventsRunning;

    private void Start()
    {
        if (levelDirector == null)
        {
            levelDirector =
                FindFirstObjectByType<
                    EnvironmentWrathDirector>();
        }

        WrathActive = false;
        eventsRunning = false;

        if (directionalLight != null)
        {
            originalLightIntensity =
                directionalLight.intensity;

            originalLightColor =
                directionalLight.color;
        }

        originalSkybox = RenderSettings.skybox;

        if (wrathEffects != null)
        {
            foreach (GameObject effect in wrathEffects)
            {
                if (effect != null)
                    effect.SetActive(false);
            }
        }

        CollectSources();
        UpdateDepletion();

        initialized = true;
        UpdateStatue();
    }

    private void CollectSources()
    {
        trackedSources.Clear();

        if (!triggerFromSourceDepletion)
            return;

        ElementSource[] sources =
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None
            );

        foreach (ElementSource source in sources)
        {
            if (source == null)
                continue;

            ElementData data =
                source.DefaultElement != null
                    ? source.DefaultElement
                    : source.grantsElement;

            if (data == null || wrathSourceTypes == null)
                continue;

            foreach (ElementId type in wrathSourceTypes)
            {
                if (data.id == type)
                {
                    trackedSources.Add(source);
                    break;
                }
            }
        }

        if (logEvents)
        {
            Debug.Log(
                GodName + ": Tracking " +
                trackedSources.Count +
                " qualifying sources.",
                this
            );
        }
    }

    private void UpdateDepletion()
    {
        int count = 0;

        foreach (ElementSource source in trackedSources)
        {
            if (source == null || source.IsDepleted)
                count++;
        }

        DepletedWrathSources = count;
    }

    private void Update()
    {
        if (!initialized ||
            (levelDirector != null &&
             levelDirector.Finished))
        {
            return;
        }

        UpdateDepletion();

        if (!WrathActive)
        {
            bool sourcesTriggered =
                triggerFromSourceDepletion &&
                trackedSources.Count > 0 &&
                DepletedWrathSources >=
                    sourcesToTriggerWrath;

            bool timeTriggered =
                triggerFromTime &&
                levelDirector != null &&
                levelDirector.SecondsRemaining <=
                    wrathAtSecondsRemaining;

            if (sourcesTriggered || timeTriggered)
                BeginWrath();
        }

        UpdateStatue();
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
        if (!Application.isPlaying ||
            WrathActive ||
            (levelDirector != null &&
             levelDirector.Finished))
        {
            return;
        }

        WrathActive = true;

        if (wrathEffects != null)
        {
            foreach (GameObject effect in wrathEffects)
            {
                if (effect != null)
                    effect.SetActive(true);
            }
        }

        if (directionalLight != null)
        {
            directionalLight.intensity =
                wrathLightIntensity;

            directionalLight.color =
                wrathLightColor;
        }

        if (changeSkyboxOnWrath &&
            wrathSkybox != null)
        {
            RenderSettings.skybox = wrathSkybox;
            DynamicGI.UpdateEnvironment();
        }

        UpdateStatue();

        eventsRunning = true;
        onWrathStarted?.Invoke();
        WrathBegan?.Invoke();

        if (logEvents)
        {
            Debug.Log(
                GodName + "'S WRATH HAS BEGUN! " +
                "Sources: " +
                DepletedWrathSources + "/" +
                trackedSources.Count,
                this
            );
        }
    }

    public void StopWrath()
    {
        if (!eventsRunning)
            return;

        eventsRunning = false;

        onWrathStopped?.Invoke();

        // WrathActive intentionally remains true
        // until the scene ends, so the statue
        // doesn't reset to its calm appearance.
    }

    [ContextMenu("TEST: Begin God Wrath")]
    public void TestBeginWrath()
    {
        if (Application.isPlaying)
            BeginWrath();
    }

    [ContextMenu("DEBUG: Source Depletion")]
    public void DebugSourceCount()
    {
        if (!Application.isPlaying)
            return;

        UpdateDepletion();

        Debug.Log(
            GodName + " depleted sources: " +
            DepletedWrathSources + "/" +
            trackedSources.Count,
            this
        );
    }

    private void OnDestroy()
    {
        if (eventsRunning)
            StopWrath();

        if (directionalLight != null)
        {
            directionalLight.intensity =
                originalLightIntensity;

            directionalLight.color =
                originalLightColor;
        }

        if (changeSkyboxOnWrath &&
            originalSkybox != null)
        {
            RenderSettings.skybox = originalSkybox;
        }
    }
}
