using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Eris Phase 3: buffs ALL live EnemyLayers (shadows and regular Voids),
/// and summons a FINITE final wave of new shadow hunters.
/// The initial anger denominator is never changed.
/// </summary>
public class ErisChaosDirector : MonoBehaviour
{
    [Header("Existing scene systems")]
    public ErisAngerDirector angerDirector;
    public ErisVictoryDirector victoryDirector;

    [Header("Shadow reinforcement setup")]
    public ErisShadowHunter shadowPrefab;
    public Transform[] spawnPoints;
    public Transform spawnedParent;
    [Min(0)] public int totalReinforcements = 6;
    [Min(0f)] public float secondsBetweenSpawns = 2f;
    [Min(0.5f)] public float navMeshSearchRadius = 6f;
    [Min(1)] public int maxSpawnAttemptsPerEnemy = 12;

    [Header("50% Anger: mild empowerment")]
    [Min(1f)] public float halfwaySpeedMultiplier = 1.12f;
    [Min(1f)] public float halfwayDamageMultiplier = 1.10f;
    [Min(1f)] public float halfwayAttackRateMultiplier = 1.10f;

    [Header("100% Anger: Eris's own Wrath")]
    [Min(1f)] public float finalSpeedMultiplier = 1.35f;
    [Min(1f)] public float finalDamageMultiplier = 1.40f;
    [Min(1f)] public float finalAttackRateMultiplier = 1.25f;
    [Tooltip("Add an extra same-element EnemyLayers shell to existing enemies. Off by default to preserve the original one-layer shadow design.")]
    public bool extraProtectionLayer = false;

    [Header("Diagnostics (Play Mode)")]
    [SerializeField] private int currentPhase;
    [SerializeField] private int reinforcementSpawned;
    [SerializeField] private bool reinforcementWaveComplete;
    public bool logEvents = true;
    public int CurrentPhase => currentPhase;
    public int ReinforcementsSpawned => reinforcementSpawned;
    public bool ReinforcementWaveComplete => reinforcementWaveComplete;

    private Coroutine wave;
    private bool subscribed;

    private void Start()
    {
        if (angerDirector == null) angerDirector = FindFirstObjectByType<ErisAngerDirector>();
        if (victoryDirector == null) victoryDirector = FindFirstObjectByType<ErisVictoryDirector>();
        if (angerDirector == null)
        {
            Debug.LogError("[ERIS] Assign ErisAngerDirector to Chaos Director.", this);
            enabled = false;
            return;
        }
        angerDirector.HalfwayAngerReached += HandleHalfway;
        angerDirector.MaximumAngerReached += HandleMaximum;
        subscribed = true;
        // Handles scripts starting after anger already progressed.
        if (angerDirector.MaximumReached) HandleMaximum();
        else if (angerDirector.HalfwayReached) HandleHalfway();
    }

    private void Update()
    {
        // Also buff Elemental Voids that are spawned or enabled after a phase begins.
        if (currentPhase == 0) return;
        // Recheck periodically rather than every frame.
        if (Time.frameCount % 30 != 0) return;
        EmpowerAllLiving();
    }

    private void HandleHalfway()
    {
        if (currentPhase >= 1) return;
        currentPhase = 1;
        EmpowerAllLiving();
        if (logEvents) Debug.Log("[ERIS] Half anger: her Void army grows stronger!", this);
    }

    private void HandleMaximum()
    {
        if (currentPhase >= 2) return;
        currentPhase = 2;
        reinforcementWaveComplete = false;
        // Reserve the final battle before spawning so victory cannot happen between waves.
        if (victoryDirector != null) victoryDirector.NotifyFinalWrathStarted();
        EmpowerAllLiving();
        if (logEvents) Debug.Log("[ERIS] FINAL WRATH: shadow reinforcements incoming!", this);
        wave = StartCoroutine(SpawnFinalWave());
    }

    private void EmpowerAllLiving()
    {
        EnemyLayers[] all = FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None);
        foreach (EnemyLayers enemy in all)
        {
            if (enemy == null || enemy.CurrentLayer == null) continue;
            ErisEnemyEmpowerment buff = enemy.GetComponent<ErisEnemyEmpowerment>();
            if (buff == null) buff = enemy.gameObject.AddComponent<ErisEnemyEmpowerment>();
            if (currentPhase == 1)
                buff.ApplyPhase(1, halfwaySpeedMultiplier, halfwayDamageMultiplier,
                    halfwayAttackRateMultiplier, false);
            else
                buff.ApplyPhase(2, finalSpeedMultiplier, finalDamageMultiplier,
                    finalAttackRateMultiplier, extraProtectionLayer);
        }
    }

    private IEnumerator SpawnFinalWave()
    {
        if (totalReinforcements > 0 && (shadowPrefab == null || spawnPoints == null || spawnPoints.Length == 0))
            Debug.LogError("[ERIS] Assign Shadow Prefab and at least one Spawn Point. No reinforcements will spawn.", this);
        for (int i = 0; i < totalReinforcements; i++)
        {
            if (shadowPrefab == null || spawnPoints == null || spawnPoints.Length == 0) break;
            bool succeeded = false;
            for (int attempt = 0; attempt < Mathf.Max(1, maxSpawnAttemptsPerEnemy); attempt++)
            {
                Transform marker = spawnPoints[Random.Range(0, spawnPoints.Length)];
                if (marker == null) continue;
                Vector3 candidate = marker.position + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, navMeshSearchRadius, NavMesh.AllAreas)) continue;
                ErisShadowHunter shadow = Instantiate(shadowPrefab, hit.position, marker.rotation, spawnedParent);
                shadow.name = "Eris_Reinforcement_" + (reinforcementSpawned + 1).ToString("00");
                if (shadow.GetComponent<EnemyLayers>() == null)
                {
                    Debug.LogError("[ERIS] Reinforcement prefab requires EnemyLayers.", shadow);
                    Destroy(shadow.gameObject);
                    continue;
                }
                ErisEnemyEmpowerment buff = shadow.GetComponent<ErisEnemyEmpowerment>();
                if (buff == null) buff = shadow.gameObject.AddComponent<ErisEnemyEmpowerment>();
                buff.ApplyPhase(2, finalSpeedMultiplier, finalDamageMultiplier, finalAttackRateMultiplier, extraProtectionLayer);
                reinforcementSpawned++;
                succeeded = true;
                break;
            }
            if (!succeeded) Debug.LogWarning("[ERIS] Could not find valid NavMesh spawn for reinforcement " + (i + 1), this);
            if (secondsBetweenSpawns > 0f) yield return new WaitForSeconds(secondsBetweenSpawns);
            else yield return null;
        }
        reinforcementWaveComplete = true;
        if (victoryDirector != null) victoryDirector.NotifyAllReinforcementsSpawned();
        if (logEvents) Debug.Log("[ERIS] Final wave complete. Spawned " + reinforcementSpawned + ". Defeat every remaining Void to win.", this);
        wave = null;
    }

    [ContextMenu("TEST: Trigger Half Anger")]
    public void TestHalf() { if (Application.isPlaying) HandleHalfway(); }
    [ContextMenu("TEST: Trigger Eris Final Wrath")]
    public void TestMaximum() { if (Application.isPlaying) HandleMaximum(); }

    private void OnDestroy()
    {
        if (subscribed && angerDirector != null)
        {
            angerDirector.HalfwayAngerReached -= HandleHalfway;
            angerDirector.MaximumAngerReached -= HandleMaximum;
        }
    }
}
