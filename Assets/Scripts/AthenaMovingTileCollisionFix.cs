using UnityEngine;

// Add ONCE to AthenaLabyrinthSystem. Generated tiles are kinematic and
// previously used Discrete collision detection. Give them speculative CCD.
public class AthenaMovingTileCollisionFix : MonoBehaviour
{
    public bool applyOnStart = true;
    public bool includeStationaryTiles = true;
    public bool logResults = true;
    public int updatedTileBodies;

    void Start()
    {
        if (applyOnStart) ConfigureTiles();
    }

    [ContextMenu("Configure Athena Tile Collisions")]
    public void ConfigureTiles()
    {
        int count = 0;
        AthenaLabyrinthTile[] tiles =
            FindObjectsByType<AthenaLabyrinthTile>(FindObjectsSortMode.None);
        foreach (AthenaLabyrinthTile tile in tiles)
        {
            if (tile == null || (!includeStationaryTiles && !tile.canMove))
                continue;
            Rigidbody body = tile.GetComponent<Rigidbody>();
            if (body == null) continue;
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode =
                CollisionDetectionMode.ContinuousSpeculative;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.solverIterations = 12;
            body.solverVelocityIterations = 8;
            count++;
        }
        updatedTileBodies = count;
        if (logResults)
            Debug.Log("[ATHENA] Continuous Speculative configured on " +
                count + " generated tile Rigidbodies.", this);
    }
}
