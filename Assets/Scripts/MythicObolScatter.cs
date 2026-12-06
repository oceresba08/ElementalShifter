
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MythicObolScatter : MonoBehaviour
{
    [Header("References")]
    public Terrain terrain;
    public GameObject obolPrefab;

    [Header("Obol Placement")]
    [Min(0)] public int pickupCount = 28;
    [Min(0.1f)] public float minimumSeparation = 6f;
    [Min(0f)] public float terrainBorderPadding = 9f;
    [Min(0f)] public float heightAboveGround = 0.9f;
    [Range(0f, 50f)]
    public float maximumGroundSlope = 30f;

    [Header("Protected Areas")]
    public Transform playerSpawn;
    [Min(0f)] public float playerClearance = 12f;

    public Transform protectedGodStatue;
    [Min(0f)] public float statueClearance = 35f;

    [Header("Obstacle Avoidance")]
    public bool avoidSolidProps = true;
    public bool avoidPermanentWater = true;
    [Min(0f)] public float propClearance = 1.25f;
    [Min(10)] public int attemptsPerPickup = 75;

    [Header("Runtime Generation")]
    public bool generateOnStart = true;
    public bool randomizeEveryRun = true;

    [Min(0f)]
    public float generationDelay = 0f;

    [Header("Seed and Debugging")]
    public int layoutSeed = 43217;
    public bool logResults = true;

    private const string GeneratedRoot =
        "_PlacedObols_Editor";

    private const string RuntimeRoot =
        "_PlacedObols_Runtime";

    private IEnumerator Start()
    {
        if (!generateOnStart)
            yield break;

        // Immediately disable old editor-generated coins.
        ClearGenerated();

        // Allow other scene objects to initialize.
        yield return null;

        if (generationDelay > 0f)
        {
            yield return new WaitForSeconds(
                generationDelay
            );
        }

        GenerateRuntime();
    }

    // ==============================
    // RUNTIME GENERATION
    // ==============================

    [ContextMenu("GENERATE: Random Runtime Obols")]
    public void GenerateRuntime()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "[OBOLS] Enter Play Mode first.",
                this
            );

            return;
        }

        if (!ValidateReferences())
            return;

        ClearGenerated();

        int seed = randomizeEveryRun
            ? System.Guid.NewGuid().GetHashCode()
            : layoutSeed;

        GenerateLayout(seed, false);
    }

    // ==============================
    // EDITOR GENERATION
    // ==============================

    [ContextMenu("GENERATE: Place Obols (Edit Mode)")]
    public void GenerateInEditor()
    {
#if UNITY_EDITOR

        if (Application.isPlaying)
        {
            Debug.LogWarning(
                "[OBOLS] Exit Play Mode first.",
                this
            );

            return;
        }

        if (!ValidateReferences())
            return;

        ClearGenerated();

        GenerateLayout(layoutSeed, true);

#else

        Debug.LogWarning(
            "[OBOLS] Editor generation is unavailable.",
            this
        );

#endif
    }

    // ==============================
    // SHARED GENERATION LOGIC
    // ==============================

    private void GenerateLayout(
        int seed,
        bool editorMode)
    {
        GameObject group = new GameObject(
            editorMode ? GeneratedRoot : RuntimeRoot
        );

        group.transform.SetParent(transform, false);

#if UNITY_EDITOR

        if (editorMode)
        {
            UnityEditor.Undo.RegisterCreatedObjectUndo(
                group,
                "Create Obol Layout"
            );
        }

#endif

        System.Random random =
            new System.Random(seed);

        List<Vector3> picked =
            new List<Vector3>();

        int attempts = Mathf.Max(
            10,
            attemptsPerPickup
        );

        TerrainData data = terrain.terrainData;

        UniversalWaterBody[] waterBodies =
            FindObjectsByType<UniversalWaterBody>(
                FindObjectsSortMode.None
            );

        Vector3 origin = terrain.transform.position;

        float pad = Mathf.Max(
            0f,
            terrainBorderPadding
        );

        Physics.SyncTransforms();

        for (int i = 0; i < pickupCount; i++)
        {
            bool placed = false;

            for (int j = 0; j < attempts; j++)
            {
                if (data.size.x <= 2f * pad ||
                    data.size.z <= 2f * pad)
                {
                    break;
                }

                // Choose a random terrain position.

                float x = origin.x + pad +
                    (float)random.NextDouble() *
                    (data.size.x - 2f * pad);

                float z = origin.z + pad +
                    (float)random.NextDouble() *
                    (data.size.z - 2f * pad);

                float y = terrain.SampleHeight(
                    new Vector3(x, origin.y, z)
                ) + origin.y;

                Vector3 ground =
                    new Vector3(x, y, z);

                // Terrain coordinates.

                Vector3 uvPos = ground - origin;

                float u = Mathf.Clamp01(
                    uvPos.x / data.size.x
                );

                float v = Mathf.Clamp01(
                    uvPos.z / data.size.z
                );

                // Avoid permanent terrain holes.

                int holeX = Mathf.Clamp(
                    Mathf.FloorToInt(
                        u * data.holesResolution
                    ),
                    0,
                    data.holesResolution - 1
                );

                int holeZ = Mathf.Clamp(
                    Mathf.FloorToInt(
                        v * data.holesResolution
                    ),
                    0,
                    data.holesResolution - 1
                );

                if (data.IsHole(holeX, holeZ))
                    continue;

                // Avoid steep slopes.

                Vector3 normal =
                    data.GetInterpolatedNormal(u, v);

                if (Vector3.Angle(
                    normal,
                    Vector3.up
                ) > maximumGroundSlope)
                {
                    continue;
                }

                // Avoid player spawn.

                if (playerSpawn != null &&
                    FlatDistance(
                        ground,
                        playerSpawn.position
                    ) < playerClearance)
                {
                    continue;
                }

                // Avoid protected god statue.

                if (protectedGodStatue != null &&
                    FlatDistance(
                        ground,
                        protectedGodStatue.position
                    ) < statueClearance)
                {
                    continue;
                }

                // Avoid other coins.

                bool close = false;

                foreach (Vector3 other in picked)
                {
                    if (FlatDistance(
                        ground,
                        other
                    ) < minimumSeparation)
                    {
                        close = true;
                        break;
                    }
                }

                if (close)
                    continue;

                // Avoid permanent water.

                if (avoidPermanentWater &&
                    OverlapsWater(ground, waterBodies))
                {
                    continue;
                }

                Vector3 coinPosition =
                    ground +
                    Vector3.up * heightAboveGround;

                // Avoid solid obstacles.

                if (avoidSolidProps)
                {
                    Collider[] hits =
                        Physics.OverlapSphere(
                            coinPosition,
                            propClearance,
                            ~0,
                            QueryTriggerInteraction.Ignore
                        );

                    foreach (Collider hit in hits)
                    {
                        if (hit == null ||
                            hit is TerrainCollider)
                        {
                            continue;
                        }

                        if (hit.transform.IsChildOf(
                            group.transform))
                        {
                            continue;
                        }

                        if (playerSpawn != null &&
                            hit.transform.IsChildOf(
                                playerSpawn))
                        {
                            continue;
                        }

                        close = true;
                        break;
                    }

                    if (close)
                        continue;
                }

                Quaternion rotation =
                    Quaternion.Euler(
                        0f,
                        (float)random.NextDouble() * 360f,
                        0f
                    );

                GameObject coin = null;

                // Preserve prefab links in Edit Mode.

#if UNITY_EDITOR

                if (editorMode)
                {
                    coin =
                        UnityEditor.PrefabUtility
                        .InstantiatePrefab(
                            obolPrefab,
                            group.transform
                        ) as GameObject;
                }

#endif

                // Runtime spawning works in builds.

                if (coin == null)
                {
                    coin = Instantiate(
                        obolPrefab,
                        coinPosition,
                        rotation,
                        group.transform
                    );
                }

                coin.name =
                    "Obol_" + (i + 1).ToString("00");

                coin.transform.SetPositionAndRotation(
                    coinPosition,
                    rotation
                );

                // Preserve pond/decor footprint integration.

                DecorGeneratedFootprint marker =
                    coin.GetComponent<
                        DecorGeneratedFootprint>();

                if (marker == null)
                {
                    marker = coin.AddComponent<
                        DecorGeneratedFootprint>();
                }

                marker.radius = Mathf.Max(
                    0.65f,
                    propClearance
                );

#if UNITY_EDITOR

                if (editorMode)
                {
                    UnityEditor.Undo
                        .RegisterCreatedObjectUndo(
                            coin,
                            "Place Obol"
                        );
                }

#endif

                picked.Add(ground);

                placed = true;

                break;
            }

            if (!placed && logResults)
            {
                Debug.LogWarning(
                    "[OBOLS] No free spot for pickup " +
                    (i + 1) +
                    ". Reduce spacing or clearances.",
                    this
                );
            }
        }

#if UNITY_EDITOR

        if (editorMode)
        {
            UnityEditor.SceneManagement
                .EditorSceneManager.MarkSceneDirty(
                    gameObject.scene
                );
        }

#endif

        if (logResults)
        {
            Debug.Log(
                "[OBOLS] Spawned " +
                picked.Count + "/" + pickupCount +
                " obols. Seed: " + seed +
                " | Mode: " +
                (editorMode ? "Editor" : "Runtime"),
                this
            );
        }
    }

    // ==============================
    // CLEAR OLD OBOLS
    // ==============================

    [ContextMenu("CLEAR: Generated Obols")]
    public void ClearGenerated()
    {
        for (int i = transform.childCount - 1;
             i >= 0;
             i--)
        {
            Transform child = transform.GetChild(i);

            if (child.name != GeneratedRoot &&
                child.name != RuntimeRoot)
            {
                continue;
            }

            if (Application.isPlaying)
            {
                // Disable immediately so old coins
                // cannot be collected.
                child.gameObject.SetActive(false);

                Destroy(child.gameObject);
            }
            else
            {
#if UNITY_EDITOR

                UnityEditor.Undo.DestroyObjectImmediate(
                    child.gameObject
                );

                UnityEditor.SceneManagement
                    .EditorSceneManager.MarkSceneDirty(
                        gameObject.scene
                    );

#endif
            }
        }
    }

    // ==============================
    // VALIDATION
    // ==============================

    private bool ValidateReferences()
    {
        if (terrain == null)
            terrain = Terrain.activeTerrain;

        if (terrain == null ||
            terrain.terrainData == null ||
            obolPrefab == null)
        {
            Debug.LogWarning(
                "[OBOLS] Assign Terrain and Obol Prefab.",
                this
            );

            return false;
        }

        if (obolPrefab.GetComponentInChildren<
            MythicObolPickup>(true) == null)
        {
            Debug.LogError(
                "[OBOLS] Prefab needs MythicObolPickup.",
                obolPrefab
            );

            return false;
        }

        return true;
    }

    // ==============================
    // WATER AVOIDANCE
    // ==============================

    private static bool OverlapsWater(
        Vector3 point,
        UniversalWaterBody[] bodies)
    {
        if (bodies == null)
            return false;

        foreach (UniversalWaterBody body in bodies)
        {
            if (body == null ||
                !body.isActiveAndEnabled)
            {
                continue;
            }

            float waterY =
                body.transform.position.y +
                body.surfaceHeightOffset;

            if (point.y > waterY + 0.25f)
                continue;

            switch (body.shape)
            {
                case UniversalWaterBody.WaterShape
                    .PondOrLake:
                    {
                        Vector3 local =
                            body.transform
                            .InverseTransformPoint(point);

                        float rx = Mathf.Max(
                            0.1f,
                            body.pondRadii.x + 1f
                        );

                        float rz = Mathf.Max(
                            0.1f,
                            body.pondRadii.y + 1f
                        );

                        if (
                            local.x * local.x / (rx * rx) +
                            local.z * local.z / (rz * rz)
                            < 1f
                        )
                        {
                            return true;
                        }

                        break;
                    }

                case UniversalWaterBody.WaterShape
                    .Ocean:
                    {
                        Vector3 local =
                            body.transform
                            .InverseTransformPoint(point);

                        if (
                            Mathf.Abs(local.x) <
                            body.oceanSize.x * 0.5f &&
                            Mathf.Abs(local.z) <
                            body.oceanSize.y * 0.5f
                        )
                        {
                            return true;
                        }

                        break;
                    }

                case UniversalWaterBody.WaterShape
                    .River:
                    {
                        if (body.riverPoints == null)
                            break;

                        for (
                            int i = 1;
                            i < body.riverPoints.Length;
                            i++
                        )
                        {
                            Transform a =
                                body.riverPoints[i - 1];

                            Transform b =
                                body.riverPoints[i];

                            if (a == null || b == null)
                                continue;

                            Vector2 p =
                                new Vector2(
                                    point.x,
                                    point.z
                                );

                            Vector2 start =
                                new Vector2(
                                    a.position.x,
                                    a.position.z
                                );

                            Vector2 end =
                                new Vector2(
                                    b.position.x,
                                    b.position.z
                                );

                            Vector2 ab = end - start;

                            float t =
                                ab.sqrMagnitude < 0.0001f
                                ? 0f
                                : Mathf.Clamp01(
                                    Vector2.Dot(
                                        p - start,
                                        ab
                                    ) / ab.sqrMagnitude
                                );

                            if (Vector2.Distance(
                                p,
                                start + ab * t
                            ) < body.riverWidth * 0.5f + 1f)
                            {
                                return true;
                            }
                        }

                        break;
                    }
            }
        }

        return false;
    }

    private static float FlatDistance(
        Vector3 a,
        Vector3 b)
    {
        float x = a.x - b.x;
        float z = a.z - b.z;

        return Mathf.Sqrt(x * x + z * z);
    }
}
