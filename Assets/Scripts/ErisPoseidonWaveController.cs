using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Straight, cardinal-direction Poseidon waves for Eris's flat arena.
/// Respects arena axes instead of introducing arbitrary diagonal rotations.
/// Preserve BeginWrath/StopWrath UnityEvent hookups.
/// </summary>
public class ErisPoseidonWaveController : MonoBehaviour
{
    [Header("Scene")]
    public Transform arenaCenter;
    public Transform player;
    public Transform waveParent;

    [Header("Arena (full dimensions = 2 x half dimensions)")]
    [Min(5f)] public float arenaHalfWidth = 32f;
    [Min(5f)] public float arenaHalfLength = 32f;
    [Tooltip("Off: straight along WORLD X/Z. On: aligned to Arena Center yaw, for rotated rectangular arenas.")]
    public bool followArenaCenterYaw = false;
    public float floorHeightOffset = .2f;

    [Header("Timing")]
    public bool attackImmediately = true;
    [Min(1f)] public float secondsBetweenWaves = 7f;
    [Min(0f)] public float warningSeconds = 1.5f;
    [Min(1f)] public float waveSpeed = 16f;
    [Range(1, 3)] public int maximumSimultaneousWaves = 2;

    [Header("Wave")]
    [Min(1f)] public float waveHeight = 3.2f;
    [Min(.2f)] public float waveThickness = 1.3f;
    [Min(0f)] public float extraWaveWidth = 1f;
    public Color waterColor = new Color(.08f, .65f, .92f, .52f);
    public Color warningColor = new Color(.35f, .88f, 1f, .6f);
    [Tooltip("Optional VFX. Prefab local X must run across the wave; Z points along movement.")]
    public GameObject customWaveVisual;
    [Tooltip("Corrects a custom prefab's model axes. 0 for the built-in wave.")]
    public Vector3 customVisualEulerOffset = Vector3.zero;

    [Header("Player impact")]
    [Min(0f)] public float hitDamage = 12f;
    [Min(0f)] public float pushVelocity = 10f;
    [Min(0f)] public float liftVelocity = 3f;
    [Min(0f)] public float playerHitHeight = 3.5f;

    [Header("Debug")]
    public bool testWrathOnStart;
    public bool logEvents;
    public bool wrathActive;

    private Coroutine spawnRoutine;
    private readonly List<ErisPoseidonWave> waves = new List<ErisPoseidonWave>();
    private readonly List<GameObject> warnings = new List<GameObject>();

    private void Start() { if (testWrathOnStart) BeginWrath(); }

    [ContextMenu("TEST: Begin Poseidon Wrath")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive) return;
        if (arenaCenter == null) arenaCenter = transform;
        if (player == null)
        {
            PlayerDurability found = FindFirstObjectByType<PlayerDurability>();
            if (found != null) player = found.transform;
        }
        wrathActive = true;
        spawnRoutine = StartCoroutine(SpawnWaves());
    }

    [ContextMenu("TEST: Stop Poseidon Wrath")]
    public void StopWrath()
    {
        wrathActive = false;
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        spawnRoutine = null;
        foreach (GameObject warning in warnings)
            if (warning != null) Destroy(warning);
        warnings.Clear();
        foreach (ErisPoseidonWave wave in waves)
            if (wave != null) Destroy(wave.gameObject);
        waves.Clear();
    }

    private IEnumerator SpawnWaves()
    {
        if (!attackImmediately) yield return new WaitForSeconds(secondsBetweenWaves);
        while (wrathActive)
        {
            waves.RemoveAll(w => w == null);
            if (waves.Count < maximumSimultaneousWaves)
                yield return StartCoroutine(LaunchWave());
            yield return new WaitForSeconds(secondsBetweenWaves);
        }
    }

    private IEnumerator LaunchWave()
    {
        // Explicit orthogonal basis for the arena, never a random diagonal angle.
        Quaternion arenaRotation = followArenaCenterYaw
            ? Quaternion.Euler(0f, arenaCenter.eulerAngles.y, 0f)
            : Quaternion.identity;
        Vector3 right = arenaRotation * Vector3.right;
        Vector3 forward = arenaRotation * Vector3.forward;
        Vector3 center = arenaCenter.position;
        int side = Random.Range(0, 4);
        Vector3 direction;
        Vector3 edge;
        float width, distance;
        switch (side)
        {
            case 0: // south -> north
                direction = forward; edge = -forward * arenaHalfLength;
                width = 2f * (arenaHalfWidth + extraWaveWidth); distance = 2f * arenaHalfLength;
                break;
            case 1: // north -> south
                direction = -forward; edge = forward * arenaHalfLength;
                width = 2f * (arenaHalfWidth + extraWaveWidth); distance = 2f * arenaHalfLength;
                break;
            case 2: // west -> east
                direction = right; edge = -right * arenaHalfWidth;
                width = 2f * (arenaHalfLength + extraWaveWidth); distance = 2f * arenaHalfWidth;
                break;
            default: // east -> west
                direction = -right; edge = right * arenaHalfWidth;
                width = 2f * (arenaHalfLength + extraWaveWidth); distance = 2f * arenaHalfWidth;
                break;
        }
        Vector3 start = center + edge + Vector3.up * floorHeightOffset;
        Quaternion waveRotation = Quaternion.LookRotation(direction, Vector3.up);
        // Wave's local X is always perpendicular to its travel direction.
        GameObject warning = GameObject.CreatePrimitive(PrimitiveType.Cube);
        warning.name = "Poseidon_Straight_Edge_Warning";
        warning.transform.SetParent(waveParent != null ? waveParent : transform, true);
        warning.transform.SetPositionAndRotation(start + Vector3.up * .04f, waveRotation);
        warning.transform.localScale = new Vector3(width, .08f, 1.25f);
        Collider col = warning.GetComponent<Collider>();
        if (col != null) Destroy(col);
        ErisPoseidonWave.ApplyColor(warning.GetComponent<Renderer>(), warningColor);
        warnings.Add(warning);
        if (logEvents) Debug.Log($"[ERIS / POSEIDON] Straight sweep: side {side}, direction {direction}", this);
        if (warningSeconds > 0f) yield return new WaitForSeconds(warningSeconds);
        warnings.Remove(warning);
        if (warning != null) Destroy(warning);
        if (!wrathActive) yield break;

        GameObject waveGO = new GameObject("Eris_Poseidon_Straight_Traveling_Wave");
        waveGO.transform.SetParent(waveParent != null ? waveParent : transform, true);
        waveGO.transform.SetPositionAndRotation(start, waveRotation);
        ErisPoseidonWave wave = waveGO.AddComponent<ErisPoseidonWave>();
        wave.Initialize(player, direction, width, distance, waveHeight, waveThickness,
            waveSpeed, hitDamage, pushVelocity, liftVelocity, playerHitHeight,
            waterColor, customWaveVisual);
        wave.SetCustomVisualRotation(customVisualEulerOffset);
        waves.Add(wave);
    }

    private void OnDisable() { if (Application.isPlaying) StopWrath(); }
}
