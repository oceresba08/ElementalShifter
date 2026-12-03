
using System.Collections.Generic;
using UnityEngine;

public class HadesWrathController : MonoBehaviour
{
    [Header("References")]
    public UnderworldWrathDirector levelDirector;
    public HadesSoulSpawner soulSpawner;
    public GodStatueVisual godStatue;

    [Header("Early Wrath")]
    public ElementId[] wrathSourceTypes =
{
    ElementId.Fire
};

    [Min(1)]
    public int sourcesToTriggerWrath = 2;

    [Header("Timed Wrath")]
    public bool triggerFromTime = true;

    [Min(0f)]
    public float wrathAtSecondsRemaining = 60f;

    [Header("Underworld Effects")]
    public GameObject[] wrathEffects;

    [Header("Debug")]
    public bool logEvents = true;

    public bool WrathActive { get; private set; }
    public int DepletedWrathSources { get; private set; }

    private readonly List<ElementSource> trackedSources =
        new List<ElementSource>();

    public float Anger01
    {
        get
        {
            if (WrathActive)
                return 1f;

            float sourceAnger = Mathf.Clamp01(
                (float)DepletedWrathSources /
                Mathf.Max(1, sourcesToTriggerWrath)
            );

            if (!triggerFromTime || levelDirector == null)
                return sourceAnger;

            float window =
                levelDirector.levelSeconds -
                wrathAtSecondsRemaining;

            float timeAnger = window > 0f
                ? Mathf.Clamp01(
                    (levelDirector.levelSeconds -
                     levelDirector.SecondsRemaining) / window
                )
                : 0f;

            return Mathf.Max(sourceAnger, timeAnger);
        }
    }

    private void Start()
    {
        if (levelDirector == null)
        {
            levelDirector =
                FindFirstObjectByType<UnderworldWrathDirector>();
        }

        if (soulSpawner == null)
        {
            soulSpawner =
                FindFirstObjectByType<HadesSoulSpawner>();
        }

        WrathActive = false;

        if (soulSpawner != null)
        {
            soulSpawner.StopSpawning();
            soulSpawner.spawnAutomatically = false;
        }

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
        RefreshStatue();
    }

    private void CollectSources()
    {
        trackedSources.Clear();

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
                "Hades tracking " + trackedSources.Count +
                " qualifying elemental sources.",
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
        if (levelDirector != null &&
            levelDirector.Finished)
            return;

        UpdateDepletion();
        RefreshStatue();

        if (WrathActive)
            return;

        bool sourceTrigger =
            trackedSources.Count > 0 &&
            DepletedWrathSources >= sourcesToTriggerWrath;

        bool timeTrigger =
            triggerFromTime &&
            levelDirector != null &&
            levelDirector.SecondsRemaining <=
                wrathAtSecondsRemaining;

        if (sourceTrigger || timeTrigger)
            BeginWrath();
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

        if (wrathEffects != null)
        {
            foreach (GameObject effect in wrathEffects)
            {
                if (effect != null)
                    effect.SetActive(true);
            }
        }

        if (soulSpawner != null)
            soulSpawner.StartSpawning();

        RefreshStatue();

        if (logEvents)
            Debug.Log("HADES'S WRATH HAS BEGUN!", this);
    }

    public void StopWrath()
    {
        if (soulSpawner != null)
            soulSpawner.StopSpawning();
    }

    [ContextMenu("TEST: Begin Hades Wrath")]
    public void TestBeginWrath()
    {
        if (Application.isPlaying)
            BeginWrath();
    }

    [ContextMenu("DEBUG: Source Count")]
    public void DebugSourceCount()
    {
        UpdateDepletion();

        Debug.Log(
            "Hades sources depleted: " +
            DepletedWrathSources + "/" +
            trackedSources.Count,
            this
        );
    }
}
