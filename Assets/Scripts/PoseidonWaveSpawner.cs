
using System.Collections;
using UnityEngine;

public class PoseidonWaveSpawner : MonoBehaviour
{
    public enum WaveSide
    {
        North,
        South,
        East,
        West
    }

    [Header("Wave Prefab")]
    public PoseidonTidalWave wavePrefab;

    [Header("Arena")]
    public Transform arenaCenter;

    [Min(1f)] public float arenaWidth = 30f;
    [Min(1f)] public float arenaDepth = 30f;

    [Tooltip("World Y of the playable arena floor.")]
    public float groundY = 0f;

    [Min(0f)] public float edgePadding = 3f;
    [Min(0f)] public float widthExtra = 2f;

    [Header("Timing")]
    [Min(0.1f)]
    public float warningDuration = 2f;

    [Min(0.1f)]
    public float minSecondsBetweenWaves = 7f;

    [Min(0.1f)]
    public float maxSecondsBetweenWaves = 11f;

    [Header("Activation")]
    public bool spawnAutomatically = false;
    public bool logWaves = true;

    [Header("Warning Marker")]
    public bool generateWarningMarker = true;
    public Color warningColor =
        new Color(0.15f, 0.85f, 1f);

    private Coroutine spawnRoutine;

    private void OnEnable()
    {
        if (Application.isPlaying && spawnAutomatically)
            StartSpawning();
    }

    private void OnDisable()
    {
        StopSpawning();
    }

    public void StartSpawning()
    {
        if (!Application.isPlaying || spawnRoutine != null)
            return;

        spawnRoutine = StartCoroutine(SpawnLoop());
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

            yield return SpawnWaveSequence(
                (WaveSide)Random.Range(0, 4)
            );
        }
    }

    private IEnumerator SpawnWaveSequence(WaveSide side)
    {
        if (wavePrefab == null)
        {
            Debug.LogWarning(
                "PoseidonWaveSpawner: Wave Prefab missing.",
                this
            );
            yield break;
        }

        Vector3 center = arenaCenter != null
            ? arenaCenter.position
            : transform.position;

        center.y = groundY;

        float halfWidth = arenaWidth * 0.5f;
        float halfDepth = arenaDepth * 0.5f;

        Vector3 start;
        Vector3 direction;
        float travelDistance;
        float wallWidth;

        switch (side)
        {
            case WaveSide.North:
                start = center +
                    Vector3.forward *
                    (halfDepth + edgePadding);

                direction = Vector3.back;
                travelDistance =
                    arenaDepth + edgePadding * 2f;

                wallWidth = arenaWidth + widthExtra;
                break;

            case WaveSide.South:
                start = center +
                    Vector3.back *
                    (halfDepth + edgePadding);

                direction = Vector3.forward;
                travelDistance =
                    arenaDepth + edgePadding * 2f;

                wallWidth = arenaWidth + widthExtra;
                break;

            case WaveSide.East:
                start = center +
                    Vector3.right *
                    (halfWidth + edgePadding);

                direction = Vector3.left;
                travelDistance =
                    arenaWidth + edgePadding * 2f;

                wallWidth = arenaDepth + widthExtra;
                break;

            default:
                start = center +
                    Vector3.left *
                    (halfWidth + edgePadding);

                direction = Vector3.right;
                travelDistance =
                    arenaWidth + edgePadding * 2f;

                wallWidth = arenaDepth + widthExtra;
                break;
        }

        Quaternion rotation =
            Quaternion.LookRotation(direction, Vector3.up);

        GameObject marker = null;

        if (generateWarningMarker)
        {
            marker = GameObject.CreatePrimitive(
                PrimitiveType.Cube
            );

            marker.name = "PoseidonWaveWarning_" + side;

            marker.transform.SetPositionAndRotation(
                start + direction * edgePadding +
                    Vector3.up * 0.12f,
                rotation
            );

            marker.transform.localScale =
                new Vector3(
                    wallWidth,
                    0.2f,
                    1.2f
                );

            Collider markerCollider =
                marker.GetComponent<Collider>();

            if (markerCollider != null)
                Destroy(markerCollider);

            Renderer renderer =
                marker.GetComponent<Renderer>();

            if (renderer != null)
            {
                MaterialPropertyBlock block =
                    new MaterialPropertyBlock();

                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", warningColor);
                block.SetColor("_Color", warningColor);
                renderer.SetPropertyBlock(block);
            }
        }

        if (logWaves)
        {
            Debug.Log(
                "POSEIDON WARNING: Wave approaching from " +
                side,
                this
            );
        }

        yield return new WaitForSeconds(warningDuration);

        if (marker != null)
            Destroy(marker);

        PoseidonTidalWave wave = Instantiate(
            wavePrefab,
            start,
            rotation
        );

        wave.Launch(
            start,
            direction,
            travelDistance,
            wallWidth
        );

        if (logWaves)
            Debug.Log("POSEIDON WAVE: " + side, this);
    }

    [ContextMenu("TEST: Wave From North")]
    public void TestNorth()
    {
        if (Application.isPlaying)
            StartCoroutine(
                SpawnWaveSequence(WaveSide.North)
            );
    }

    [ContextMenu("TEST: Wave From South")]
    public void TestSouth()
    {
        if (Application.isPlaying)
            StartCoroutine(
                SpawnWaveSequence(WaveSide.South)
            );
    }

    [ContextMenu("TEST: Wave From East")]
    public void TestEast()
    {
        if (Application.isPlaying)
            StartCoroutine(
                SpawnWaveSequence(WaveSide.East)
            );
    }

    [ContextMenu("TEST: Wave From West")]
    public void TestWest()
    {
        if (Application.isPlaying)
            StartCoroutine(
                SpawnWaveSequence(WaveSide.West)
            );
    }
}
