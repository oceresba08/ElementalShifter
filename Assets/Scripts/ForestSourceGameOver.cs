
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ForestSourceGameOver : MonoBehaviour
{
    [Header("References")]
    public ForestWrathDirector director;

    [Header("Settings")]
    [Min(0.1f)]
    public float checkInterval = 0.25f;

    public bool logStatus = true;

    private readonly List<ElementSource> sources =
        new List<ElementSource>();

    private bool gameOverTriggered;

    private IEnumerator Start()
    {
        if (director == null)
        {
            director =
                FindFirstObjectByType<ForestWrathDirector>();
        }

        // Allow all sources to finish initialization.
        yield return null;

        ElementSource[] found =
            FindObjectsByType<ElementSource>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        sources.AddRange(found);

        if (logStatus)
        {
            Debug.Log(
                "Forest Source Monitor: Tracking " +
                sources.Count + " original sources.",
                this
            );
        }

        if (sources.Count == 0)
        {
            Debug.LogWarning(
                "No ElementSource components found. " +
                "Game Over monitoring cannot start.",
                this
            );
            yield break;
        }

        while (!gameOverTriggered)
        {
            CheckSources();

            yield return new WaitForSecondsRealtime(
                Mathf.Max(0.1f, checkInterval)
            );
        }
    }

    private void CheckSources()
    {
        if (director == null ||
            director.Finished ||
            gameOverTriggered)
        {
            return;
        }

        int remaining = 0;

        foreach (ElementSource source in sources)
        {
            // A destroyed original source also
            // counts as no longer available.
            if (source != null && !source.IsDepleted)
            {
                remaining++;
            }
        }

        if (remaining > 0)
            return;

        gameOverTriggered = true;

        Debug.Log(
            "GAME OVER: All original elemental " +
            "sources are depleted!",
            this
        );

        director.Lose(
            "ALL ELEMENT SOURCES EXHAUSTED"
        );
    }

    [ContextMenu("DEBUG: Check Source Status")]
    public void DebugSourceStatus()
    {
        int remaining = 0;

        foreach (ElementSource source in sources)
        {
            if (source != null && !source.IsDepleted)
                remaining++;
        }

        Debug.Log(
            "Source Monitor: " +
            remaining + "/" + sources.Count +
            " sources remaining. Director finished: " +
            (director != null && director.Finished),
            this
        );
    }
}
