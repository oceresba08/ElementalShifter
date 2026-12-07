
using System.Collections.Generic;
using UnityEngine;

public class ZeusLightningSpawner : MonoBehaviour
{
    [Header("References")]
    public ZeusLightningStrike lightningPrefab;
    public Transform player;
    public EnvironmentWrathDirector environmentDirector;

    // Retained for compatibility with old scripts.
    // No longer used to control spawning.
    [HideInInspector]
    public ZeusWrathController zeusWrath;

    [HideInInspector]
    public MountainWrathDirector levelDirector;

    [Header("Activation")]
    public bool onlySpawnDuringWrath = true;
    public bool testSpawningImmediately = false;

    [Header("Timing")]
    [Min(0.2f)]
    public float minSecondsBetweenStrikes = 3f;

    [Min(0.2f)]
    public float maxSecondsBetweenStrikes = 5f;

    [Header("Strike Spread")]
    [Min(0f)]
    public float minimumDistanceFromPlayer = 4f;

    [Min(0.1f)]
    public float maximumDistanceFromPlayer = 14f;

    [Min(0f)]
    public float minimumDistanceBetweenStrikes = 7f;

    [Range(1, 8)]
    public int strikesPerWave = 2;

    [Range(1, 30)]
    public int placementAttempts = 15;

    [Header("Ground Detection")]
    public LayerMask groundMask = ~0;

    [Min(1f)]
    public float raycastHeight = 60f;

    [Min(1f)]
    public float raycastDistance = 150f;

    [Header("Debug")]
    public bool logStrikes = false;

    [SerializeField]
    private bool wrathActive;

    public bool WrathActive => wrathActive;

    private float nextStrikeTime;
    private bool wasSpawning;

    private void Start()
    {
        FindReferences();
    }

    private void FindReferences()
    {
        if (player == null)
        {
            PlayerElements found =
                FindFirstObjectByType<PlayerElements>();

            if (found != null)
                player = found.transform;
        }

        if (environmentDirector == null)
        {
            environmentDirector =
                FindFirstObjectByType<
                    EnvironmentWrathDirector>();
        }
    }

    // ==========================================
    // UNIVERSAL WRATH EVENTS
    // ==========================================

    public void StartSpawning()
    {
        if (wrathActive)
            return;

        FindReferences();

        if (environmentDirector != null &&
            environmentDirector.Finished)
        {
            return;
        }

        wrathActive = true;
        wasSpawning = false;

        if (logStrikes)
        {
            Debug.Log(
                "[ZEUS] Lightning spawning activated.",
                this
            );
        }
    }

    public void StopSpawning()
    {
        wrathActive = false;
        wasSpawning = false;

        if (logStrikes)
        {
            Debug.Log(
                "[ZEUS] Lightning spawning stopped.",
                this
            );
        }
    }

    // Optional alternative event names.

    public void BeginWrath()
    {
        StartSpawning();
    }

    public void StopWrath()
    {
        StopSpawning();
    }

    // ==========================================
    // SPAWNING LOOP
    // ==========================================

    private void Update()
    {
        if (player == null || lightningPrefab == null)
            return;

        if (environmentDirector != null &&
            environmentDirector.Finished)
        {
            if (wrathActive || wasSpawning)
                StopSpawning();

            return;
        }

        bool canSpawn =
            testSpawningImmediately ||
            !onlySpawnDuringWrath ||
            wrathActive;

        if (!canSpawn)
        {
            wasSpawning = false;
            return;
        }

        if (Time.timeScale <= 0f)
            return;

        if (!wasSpawning)
        {
            wasSpawning = true;
            ScheduleNextWave();
        }

        if (Time.time < nextStrikeTime)
            return;

        SpawnWave();
        ScheduleNextWave();
    }

    private void ScheduleNextWave()
    {
        float minimum = Mathf.Max(
            0.2f,
            minSecondsBetweenStrikes
        );

        float maximum = Mathf.Max(
            minimum,
            maxSecondsBetweenStrikes
        );

        nextStrikeTime =
            Time.time + Random.Range(minimum, maximum);
    }

    // ==========================================
    // LIGHTNING WAVES
    // ==========================================

    private void SpawnWave()
    {
        if (player == null || lightningPrefab == null)
            return;

        if (environmentDirector != null &&
            environmentDirector.Finished)
        {
            return;
        }

        List<Vector3> positions =
            new List<Vector3>();

        for (int i = 0; i < strikesPerWave; i++)
        {
            if (TryFindStrikePosition(
                positions,
                out Vector3 position))
            {
                positions.Add(position);

                ZeusLightningStrike strike =
                    Instantiate(
                        lightningPrefab,
                        position,
                        Quaternion.identity
                    );

                strike.BeginStrike(position);

                if (logStrikes)
                {
                    Debug.Log(
                        "Zeus lightning target: " + position,
                        this
                    );
                }
            }
        }
    }

    // ==========================================
    // RANDOM GROUND PLACEMENT
    // ==========================================

    private bool TryFindStrikePosition(
        List<Vector3> existingPositions,
        out Vector3 result)
    {
        result = Vector3.zero;

        float minimum = Mathf.Max(
            0f,
            minimumDistanceFromPlayer
        );

        float maximum = Mathf.Max(
            minimum + 0.1f,
            maximumDistanceFromPlayer
        );

        for (int attempt = 0;
             attempt < placementAttempts;
             attempt++)
        {
            Vector2 direction =
                Random.insideUnitCircle.normalized;

            if (direction.sqrMagnitude < 0.01f)
                direction = Vector2.right;

            float distance =
                Random.Range(minimum, maximum);

            Vector3 candidate =
                player.position +
                new Vector3(
                    direction.x * distance,
                    0f,
                    direction.y * distance
                );

            Vector3 rayOrigin =
                candidate +
                Vector3.up * raycastHeight;

            if (!Physics.Raycast(
                rayOrigin,
                Vector3.down,
                out RaycastHit hit,
                raycastDistance,
                groundMask,
                QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            Vector3 position =
                hit.point + Vector3.up * 0.05f;

            bool tooClose = false;

            foreach (Vector3 existing in existingPositions)
            {
                Vector2 a = new Vector2(
                    position.x,
                    position.z
                );

                Vector2 b = new Vector2(
                    existing.x,
                    existing.z
                );

                if (Vector2.Distance(a, b) <
                    minimumDistanceBetweenStrikes)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
                continue;

            result = position;
            return true;
        }

        if (logStrikes)
        {
            Debug.LogWarning(
                "Zeus couldn't find a sufficiently " +
                "spaced ground position.",
                this
            );
        }

        return false;
    }

    // ==========================================
    // TESTING
    // ==========================================

    [ContextMenu("TEST: Spawn Lightning Wave")]
    public void TestSpawnWave()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "Enter Play Mode first.",
                this
            );
            return;
        }

        FindReferences();

        if (player == null || lightningPrefab == null)
        {
            Debug.LogWarning(
                "Assign Player and Lightning Prefab.",
                this
            );
            return;
        }

        SpawnWave();
    }

    [ContextMenu("TEST: Start Lightning Wrath")]
    private void TestStartWrath()
    {
        if (Application.isPlaying)
            StartSpawning();
    }

    [ContextMenu("TEST: Stop Lightning Wrath")]
    private void TestStopWrath()
    {
        if (Application.isPlaying)
            StopSpawning();
    }

    private void OnDisable()
    {
        wrathActive = false;
        wasSpawning = false;
    }
}
