
using System.Collections.Generic;
using UnityEngine;

public class PoseidonWrathController : MonoBehaviour
{
    [Header("References")]
    public IslandWrathDirector levelDirector;
    public PoseidonWaveSpawner waveSpawner;
    public GodStatueVisual godStatue;

    [Header("Early Wrath")]
    [Min(1)] public int waterSourcesToTriggerWrath = 2;

    [Header("Timed Wrath")]
    public bool triggerFromTime = true;
    [Min(0f)] public float wrathAtSecondsRemaining = 60f;

    [Header("Wrath Atmosphere")]
    public GameObject[] wrathEffects;

    [Header("Debug")]
    public bool logEvents = true;

    public bool WrathActive { get; private set; }
    public int DepletedWaterSources { get; private set; }

    private readonly List<ElementSource> waterSources =
        new List<ElementSource>();

    public float Anger01
    {
        get
        {
            if (WrathActive)
                return 1f;

            float sourceAnger = Mathf.Clamp01(
                (float)DepletedWaterSources /
                Mathf.Max(1, waterSourcesToTriggerWrath)
            );

            if (!triggerFromTime ||
                levelDirector == null)
                return sourceAnger;

            float total = levelDirector.levelSeconds;
            float remaining =
                levelDirector.SecondsRemaining;

            float window =
                total - wrathAtSecondsRemaining;

            float timeAnger = window > 0f
                ? Mathf.Clamp01(
                    (total - remaining) / window
                )
                : 0f;

            return Mathf.Max(sourceAnger, timeAnger);
        }
    }

    private void Start()
    {
        if (levelDirector == null)
            levelDirector =
                FindFirstObjectByType<IslandWrathDirector>();

        if (waveSpawner == null)
            waveSpawner =
                FindFirstObjectByType<PoseidonWaveSpawner>();

        WrathActive = false;

        if (waveSpawner != null)
            waveSpawner.StopSpawning();

        foreach (GameObject effect in wrathEffects)
        {
            if (effect != null)
                effect.SetActive(false);
        }

        foreach (ElementSource source in
            FindObjectsByType<ElementSource>(
                FindObjectsSortMode.None))
        {
            if (source == null)
                continue;

            ElementData data =
                source.DefaultElement != null
                    ? source.DefaultElement
                    : source.grantsElement;

            if (data != null &&
                data.id == ElementId.Water)
            {
                waterSources.Add(source);
            }
        }

        if (logEvents)
        {
            Debug.Log(
                "Poseidon tracking " +
                waterSources.Count +
                " Water sources.",
                this
            );
        }

        RefreshStatue();
    }

    private void Update()
    {
        if (levelDirector != null &&
            levelDirector.Finished)
            return;

        UpdateDepletedWaterSources();
        RefreshStatue();

        if (WrathActive)
            return;

        bool depletedEnough =
            DepletedWaterSources >=
            waterSourcesToTriggerWrath;

        bool timeReached =
            triggerFromTime &&
            levelDirector != null &&
            levelDirector.SecondsRemaining <=
                wrathAtSecondsRemaining;

        if (depletedEnough || timeReached)
            BeginWrath();
    }

    private void UpdateDepletedWaterSources()
    {
        int depleted = 0;

        foreach (ElementSource source in waterSources)
        {
            if (source == null || source.IsDepleted)
                depleted++;
        }

        DepletedWaterSources = depleted;
    }

    private void RefreshStatue()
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
        if (WrathActive ||
            (levelDirector != null &&
             levelDirector.Finished))
            return;

        WrathActive = true;

        foreach (GameObject effect in wrathEffects)
        {
            if (effect != null)
                effect.SetActive(true);
        }

        if (waveSpawner != null)
            waveSpawner.StartSpawning();

        RefreshStatue();

        if (logEvents)
        {
            Debug.Log(
                "POSEIDON'S WRATH HAS BEGUN!",
                this
            );
        }
    }

    public void StopWrath()
    {
        if (waveSpawner != null)
            waveSpawner.StopSpawning();
    }

    [ContextMenu("TEST: Activate Poseidon Wrath")]
    public void TestWrath()
    {
        if (Application.isPlaying)
            BeginWrath();
    }
}
