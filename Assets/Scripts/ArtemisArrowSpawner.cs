
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ArtemisArrowSpawner : MonoBehaviour
{
    [Header("References")]
    public ArtemisArrowStrike arrowPrefab;
    public Transform player;

    [Header("Activation")]
    public bool testSpawningImmediately = false;
    public bool logShots = true;

    [Header("Batch Settings")]
    [Tooltip("Number of independent arrow sequences per batch.")]
    [Min(1)]
    public int arrowsPerBatch = 2;

    [Tooltip("Number of volleys in each batch.")]
    [Min(1)]
    public int shotsPerSequence = 3;

    [Tooltip("Every Nth shot in each sequence is fatal.")]
    [Min(1)]
    public int fatalEvery = 3;

    [Tooltip("Seconds between volleys in the same batch.")]
    [Min(0.1f)]
    public float secondsBetweenVolleys = 4.5f;

    [Tooltip("Seconds between completed batches.")]
    [Min(0f)]
    public float secondsBetweenBatches = 3f;

    [Tooltip("Delay between arrows in the same volley.")]
    [Min(0f)]
    public float arrowStagger = 0.8f;

    [Tooltip("0 = unlimited batches until Wrath ends.")]
    [Min(0)]
    public int maximumBatches = 0;

    [Header("Target Spacing")]
    [Tooltip("Minimum distance from the player to each arrow's tracked target.")]
    [Min(0f)]
    public float batchSpreadRadius = 3.5f;

    [Tooltip("Automatically separate targets based on their fatal impact radius.")]
    public bool preventWarningOverlap = true;

    [Min(0f)]
    public float extraRingSpacing = 0.75f;

    [Tooltip("Rotate the formation between batches.")]
    public bool randomizeBatchRotation = true;

    [Header("Targeting")]
    [Range(0f, 1f)]
    public float chanceToTargetPlayer = 1f;

    [Min(0f)]
    public float randomTargetRadius = 6f;

    [Header("Ground Detection")]
    public LayerMask groundMask = ~0;
    public float raycastHeight = 40f;
    public float raycastDistance = 100f;

    [Header("Debug")]
    public int ShotsFired { get; private set; }
    public int BatchesStarted { get; private set; }

    public bool IsFiring => firingRoutine != null;

    private Coroutine firingRoutine;

    private readonly List<ArtemisArrowStrike> activeArrows =
        new List<ArtemisArrowStrike>();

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
            StartFiring();
    }

    // ==========================================
    // WRATH CONTROLLER METHODS
    // ==========================================

    public void StartFiring()
    {
        if (!Application.isPlaying ||
            firingRoutine != null)
        {
            return;
        }

        if (player == null)
        {
            PlayerElements found =
                FindFirstObjectByType<PlayerElements>();

            if (found != null)
                player = found.transform;
        }

        if (arrowPrefab == null || player == null)
        {
            Debug.LogWarning(
                "Artemis: Assign Arrow Prefab and Player.",
                this
            );

            return;
        }

        firingRoutine = StartCoroutine(BatchLoop());
    }

    public void StopFiring()
    {
        if (firingRoutine != null)
        {
            StopCoroutine(firingRoutine);
            firingRoutine = null;
        }

        // Destroy active strike objects when Wrath ends.
        // Fatal arrows already attached to the Player
        // are detached from these objects and remain visible.
        foreach (ArtemisArrowStrike arrow in activeArrows)
        {
            if (arrow != null)
                Destroy(arrow.gameObject);
        }

        activeArrows.Clear();
    }

    // ==========================================
    // BATCH LOOP
    // ==========================================

    private IEnumerator BatchLoop()
    {
        int completedBatches = 0;

        while (maximumBatches == 0 ||
               completedBatches < maximumBatches)
        {
            yield return StartCoroutine(FireBatch());

            completedBatches++;

            if (maximumBatches > 0 &&
                completedBatches >= maximumBatches)
            {
                break;
            }

            if (secondsBetweenBatches > 0f)
            {
                yield return new WaitForSeconds(
                    secondsBetweenBatches
                );
            }
        }

        firingRoutine = null;
    }

    private IEnumerator FireBatch()
    {
        if (arrowPrefab == null || player == null)
        {
            Debug.LogWarning(
                "Artemis: Missing Arrow Prefab or Player.",
                this
            );

            yield break;
        }

        BatchesStarted++;

        int laneCount = Mathf.Max(1, arrowsPerBatch);
        int volleys = Mathf.Max(1, shotsPerSequence);

        float batchRotation =
            randomizeBatchRotation
                ? Random.Range(0f, 360f)
                : 0f;

        if (logShots)
        {
            Debug.Log(
                "ARTEMIS BATCH #" + BatchesStarted +
                " STARTED | Lanes: " + laneCount,
                this
            );
        }

        // Every lane follows its own 3-shot pattern.
        // Volley 1: Normal
        // Volley 2: Normal
        // Volley 3: Fatal
        for (int volley = 1; volley <= volleys; volley++)
        {
            if (player == null)
                yield break;

            for (int lane = 0; lane < laneCount; lane++)
            {
                bool fatal =
                    volley % Mathf.Max(1, fatalEvery) == 0;

                Vector3 laneOffset =
                    CalculateLaneOffset(
                        lane,
                        laneCount,
                        batchRotation
                    );

                FireArrow(
                    laneOffset,
                    fatal,
                    lane,
                    volley
                );

                if (arrowStagger > 0f &&
                    lane < laneCount - 1)
                {
                    yield return new WaitForSeconds(
                        arrowStagger
                    );
                }
            }

            if (volley < volleys)
            {
                yield return new WaitForSeconds(
                    secondsBetweenVolleys
                );
            }
        }

        // Allow the last volley to finish before
        // starting another batch.
        float longestWarning =
            Mathf.Max(
                arrowPrefab.normalWarning,
                arrowPrefab.fatalWarning
            );

        float completionDelay =
            longestWarning +
            arrowPrefab.fallingDuration +
            arrowPrefab.groundArrowLifetime;

        if (completionDelay > 0f)
        {
            yield return new WaitForSeconds(
                completionDelay
            );
        }

        CleanArrowList();
    }

    // ==========================================
    // AUTOMATIC TARGET SPACING
    // ==========================================


    private Vector3 CalculateLaneOffset(
        int lane,
        int laneCount,
        float rotationDegrees)
    {
        // Every arrow targets the player's
        // exact ground position.
        // No sideways offsets.
        return Vector3.zero;
    }


    // ==========================================
    // FIRE INDIVIDUAL ARROW
    // ==========================================

    private void FireArrow(
        Vector3 laneOffset,
        bool fatal,
        int lane,
        int volley)
    {
        if (arrowPrefab == null || player == null)
            return;

        CleanArrowList();

        Vector3 targetPosition =
            player.position + laneOffset;

        Vector3 trackingOffset = laneOffset;

        if (Random.value > chanceToTargetPlayer)
        {
            Vector2 random =
                Random.insideUnitCircle *
                randomTargetRadius;

            Vector3 additionalOffset = new Vector3(
                random.x,
                0f,
                random.y
            );

            targetPosition += additionalOffset;
            trackingOffset += additionalOffset;
        }

        if (!TryFindGround(
            targetPosition,
            out Vector3 groundPosition))
        {
            if (logShots)
            {
                Debug.LogWarning(
                    "Artemis: Could not find ground. " +
                    "Check Ground Mask.",
                    this
                );
            }

            return;
        }

        ArtemisArrowStrike arrow =
            Instantiate(
                arrowPrefab,
                groundPosition,
                Quaternion.identity
            );

        // Compatible with the current
        // ArtemisArrowStrike Launch() method.
        arrow.Launch(
            groundPosition,
            fatal,
            player,
            trackingOffset
        );

        activeArrows.Add(arrow);
        ShotsFired++;

        if (logShots)
        {
            Debug.Log(
                "Batch " + BatchesStarted +
                " | Lane " + (lane + 1) +
                " | Shot " + volley +
                (fatal ? " [FATAL]" : " [NORMAL]"),
                this
            );
        }
    }

    // ==========================================
    // GROUND DETECTION
    // ==========================================

    private bool TryFindGround(
        Vector3 position,
        out Vector3 ground)
    {
        Vector3 origin =
            position +
            Vector3.up * raycastHeight;

        if (Physics.Raycast(
            origin,
            Vector3.down,
            out RaycastHit hit,
            raycastDistance,
            groundMask,
            QueryTriggerInteraction.Ignore))
        {
            ground =
                hit.point +
                Vector3.up * 0.05f;

            return true;
        }

        ground = position;
        return false;
    }

    private void CleanArrowList()
    {
        activeArrows.RemoveAll(
            arrow => arrow == null
        );
    }

    // ==========================================
    // TEST METHODS
    // ==========================================

    [ContextMenu("TEST: Start Batches")]
    public void TestStartBatches()
    {
        if (Application.isPlaying)
            StartFiring();
    }

    [ContextMenu("TEST: Stop Batches")]
    public void TestStopBatches()
    {
        if (Application.isPlaying)
            StopFiring();
    }

    [ContextMenu("TEST: Fire One Arrow")]
    public void TestFireOneArrow()
    {
        if (!Application.isPlaying)
            return;

        FireArrow(
            Vector3.zero,
            false,
            0,
            1
        );
    }

    [ContextMenu("TEST: Fire One Fatal Arrow")]
    public void TestFireFatalArrow()
    {
        if (!Application.isPlaying)
            return;

        FireArrow(
            Vector3.zero,
            true,
            0,
            fatalEvery
        );
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
            StopFiring();
    }
}
