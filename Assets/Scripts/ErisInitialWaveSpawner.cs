using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Phase 1 only: spawns an initial, finite wave of Eris shadows.
/// Counts original enemies' Defeated events without spawning reinforcements.
/// The stable InitialCount is used for future Eris anger thresholds.
/// </summary>
public class ErisInitialWaveSpawner : MonoBehaviour
{
    [Header("Spawn Setup")]
    public ErisShadowHunter shadowPrefab;
    public Transform[] spawnPoints;
    public Transform spawnedParent;
    [Min(1)] public int initialEnemyCount = 10;
    [Min(0.1f)] public float navMeshSearchRadius = 6f;
    public bool spawnOnStart = true;

    [Header("Debug - Read Only During Play")]
    [SerializeField] private int initialCount;
    [SerializeField] private int initialDefeated;

    public int InitialCount => initialCount;
    public int InitialDefeated => initialDefeated;
    public int InitialRemaining => Mathf.Max(0, initialCount - initialDefeated);
    public float DefeatedFraction => initialCount > 0 ? (float)initialDefeated / initialCount : 0f;
    public event Action<int, int> OriginalEnemyDefeated;

    private readonly HashSet<EnemyLayers> tracked = new HashSet<EnemyLayers>();
    private bool spawned;

    private void Start()
    {
        if (spawnOnStart) SpawnInitialWave();
    }

    [ContextMenu("TEST: Spawn Eris Initial Wave")]
    public void SpawnInitialWave()
    {
        if (!Application.isPlaying || spawned) return;
        if (shadowPrefab == null || spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("[ERIS] Assign the Shadow Prefab and at least one Spawn Point.", this);
            return;
        }
        spawned = true;
        initialCount = 0;
        initialDefeated = 0;
        int attempts = Mathf.Max(initialEnemyCount * 3, initialEnemyCount);
        for (int i = 0; i < attempts && initialCount < initialEnemyCount; i++)
        {
            Transform marker = spawnPoints[i % spawnPoints.Length];
            if (marker == null) continue;
            Vector3 guess = marker.position;
            guess += new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f,
                UnityEngine.Random.Range(-1.5f, 1.5f));
            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, navMeshSearchRadius, NavMesh.AllAreas))
                continue;

            ErisShadowHunter shadow = Instantiate(shadowPrefab,
                hit.position, marker.rotation, spawnedParent);
            shadow.name = "Eris_Shadow_" + (initialCount + 1).ToString("00");
            EnemyLayers enemy = shadow.GetComponent<EnemyLayers>();
            if (enemy == null)
            {
                Debug.LogError("[ERIS] Shadow prefab needs EnemyLayers for damage and death tracking.", shadow);
                Destroy(shadow.gameObject);
                continue;
            }
            tracked.Add(enemy);
            enemy.Defeated += OnOriginalEnemyDefeated;
            initialCount++;
        }
        Debug.Log("[ERIS] Spawned " + initialCount + "/" + initialEnemyCount + " original shadows.", this);
    }

    private void OnOriginalEnemyDefeated(EnemyLayers enemy)
    {
        if (enemy == null || !tracked.Remove(enemy)) return;
        enemy.Defeated -= OnOriginalEnemyDefeated;
        initialDefeated++;
        OriginalEnemyDefeated?.Invoke(initialDefeated, initialCount);
        Debug.Log("[ERIS] Initial shadows defeated: " + initialDefeated + "/" + initialCount, this);
    }

    private void OnDestroy()
    {
        foreach (EnemyLayers enemy in tracked)
            if (enemy != null) enemy.Defeated -= OnOriginalEnemyDefeated;
        tracked.Clear();
    }
}
