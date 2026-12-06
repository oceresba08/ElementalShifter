using UnityEngine;

/// <summary>
/// Optional gentle movement for small magical shallow ponds.
/// Changes only the water visual's world position, not TerrainData or navigation.
/// Assign a small radius, since the parent spawner checks its entire movement region.
/// </summary>
public class UniversalWaterPondDrift : MonoBehaviour
{
    public Terrain terrain;
    [Min(0f)] public float roamRadius = 0.8f;
    [Min(0.01f)] public float speed = 0.4f;
    public float waterSurfaceOffset = 0.08f;

    private Vector3 home;
    private float phase;

    private void Start()
    {
        home = transform.position;
        if (terrain == null) terrain = Terrain.activeTerrain;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        if (terrain == null || roamRadius <= 0f) return;
        float t = Time.time * speed + phase;
        // Lissajous-inspired gentle drift rather than a fast circular orbit.
        float x = home.x + Mathf.Sin(t) * roamRadius;
        float z = home.z + Mathf.Sin(t * 0.73f + 1.1f) * roamRadius;
        float y = terrain.SampleHeight(new Vector3(x, 0f, z)) +
                  terrain.transform.position.y + waterSurfaceOffset;
        transform.position = new Vector3(x, y, z);
    }
}
