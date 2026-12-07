using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Short cardinal-direction waves with random lateral lanes.
public class ErisPoseidonWaveController : MonoBehaviour
{
    [Header("Scene")]
    public Transform arenaCenter;
    public Transform player;
    public Transform waveParent;
    [Header("Arena (full dimensions = 2 x half dimensions)")]
    [Min(5f)] public float arenaHalfWidth = 32f;
    [Min(5f)] public float arenaHalfLength = 32f;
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
    [Range(.1f, .8f)] public float waveWidthFraction = .35f;
    [Range(0f, 1f)] public float playerLaneBias = .35f;
    public Color waterColor = new Color(.08f, .65f, .92f, .52f);
    public Color warningColor = new Color(.35f, .88f, 1f, .6f);
    public GameObject customWaveVisual;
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
        foreach (GameObject warning in warnings) if (warning != null) Destroy(warning);
        warnings.Clear();
        foreach (ErisPoseidonWave wave in waves) if (wave != null) Destroy(wave.gameObject);
        waves.Clear();
    }
    private IEnumerator SpawnWaves()
    {
        if (!attackImmediately) yield return new WaitForSeconds(secondsBetweenWaves);
        while (wrathActive)
        {
            waves.RemoveAll(w => w == null);
            if (waves.Count < maximumSimultaneousWaves) yield return LaunchWave();
            yield return new WaitForSeconds(secondsBetweenWaves);
        }
    }
    private IEnumerator LaunchWave()
    {
        Quaternion rotation = followArenaCenterYaw ? Quaternion.Euler(0, arenaCenter.eulerAngles.y, 0) : Quaternion.identity;
        Vector3 right = rotation * Vector3.right, forward = rotation * Vector3.forward;
        Vector3 center = arenaCenter.position;
        int side = Random.Range(0, 4);
        Vector3 direction, edge;
        float acrossHalf, travelHalf;
        switch (side)
        {
            case 0: direction = forward; edge = -forward * arenaHalfLength; acrossHalf = arenaHalfWidth; travelHalf = arenaHalfLength; break;
            case 1: direction = -forward; edge = forward * arenaHalfLength; acrossHalf = arenaHalfWidth; travelHalf = arenaHalfLength; break;
            case 2: direction = right; edge = -right * arenaHalfWidth; acrossHalf = arenaHalfLength; travelHalf = arenaHalfWidth; break;
            default: direction = -right; edge = right * arenaHalfWidth; acrossHalf = arenaHalfLength; travelHalf = arenaHalfWidth; break;
        }
        Quaternion waveRotation = Quaternion.LookRotation(direction, Vector3.up);
        Vector3 lateral = waveRotation * Vector3.right;
        // Keep the playable arena dimensions unchanged; shorten only the moving wall.
        float span = acrossHalf * 2f;
        float width = Mathf.Clamp(span * waveWidthFraction + extraWaveWidth * 2f, span * .1f, span * .8f);
        float laneLimit = Mathf.Max(0, acrossHalf - width * .5f);
        float lane = Random.Range(-laneLimit, laneLimit);
        if (player != null)
        {
            float target = Mathf.Clamp(Vector3.Dot(player.position - center, lateral), -laneLimit, laneLimit);
            lane = Mathf.Lerp(lane, target, playerLaneBias);
        }
        Vector3 start = center + edge + lateral * lane + Vector3.up * floorHeightOffset;
        float distance = travelHalf * 2f;
        GameObject warning = GameObject.CreatePrimitive(PrimitiveType.Cube);
        warning.name = "Poseidon_Short_Wave_Warning";
        warning.transform.SetParent(waveParent != null ? waveParent : transform, true);
        warning.transform.SetPositionAndRotation(start + Vector3.up * .04f, waveRotation);
        warning.transform.localScale = new Vector3(width, .08f, 1.25f);
        Collider col = warning.GetComponent<Collider>();
        if (col != null) { col.enabled = false; Destroy(col); }
        ErisPoseidonWave.ApplyColor(warning.GetComponent<Renderer>(), warningColor);
        warnings.Add(warning);
        if (logEvents) Debug.Log($"[ERIS / POSEIDON] Side {side}, width {width:F1}, lane {lane:F1}", this);
        if (warningSeconds > 0f) yield return new WaitForSeconds(warningSeconds);
        warnings.Remove(warning);
        if (warning != null) Destroy(warning);
        if (!wrathActive) yield break;
        GameObject waveGO = new GameObject("Eris_Poseidon_Short_Traveling_Wave");
        waveGO.transform.SetParent(waveParent != null ? waveParent : transform, true);
        waveGO.transform.SetPositionAndRotation(start, waveRotation);
        ErisPoseidonWave wave = waveGO.AddComponent<ErisPoseidonWave>();
        wave.Initialize(player, direction, width, distance, waveHeight, waveThickness, waveSpeed, hitDamage, pushVelocity, liftVelocity, playerHitHeight, waterColor, customWaveVisual);
        wave.SetCustomVisualRotation(customVisualEulerOffset);
        waves.Add(wave);
    }
    private void OnDisable() { if (Application.isPlaying) StopWrath(); }
}
