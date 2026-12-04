
using System.Collections.Generic;
using UnityEngine;

public class AthenaWrathCoverageController : MonoBehaviour
{
    [Header("References")]
    public AthenaTileManager manager;

    [Header("Countdown")]
    [Min(1f)] public float levelDurationSeconds = 180f;
    [Min(1f)] public float startAtRemainingSeconds = 60f;

    [Tooltip("Enable when another timer calls SetSecondsRemaining.")]
    public bool useExternalTimer = false;

    [Header("Coverage")]
    [Range(0f, 1f)]
    public float targetCoverage = 0.9f;

    [Min(0f)] public float spikeWarningSeconds = 0.3f;

    [Header("Debug")]
    public float secondsRemaining;
    public int eligibleTiles;
    public int targetSpikeCount;
    public int currentSpikes;
    public bool logProgress = false;

    private readonly List<AthenaLabyrinthTile> candidates =
        new List<AthenaLabyrinthTile>();

    private float elapsed;
    private int requestedSpikes;
    private bool initialized;

    void Start()
    {
        if (manager == null)
            manager = GetComponent<AthenaTileManager>();

        if (manager == null)
        {
            Debug.LogError(
                "AthenaWrathCoverageController needs AthenaTileManager.",
                this);
            enabled = false;
            return;
        }

        secondsRemaining = levelDurationSeconds;
        BuildTileList();
    }

    void BuildTileList()
    {
        candidates.Clear();

        AthenaLabyrinthTile[] tiles =
            FindObjectsByType<AthenaLabyrinthTile>(
                FindObjectsSortMode.None);

        foreach (AthenaLabyrinthTile tile in tiles)
        {
            if (tile == null || tile.manager != manager)
                continue;

            if (tile.CanActivateSpikes())
                candidates.Add(tile);
        }

        // Shuffle so every run has a different
        // distribution across the labyrinth.
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            AthenaLabyrinthTile temp = candidates[i];
            candidates[i] = candidates[j];
            candidates[j] = temp;
        }

        eligibleTiles = candidates.Count;

        targetSpikeCount = Mathf.CeilToInt(
            eligibleTiles * targetCoverage);

        requestedSpikes = 0;
        initialized = true;

        if (eligibleTiles == 0)
            Debug.LogWarning(
                "Athena Wrath found no spike-eligible tiles.",
                this);
    }

    void Update()
    {
        if (!initialized)
            return;

        if (!useExternalTimer)
        {
            elapsed += Time.deltaTime;
            secondsRemaining = Mathf.Max(
                0f,
                levelDurationSeconds - elapsed);
        }

        float window = Mathf.Max(
            1f, startAtRemainingSeconds);

        if (secondsRemaining > window)
            return;

        float progress = Mathf.Clamp01(
            1f - secondsRemaining / window);

        // Smooth escalation through the final minute.
        float escalation = Mathf.SmoothStep(
            0f, 1f, progress);

        int desiredCount = Mathf.CeilToInt(
            targetSpikeCount * escalation);

        if (secondsRemaining <= 0f)
            desiredCount = targetSpikeCount;

        ActivateUntil(desiredCount);

        currentSpikes = 0;

        foreach (AthenaLabyrinthTile tile in candidates)
        {
            if (tile != null && tile.IsSpiked)
                currentSpikes++;
        }
    }

    void ActivateUntil(int desiredCount)
    {
        int limit = Mathf.Min(
            desiredCount,
            candidates.Count);

        while (requestedSpikes < limit)
        {
            AthenaLabyrinthTile tile =
                candidates[requestedSpikes];

            requestedSpikes++;

            if (tile == null)
                continue;

            if (tile.CanActivateSpikes())
            {
                float warning =
                    secondsRemaining <= spikeWarningSeconds
                    ? 0f
                    : spikeWarningSeconds;

                tile.BeginSpikeWarning(warning);
            }
        }

        if (logProgress && desiredCount > 0 &&
            Time.frameCount % 120 == 0)
        {
            Debug.Log(
                "[ATHENA WRATH] " +
                currentSpikes + "/" + targetSpikeCount +
                " spiked.", this);
        }
    }

    // Call this from an existing level timer
    // when Use External Timer is enabled.
    public void SetSecondsRemaining(float seconds)
    {
        useExternalTimer = true;

        secondsRemaining = Mathf.Max(
            0f, seconds);
    }
}
