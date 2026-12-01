
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class DemeterWrathSpawner : MonoBehaviour
{
    [Header("Warnings")]
    public TMP_Text warningText;

    [TextArea]
    public string approachingMessage =
        "Demeter's getting angry...";

    [Min(0f)]
    public float approachingWarningDuration = 3f;

    [TextArea]
    public string wrathMessage =
        "Demeter's furies are rising...";

    [Min(0f)]
    public float wrathWarningDuration = 3.5f;

    [Header("Flower Hazards")]
    public GameObject flowerPrefab;

    [Min(0.1f)]
    public float spawnInterval = 3f;

    [Min(1)]
    public int maxActiveFlowers = 30;

    public bool removeFlowersWhenStopped = true;

    [Header("Flower Waves")]
    [Min(1)]
    public int flowersPerWave = 6;

    [Min(0f)]
    public float delayBetweenFlowers = 0.12f;

    [Header("Spawn Rectangle")]
    public Transform arenaCenter;

    public Vector2 arenaSize = new Vector2(40f, 40f);

    [Min(0f)]
    public float edgePadding = 5f;

    [Header("Ground Detection")]
    [Tooltip("Choose the layer used by ForestTerrain or your floor.")]
    public LayerMask groundMask;

    [Min(1f)]
    public float raycastHeight = 150f;

    [Range(0f, 1f)]
    public float minimumGroundNormalY = 0.75f;

    [Header("Obstacle Avoidance")]
    [Tooltip("Include Player, Enemy, Source, and Obstacles. Exclude Ground.")]
    public LayerMask blockedLayers;

    [Min(0.1f)]
    public float clearRadius = 1f;

    [Min(0f)]
    public float flowerSpacing = 2f;

    [Min(1)]
    public int spawnAttempts = 80;

    public Transform player;

    [Min(0f)]
    public float playerSafeDistance = 3.5f;

    [Header("Debug")]
    public bool logSpawnFailures = true;

    private bool wrathActive;

    private Coroutine warningRoutine;
    private Coroutine spawnRoutine;

    private readonly List<GameObject> activeFlowers =
        new List<GameObject>();

    public bool IsWrathActive => wrathActive;

    private void Awake()
    {
        HideWarning();
    }

    public void ShowApproachingWarning()
    {
        if (!Application.isPlaying || wrathActive)
            return;

        ShowTemporaryWarning(
            approachingMessage,
            approachingWarningDuration);
    }

    public void ShowTemporaryWarning(
        string message,
        float seconds)
    {
        if (!Application.isPlaying || wrathActive)
            return;

        if (warningRoutine != null)
            StopCoroutine(warningRoutine);

        warningRoutine = StartCoroutine(
            WarningSequence(message, seconds));
    }

    private IEnumerator WarningSequence(
        string message,
        float duration)
    {
        if (warningText != null)
        {
            warningText.text = message;
            warningText.gameObject.SetActive(true);
        }
        else
        {
            Debug.LogWarning(
                "DemeterWrathSpawner: Warning Text is not assigned.",
                this);
        }

        yield return new WaitForSeconds(
            Mathf.Max(0f, duration));

        HideWarning();
        warningRoutine = null;
    }

    [ContextMenu("TEST: Begin Demeter Wrath (Play Mode)")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive)
            return;

        wrathActive = true;

        if (warningRoutine != null)
        {
            StopCoroutine(warningRoutine);
            warningRoutine = null;
        }

        HideWarning();

        if (flowerPrefab == null)
        {
            Debug.LogError(
                "DemeterWrathSpawner: Flower Prefab is missing!",
                this);
        }

        if (groundMask.value == 0)
        {
            Debug.LogError(
                "DemeterWrathSpawner: Ground Mask is Nothing! " +
                "Choose your terrain or floor layer.",
                this);
        }

        if (arenaSize.x <= edgePadding * 2f ||
            arenaSize.y <= edgePadding * 2f)
        {
            Debug.LogError(
                "DemeterWrathSpawner: Arena Size is too small.",
                this);
        }

        spawnRoutine = StartCoroutine(WrathSequence());
    }

    private IEnumerator WrathSequence()
    {
        if (warningText != null)
        {
            warningText.text = wrathMessage;
            warningText.gameObject.SetActive(true);
        }
        else
        {
            Debug.LogWarning(
                "DemeterWrathSpawner: Warning Text is unassigned.",
                this);
        }

        yield return new WaitForSeconds(
            Mathf.Max(0f, wrathWarningDuration));

        HideWarning();

        while (wrathActive)
        {
            // Remove references to flowers that have already exploded.
            activeFlowers.RemoveAll(
                flower => flower == null);

            int availableSlots = Mathf.Max(
                0,
                maxActiveFlowers - activeFlowers.Count);

            int amountToSpawn = Mathf.Min(
                Mathf.Max(1, flowersPerWave),
                availableSlots);

            // Spawn several flowers in quick succession.
            for (int i = 0; i < amountToSpawn && wrathActive; i++)
            {
                if (flowerPrefab != null &&
                    TryFindSpawnPosition(out Vector3 position))
                {
                    GameObject flower = Instantiate(
                        flowerPrefab,
                        position,
                        Quaternion.identity);

                    activeFlowers.Add(flower);

                    if (logSpawnFailures)
                    {
                        Debug.Log(
                            "Demeter flower spawned at " + position,
                            flower);
                    }
                }

                yield return new WaitForSeconds(
                    Mathf.Max(0.02f, delayBetweenFlowers));
            }

            // Brief pause before another flower wave.
            yield return new WaitForSeconds(
                Mathf.Max(0.1f, spawnInterval));
        }

        spawnRoutine = null;
    }

    private bool TryFindSpawnPosition(
        out Vector3 location)
    {
        location = Vector3.zero;

        if (groundMask.value == 0 ||
            flowerPrefab == null)
        {
            return false;
        }

        Transform center = arenaCenter != null
            ? arenaCenter
            : transform;

        float halfX =
            arenaSize.x * 0.5f - edgePadding;

        float halfZ =
            arenaSize.y * 0.5f - edgePadding;

        if (halfX <= 0f || halfZ <= 0f)
            return false;

        int noGround = 0;
        int steep = 0;
        int blocked = 0;
        int nearPlayer = 0;
        int nearFlower = 0;

        for (int i = 0; i < spawnAttempts; i++)
        {
            float x =
                center.position.x +
                Random.Range(-halfX, halfX);

            float z =
                center.position.z +
                Random.Range(-halfZ, halfZ);

            Vector3 rayStart = new Vector3(
                x,
                center.position.y + raycastHeight,
                z);

            if (!Physics.Raycast(
                rayStart,
                Vector3.down,
                out RaycastHit hit,
                raycastHeight * 2f,
                groundMask,
                QueryTriggerInteraction.Ignore))
            {
                noGround++;
                continue;
            }

            if (hit.normal.y < minimumGroundNormalY)
            {
                steep++;
                continue;
            }

            Vector3 groundPoint = hit.point;

            Vector2 pointXZ = new Vector2(
                groundPoint.x,
                groundPoint.z);

            // Prevent flowers appearing directly on the player.
            if (player != null)
            {
                Vector2 playerXZ = new Vector2(
                    player.position.x,
                    player.position.z);

                if (Vector2.Distance(
                    pointXZ,
                    playerXZ) < playerSafeDistance)
                {
                    nearPlayer++;
                    continue;
                }
            }

            // Avoid enemy, source, player, and obstacle colliders.
            // Ground must NOT be in blockedLayers.
            Vector3 overlapCenter =
                groundPoint +
                Vector3.up * (clearRadius + 0.06f);

            if (Physics.CheckSphere(
                overlapCenter,
                clearRadius,
                blockedLayers,
                QueryTriggerInteraction.Collide))
            {
                blocked++;
                continue;
            }

            // Keep flowers from appearing on top of each other.
            bool tooCloseToFlower = false;

            foreach (GameObject flower in activeFlowers)
            {
                if (flower == null)
                    continue;

                Vector2 otherXZ = new Vector2(
                    flower.transform.position.x,
                    flower.transform.position.z);

                if (Vector2.Distance(
                    otherXZ,
                    pointXZ) < flowerSpacing)
                {
                    tooCloseToFlower = true;
                    break;
                }
            }

            if (tooCloseToFlower)
            {
                nearFlower++;
                continue;
            }

            // Slight upward offset prevents clipping into terrain.
            location =
                groundPoint + Vector3.up * 0.05f;

            return true;
        }

        if (logSpawnFailures)
        {
            Debug.LogWarning(
                "Demeter: No safe spawn after " +
                spawnAttempts + " attempts. " +
                "No ground: " + noGround +
                "; steep: " + steep +
                "; blocked collider: " + blocked +
                "; too near player: " + nearPlayer +
                "; too near flower: " + nearFlower +
                ". Check Ground Mask, Blocked Layers, " +
                "Arena Center and Arena Size.",
                this);
        }

        return false;
    }

    public void StopWrath()
    {
        wrathActive = false;

        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
            spawnRoutine = null;
        }

        if (warningRoutine != null)
        {
            StopCoroutine(warningRoutine);
            warningRoutine = null;
        }

        HideWarning();

        if (removeFlowersWhenStopped)
        {
            foreach (GameObject flower in activeFlowers)
            {
                if (flower != null)
                    Destroy(flower);
            }

            activeFlowers.Clear();
        }
    }

    private void HideWarning()
    {
        if (warningText == null)
            return;

        warningText.text = "";
        warningText.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
            StopWrath();
    }

    private void OnDrawGizmosSelected()
    {
        Transform center = arenaCenter != null
            ? arenaCenter
            : transform;

        Gizmos.color = new Color(
            1f, 0.45f, 0.65f, 0.9f);

        Gizmos.DrawWireCube(
            center.position,
            new Vector3(
                arenaSize.x,
                0.2f,
                arenaSize.y));
    }
}
