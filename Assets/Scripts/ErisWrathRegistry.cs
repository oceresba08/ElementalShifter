using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 4: collects one arena adapter per god. No automatic selection yet.
/// Phase 5 will request random distinct Wraths from this registry.
/// </summary>
public class ErisWrathRegistry : MonoBehaviour
{
    public ErisArenaWrath[] wrathAdapters;
    public bool discoverChildrenOnAwake = true;
    private readonly HashSet<ErisArenaWrath.God> started = new HashSet<ErisArenaWrath.God>();
    public int StartedCount => started.Count;

    private void Awake()
    {
        if (discoverChildrenOnAwake)
            wrathAdapters = GetComponentsInChildren<ErisArenaWrath>(true);
    }

    public bool StartGod(ErisArenaWrath.God god)
    {
        if (started.Contains(god)) return false;
        foreach (ErisArenaWrath adapter in wrathAdapters)
        {
            if (adapter == null || adapter.god != god) continue;
            started.Add(god);
            adapter.BeginWrath();
            return true;
        }
        Debug.LogWarning("[ERIS] No Wrath adapter assigned for " + god, this);
        return false;
    }

    public bool StartRandomImitation()
    {
        List<ErisArenaWrath.God> candidates = new List<ErisArenaWrath.God>();
        foreach (ErisArenaWrath adapter in wrathAdapters)
        {
            if (adapter == null || adapter.god == ErisArenaWrath.God.Eris ||
                started.Contains(adapter.god) || candidates.Contains(adapter.god)) continue;
            candidates.Add(adapter.god);
        }
        if (candidates.Count == 0) return false;
        return StartGod(candidates[Random.Range(0, candidates.Count)]);
    }

    [ContextMenu("TEST: Start Random Imitation")]
    public void TestStartRandom() { if (Application.isPlaying) StartRandomImitation(); }

    [ContextMenu("TEST: Start Eris Wrath")]
    public void TestStartEris() { if (Application.isPlaying) StartGod(ErisArenaWrath.God.Eris); }

    [ContextMenu("TEST: Stop All")]
    public void StopAll()
    {
        foreach (ErisArenaWrath adapter in wrathAdapters)
            if (adapter != null) adapter.StopWrath();
        started.Clear();
    }

    private void OnDisable() { if (Application.isPlaying) StopAll(); }
}
