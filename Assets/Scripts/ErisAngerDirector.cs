using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Eris: tracks only the opening wave for the emotion meter.
/// Extra diagnostics report any unseen/stuck initial enemies.
/// If an original is Destroyed without firing EnemyLayers.Defeated,
/// optionally treat its disappearance as a defeat to prevent softlocks.
/// Reinforcements never change the anger denominator.
/// </summary>
public class ErisAngerDirector : MonoBehaviour
{
    public enum Emotion { Amused, Delighted, Ecstatic }

    [Header("Original Enemy Tracking")]
    public ErisInitialWaveSpawner initialWaveSpawner;
    public bool autoRegisterOpeningEnemies = true;
    public bool spawnOpeningWaveIfNeeded = false;
    [Min(1)] public int initializationFrames = 2;
    public bool logEvents = true;

    [Header("Missing Enemy Safeguard")]
    [Tooltip("When an ORIGINAL enemy GameObject was Destroyed without invoking EnemyLayers.Defeated, treat it as eliminated. This does not count disabled or hidden enemies, and does not affect reinforcements.")]
    public bool countDestroyedOriginalsAsDefeated = true;
    [Min(0.1f)] public float verifyIntervalSeconds = 0.5f;
    [Tooltip("Print the remaining original enemy names and positions on phase transitions.")]
    public bool logRemainingOnThreshold = true;

    [Header("Read Only During Play")]
    [SerializeField] private int originalEnemyCount;
    [SerializeField] private int originalDefeated;
    [SerializeField] private bool trackingReady;
    [SerializeField] private bool halfwayReached;
    [SerializeField] private bool maximumReached;
    [SerializeField] private string[] remainingOriginals = Array.Empty<string>();

    public int OriginalEnemyCount => originalEnemyCount;
    public int OriginalDefeated => originalDefeated;
    public int OriginalRemaining => Mathf.Max(0, originalEnemyCount - originalDefeated);
    public float Anger01 => originalEnemyCount <= 0 ? 0f :
        Mathf.Clamp01((float)originalDefeated / originalEnemyCount);
    public float AngerPercent => Anger01 * 100f;
    public Emotion CurrentEmotion => Anger01 >= 1f ? Emotion.Ecstatic :
        Anger01 >= 0.5f ? Emotion.Delighted : Emotion.Amused;
    public bool TrackingReady => trackingReady;
    public bool HalfwayReached => halfwayReached;
    public bool MaximumReached => maximumReached;

    public event Action<int, int> KillCountChanged;
    public event Action<float> AngerChanged;
    public event Action HalfwayAngerReached;
    public event Action MaximumAngerReached;

    private sealed class OriginalRecord
    {
        public EnemyLayers enemy;
        public readonly string initialName;
        public Vector3 lastKnownPosition;
        public bool defeated;
        public OriginalRecord(EnemyLayers e)
        {
            enemy = e;
            initialName = e.gameObject.name;
            lastKnownPosition = e.transform.position;
        }
    }

    private readonly List<OriginalRecord> records = new List<OriginalRecord>();
    private readonly Dictionary<EnemyLayers, OriginalRecord> byEnemy = new Dictionary<EnemyLayers, OriginalRecord>();
    private Coroutine verifyRoutine;

    private IEnumerator Start()
    {
        if (spawnOpeningWaveIfNeeded && initialWaveSpawner != null)
            initialWaveSpawner.SpawnInitialWave();
        for (int i = 0; i < Mathf.Max(1, initializationFrames); i++)
            yield return null;
        if (autoRegisterOpeningEnemies)
        {
            // Finds active EnemyLayers in the current scene. Does not count Project prefabs.
            EnemyLayers[] enemies = FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None);
            foreach (EnemyLayers enemy in enemies) RegisterOriginalEnemy(enemy);
        }
        trackingReady = true;
        RefreshRemainingList();
        if (logEvents) Debug.Log($"[ERIS] Tracking {originalEnemyCount} original enemies. Inspect Remaining Originals in Play Mode.", this);
        NotifyChanged();
        verifyRoutine = StartCoroutine(VerifyOriginals());
    }

    /// <summary>Call only for additional ORIGINAL starting enemies, not reinforcements.</summary>
    public void RegisterOriginalEnemy(EnemyLayers enemy)
    {
        if (enemy == null) return;
        if (byEnemy.ContainsKey(enemy)) return;
        var rec = new OriginalRecord(enemy);
        records.Add(rec);
        byEnemy.Add(enemy, rec);
        enemy.Defeated += HandleEnemyDefeated;
        originalEnemyCount++;
        RefreshRemainingList();
        NotifyChanged();
    }

    private void HandleEnemyDefeated(EnemyLayers enemy)
    {
        if (ReferenceEquals(enemy, null)) return;
        OriginalRecord rec;
        if (!byEnemy.TryGetValue(enemy, out rec) || rec.defeated) return;
        enemy.Defeated -= HandleEnemyDefeated;
        rec.lastKnownPosition = enemy.transform.position;
        CompleteOriginal(rec, false);
    }

    private void CompleteOriginal(OriginalRecord rec, bool disappeared)
    {
        if (rec.defeated) return;
        rec.defeated = true;
        originalDefeated++;
        RefreshRemainingList();
        NotifyChanged();
        if (logEvents)
            Debug.Log($"[ERIS] {(disappeared ? "Missing/destroyed" : "Defeated")} original '{rec.initialName}' at {rec.lastKnownPosition:F1}: {originalDefeated}/{originalEnemyCount}", this);
        CheckThresholds();
    }

    private void CheckThresholds()
    {
        if (!halfwayReached && originalEnemyCount > 0 && Anger01 >= 0.5f)
        {
            halfwayReached = true;
            HalfwayAngerReached?.Invoke();
            if (logEvents) Debug.Log("[ERIS] HALF ANGER reached.", this);
            if (logRemainingOnThreshold) PrintRemainingOriginals();
        }
        if (!maximumReached && originalEnemyCount > 0 && Anger01 >= 1f)
        {
            maximumReached = true;
            MaximumAngerReached?.Invoke();
            if (logEvents) Debug.Log("[ERIS] MAX ANGER reached: final Wrath should begin.", this);
        }
    }

    private IEnumerator VerifyOriginals()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, verifyIntervalSeconds));
            if (!trackingReady) continue;
            // Unity destroyed objects compare == null even when managed reference still exists.
            // Snapshot the records as callbacks may fire while checking.
            foreach (OriginalRecord rec in records)
            {
                if (rec.defeated) continue;
                if (rec.enemy == null)
                {
                    if (countDestroyedOriginalsAsDefeated)
                        CompleteOriginal(rec, true);
                    continue;
                }
                rec.lastKnownPosition = rec.enemy.transform.position;
            }
            RefreshRemainingList();
        }
    }

    private void RefreshRemainingList()
    {
        var list = new List<string>();
        foreach (OriginalRecord rec in records)
        {
            if (rec.defeated) continue;
            if (rec.enemy == null)
                list.Add($"MISSING/DESTROYED: {rec.initialName} (last at {rec.lastKnownPosition:F1})");
            else
                list.Add($"{rec.enemy.name} at {rec.enemy.transform.position:F1} | active={rec.enemy.gameObject.activeInHierarchy} | EnemyLayers enabled={rec.enemy.enabled} | layers={rec.enemy.RemainingLayers}");
        }
        remainingOriginals = list.ToArray();
    }

    [ContextMenu("DEBUG: Print Remaining Original Enemies")]
    public void PrintRemainingOriginals()
    {
        RefreshRemainingList();
        if (remainingOriginals.Length == 0)
        {
            Debug.Log($"[ERIS] No original enemies remain. Count {originalDefeated}/{originalEnemyCount}", this);
            return;
        }
        Debug.Log("[ERIS] Remaining ORIGINAL enemies (not reinforcements):\n" + string.Join("\n", remainingOriginals), this);
    }

    private void NotifyChanged()
    {
        KillCountChanged?.Invoke(originalDefeated, originalEnemyCount);
        AngerChanged?.Invoke(Anger01);
    }

    private void OnDestroy()
    {
        if (verifyRoutine != null) StopCoroutine(verifyRoutine);
        foreach (OriginalRecord rec in records)
            if (rec.enemy != null) rec.enemy.Defeated -= HandleEnemyDefeated;
        records.Clear();
        byEnemy.Clear();
    }
}
