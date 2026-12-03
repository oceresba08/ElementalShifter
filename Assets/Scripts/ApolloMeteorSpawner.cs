
using System.Collections;
using UnityEngine;

public class ApolloMeteorSpawner : MonoBehaviour
{
    [Header("References")]
    public ApolloMeteorStrike meteorPrefab;
    public Transform player;

    [Header("Activation")]
    public bool testSpawningImmediately = false;

    [Header("Shower Batches")]
    [Min(1)] public int meteorsPerBatch = 5;
    [Min(0f)] public float meteorStagger = 0.35f;
    [Min(0f)] public float secondsBetweenBatches = 2f;

    [Tooltip("0 = repeat until Wrath stops.")]
    [Min(0)] public int maximumBatches = 0;

    [Header("Random Target Area")]
    [Min(0f)] public float minimumDistanceFromPlayer = 1f;
    [Min(1f)] public float maximumDistanceFromPlayer = 12f;

    [Tooltip("Try not to place new meteors on top of another target in the same batch.")]
    public bool spreadTargets = true;

    [Min(0f)] public float minimumTargetSpacing = 4f;
    [Min(1)] public int placementAttempts = 18;

    [Header("Ground Detection")]
    public LayerMask groundMask = ~0;
    public float raycastHeight = 40f;
    public float raycastDistance = 100f;

    [Header("Debug")]
    public bool logBatches = false;

    public int BatchesStarted { get; private set; }
    public int MeteorsSpawned { get; private set; }

    private Coroutine showerRoutine;

    private void Start()
    {
        if (player == null)
        {
            PlayerElements found =
                FindFirstObjectByType<PlayerElements>();

            if (found != null)
                player = found.transform;
        }

        if (testSpawningImmediately)
            StartShower();
    }

    public void StartShower()
    {
        if (!Application.isPlaying ||
            showerRoutine != null)
            return;

        if (player == null)
        {
            PlayerElements found =
                FindFirstObjectByType<PlayerElements>();

            if (found != null)
                player = found.transform;
        }

        if (meteorPrefab == null || player == null)
        {
            Debug.LogWarning(
                "Apollo: Assign Meteor Prefab and Player.",
                this
            );
            return;
        }

        showerRoutine = StartCoroutine(ShowerLoop());
    }

    public void StopShower()
    {
        if (showerRoutine != null)
        {
            StopCoroutine(showerRoutine);
            showerRoutine = null;
        }

        // Clear remaining spawned meteors
        // when the level finishes.
        foreach (ApolloMeteorStrike meteor in
            FindObjectsByType<ApolloMeteorStrike>(
                FindObjectsSortMode.None))
        {
            if (meteor != null)
                Destroy(meteor.gameObject);
        }
    }

    private IEnumerator ShowerLoop()
    {
        int completedBatches = 0;

        while (maximumBatches == 0 ||
               completedBatches < maximumBatches)
        {
            yield return StartCoroutine(
                SpawnBatch()
            );

            completedBatches++;

            if (maximumBatches > 0 &&
                completedBatches >= maximumBatches)
                break;

            yield return new WaitForSeconds(
                secondsBetweenBatches
            );
        }

        showerRoutine = null;
    }

    private IEnumerator SpawnBatch()
    {
        if (meteorPrefab == null || player == null)
            yield break;

        BatchesStarted++;

        System.Collections.Generic.List<Vector3> chosen =
            new System.Collections.Generic.List<Vector3>();

        int count = Mathf.Max(1, meteorsPerBatch);

        for (int i = 0; i < count; i++)
        {
            if (player == null)
                yield break;

            if (TryChooseTarget(chosen, out Vector3 target))
            {
                ApolloMeteorStrike meteor = Instantiate(
                    meteorPrefab,
                    target,
                    Quaternion.identity
                );

                meteor.Launch(target);

                chosen.Add(target);
                MeteorsSpawned++;
            }

            if (i < count - 1 && meteorStagger > 0f)
            {
                yield return new WaitForSeconds(
                    meteorStagger
                );
            }
        }

        if (logBatches)
        {
            Debug.Log(
                "Apollo batch " + BatchesStarted +
                " | Meteors spawned: " + chosen.Count,
                this
            );
        }
    }

    private bool TryChooseTarget(
        System.Collections.Generic.List<Vector3> chosen,
        out Vector3 target)
    {
        target = Vector3.zero;

        float minDistance = Mathf.Max(
            0f, minimumDistanceFromPlayer
        );

        float maxDistance = Mathf.Max(
            minDistance + 0.1f,
            maximumDistanceFromPlayer
        );

        for (int attempt = 0;
             attempt < placementAttempts;
             attempt++)
        {
            Vector2 direction =
                Random.insideUnitCircle;

            if (direction.sqrMagnitude < 0.001f)
                direction = Vector2.right;

            direction.Normalize();

            float distance =
                Random.Range(minDistance, maxDistance);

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

            Vector3 grounded =
                hit.point + Vector3.up * 0.05f;

            bool tooClose = false;

            if (spreadTargets)
            {
                foreach (Vector3 previous in chosen)
                {
                    Vector2 a = new Vector2(
                        previous.x, previous.z
                    );

                    Vector2 b = new Vector2(
                        grounded.x, grounded.z
                    );

                    if (Vector2.Distance(a, b) <
                        minimumTargetSpacing)
                    {
                        tooClose = true;
                        break;
                    }
                }
            }

            if (tooClose)
                continue;

            target = grounded;
            return true;
        }

        return false;
    }

    [ContextMenu("TEST: Start Meteor Shower")]
    public void TestStartShower()
    {
        if (Application.isPlaying)
            StartShower();
    }

    [ContextMenu("TEST: Stop Meteor Shower")]
    public void TestStopShower()
    {
        if (Application.isPlaying)
            StopShower();
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
            StopShower();
    }
}
