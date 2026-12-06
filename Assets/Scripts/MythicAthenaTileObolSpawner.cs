
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MythicAthenaTileObolSpawner : MonoBehaviour
{
    [Header("Prefab")]
    public GameObject obolPrefab;

    [Header("Tile References")]
    public Transform tilesRoot;
    public string anchorName = "ObolAnchor";

    [Header("Spawn Settings")]
    public int minimumObols = 20;
    public int maximumObols = 35;
    public float surfaceOffset = 0.6f;
    public float minimumSpacing = 1.5f;

    [Header("Safety")]
    public LayerMask obstacleMask;
    public float obstacleCheckRadius = 0.4f;

    [Header("Generation Timing")]
    public bool spawnOnStart = true;
    public float generationDelay = 1f;
    public float anchorWaitTimeout = 10f;

    private readonly List<GameObject> spawnedObols =
        new List<GameObject>();

    private IEnumerator Start()
    {
        if (!spawnOnStart)
            yield break;

        yield return new WaitForSeconds(generationDelay);

        float elapsed = 0f;

        while (FindAnchors().Count == 0 &&
               elapsed < anchorWaitTimeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        SpawnObols();
    }

    [ContextMenu("Generate Obols")]
    public void SpawnObols()
    {
        if (!Application.isPlaying)
            return;

        ClearObols();

        if (obolPrefab == null || tilesRoot == null)
        {
            Debug.LogWarning(
                "Athena obol prefab or tiles root is missing."
            );

            return;
        }

        List<Transform> anchors = FindAnchors();

        if (anchors.Count == 0)
        {
            Debug.LogWarning(
                "No Athena obol anchors were found."
            );

            return;
        }

        Shuffle(anchors);
        Physics.SyncTransforms();

        int min = Mathf.Max(0, minimumObols);
        int max = Mathf.Max(min, maximumObols);

        int targetCount = Random.Range(min, max + 1);

        int spawnedCount = 0;

        List<Vector3> usedPositions =
            new List<Vector3>();

        foreach (Transform anchor in anchors)
        {
            if (spawnedCount >= targetCount)
                break;

            if (anchor == null ||
                !anchor.gameObject.activeInHierarchy)
                continue;

            Vector3 position = anchor.position +
                anchor.up * surfaceOffset;

            if (Physics.CheckSphere(
                position,
                obstacleCheckRadius,
                obstacleMask,
                QueryTriggerInteraction.Collide))
            {
                continue;
            }

            bool tooClose = false;

            foreach (Vector3 used in usedPositions)
            {
                if (Vector3.Distance(position, used)
                    < minimumSpacing)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
                continue;

            GameObject obol = Instantiate(
                obolPrefab,
                position,
                anchor.rotation,
                anchor
            );

            obol.transform.localRotation =
                Quaternion.Euler(
                    0f,
                    Random.Range(0f, 360f),
                    0f
                );

            spawnedObols.Add(obol);
            usedPositions.Add(position);

            spawnedCount++;
        }

        Debug.Log(
            $"Athena obols: {spawnedCount}/{targetCount}"
        );
    }

    private List<Transform> FindAnchors()
    {
        List<Transform> anchors =
            new List<Transform>();

        if (tilesRoot == null)
            return anchors;

        Transform[] children =
            tilesRoot.GetComponentsInChildren<Transform>(
                false
            );

        foreach (Transform child in children)
        {
            if (child.name.StartsWith(anchorName))
                anchors.Add(child);
        }

        return anchors;
    }

    private void Shuffle(List<Transform> items)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);

            Transform temp = items[i];
            items[i] = items[randomIndex];
            items[randomIndex] = temp;
        }
    }

    public void ClearObols()
    {
        foreach (GameObject obol in spawnedObols)
        {
            if (obol != null)
            {
                obol.SetActive(false);
                Destroy(obol);
            }
        }

        spawnedObols.Clear();
    }
}
