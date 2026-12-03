using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.AI.Navigation;

// Generates a six-sided room. The wall BLOCKS themselves are platforms:
// they slide horizontally into the room, and their world-up faces are walkable.
// No separate stair or ledge prefabs are required.
public class AthenaTileManager : MonoBehaviour
{
    [Header("Prefabs / Parent")]
    [Tooltip("Your existing floor tile prefab, with AthenaLabyrinthTile on its root.")]
    public AthenaLabyrinthTile tilePrefab;
    [Tooltip("Optional material source only; wall blocks are generated as properly sized solid cubes.")]
    public AthenaLabyrinthTile wallTilePrefab;
    public Transform tilesContainer;
    public Material wallMaterial;

    [Header("Hollow Room Size")]
    [Min(1)] public int gridWidth = 5;
    [Min(1)] public int gridLength = 5;
    [Min(1)] public int wallHeightTiles = 4;
    [Min(0.5f)] public float tileSize = 4f;
    [Min(0f)] public float tileSpacing = 0f;
    public bool centerGrid = true;

    [Header("Moving Floor")]
    [Range(0f, 100f)] public float movingTilePercentage = 45f;
    [Range(0f, 100f)] public float spikeEligiblePercentage = 85f;
    public bool randomizeStartingHeight = false;
    public bool protectCenterTile = true;
    public bool stationaryTilesAreSafe = false;
    [Tooltip("Preserves a connected plus-shaped floor route for NavMeshAgent enemies.")]
    public bool protectCentralNavMeshCross = true;

    [Header("Wall Blocks = Parkour Platforms")]
    [Tooltip("When enabled, EVERY wall block moves. Overrides the percentage below, including the top wall row.")]
    public bool moveAllWallBlocks = true;
    [Range(0f, 100f)] public float movingWallPercentage = 100f;
    [Tooltip("The physical depth of each wall block. Effective depth is automatically increased if required to remain embedded in the wall.")]
    [Min(0.5f)] public float wallBlockDepth = 20f;
    [Tooltip("How far wall blocks slide HORIZONTALLY into the room. Serialized name retained so existing Inspector scenes do not lose settings.")]
    [Min(0f)] public float wallRiseHeight = 14f;
    [Tooltip("How much of each block remains inside the outside wall when fully extended.")]
    [Min(0.1f)] public float minimumWallEmbedDepth = 2f;
    [Tooltip("How far the blocks already protrude in the resting position, so the walls are NEVER completely flat.")]
    [Min(0f)] public float restingWallProtrusion = 2.5f;
    [Tooltip("Chance a moving wall starts extended when Play begins; makes the room feel alive immediately.")]
    [Range(0f, 100f)] public float wallInitiallyExtendedPercentage = 35f;
    [Tooltip("Narrow marble seams between visually adjacent blocks; solid physics colliders stay full-size.")]
    [Range(0f, 0.5f)] public float visualSeamGap = 0.13f;
    [Min(0.05f)] public float wallMovementSpeed = 2.5f;
    [Tooltip("Stationary wall blocks extend this far into the room to create permanent jumpable resting points.")]
    [Min(0f)] public float stationaryWallProtrusion = 2.5f;
    [Tooltip("A thin fixed wall behind retracting blocks closes the room so you cannot walk outside through their holes.")]
    public bool generateOuterBackingWalls = true;
    [Min(0.1f)] public float backingWallThickness = 0.5f;
    [Tooltip("Legacy field, not used when Allow Wall Spikes is checked.")]
    public bool wallsAreSpikeFree = false;

    [Header("Ceiling: Descending Solid Blocks")]
    [Tooltip("Spawn ceiling as thick, descending solid blocks rather than thin upside-down floor tiles.")]
    public bool ceilingCanMove = true;
    public bool moveAllCeilingBlocks = true;
    [Range(0f, 100f)] public float movingCeilingPercentage = 100f;
    [Min(0.5f)] public float ceilingBlockDepth = 11f;
    [Tooltip("How far the ceiling blocks descend into the room.")]
    [Min(0f)] public float ceilingDropDistance = 8f;
    [Min(0.05f)] public float ceilingMovementSpeed = 1.8f;
    [Min(0.1f)] public float minimumCeilingRoofEmbed = 2f;
    [Tooltip("Protect this much open room above the floor at full ceiling extension.")]
    [Min(1f)] public float minimumCeilingFloorClearance = 4f;
    [Range(0f, 100f)] public float ceilingInitiallyDroppedPercentage = 40f;
    public bool generateBackingRoof = true;
    public Material ceilingMaterial;

    [Header("Independent Motion Timing")]
    [Tooltip("Start times spread across this many seconds, for floor tiles.")]
    [Min(0f)] public float floorStaggerWindow = 12f;
    [Tooltip("Wall blocks start their cycles at different times.")]
    [Min(0f)] public float wallStaggerWindow = 26f;
    [Tooltip("Ceiling blocks start their cycles at different times.")]
    [Min(0f)] public float ceilingStaggerWindow = 20f;
    [Range(0f, 0.85f)] public float individualSpeedVariation = 0.48f;
    [Min(0f)] public float individualPauseVariation = 2.25f;
    [Tooltip("Every cycle receives its own random pause adjustment. Stops blocks resynchronizing.")]
    [Min(0f)] public float perCyclePauseJitter = 2f;

    [Header("Spikes On All Six Room Faces")]
    public bool allowWallSpikes = true;
    [Range(0f, 100f)] public float wallSpikeEligiblePercentage = 90f;
    [Tooltip("Some wall blocks get spikes on their jumpable tops; others on their inward faces.")]
    [Range(0f, 100f)] public float wallSpikeOnTopChance = 35f;
    public bool allowCeilingSpikes = true;
    [Range(0f, 100f)] public float ceilingSpikeEligiblePercentage = 90f;
    [Tooltip("Pick from different surfaces first, so wrath spreads beyond just the floor.")]
    public bool spreadWrathAcrossSurfaces = true;
    [Min(1)] public int minSpikesPerTile = 3;
    [Min(1)] public int maxSpikesPerTile = 6;
    [Min(0.1f)] public float spikeLength = 1.25f;
    [Min(0.05f)] public float spikeBaseRadius = 0.28f;
    [Min(0f)] public float spikeEdgeMargin = 0.55f;
    [Tooltip("How much to sink spike bases into the collider face. Compensates for the marble visual seam.")]
    [Range(0f, 0.5f)] public float spikeBaseInset = 0.14f;
    [Tooltip("Damage when the player actually touches a spike.")]
    [Min(0f)] public float generatedSpikeDamage = 20f;
    [Min(0.05f)] public float generatedSpikeDamageInterval = 0.75f;
    public Material spikeMaterial;

    [Header("Navigation")]
    [Tooltip("Generated moving tiles and spike tiles are excluded from baked NavMeshes. They still have solid physics colliders for the player.")]
    public bool excludeDynamicTilesFromNavMesh = true;
    [Tooltip("Existing physics layer. The generator assigns it to the room and all children.")]
    public string groundLayerName = "Ground";

    [Header("Random Seed")]
    public bool useFixedSeed = true;
    public int randomSeed = 12345;

    [Header("Global Floor Movement")]
    [Min(0f)] public float globalRiseHeight = 2f;
    [Min(0.05f)] public float globalMovementSpeed = 1.5f;
    [Min(0f)] public float globalPauseAtTop = 1f;
    [Min(0f)] public float globalPauseAtBottom = 1f;
    public bool randomizeTileTiming = true;
    [Min(0f)] public float maximumRandomStartDelay = 3f;

    [Header("Athena's Wrath")]
    public bool testWrathImmediately = false;
    [Min(1)] public int spikesPerWave = 12;
    [Tooltip("Add more spiked tiles per wave in large rooms, without spawning all at once.")]
    public bool scaleSpikeWavesToRoom = true;
    [Range(0f, 0.3f)] public float eligibleTilesPerWaveFraction = 0.08f;
    [Min(1)] public int maximumNewSpikeTilesPerWave = 40;
    [Min(0.1f)] public float secondsBetweenWaves = 5f;
    [Min(0f)] public float spikeWarningDuration = 2f;
    [Tooltip("0 = unlimited waves")]
    [Min(0)] public int maximumWaves = 0;
    [Min(0)] public int minimumSafeTiles = 5;

    [Header("Debug")]
    public bool logEvents = true;

    public bool WrathActive { get; private set; }
    public int WavesStarted { get; private set; }
    public int TotalTiles => tiles.Count;
    public int SpikedTiles
    {
        get
        {
            int n = 0;
            foreach (var tile in tiles) if (tile != null && tile.IsSpiked) n++;
            return n;
        }
    }

    private const string GeneratedName = "GeneratedAthenaRoom";
    private readonly List<AthenaLabyrinthTile> tiles = new List<AthenaLabyrinthTile>();
    private readonly List<AthenaLabyrinthTile> candidates = new List<AthenaLabyrinthTile>();
    private Coroutine wrathRoutine;

#if UNITY_EDITOR
    [ContextMenu("GENERATE: Hollow Parkour Room")]
    public void GenerateHollowLabyrinth()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Exit Play mode before generating.", this);
            return;
        }
        if (tilePrefab == null)
        {
            Debug.LogError("Athena: Assign Tile Prefab (floor) first.", this);
            return;
        }
        if (Mathf.Abs(transform.lossyScale.x - 1f) > 0.001f ||
            Mathf.Abs(transform.lossyScale.y - 1f) > 0.001f ||
            Mathf.Abs(transform.lossyScale.z - 1f) > 0.001f)
        {
            Debug.LogWarning("For correctly sized walls, keep Athena manager and Tiles parent scales at (1,1,1).", this);
        }

        int layer = LayerMask.NameToLayer(groundLayerName);
        if (layer < 0)
        {
            Debug.LogError("Create a Unity layer named '" + groundLayerName + "' first.", this);
            return;
        }

        int width = Mathf.Max(1, gridWidth);
        int length = Mathf.Max(1, gridLength);
        int rows = Mathf.Max(1, wallHeightTiles);
        float step = tileSize + tileSpacing;
        float x0 = centerGrid ? -(width - 1) * step * 0.5f : 0f;
        float z0 = centerGrid ? -(length - 1) * step * 0.5f : 0f;
        float westX = x0 - tileSize * 0.5f;
        float eastX = x0 + (width - 1) * step + tileSize * 0.5f;
        float southZ = z0 - tileSize * 0.5f;
        float northZ = z0 + (length - 1) * step + tileSize * 0.5f;
        float roomHeight = rows * tileSize;
        float roomWidth = eastX - westX;
        float roomLength = northZ - southZ;
        // A wall's resting face starts slightly inside the room. Limit
        // combined extension so opposite walls do not cross the center.
        float maxReachIntoRoom = Mathf.Min(roomWidth, roomLength) * 0.45f;
        float actualWallTravel = Mathf.Min(wallRiseHeight,
            Mathf.Max(0f, maxReachIntoRoom - restingWallProtrusion));
        float effectiveWallDepth = Mathf.Max(wallBlockDepth,
            actualWallTravel + restingWallProtrusion + Mathf.Max(0.1f, minimumWallEmbedDepth));
        float actualCeilingDrop = Mathf.Min(ceilingDropDistance,
            Mathf.Max(0f, roomHeight - minimumCeilingFloorClearance));
        float effectiveCeilingDepth = Mathf.Max(ceilingBlockDepth,
            actualCeilingDrop + Mathf.Max(0.1f, minimumCeilingRoofEmbed));

        Transform parent = tilesContainer != null ? tilesContainer : transform;
        ClearGeneratedGrid();

        GameObject root = NewGroup(GeneratedName, parent);
        var random = new System.Random(useFixedSeed ? randomSeed : Environment.TickCount);
        var floor = NewGroup("Floor", root.transform);
        var ceiling = NewGroup("Ceiling", root.transform);
        var west = NewGroup("WestWall", root.transform);
        var east = NewGroup("EastWall", root.transform);
        var south = NewGroup("SouthWall", root.transform);
        var north = NewGroup("NorthWall", root.transform);

        int floorCount = 0, wallCount = 0, movingCount = 0;
        for (int z = 0; z < length; z++)
        {
            for (int x = 0; x < width; x++)
            {
                float px = x0 + x * step;
                float pz = z0 + z * step;
                bool onSafeCross = protectCentralNavMeshCross &&
                    (x == width / 2 || z == length / 2);
                bool center = protectCenterTile && x == width / 2 && z == length / 2;
                bool canMove = !onSafeCross && Roll(random, movingTilePercentage);
                bool safe = onSafeCross || center || (stationaryTilesAreSafe && !canMove);
                bool canSpike = !safe && Roll(random, spikeEligiblePercentage);

                AthenaLabyrinthTile floorTile = SpawnPrefabTile(
                    floor.transform, $"Floor_{x:00}_{z:00}",
                    new Vector3(px, 0f, pz), Quaternion.identity, layer);
                if (floorTile != null)
                {
                    floorTile.surfaceType = AthenaLabyrinthTile.SurfaceType.Floor;
                    floorTile.canMove = canMove;
                    floorTile.canBecomeSpiked = canSpike;
                    floorTile.permanentlySafe = safe;
                    floorTile.useCustomMovement = false;
                    floorTile.motionAxis = AthenaLabyrinthTile.MotionAxis.WorldUp;
                    floorTile.startRaised = canMove && randomizeStartingHeight && Roll(random, 50f);
                    if (canSpike)
                        BuildRandomSpikeGroup(floorTile, Vector3.up, layer, random);
                    ConfigureNavigation(floorTile.gameObject, canMove || canSpike);
                    SavePrefabChanges(floorTile);
                    floorCount++;
                    if (canMove) movingCount++;
                }

                // Solid ceiling block, embedded above the room, with its
                // underside flush at roomHeight when fully retracted.
                SpawnCeilingBlock(ceiling.transform, $"Ceiling_{x:00}_{z:00}",
                    new Vector3(px, roomHeight + effectiveCeilingDepth * 0.5f, pz),
                    new Vector3(tileSize, effectiveCeilingDepth, tileSize),
                    actualCeilingDrop, layer, random, ref movingCount);
            }
        }

        // All solid wall blocks are world-aligned with horizontal TOP faces.
        // They always extend a little even while resting, then slide farther.
        for (int row = 0; row < rows; row++)
        {
            float py = (row + 0.5f) * tileSize;
            for (int z = 0; z < length; z++)
            {
                float pz = z0 + z * step;
                SpawnWallBlock(west.transform, $"West_{row:00}_{z:00}",
                    new Vector3(westX - effectiveWallDepth * 0.5f, py, pz),
                    new Vector3(effectiveWallDepth, tileSize, tileSize), Vector3.right,
                    actualWallTravel, layer, random, ref wallCount, ref movingCount);
                SpawnWallBlock(east.transform, $"East_{row:00}_{z:00}",
                    new Vector3(eastX + effectiveWallDepth * 0.5f, py, pz),
                    new Vector3(effectiveWallDepth, tileSize, tileSize), Vector3.left,
                    actualWallTravel, layer, random, ref wallCount, ref movingCount);
            }
            for (int x = 0; x < width; x++)
            {
                float px = x0 + x * step;
                SpawnWallBlock(south.transform, $"South_{row:00}_{x:00}",
                    new Vector3(px, py, southZ - effectiveWallDepth * 0.5f),
                    new Vector3(tileSize, tileSize, effectiveWallDepth), Vector3.forward,
                    actualWallTravel, layer, random, ref wallCount, ref movingCount);
                SpawnWallBlock(north.transform, $"North_{row:00}_{x:00}",
                    new Vector3(px, py, northZ + effectiveWallDepth * 0.5f),
                    new Vector3(tileSize, tileSize, effectiveWallDepth), Vector3.back,
                    actualWallTravel, layer, random, ref wallCount, ref movingCount);
            }
        }

        if (generateBackingRoof)
        {
            var roof = NewGroup("OuterBackingRoof", root.transform);
            float thick = Mathf.Max(0.1f, backingWallThickness);
            float roofX = eastX - westX + 2f * effectiveWallDepth + 2f * thick;
            float roofZ = northZ - southZ + 2f * effectiveWallDepth + 2f * thick;
            MakeBacking(roof.transform, "RoofAboveMovingCeiling",
                new Vector3((westX + eastX) * 0.5f,
                    roomHeight + effectiveCeilingDepth + thick * 0.5f,
                    (southZ + northZ) * 0.5f),
                new Vector3(roofX, thick, roofZ), layer);
        }

        if (generateOuterBackingWalls)
        {
            var backing = NewGroup("OuterBackingWalls", root.transform);
            float thick = Mathf.Max(0.1f, backingWallThickness);
            float outsideDepth = effectiveWallDepth + thick;
            float fullX = eastX - westX + 2f * outsideDepth;
            float fullZ = northZ - southZ + 2f * outsideDepth;
            float midX = (eastX + westX) * 0.5f;
            float midZ = (northZ + southZ) * 0.5f;
            MakeBacking(backing.transform, "BackingWest",
                new Vector3(westX - effectiveWallDepth - thick * 0.5f, roomHeight * 0.5f, midZ),
                new Vector3(thick, roomHeight, fullZ), layer);
            MakeBacking(backing.transform, "BackingEast",
                new Vector3(eastX + effectiveWallDepth + thick * 0.5f, roomHeight * 0.5f, midZ),
                new Vector3(thick, roomHeight, fullZ), layer);
            MakeBacking(backing.transform, "BackingSouth",
                new Vector3(midX, roomHeight * 0.5f, southZ - effectiveWallDepth - thick * 0.5f),
                new Vector3(fullX, roomHeight, thick), layer);
            MakeBacking(backing.transform, "BackingNorth",
                new Vector3(midX, roomHeight * 0.5f, northZ + effectiveWallDepth + thick * 0.5f),
                new Vector3(fullX, roomHeight, thick), layer);
        }

        ApplyIndependentStagger(root.transform, random);
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        Debug.Log($"ATHENA ROOM: {floorCount} floor tiles, {width * length} solid moving-capable ceiling blocks, {wallCount} solid wall blocks, " +
                  $"{movingCount} moving surfaces. All walls moving: {moveAllWallBlocks}. " +
                  $"Wall travel: {actualWallTravel:F1}, at-rest protrusion: {restingWallProtrusion:F1}, wall depth: {effectiveWallDepth:F1}. " +
                  $"Ceiling drop: {actualCeilingDrop:F1}, ceiling depth: {effectiveCeilingDepth:F1}. " +
                  "Bake NavMesh again after generation.", this);
    }

    [ContextMenu("GENERATE: STAGGERED ROOM + ALL-SURFACE SPIKES")]
    private void GenerateStaggeredSpikyRoom()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Exit Play mode first.", this);
            return;
        }
        ApplyDramaticParkourPreset();
        UnityEditor.Undo.RecordObject(this, "Athena All-Surface Wrath Preset");
        allowWallSpikes = true;
        allowCeilingSpikes = true;
        wallsAreSpikeFree = false;
        moveAllWallBlocks = true;
        moveAllCeilingBlocks = true;
        ceilingCanMove = true;
        spikeEligiblePercentage = Mathf.Max(85f, spikeEligiblePercentage);
        wallSpikeEligiblePercentage = Mathf.Max(90f, wallSpikeEligiblePercentage);
        ceilingSpikeEligiblePercentage = Mathf.Max(90f, ceilingSpikeEligiblePercentage);
        spikesPerWave = Mathf.Max(12, spikesPerWave);
        scaleSpikeWavesToRoom = true;
        eligibleTilesPerWaveFraction = Mathf.Max(0.08f, eligibleTilesPerWaveFraction);
        secondsBetweenWaves = Mathf.Min(5f, secondsBetweenWaves);
        wallStaggerWindow = Mathf.Max(26f, wallStaggerWindow);
        ceilingStaggerWindow = Mathf.Max(20f, ceilingStaggerWindow);
        perCyclePauseJitter = Mathf.Max(2f, perCyclePauseJitter);
        GenerateHollowLabyrinth();
    }

    [ContextMenu("REGENERATE: FIX SPIKES + NAVMESH")]
    private void RegenerateWithCorrectedSpikes()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Exit Play mode before regenerating Athena.", this);
            return;
        }
        ApplyDramaticParkourPreset();
        UnityEditor.Undo.RecordObject(this, "Fix Athena Spike Coverage");
        allowWallSpikes = true;
        allowCeilingSpikes = true;
        spikeEligiblePercentage = Mathf.Max(85f, spikeEligiblePercentage);
        wallSpikeEligiblePercentage = Mathf.Max(90f, wallSpikeEligiblePercentage);
        ceilingSpikeEligiblePercentage = Mathf.Max(90f, ceilingSpikeEligiblePercentage);
        spikesPerWave = Mathf.Max(12, spikesPerWave);
        secondsBetweenWaves = Mathf.Min(5f, secondsBetweenWaves);
        scaleSpikeWavesToRoom = true;
        eligibleTilesPerWaveFraction = Mathf.Max(0.08f, eligibleTilesPerWaveFraction);
        maximumNewSpikeTilesPerWave = Mathf.Max(40, maximumNewSpikeTilesPerWave);
        excludeDynamicTilesFromNavMesh = true;
        spreadWrathAcrossSurfaces = true;
        GenerateHollowLabyrinth();
    }

    // Convenient one-click setup, including scenes whose Inspector kept old
    // serialized values (55% moving, 4-unit reach, 5-unit depth).
    [ContextMenu("GENERATE: DEEP WALLS + MOVING CEILING")]
    private void GenerateAllMovingWalls()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Exit Play mode before generating.", this);
            return;
        }
        ApplyDramaticParkourPreset();
        GenerateHollowLabyrinth();
    }

    private void ApplyDramaticParkourPreset()
    {
        UnityEditor.Undo.RecordObject(this, "Configure Deep Athena Parkour Room");
        moveAllWallBlocks = true;
        movingWallPercentage = 100f;
        restingWallProtrusion = Mathf.Max(2.5f, restingWallProtrusion);
        wallInitiallyExtendedPercentage = Mathf.Max(35f, wallInitiallyExtendedPercentage);
        wallRiseHeight = Mathf.Max(14f, wallRiseHeight);
        minimumWallEmbedDepth = Mathf.Max(2f, minimumWallEmbedDepth);
        wallBlockDepth = Mathf.Max(wallBlockDepth,
            wallRiseHeight + restingWallProtrusion + minimumWallEmbedDepth);
        wallMovementSpeed = Mathf.Max(2.5f, wallMovementSpeed);
        ceilingCanMove = true;
        moveAllCeilingBlocks = true;
        movingCeilingPercentage = 100f;
        ceilingDropDistance = Mathf.Max(8f, ceilingDropDistance);
        ceilingBlockDepth = Mathf.Max(ceilingBlockDepth,
            ceilingDropDistance + minimumCeilingRoofEmbed);
        ceilingMovementSpeed = Mathf.Max(1.8f, ceilingMovementSpeed);
        ceilingInitiallyDroppedPercentage = Mathf.Max(40f, ceilingInitiallyDroppedPercentage);
        generateBackingRoof = true;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    // Adjusts the wall blocks already in your scene without deleting the
    // GeneratedAthenaRoom or anything the user placed inside it.
    [ContextMenu("FIX EXISTING ROOM: WALLS ONLY (No Ceiling)")]
    private void FixExistingWalls()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Exit Play mode before modifying existing walls.", this);
            return;
        }
        Transform parent = tilesContainer != null ? tilesContainer : transform;
        Transform room = parent.Find(GeneratedName);
        if (room == null)
        {
            Debug.LogWarning("No GeneratedAthenaRoom found. Use GENERATE instead.", this);
            return;
        }

        // Save previous protrusion amount before changing any settings.
        float oldStationaryProtrusion = stationaryWallProtrusion;
        ApplyDramaticParkourPreset();
        float newDepth = Mathf.Max(wallBlockDepth,
            wallRiseHeight + restingWallProtrusion + minimumWallEmbedDepth);
        int changed = 0;
        foreach (AthenaLabyrinthTile tile in room.GetComponentsInChildren<AthenaLabyrinthTile>(true))
        {
            if (tile == null || tile.surfaceType != AthenaLabyrinthTile.SurfaceType.Wall)
                continue;
            BoxCollider col = tile.GetComponent<BoxCollider>();
            if (col == null) continue;
            Vector3 axis = tile.customWorldDirection.sqrMagnitude > 0.001f
                ? tile.customWorldDirection.normalized : Vector3.forward;
            bool alongX = Mathf.Abs(axis.x) > Mathf.Abs(axis.z);
            float oldDepth = alongX ? col.size.x : col.size.z;

            // Recover the original inner-wall plane, including for the
            // stationary blocks that were offset toward the room.
            float oldOffset = tile.canMove ? 0f : oldStationaryProtrusion;
            Vector3 oldPlane = tile.transform.position +
                axis * (oldDepth * 0.5f - oldOffset);

            UnityEditor.Undo.RecordObject(tile.transform, "Move Athena Block Rest Position");
            tile.transform.position = oldPlane - axis * (newDepth * 0.5f - restingWallProtrusion);
            UnityEditor.Undo.RecordObject(col, "Resize Athena Block Collider");
            Vector3 newSize = col.size;
            if (alongX) newSize.x = newDepth;
            else newSize.z = newDepth;
            col.size = newSize;

            Transform mesh = tile.transform.Find("SolidBlockMesh");
            if (mesh != null)
            {
                UnityEditor.Undo.RecordObject(mesh, "Resize Athena Block Mesh");
                mesh.localPosition = Vector3.zero;
                mesh.localScale = newSize;
            }
            UnityEditor.Undo.RecordObject(tile, "Configure Every Athena Wall Block");
            tile.canMove = true;
            tile.useCustomMovement = true;
            tile.motionAxis = AthenaLabyrinthTile.MotionAxis.CustomWorldDirection;
            tile.customWorldDirection = axis;
            tile.riseHeight = wallRiseHeight;
            tile.movementSpeed = wallMovementSpeed;
            tile.pauseAtTop = globalPauseAtTop;
            tile.pauseAtBottom = globalPauseAtBottom;
            tile.startRaised = false;
            tile.canBecomeSpiked = false;
            ConfigureNavigation(tile.gameObject, true);
            UnityEditor.EditorUtility.SetDirty(tile);
            changed++;
        }

        // Keep the exterior backing walls flush with the new resting depth.
        Transform backing = room.Find("OuterBackingWalls");
        if (backing != null) UpdateBackingWallPlacement(backing, newDepth);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        Debug.Log($"Updated {changed} existing wall blocks (all rows and sides). " +
            $"Travel={wallRiseHeight:F1}, block depth={newDepth:F1}. Bake NavMesh again.", this);
    }

    private void UpdateBackingWallPlacement(Transform backing, float depth)
    {
        int width = Mathf.Max(1, gridWidth);
        int length = Mathf.Max(1, gridLength);
        int rows = Mathf.Max(1, wallHeightTiles);
        float step = tileSize + tileSpacing;
        float x0 = centerGrid ? -(width - 1) * step * 0.5f : 0f;
        float z0 = centerGrid ? -(length - 1) * step * 0.5f : 0f;
        float westX = x0 - tileSize * 0.5f;
        float eastX = x0 + (width - 1) * step + tileSize * 0.5f;
        float southZ = z0 - tileSize * 0.5f;
        float northZ = z0 + (length - 1) * step + tileSize * 0.5f;
        float height = rows * tileSize;
        float thick = Mathf.Max(0.1f, backingWallThickness);
        float outsideDepth = depth + thick;
        float fullX = eastX - westX + 2f * outsideDepth;
        float fullZ = northZ - southZ + 2f * outsideDepth;
        float midX = (eastX + westX) * 0.5f;
        float midZ = (northZ + southZ) * 0.5f;
        SetBackingTransform(backing.Find("BackingWest"),
            new Vector3(westX - depth - thick * 0.5f, height * 0.5f, midZ),
            new Vector3(thick, height, fullZ));
        SetBackingTransform(backing.Find("BackingEast"),
            new Vector3(eastX + depth + thick * 0.5f, height * 0.5f, midZ),
            new Vector3(thick, height, fullZ));
        SetBackingTransform(backing.Find("BackingSouth"),
            new Vector3(midX, height * 0.5f, southZ - depth - thick * 0.5f),
            new Vector3(fullX, height, thick));
        SetBackingTransform(backing.Find("BackingNorth"),
            new Vector3(midX, height * 0.5f, northZ + depth + thick * 0.5f),
            new Vector3(fullX, height, thick));
    }

    private static void SetBackingTransform(Transform target, Vector3 localPosition, Vector3 localScale)
    {
        if (target == null) return;
        UnityEditor.Undo.RecordObject(target, "Resize Athena Outer Wall");
        target.localPosition = localPosition;
        target.localScale = localScale;
    }

    [ContextMenu("GENERATE: Hollow Labyrinth")]
    private void GenerateLegacyMenu() => GenerateHollowLabyrinth();
    [ContextMenu("GENERATE: Tile Grid")]
    public void GenerateGrid() => GenerateHollowLabyrinth();

    [ContextMenu("CLEAR: Generated Room")]
    public void ClearGeneratedGrid()
    {
        if (Application.isPlaying) return;
        Transform parent = tilesContainer != null ? tilesContainer : transform;
        foreach (string nameToClear in new[] { GeneratedName, "GeneratedTiles" })
        {
            Transform old = parent.Find(nameToClear);
            if (old != null) UnityEditor.Undo.DestroyObjectImmediate(old.gameObject);
        }
    }

    private GameObject NewGroup(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Generate Athena Room");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static bool Roll(System.Random random, float percent) => random.NextDouble() * 100.0 < percent;

    private AthenaLabyrinthTile SpawnPrefabTile(
        Transform parent, string name, Vector3 localPos, Quaternion localRotation, int layer)
    {
        GameObject go = UnityEditor.PrefabUtility.InstantiatePrefab(
            tilePrefab.gameObject, parent) as GameObject;
        if (go == null)
        {
            Debug.LogError("Tile Prefab must be a saved prefab asset, not a scene object.", this);
            return null;
        }
        UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Generate Athena Tile");
        go.name = name;
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRotation;
        go.transform.localScale = Vector3.one;
        SetLayersRecursively(go.transform, layer);
        var tile = go.GetComponent<AthenaLabyrinthTile>();
        if (tile == null)
        {
            Debug.LogError("Athena Tile Prefab is missing AthenaLabyrinthTile on its root!", go);
            return null;
        }
        UnityEditor.Undo.RecordObject(tile, "Configure Athena Tile");
        tile.manager = this;
        return tile;
    }

    private void SpawnWallBlock(
        Transform parent, string name, Vector3 localPosition,
        Vector3 size, Vector3 inwardWorldAxis, float actualTravel, int layer,
        System.Random random, ref int wallCount, ref int movingCount)
    {
        bool moving = moveAllWallBlocks || Roll(random, movingWallPercentage);
        GameObject root = new GameObject(name);
        UnityEditor.Undo.RegisterCreatedObjectUndo(root, "Create Athena Wall Block");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPosition + inwardWorldAxis *
            (moving ? restingWallProtrusion : stationaryWallProtrusion);
        root.transform.localRotation = Quaternion.identity;
        root.layer = layer;

        BoxCollider collider = UnityEditor.Undo.AddComponent<BoxCollider>(root);
        collider.size = size;
        collider.center = Vector3.zero;

        Rigidbody body = UnityEditor.Undo.AddComponent<Rigidbody>(root);
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEditor.Undo.RegisterCreatedObjectUndo(block, "Create Solid Wall Mesh");
        block.name = "SolidBlockMesh";
        block.transform.SetParent(root.transform, false);
        block.transform.localPosition = Vector3.zero;
        block.transform.localRotation = Quaternion.identity;
        Vector3 visualSize = size;
        if (Mathf.Abs(inwardWorldAxis.x) > 0.5f)
        {
            visualSize.y = Mathf.Max(0.1f, size.y - visualSeamGap);
            visualSize.z = Mathf.Max(0.1f, size.z - visualSeamGap);
        }
        else
        {
            visualSize.x = Mathf.Max(0.1f, size.x - visualSeamGap);
            visualSize.y = Mathf.Max(0.1f, size.y - visualSeamGap);
        }
        block.transform.localScale = visualSize;
        block.layer = layer;
        Collider visualCollider = block.GetComponent<Collider>();
        if (visualCollider != null)
            UnityEditor.Undo.DestroyObjectImmediate(visualCollider);

        Renderer render = block.GetComponent<Renderer>();
        Material chosenMaterial = wallMaterial;
        if (chosenMaterial == null && wallTilePrefab != null)
        {
            Renderer source = wallTilePrefab.GetComponentInChildren<Renderer>();
            if (source != null) chosenMaterial = source.sharedMaterial;
        }
        if (render != null && chosenMaterial != null)
            render.sharedMaterial = chosenMaterial;

        AthenaLabyrinthTile tile = UnityEditor.Undo.AddComponent<AthenaLabyrinthTile>(root);
        tile.manager = this;
        tile.surfaceType = AthenaLabyrinthTile.SurfaceType.Wall;
        tile.tileRenderer = render;
        tile.canMove = moving;
        tile.useCustomMovement = true;
        tile.motionAxis = AthenaLabyrinthTile.MotionAxis.CustomWorldDirection;
        tile.customWorldDirection = inwardWorldAxis;
        tile.riseHeight = actualTravel;
        tile.movementSpeed = wallMovementSpeed;
        tile.pauseAtTop = globalPauseAtTop;
        tile.pauseAtBottom = globalPauseAtBottom;
        tile.startRaised = moving && Roll(random, wallInitiallyExtendedPercentage);
        tile.canBecomeSpiked = allowWallSpikes &&
            Roll(random, wallSpikeEligiblePercentage);
        tile.permanentlySafe = !tile.canBecomeSpiked;
        tile.stopMovingWhenSpiked = false;
        if (tile.canBecomeSpiked)
            BuildRandomSpikeGroup(tile,
                Roll(random, wallSpikeOnTopChance) ? Vector3.up : inwardWorldAxis,
                layer, random);

        // Dynamic and/or spiked blocks must never be baked as fixed walkable areas.
        ConfigureNavigation(root, moving || tile.canBecomeSpiked);
        wallCount++;
        if (moving) movingCount++;
    }

    private void SpawnCeilingBlock(
        Transform parent, string name, Vector3 localPosition,
        Vector3 size, float actualDrop, int layer,
        System.Random random, ref int movingCount)
    {
        bool moving = ceilingCanMove &&
            (moveAllCeilingBlocks || Roll(random, movingCeilingPercentage));
        GameObject root = new GameObject(name);
        UnityEditor.Undo.RegisterCreatedObjectUndo(root, "Create Athena Ceiling Block");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPosition;
        root.transform.localRotation = Quaternion.identity;
        root.layer = layer;

        BoxCollider col = UnityEditor.Undo.AddComponent<BoxCollider>(root);
        col.center = Vector3.zero;
        col.size = size;
        Rigidbody body = UnityEditor.Undo.AddComponent<Rigidbody>(root);
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEditor.Undo.RegisterCreatedObjectUndo(mesh, "Create Ceiling Block Mesh");
        mesh.name = "SolidCeilingMesh";
        mesh.transform.SetParent(root.transform, false);
        mesh.transform.localPosition = Vector3.zero;
        mesh.transform.localRotation = Quaternion.identity;
        mesh.transform.localScale = new Vector3(
            Mathf.Max(0.1f, size.x - visualSeamGap),
            size.y,
            Mathf.Max(0.1f, size.z - visualSeamGap));
        mesh.layer = layer;
        Collider meshCollider = mesh.GetComponent<Collider>();
        if (meshCollider != null)
            UnityEditor.Undo.DestroyObjectImmediate(meshCollider);
        Renderer render = mesh.GetComponent<Renderer>();
        Material chosen = ceilingMaterial != null ? ceilingMaterial : wallMaterial;
        if (chosen == null && tilePrefab != null)
        {
            Renderer floorRender = tilePrefab.GetComponentInChildren<Renderer>();
            if (floorRender != null) chosen = floorRender.sharedMaterial;
        }
        if (chosen != null && render != null) render.sharedMaterial = chosen;

        AthenaLabyrinthTile tile = UnityEditor.Undo.AddComponent<AthenaLabyrinthTile>(root);
        tile.manager = this;
        tile.surfaceType = AthenaLabyrinthTile.SurfaceType.Ceiling;
        tile.tileRenderer = render;
        tile.canMove = moving;
        tile.permanentlySafe = true;
        tile.canBecomeSpiked = false;
        tile.useCustomMovement = true;
        tile.motionAxis = AthenaLabyrinthTile.MotionAxis.CustomWorldDirection;
        tile.customWorldDirection = Vector3.down;
        tile.riseHeight = actualDrop;
        tile.movementSpeed = ceilingMovementSpeed;
        tile.pauseAtTop = globalPauseAtTop;
        tile.pauseAtBottom = globalPauseAtBottom;
        tile.startRaised = moving && Roll(random, ceilingInitiallyDroppedPercentage);
        tile.canBecomeSpiked = allowCeilingSpikes &&
            Roll(random, ceilingSpikeEligiblePercentage);
        tile.permanentlySafe = !tile.canBecomeSpiked;
        tile.stopMovingWhenSpiked = false;
        if (tile.canBecomeSpiked)
            BuildRandomSpikeGroup(tile, Vector3.down, layer, random);
        ConfigureNavigation(root, true);
        if (moving) movingCount++;
    }

    // Each surface is shuffled and spread over a long, separate window.
    // Speed differences + per-cycle jitter prevent future re-synchronization.
    private void ApplyIndependentStagger(Transform room, System.Random random)
    {
        var floor = new List<AthenaLabyrinthTile>();
        var walls = new List<AthenaLabyrinthTile>();
        var ceiling = new List<AthenaLabyrinthTile>();
        foreach (AthenaLabyrinthTile tile in room.GetComponentsInChildren<AthenaLabyrinthTile>(true))
        {
            if (tile == null || !tile.canMove) continue;
            switch (tile.surfaceType)
            {
                case AthenaLabyrinthTile.SurfaceType.Floor: floor.Add(tile); break;
                case AthenaLabyrinthTile.SurfaceType.Wall: walls.Add(tile); break;
                case AthenaLabyrinthTile.SurfaceType.Ceiling: ceiling.Add(tile); break;
            }
        }
        StaggerTiles(floor, floorStaggerWindow, globalMovementSpeed, random);
        StaggerTiles(walls, wallStaggerWindow, wallMovementSpeed, random);
        StaggerTiles(ceiling, ceilingStaggerWindow, ceilingMovementSpeed, random);
    }

    private void StaggerTiles(List<AthenaLabyrinthTile> list, float window, float baseSpeed,
        System.Random random)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            AthenaLabyrinthTile swap = list[i]; list[i] = list[j]; list[j] = swap;
        }
        for (int i = 0; i < list.Count; i++)
        {
            AthenaLabyrinthTile tile = list[i];
            UnityEditor.Undo.RecordObject(tile, "Independently Stagger Athena Tile");
            tile.useCustomMovement = true;
            if (tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Floor)
                tile.riseHeight = globalRiseHeight;
            float speedFactor = Mathf.Lerp(1f - individualSpeedVariation,
                1f + individualSpeedVariation, (float)random.NextDouble());
            tile.movementSpeed = Mathf.Max(0.1f, baseSpeed * speedFactor);
            tile.pauseAtTop = Mathf.Max(0.1f, globalPauseAtTop +
                RandomRange(random, -individualPauseVariation, individualPauseVariation));
            tile.pauseAtBottom = Mathf.Max(0.1f, globalPauseAtBottom +
                RandomRange(random, -individualPauseVariation, individualPauseVariation));
            // Stratified start windows avoid a crowd of tiles beginning at once.
            tile.startDelay = list.Count <= 1
                ? RandomRange(random, 0f, window)
                : window * (i + (float)random.NextDouble()) / list.Count;
            tile.cyclePauseJitter = perCyclePauseJitter;
            UnityEditor.EditorUtility.SetDirty(tile);
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(tile))
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(tile);
        }
    }

    private static float RandomRange(System.Random random, float low, float high) =>
        Mathf.Lerp(low, high, (float)random.NextDouble());

    // Build spike groups in their tile collider's LOCAL frame rather than relying
    // on Collider.bounds during editor generation. Freshly created/relocated
    // colliders can report stale world-space bounds until physics syncs them.
    // Using box center, size and transform axes prevents spikes collecting at
    // the scene origin or in a tall central cluster.
    private void BuildRandomSpikeGroup(AthenaLabyrinthTile tile, Vector3 normal,
        int layer, System.Random random)
    {
        BoxCollider box = tile.GetComponent<BoxCollider>();
        if (box == null) box = tile.GetComponentInChildren<BoxCollider>();
        if (box == null)
        {
            Debug.LogWarning("Athena tile requires a BoxCollider for anchored spikes: "
                + tile.name, tile);
            tile.canBecomeSpiked = false;
            return;
        }

        if (tile.spikeVisual != null)
        {
            UnityEditor.Undo.RecordObject(tile.spikeVisual.gameObject, "Hide Legacy Spikes");
            tile.spikeVisual.gameObject.SetActive(false);
        }

        Vector3 outward = normal.sqrMagnitude > 0.001f ?
            normal.normalized : Vector3.up;

        // Calculate true face geometry from BoxCollider's own local space.
        Vector3 center = box.transform.TransformPoint(box.center);
        Vector3 halfX = box.transform.TransformVector(
            Vector3.right * (box.size.x * 0.5f));
        Vector3 halfY = box.transform.TransformVector(
            Vector3.up * (box.size.y * 0.5f));
        Vector3 halfZ = box.transform.TransformVector(
            Vector3.forward * (box.size.z * 0.5f));
        float normalExtent = ProjectedExtent(outward, halfX, halfY, halfZ);
        Vector3 faceCenter = center + outward * Mathf.Max(0f, normalExtent - spikeBaseInset);

        Quaternion faceRotation = Quaternion.FromToRotation(Vector3.up, outward);
        Vector3 faceRight = faceRotation * Vector3.right;
        Vector3 faceForward = faceRotation * Vector3.forward;
        float halfU = ProjectedExtent(faceRight, halfX, halfY, halfZ);
        float halfV = ProjectedExtent(faceForward, halfX, halfY, halfZ);

        float usableU = Mathf.Max(0.1f, halfU - Mathf.Min(spikeEdgeMargin, halfU * 0.65f));
        float usableV = Mathf.Max(0.1f, halfV - Mathf.Min(spikeEdgeMargin, halfV * 0.65f));

        Mesh mesh = GetOrCreateSpikeCone();
        GameObject group = NewGroup("GeneratedSpikeVisual", tile.transform);
        group.layer = layer;
        group.transform.position = faceCenter;
        group.transform.rotation = faceRotation;
        group.transform.localScale = Vector3.one;

        int minCount = Mathf.Max(1, minSpikesPerTile);
        int maxCount = Mathf.Max(minCount, maxSpikesPerTile);
        int count = random.Next(minCount, maxCount + 1);

        // Distribute spikes across distinct grid cells to avoid piles or towers.
        int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
        int rows = Mathf.CeilToInt((float)count / columns);
        var slots = new List<int>();
        for (int j = 0; j < columns * rows; j++) slots.Add(j);
        for (int j = slots.Count - 1; j > 0; j--)
        {
            int k = random.Next(j + 1);
            int tmp = slots[j]; slots[j] = slots[k]; slots[k] = tmp;
        }

        Material mat = spikeMaterial != null ? spikeMaterial :
            (wallMaterial != null ? wallMaterial :
            tile.tileRenderer != null ? tile.tileRenderer.sharedMaterial : null);

        for (int i = 0; i < count; i++)
        {
            GameObject spike = new GameObject("Spike_" + (i + 1).ToString("00"));
            UnityEditor.Undo.RegisterCreatedObjectUndo(spike, "Create Athena Spike");
            spike.transform.SetParent(group.transform, false);
            spike.layer = layer;

            int cellX = slots[i] % columns;
            int cellZ = slots[i] / columns;
            float u = -usableU + (2f * usableU) *
                ((cellX + RandomRange(random, 0.30f, 0.70f)) / columns);
            float v = -usableV + (2f * usableV) *
                ((cellZ + RandomRange(random, 0.30f, 0.70f)) / rows);

            // A wall block can be 20+ units deep, with much of its top
            // hidden outside the room. Place TOP spikes near its front edge,
            // so the player sees them on the usable parkour platform.
            if (tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Wall &&
                outward.y > 0.85f &&
                tile.customWorldDirection.sqrMagnitude > 0.01f)
            {
                Vector3 inward = tile.customWorldDirection.normalized;
                Vector3 offset = faceRight * u + faceForward * v;
                float front = ProjectedExtent(inward, halfX, halfY, halfZ);
                float visibleBand = Mathf.Min(4f, Mathf.Max(0.65f, front * 1.3f));
                float desired = front - RandomRange(random, 0.45f, visibleBand);
                offset += inward * (desired - Vector3.Dot(offset, inward));
                Vector3 adjusted = Quaternion.Inverse(faceRotation) * offset;
                u = Mathf.Clamp(adjusted.x, -usableU, usableU);
                v = Mathf.Clamp(adjusted.z, -usableV, usableV);
            }
            spike.transform.localPosition = new Vector3(u, 0f, v);
            spike.transform.localRotation = Quaternion.identity;
            float height = spikeLength * RandomRange(random, 0.78f, 1.14f);
            float radius = spikeBaseRadius * RandomRange(random, 0.8f, 1.25f);
            spike.transform.localScale = new Vector3(radius, height, radius);

            MeshFilter filter = UnityEditor.Undo.AddComponent<MeshFilter>(spike);
            filter.sharedMesh = mesh;
            MeshRenderer renderer = UnityEditor.Undo.AddComponent<MeshRenderer>(spike);
            if (mat != null) renderer.sharedMaterial = mat;
            if (spikeMaterial == null && renderer.sharedMaterial != null)
            {
                var colorBlock = new MaterialPropertyBlock();
                colorBlock.SetColor("_BaseColor", new Color(0.9f, 0.34f, 0.12f));
                colorBlock.SetColor("_Color", new Color(0.9f, 0.34f, 0.12f));
                renderer.SetPropertyBlock(colorBlock);
            }
            BoxCollider hit = UnityEditor.Undo.AddComponent<BoxCollider>(spike);
            // Enclose the tapered cone, including its base, so a
            // rolling ball touching the base will register contact.
            hit.center = new Vector3(0f, 0.50f, 0f);
            hit.size = new Vector3(1.85f, 1.05f, 1.85f);
            hit.isTrigger = true;
            AthenaSpikeHitbox hitbox = UnityEditor.Undo.AddComponent<AthenaSpikeHitbox>(spike);
            hitbox.owner = tile;
        }
        tile.spikeDamage = generatedSpikeDamage;
        tile.damageInterval = generatedSpikeDamageInterval;
        // The trigger determines the hurt target by PlayerDurability;
        // every player-child layer is accepted, including Default.
        tile.playerLayers = ~0;
        tile.spikeFaceNormal = outward;
        tile.spikeVisual = group.transform;
        tile.spikeHiddenDepth = Mathf.Max(0.2f, spikeLength);
        group.SetActive(false);
        UnityEditor.EditorUtility.SetDirty(tile);
    }

    private static float ProjectedExtent(Vector3 direction,
        Vector3 halfX, Vector3 halfY, Vector3 halfZ)
    {
        return Mathf.Abs(Vector3.Dot(direction, halfX)) +
            Mathf.Abs(Vector3.Dot(direction, halfY)) +
            Mathf.Abs(Vector3.Dot(direction, halfZ));
    }

    [ContextMenu("FIX EXISTING ROOM: Reattach Spikes + Hitboxes")]
    public void RepairExistingSpikeAnchors()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Exit Play mode before repairing spike anchors.", this);
            return;
        }
        Transform parent = tilesContainer != null ? tilesContainer : transform;
        Transform generated = parent.Find(GeneratedName);
        if (generated == null)
        {
            Debug.LogWarning("No GeneratedAthenaRoom found. Generate the room first.", this);
            return;
        }
        int fixedCount = 0;
        foreach (AthenaLabyrinthTile tile in generated.GetComponentsInChildren<AthenaLabyrinthTile>(true))
        {
            if (tile == null || tile.spikeVisual == null ||
                tile.spikeVisual.name != "GeneratedSpikeVisual") continue;
            BoxCollider box = tile.GetComponent<BoxCollider>();
            if (box == null) box = tile.GetComponentInChildren<BoxCollider>();
            if (box == null) continue;
            Vector3 normal = tile.spikeFaceNormal.sqrMagnitude > 0.001f ?
                tile.spikeFaceNormal.normalized : Vector3.up;
            Vector3 halfX = box.transform.TransformVector(Vector3.right * box.size.x * 0.5f);
            Vector3 halfY = box.transform.TransformVector(Vector3.up * box.size.y * 0.5f);
            Vector3 halfZ = box.transform.TransformVector(Vector3.forward * box.size.z * 0.5f);
            float halfExtent = ProjectedExtent(normal, halfX, halfY, halfZ);
            Vector3 target = box.transform.TransformPoint(box.center) +
                normal * Mathf.Max(0f, halfExtent - spikeBaseInset);
            UnityEditor.Undo.RecordObject(tile.spikeVisual, "Anchor Athena Spikes");
            tile.spikeVisual.position = target;
            tile.spikeVisual.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            tile.spikeVisual.localScale = Vector3.one;
            tile.spikeDamage = generatedSpikeDamage;
            tile.damageInterval = generatedSpikeDamageInterval;
            tile.playerLayers = ~0;
            foreach (AthenaSpikeHitbox spike in tile.spikeVisual.GetComponentsInChildren<AthenaSpikeHitbox>(true))
            {
                UnityEditor.Undo.RecordObject(spike, "Repair Athena Spike Owner");
                spike.owner = tile;
                BoxCollider hit = spike.GetComponent<BoxCollider>();
                if (hit != null)
                {
                    UnityEditor.Undo.RecordObject(hit, "Resize Athena Spike Hitbox");
                    hit.isTrigger = true;
                    hit.center = new Vector3(0f, 0.5f, 0f);
                    hit.size = new Vector3(1.85f, 1.05f, 1.85f);
                    UnityEditor.EditorUtility.SetDirty(hit);
                }
                UnityEditor.EditorUtility.SetDirty(spike);
            }
            UnityEditor.EditorUtility.SetDirty(tile.spikeVisual);
            UnityEditor.EditorUtility.SetDirty(tile);
            fixedCount++;
        }
        if (gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        Debug.Log($"Athena: realigned {fixedCount} spike groups with their own tile colliders. " +
            "Room was NOT regenerated.", this);
    }

    // Asset is saved once so the generated spikes survive scene reloads/builds.
    private static Mesh GetOrCreateSpikeCone()
    {
        const string folder = "Assets/AthenaGenerated";
        const string path = folder + "/AthenaSpikeCone.asset";
        Mesh existing = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        if (!UnityEditor.AssetDatabase.IsValidFolder(folder))
            UnityEditor.AssetDatabase.CreateFolder("Assets", "AthenaGenerated");
        const int sides = 9;
        var mesh = new Mesh { name = "AthenaSpikeCone" };
        Vector3[] vertices = new Vector3[sides + 2];
        vertices[0] = new Vector3(0f, 1f, 0f);
        vertices[1] = Vector3.zero;
        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            vertices[i + 2] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }
        int[] triangles = new int[sides * 6];
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            int t = i * 6;
            triangles[t] = 0;
            triangles[t + 1] = next + 2;
            triangles[t + 2] = i + 2;
            triangles[t + 3] = 1;
            triangles[t + 4] = i + 2;
            triangles[t + 5] = next + 2;
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        UnityEditor.AssetDatabase.CreateAsset(mesh, path);
        UnityEditor.AssetDatabase.SaveAssets();
        return mesh;
    }

    private void MakeBacking(Transform parent, string name, Vector3 center, Vector3 size, int layer)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Create Athena Backing Wall");
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localScale = size;
        go.layer = layer;
        Material chosenMaterial = wallMaterial;
        if (chosenMaterial == null && wallTilePrefab != null)
        {
            Renderer source = wallTilePrefab.GetComponentInChildren<Renderer>();
            if (source != null) chosenMaterial = source.sharedMaterial;
        }
        if (chosenMaterial != null) go.GetComponent<Renderer>().sharedMaterial = chosenMaterial;
        ConfigureNavigation(go, true); // Backing is never a usable enemy path.
    }

    private void ConfigureNavigation(GameObject go, bool exclude)
    {
        if (!excludeDynamicTilesFromNavMesh) return;
        NavMeshModifier mod = go.GetComponent<NavMeshModifier>();
        if (mod == null) mod = UnityEditor.Undo.AddComponent<NavMeshModifier>(go);
        mod.applyToChildren = true;
        mod.ignoreFromBuild = exclude;
        UnityEditor.EditorUtility.SetDirty(mod);
    }

    private void SavePrefabChanges(AthenaLabyrinthTile tile)
    {
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(tile);
        UnityEditor.EditorUtility.SetDirty(tile);
    }

    private static void SetLayersRecursively(Transform current, int layer)
    {
        current.gameObject.layer = layer;
        for (int i = 0; i < current.childCount; i++)
            SetLayersRecursively(current.GetChild(i), layer);
    }
#else
    public void GenerateHollowLabyrinth() => Debug.LogWarning("Editor-only generator.");
    public void GenerateGrid() => GenerateHollowLabyrinth();
    public void ClearGeneratedGrid() => Debug.LogWarning("Editor-only generator.");
#endif

    private void Start()
    {
        DiscoverTiles();
        if (testWrathImmediately) BeginWrath();
    }

    public void DiscoverTiles()
    {
        tiles.Clear();
        Transform root = tilesContainer != null ? tilesContainer : transform;
        foreach (AthenaLabyrinthTile tile in root.GetComponentsInChildren<AthenaLabyrinthTile>(true))
        {
            if (tile == null) continue;
            tiles.Add(tile);
            tile.manager = this;
            if (Application.isPlaying) tile.ConfigureMovement();
        }
        if (logEvents) Debug.Log($"Athena registered {tiles.Count} surfaces.", this);
    }

    public void BeginWrath()
    {
        if (!Application.isPlaying || WrathActive) return;
        if (tiles.Count == 0) DiscoverTiles();
        WrathActive = true;
        WavesStarted = 0;
        wrathRoutine = StartCoroutine(WrathLoop());
    }

    public void StopWrath()
    {
        WrathActive = false;
        if (wrathRoutine != null) StopCoroutine(wrathRoutine);
        wrathRoutine = null;
    }

    private IEnumerator WrathLoop()
    {
        while (WrathActive)
        {
            if (maximumWaves > 0 && WavesStarted >= maximumWaves) break;
            if (!HasEligibleTiles()) break;
            ActivateSpikeWave();
            yield return new WaitForSeconds(Mathf.Max(0.1f, secondsBetweenWaves));
        }
        wrathRoutine = null;
    }

    public void ActivateSpikeWave()
    {
        if (tiles.Count == 0) DiscoverTiles();
        candidates.Clear();
        int unspikedFloor = 0;
        foreach (AthenaLabyrinthTile tile in tiles)
        {
            if (tile == null) continue;
            if (tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Floor &&
                !tile.IsSpiked && !tile.IsWarning) unspikedFloor++;
            if (tile.CanActivateSpikes()) candidates.Add(tile);
        }
        int floorBudget = Mathf.Max(0, unspikedFloor - minimumSafeTiles);
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            AthenaLabyrinthTile swap = candidates[i];
            candidates[i] = candidates[j]; candidates[j] = swap;
        }
        int amount = Mathf.Max(1, spikesPerWave);
        if (scaleSpikeWavesToRoom)
            amount = Mathf.Max(amount,
                Mathf.CeilToInt(candidates.Count * eligibleTilesPerWaveFraction));
        amount = Mathf.Min(amount, Mathf.Max(1, maximumNewSpikeTilesPerWave));
        int selected = 0;
        // Try one of each surface first. Actual order is shuffled each wave.
        var order = new[] { AthenaLabyrinthTile.SurfaceType.Floor,
            AthenaLabyrinthTile.SurfaceType.Wall, AthenaLabyrinthTile.SurfaceType.Ceiling };
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            var swap = order[i]; order[i] = order[j]; order[j] = swap;
        }
        if (spreadWrathAcrossSurfaces)
        {
            foreach (AthenaLabyrinthTile.SurfaceType type in order)
            {
                if (selected >= amount) break;
                for (int i = 0; i < candidates.Count; i++)
                {
                    AthenaLabyrinthTile tile = candidates[i];
                    if (tile.surfaceType != type ||
                        (type == AthenaLabyrinthTile.SurfaceType.Floor && floorBudget <= 0))
                        continue;
                    tile.BeginSpikeWarning(spikeWarningDuration);
                    if (type == AthenaLabyrinthTile.SurfaceType.Floor) floorBudget--;
                    candidates.RemoveAt(i);
                    selected++;
                    break;
                }
            }
        }
        foreach (AthenaLabyrinthTile tile in candidates)
        {
            if (selected >= amount) break;
            if (tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Floor)
            {
                if (floorBudget <= 0) continue;
                floorBudget--;
            }
            tile.BeginSpikeWarning(spikeWarningDuration);
            selected++;
        }
        if (selected > 0)
        {
            WavesStarted++;
            if (logEvents) Debug.Log($"Athena's Wrath wave {WavesStarted}: " +
                $"{selected} new spike surfaces (floor/walls/ceiling).", this);
        }
    }

    private bool HasEligibleTiles()
    {
        int unspikedFloor = 0;
        foreach (AthenaLabyrinthTile tile in tiles)
            if (tile != null && tile.surfaceType == AthenaLabyrinthTile.SurfaceType.Floor &&
                !tile.IsSpiked && !tile.IsWarning) unspikedFloor++;
        foreach (AthenaLabyrinthTile tile in tiles)
        {
            if (tile == null || !tile.CanActivateSpikes()) continue;
            if (tile.surfaceType != AthenaLabyrinthTile.SurfaceType.Floor ||
                unspikedFloor > minimumSafeTiles)
                return true;
        }
        return false;
    }

    public void StopAllTiles()
    {
        foreach (AthenaLabyrinthTile tile in tiles) if (tile != null) tile.StopMoving();
    }

    public void ResumeAllTiles()
    {
        foreach (AthenaLabyrinthTile tile in tiles) if (tile != null) tile.ResumeMoving();
    }

    [ContextMenu("TEST: Begin Athena Wrath")]
    public void TestBeginWrath() { if (Application.isPlaying) BeginWrath(); }
    [ContextMenu("TEST: One Spike Wave")]
    public void TestSpikeWave() { if (Application.isPlaying) ActivateSpikeWave(); }
    [ContextMenu("TEST: Stop Athena Wrath")]
    public void TestStopWrath() { if (Application.isPlaying) StopWrath(); }
    private void OnDisable() { if (Application.isPlaying) StopWrath(); }
}
