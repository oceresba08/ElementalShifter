using System.Collections;
using UnityEngine;

// Call BeginWrath from the existing TownWrathSystem when Nyx's Wrath starts.
public class NyxWrathHazardDirector : MonoBehaviour
{
    [Header("Existing prefabs in the scene")]
    public NyxShadowPendulum[] pendulums;
    public NyxVoidHole[] holes;

    [Header("Escalation")]
    [Min(0.1f)] public float pendulumInterval = 5f;
    [Min(0.1f)] public float holeInterval = 7f;
    public bool randomizeOrder = true;
    public bool testWrathOnStart = false;

    public bool IsActive { get; private set; }
    private Coroutine sequence;

    void Start()
    {
        if (pendulums == null || pendulums.Length == 0)
            pendulums = FindObjectsByType<NyxShadowPendulum>(FindObjectsSortMode.None);
        if (holes == null || holes.Length == 0)
            holes = FindObjectsByType<NyxVoidHole>(FindObjectsSortMode.None);
        if (testWrathOnStart) BeginWrath();
    }

    [ContextMenu("TEST: Begin Nyx Wrath")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || IsActive) return;
        IsActive = true;
        if (randomizeOrder)
        {
            Shuffle(pendulums);
            Shuffle(holes);
        }
        sequence = StartCoroutine(Escalate());
    }

    IEnumerator Escalate()
    {
        int p = 0, h = 0;
        float nextP = 0f, nextH = 0f, elapsed = 0f;
        while (p < pendulums.Length || h < holes.Length)
        {
            if (p < pendulums.Length && elapsed >= nextP)
            {
                if (pendulums[p] != null) pendulums[p].Activate();
                p++; nextP += pendulumInterval;
            }
            if (h < holes.Length && elapsed >= nextH)
            {
                if (holes[h] != null) holes[h].Open();
                h++; nextH += holeInterval;
            }
            yield return null;
            elapsed += Time.deltaTime;
        }
        sequence = null;
    }

    public void StopWrath()
    {
        if (sequence != null) StopCoroutine(sequence);
        sequence = null;
        IsActive = false;
        foreach (NyxShadowPendulum p in pendulums)
            if (p != null) p.Deactivate();
    }

    static void Shuffle<T>(T[] items)
    {
        for (int i = items.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T temp = items[i]; items[i] = items[j]; items[j] = temp;
        }
    }
}
