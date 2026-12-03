
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AthenaTileManager : MonoBehaviour
{

    [Header("Tile Prefabs")]
    public AthenaLabyrinthTile tilePrefab;
    public AthenaLabyrinthTile wallTilePrefab;
    public Transform tilesContainer;


    [Header("Hollow Room Generator")]
    [Min(1)] public int gridWidth = 5;
    [Min(1)] public int gridLength = 5;
    [Min(1)] public int wallHeightTiles = 4;

    [Min(0.5f)] public float tileSize = 4f;
    [Min(0f)] public float tileSpacing = 0f;

    public bool centerGrid = true;

    [Header("Floor Settings")]
    [Range(0f, 100f)]
    public float movingTilePercentage = 60f;

    [Range(0f, 100f)]
    public float spikeEligiblePercentage = 40f;

    public bool randomizeStartingHeight = false;
    public bool protectCenterTile = true;

    public bool stationaryTilesAreSafe = false;

    [Header("Wall Settings")]
    [Range(0f, 100f)]
    public float movingWallPercentage = 30f;

    [Min(0f)]
    public float wallRiseHeight = 2f;

    [Min(0.1f)]
    public float wallMovementSpeed = 1f;

    [Tooltip("Wall tiles are not selected for spikes.")]
    public bool wallsAreSpikeFree = true;

    [Header("Ceiling")]
    [Tooltip("Keep ceiling still for the first version.")]
    public bool ceilingCanMove = false;

    [Header("Random Generation")]
    public bool useFixedSeed = true;
    public int randomSeed = 12345;

    [Header("Global Tile Movement")]
    [Min(0f)] public float globalRiseHeight = 2f;
    [Min(0.1f)] public float globalMovementSpeed = 1.5f;
    [Min(0f)] public float globalPauseAtTop = 1f;
    [Min(0f)] public float globalPauseAtBottom = 1f;

    public bool randomizeTileTiming = true;

    [Min(0f)]
    public float maximumRandomStartDelay = 3f;

    [Header("Athena's Wrath")]
    public bool testWrathImmediately = false;

    [Min(1)] public int spikesPerWave = 2;
    [Min(0.1f)] public float secondsBetweenWaves = 8f;
    [Min(0f)] public float spikeWarningDuration = 2f;

    [Tooltip("0 means unlimited waves.")]
    [Min(0)] public int maximumWaves = 0;

    [Min(0)]
    public int minimumSafeTiles = 5;

    [Header("Debug")]
    public bool logEvents = true;

    public bool WrathActive { get; private set; }
    public int WavesStarted { get; private set; }

    private const string GeneratedName =
        "GeneratedAthenaRoom";

    private readonly List<AthenaLabyrinthTile> tiles =
        new List<AthenaLabyrinthTile>();

    private readonly List<AthenaLabyrinthTile> candidates =
        new List<AthenaLabyrinthTile>();

    private Coroutine wrathRoutine;

    public int TotalTiles => tiles.Count;

    public int SpikedTiles
    {
        get
        {
            int result = 0;

            foreach (AthenaLabyrinthTile tile in tiles)
            {
                if (tile != null && tile.IsSpiked)
                    result++;
            }

            return result;
        }
    }

    // ==========================================
    // GENERATE HOLLOW ROOM
    // ==========================================

    [ContextMenu("GENERATE: Hollow Labyrinth")]
    public void GenerateHollowLabyrinth()
    {
#if UNITY_EDITOR
        if (Application.isPlaying)
        {
            Debug.LogWarning(
                "Generate in Edit mode only.", this);
            return;
        }

        if (tilePrefab == null)
        {
            Debug.LogError(
                "Assign Athena Tile Prefab first.", this);
            return;
        }

        Transform parent =
            tilesContainer != null
                ? tilesContainer
                : transform;

        int width = Mathf.Max(1, gridWidth);
        int length = Mathf.Max(1, gridLength);
        int height = Mathf.Max(1, wallHeightTiles);

        float step = Mathf.Max(
            0.5f,
            tileSize + tileSpacing
        );

        // Surface-to-surface dimensions.
        float roomWidth =
            (width - 1) * step + tileSize;

        float roomLength =
            (length - 1) * step + tileSize;

        float roomHeight = height * step;

        // Allows an optional non-centered grid.
        Vector3 offset = centerGrid
            ? Vector3.zero
            : new Vector3(
                (width - 1) * step * 0.5f,
                0f,
                (length - 1) * step * 0.5f
            );

        ClearGeneratedGrid();

        GameObject generated =
            new GameObject(GeneratedName);

        UnityEditor.Undo.RegisterCreatedObjectUndo(
            generated, "Generate Athena Labyrinth");

        generated.transform.SetParent(parent, false);
        generated.transform.localPosition = Vector3.zero;
        generated.transform.localRotation =
            Quaternion.identity;
        generated.transform.localScale = Vector3.one;

        int seed = useFixedSeed
            ? randomSeed
            : Environment.TickCount;

        System.Random random = new System.Random(seed);

        // FLOOR: visible surface faces upward.
        GenerateFace(
            generated.transform,
            "Floor",
            width,
            length,
            offset,
            Quaternion.identity,
            step,
            random,
            true,
            false
        );

        // CEILING: visible surface faces downward.
        GenerateFace(
            generated.transform,
            "Ceiling",
            width,
            length,
            offset + Vector3.up * roomHeight,
            Quaternion.Euler(180f, 0f, 0f),
            step,
            random,
            false,
            false
        );

        // WEST WALL: inward surface faces +X.
        GenerateFace(
            generated.transform,
            "WestWall",
            height,
            length,
            offset + new Vector3(
                -roomWidth * 0.5f,
                roomHeight * 0.5f,
                0f
            ),
            Quaternion.Euler(0f, 0f, -90f),
            step,
            random,
            false,
            true
        );

        // EAST WALL: inward surface faces -X.
        GenerateFace(
            generated.transform,
            "EastWall",
            height,
            length,
            offset + new Vector3(
                roomWidth * 0.5f,
                roomHeight * 0.5f,
                0f
            ),
            Quaternion.Euler(0f, 0f, 90f),
            step,
            random,
            false,
            true
        );

        // SOUTH WALL: inward surface faces +Z.
        GenerateFace(
            generated.transform,
            "SouthWall",
            width,
            height,
            offset + new Vector3(
                0f,
                roomHeight * 0.5f,
                -roomLength * 0.5f
            ),
            Quaternion.Euler(90f, 0f, 0f),
            step,
            random,
            false,
            true
        );

        // NORTH WALL: inward surface faces -Z.
        GenerateFace(
            generated.transform,
            "NorthWall",
            width,
            height,
            offset + new Vector3(
                0f,
                roomHeight * 0.5f,
                roomLength * 0.5f
            ),
            Quaternion.Euler(-90f, 0f, 0f),
            step,
            random,
            false,
            true
        );

        UnityEditor.EditorUtility.SetDirty(this);

        UnityEditor.SceneManagement
            .EditorSceneManager.MarkSceneDirty(
                gameObject.scene
            );

        int total =
            2 * width * length +
            2 * height * length +
            2 * height * width;

        Debug.Log(
            "ATHENA HOLLOW ROOM GENERATED!\n" +
            "Tiles: " + total + "\n" +
            "Width: " + roomWidth + "\n" +
            "Length: " + roomLength + "\n" +
            "Height: " + roomHeight + "\n" +
            "Seed: " + seed,
            this
        );
#else
        Debug.LogWarning(
            "Hollow generation is Editor-only.", this);
#endif
    }

    // Keep the older context menu command working.
    [ContextMenu("GENERATE: Tile Grid")]
    public void GenerateGrid()
    {
        GenerateHollowLabyrinth();
    }

    // ==========================================
    // GENERATE ONE ROOM FACE
    // ==========================================

    private void GenerateFace(
        Transform roomRoot,
        string faceName,
        int columns,
        int rows,
        Vector3 center,
        Quaternion rotation,
        float step,
        System.Random random,
        bool isFloor,
        bool isWall)
    {
#if UNITY_EDITOR
        GameObject face =
            new GameObject(faceName);

        UnityEditor.Undo.RegisterCreatedObjectUndo(
            face, "Create Athena Face");

        face.transform.SetParent(roomRoot, false);
        face.transform.localPosition = center;
        face.transform.localRotation = rotation;
        face.transform.localScale = Vector3.one;

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < columns; col++)
            {
                GameObject instance =
                    UnityEditor.PrefabUtility.InstantiatePrefab(
                        tilePrefab.gameObject,
                        face.transform
                    ) as GameObject;

                if (instance == null)
                    continue;

                UnityEditor.Undo.RegisterCreatedObjectUndo(
                    instance, "Create Athena Tile");

                instance.name =
                    faceName + "_Tile_" +
                    col.ToString("00") + "_" +
                    row.ToString("00");

                instance.transform.localPosition =
                    new Vector3(
                        (col - (columns - 1) * 0.5f)
                            * step,
                        0f,
                        (row - (rows - 1) * 0.5f)
                            * step
                    );

                instance.transform.localRotation =
                    Quaternion.identity;

                AthenaLabyrinthTile tile =
                    instance.GetComponent<
                        AthenaLabyrinthTile>();

                if (tile == null)
                    continue;

                UnityEditor.Undo.RecordObject(
                    tile, "Configure Athena Tile");

                tile.manager = this;

                if (isFloor)
                {
                    bool move =
                        random.NextDouble() * 100.0 <
                        movingTilePercentage;

                    bool spike =
                        random.NextDouble() * 100.0 <
                        spikeEligiblePercentage;

                    bool centerTile =
                        protectCenterTile &&
                        col == columns / 2 &&
                        row == rows / 2;

                    tile.canMove = move;

                    tile.permanentlySafe =
                        centerTile ||
                        (stationaryTilesAreSafe && !move);

                    tile.canBecomeSpiked =
                        spike && !tile.permanentlySafe;

                    tile.useCustomMovement = false;

                    tile.startRaised =
                        move &&
                        randomizeStartingHeight &&
                        random.NextDouble() < 0.5;
                }
                else if (isWall)
                {
                    bool move =
                        random.NextDouble() * 100.0 <
                        movingWallPercentage;

                    tile.canMove = move;

                    tile.permanentlySafe =
                        wallsAreSpikeFree;

                    tile.canBecomeSpiked =
                        !wallsAreSpikeFree &&
                        tile.spikeVisual != null;

                    tile.useCustomMovement = true;
                    tile.riseHeight = wallRiseHeight;
                    tile.movementSpeed =
                        wallMovementSpeed;
                    tile.pauseAtTop = globalPauseAtTop;
                    tile.pauseAtBottom =
                        globalPauseAtBottom;

                    tile.startRaised = false;
                }
                else
                {
                    // Ceiling tiles stay still by
                    // default to avoid sudden gaps.
                    tile.canMove = ceilingCanMove;
                    tile.canBecomeSpiked = false;
                    tile.permanentlySafe = true;
                    tile.useCustomMovement = false;
                    tile.startRaised = false;
                }

                UnityEditor.PrefabUtility
                    .RecordPrefabInstancePropertyModifications(
                        tile
                    );

                UnityEditor.EditorUtility.SetDirty(tile);
            }
        }
#endif
    }

    // ==========================================
    // CLEAR ONLY GENERATED OBJECTS
    // ==========================================

    [ContextMenu("CLEAR: Generated Tile Grid")]
    public void ClearGeneratedGrid()
    {
#if UNITY_EDITOR
        if (Application.isPlaying)
            return;

        Transform parent =
            tilesContainer != null
                ? tilesContainer
                : transform;

        string[] generatedNames =
        {
            GeneratedName,
            "GeneratedTiles"
        };

        foreach (string generatedName in generatedNames)
        {
            Transform found =
                parent.Find(generatedName);

            if (found != null)
            {
                UnityEditor.Undo.DestroyObjectImmediate(
                    found.gameObject
                );
            }
        }
#endif
    }

    // ==========================================
    // REGISTER TILES
    // ==========================================

    private void Start()
    {
        DiscoverTiles();

        if (testWrathImmediately)
            BeginWrath();
    }

    public void DiscoverTiles()
    {
        tiles.Clear();

        Transform root =
            tilesContainer != null
                ? tilesContainer
                : transform;

        AthenaLabyrinthTile[] found =
            root.GetComponentsInChildren<
                AthenaLabyrinthTile>(true);

        foreach (AthenaLabyrinthTile tile in found)
        {
            if (tile == null)
                continue;

            tile.manager = this;
            tiles.Add(tile);
        }

        if (logEvents)
        {
            Debug.Log(
                "Athena registered " + tiles.Count +
                " tiles.",
                this
            );
        }
    }

    // ==========================================
    // WRATH CONTROL
    // ==========================================

    public void BeginWrath()
    {
        if (!Application.isPlaying ||
            WrathActive)
            return;

        if (tiles.Count == 0)
            DiscoverTiles();

        WrathActive = true;
        WavesStarted = 0;

        wrathRoutine =
            StartCoroutine(WrathLoop());

        if (logEvents)
            Debug.Log("ATHENA'S WRATH!", this);
    }

    public void StopWrath()
    {
        WrathActive = false;

        if (wrathRoutine != null)
        {
            StopCoroutine(wrathRoutine);
            wrathRoutine = null;
        }
    }

    private IEnumerator WrathLoop()
    {
        while (WrathActive)
        {
            if (maximumWaves > 0 &&
                WavesStarted >= maximumWaves)
                break;

            if (!HasEligibleTiles())
                break;

            ActivateSpikeWave();

            yield return new WaitForSeconds(
                Mathf.Max(0.1f, secondsBetweenWaves)
            );
        }

        wrathRoutine = null;
    }

    public void ActivateSpikeWave()
    {
        if (tiles.Count == 0)
            DiscoverTiles();

        candidates.Clear();

        foreach (AthenaLabyrinthTile tile in tiles)
        {
            if (tile != null &&
                tile.CanActivateSpikes())
            {
                candidates.Add(tile);
            }
        }

        int amount = Mathf.Min(
            Mathf.Max(1, spikesPerWave),
            Mathf.Max(
                0,
                candidates.Count - minimumSafeTiles
            )
        );

        if (amount <= 0)
            return;

        for (int i = candidates.Count - 1;
             i > 0;
             i--)
        {
            int index = UnityEngine.Random.Range(
                0, i + 1
            );

            AthenaLabyrinthTile temp =
                candidates[i];

            candidates[i] = candidates[index];
            candidates[index] = temp;
        }

        for (int i = 0; i < amount; i++)
        {
            candidates[i].BeginSpikeWarning(
                spikeWarningDuration
            );
        }

        WavesStarted++;
    }

    private bool HasEligibleTiles()
    {
        int available = 0;

        foreach (AthenaLabyrinthTile tile in tiles)
        {
            if (tile != null &&
                tile.CanActivateSpikes())
                available++;
        }

        return available > minimumSafeTiles;
    }

    // ==========================================
    // GLOBAL MOVEMENT
    // ==========================================

    public void StopAllTiles()
    {
        foreach (AthenaLabyrinthTile tile in tiles)
        {
            if (tile != null)
                tile.StopMoving();
        }
    }

    public void ResumeAllTiles()
    {
        foreach (AthenaLabyrinthTile tile in tiles)
        {
            if (tile != null)
                tile.ResumeMoving();
        }
    }

    // ==========================================
    // TESTING
    // ==========================================

    [ContextMenu("TEST: Begin Athena Wrath")]
    public void TestBeginWrath()
    {
        if (Application.isPlaying)
            BeginWrath();
    }

    [ContextMenu("TEST: One Spike Wave")]
    public void TestSpikeWave()
    {
        if (!Application.isPlaying)
            return;

        if (tiles.Count == 0)
            DiscoverTiles();

        ActivateSpikeWave();
    }

    [ContextMenu("TEST: Stop Athena Wrath")]
    public void TestStopWrath()
    {
        if (Application.isPlaying)
            StopWrath();
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
            StopWrath();
    }
}
