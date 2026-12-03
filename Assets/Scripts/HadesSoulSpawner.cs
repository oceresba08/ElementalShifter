
using System.Collections;
using UnityEngine;

public class HadesSoulSpawner : MonoBehaviour
{
    [Header("References")]
    public HadesSoulHand soulHandPrefab;
    public Transform player;

    [Header("Spawning")]
    public bool spawnAutomatically = false;

    [Min(0.1f)]
    public float minSecondsBetweenWaves = 5f;

    [Min(0.1f)]
    public float maxSecondsBetweenWaves = 8f;

    [Range(1, 10)]
    public int handsPerWave = 2;

    [Header("Position Around Player")]
    [Min(0f)]
    public float minimumSpawnDistance = 0f;

    [Min(0.5f)]
    public float maximumSpawnDistance = 5f;

    [Min(0f)]
    public float minimumHandSpacing = 2.5f;

    [Range(1, 30)]
    public int placementAttempts = 15;

    [Header("Ground Detection")]
    public LayerMask groundMask;

    [Min(1f)]
    public float raycastHeight = 30f;

    [Min(1f)]
    public float raycastDistance = 80f;

    [Header("Debug")]
    public bool logSpawns = false;

    private Coroutine spawnRoutine;

    private void Start()
    {
        FindPlayer();

        if (spawnAutomatically)
            StartSpawning();
    }

    private void FindPlayer()
    {
        if (player != null)
            return;

        PlayerElements found =
            FindFirstObjectByType<PlayerElements>();

        if (found != null)
            player = found.transform;
    }

    public void StartSpawning()
    {
        if (!Application.isPlaying ||
            spawnRoutine != null)
        {
            return;
        }

        FindPlayer();

        spawnRoutine =
            StartCoroutine(SpawnLoop());
    }

    public void StopSpawning()
    {
        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
            spawnRoutine = null;
        }
    }

    private IEnumerator SpawnLoop()
    {
        while (true)
        {
            float minimum = Mathf.Max(
                0.1f,
                minSecondsBetweenWaves
            );

            float maximum = Mathf.Max(
                minimum,
                maxSecondsBetweenWaves
            );

            yield return new WaitForSeconds(
                Random.Range(minimum, maximum)
            );

            SpawnWave();
        }
    }

    public void SpawnWave()
    {
        if (player == null)
            FindPlayer();

        if (player == null ||
            soulHandPrefab == null)
        {
            Debug.LogWarning(
                "HadesSoulSpawner: Missing Player " +
                "or Soul Hand Prefab.",
                this
            );
            return;
        }

        System.Collections.Generic.List<Vector3>
            positions =
                new System.Collections.Generic.List<
                    Vector3>();

        for (int i = 0; i < handsPerWave; i++)
        {
            if (TryFindPosition(
                positions,
                out Vector3 position))
            {
                positions.Add(position);

                HadesSoulHand hand = Instantiate(
                    soulHandPrefab,
                    position,
                    Quaternion.identity
                );

                hand.Activate(position);

                if (logSpawns)
                {
                    Debug.Log(
                        "Hades spawned a soul hand at " +
                        position,
                        this
                    );
                }
            }
        }
    }

    private bool TryFindPosition(
        System.Collections.Generic.List<Vector3>
            existingPositions,
        out Vector3 result)
    {
        result = Vector3.zero;

        float minDistance =
            Mathf.Max(0f, minimumSpawnDistance);

        float maxDistance =
            Mathf.Max(
                minDistance + 0.1f,
                maximumSpawnDistance
            );

        for (int attempt = 0;
             attempt < placementAttempts;
             attempt++)
        {
            Vector2 direction =
                Random.insideUnitCircle.normalized;

            if (direction.sqrMagnitude < 0.001f)
                direction = Vector2.right;

            float distance = Random.Range(
                minDistance,
                maxDistance
            );

            Vector3 candidate =
                player.position +
                new Vector3(
                    direction.x * distance,
                    0f,
                    direction.y * distance
                );

            Vector3 origin =
                candidate +
                Vector3.up * raycastHeight;

            if (!Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit hit,
                raycastDistance,
                groundMask,
                QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            bool tooClose = false;

            foreach (Vector3 existing in existingPositions)
            {
                Vector2 a = new Vector2(
                    existing.x,
                    existing.z
                );

                Vector2 b = new Vector2(
                    hit.point.x,
                    hit.point.z
                );

                if (Vector2.Distance(a, b) <
                    minimumHandSpacing)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
                continue;

            result = hit.point;
            return true;
        }

        return false;
    }

    [ContextMenu("TEST: Spawn Soul Hands")]
    public void TestSpawn()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "Enter Play mode first.",
                this
            );
            return;
        }

        SpawnWave();
    }

    private void OnDisable()
    {
        StopSpawning();
    }
}
