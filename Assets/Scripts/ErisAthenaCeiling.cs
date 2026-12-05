using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Eris arena adaptation of Athena: independent ceiling tiles descend in
/// overlapping, staggered cycles. Generated tiles are visual-only; no ground
/// deformation, rigidbody collision or NavMesh changes.
/// </summary>
public class ErisAthenaCeiling : MonoBehaviour
{
    public Transform arenaCenter;

    [Header("Ceiling Grid")]
    [Min(1)] public int columns = 9;
    [Min(1)] public int rows = 9;
    [Min(.5f)] public float tileSize = 5f;
    [Min(3f)] public float ceilingHeight = 13f;
    [Min(.2f)] public float tileThickness = .5f;
    [Range(1, 9)] public int spikesPerTileSide = 3;
    [Min(.1f)] public float spikeLength = 1.8f;
    public Material tileMaterial;
    public Material spikeMaterial;

    [Header("Independent Tile Motion")]
    [Tooltip("Time before the first tile begins its warning.")]
    [Min(0f)] public float initialDelay = 1f;
    [Tooltip("Average rest time for EACH tile between cycles.")]
    [Min(.2f)] public float secondsBetweenDescents = 11f;
    [Tooltip("Randomizes each tile's first attack so they never descend together.")]
    [Min(0f)] public float firstDescentSpread = 10f;
    [Tooltip("Random rest variation added to each tile cycle.")]
    [Min(0f)] public float restJitter = 3f;
    [Range(.01f, 1f)] public float maximumDescendingFraction = .2f;
    [Tooltip("Maximum simultaneously descending / warned tiles.")]
    [Min(1)] public int maxActiveTiles = 12;
    [Min(.1f)] public float warningSeconds = 1.8f;
    [Min(.1f)] public float descendDuration = 1.4f;
    [Tooltip("Maximum downward travel. The floor-clearance limit also applies.")]
    [Min(.1f)] public float downDistance = 11f;
    [Tooltip("Distance between the lowest spike tip and the arena floor.")]
    [Min(.05f)] public float spikeTipFloorClearance = .4f;
    [Min(0f)] public float holdDownSeconds = 1.1f;
    [Min(.1f)] public float riseDuration = 2f;
    public Color warningTint = new Color(1f, .6f, .17f, 1f);

    [Header("Damage: individual low tiles")]
    [Min(0f)] public float damage = 12f;
    [Min(.05f)] public float hitCooldown = 1.2f;
    [Min(0f)] public float playerHitRadius = .65f;
    [Min(.1f)] public float hitVerticalTolerance = 1.1f;

    [Header("Runtime (read only)")]
    [SerializeField] private bool wrathActive;
    [SerializeField] private int activeTiles;

    private class Tile
    {
        public Transform root;
        public Renderer renderer;
        public Vector3 localRest;
        public float lowestLocalY;
        public bool dangerous;
        public bool reserved;
        public MaterialPropertyBlock block;
    }

    private GameObject ceilingRoot;
    private readonly List<Tile> tiles = new List<Tile>();
    private PlayerDurability player;
    private float lastHit = -100f;
    private float floorY;
    private int capacity;

    [ContextMenu("TEST: Begin Athena Ceiling")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive) return;
        if (ceilingRoot == null) BuildCeiling();
        if (ceilingRoot == null) return;
        player = FindFirstObjectByType<PlayerDurability>();
        wrathActive = true;
        activeTiles = 0;
        capacity = Mathf.Max(1, Mathf.Min(maxActiveTiles,
            Mathf.CeilToInt(tiles.Count * maximumDescendingFraction)));
        ceilingRoot.SetActive(true);
        // Each tile gets its own coroutine and timing offset.
        foreach (Tile tile in tiles) StartCoroutine(TileLoop(tile));
    }

    [ContextMenu("TEST: Stop Athena Ceiling")]
    public void StopWrath()
    {
        wrathActive = false;
        StopAllCoroutines();
        activeTiles = 0;
        foreach (Tile t in tiles)
        {
            if (t.root == null) continue;
            t.root.localPosition = t.localRest;
            t.dangerous = false;
            t.reserved = false;
            ApplyTint(t, false);
        }
        if (ceilingRoot != null) ceilingRoot.SetActive(false);
    }

    [ContextMenu("BUILD: Rebuild Visual Ceiling (Play Mode)")]
    public void BuildCeiling()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Athena ceiling is generated at runtime. Enter Play Mode to build.", this);
            return;
        }
        bool restart = wrathActive;
        if (restart) StopWrath();
        if (ceilingRoot != null) Destroy(ceilingRoot);
        ceilingRoot = null;
        tiles.Clear();

        Vector3 center = arenaCenter != null ? arenaCenter.position : transform.position;
        floorY = center.y;
        ceilingRoot = new GameObject("Eris_Athena_Independent_Ceiling_Tiles");
        ceilingRoot.transform.SetParent(transform, false);
        ceilingRoot.transform.position = center + Vector3.up * ceilingHeight;
        ceilingRoot.transform.rotation = Quaternion.identity;
        float halfX = (columns - 1) * tileSize * .5f;
        float halfZ = (rows - 1) * tileSize * .5f;
        int n = Mathf.Max(1, spikesPerTileSide);
        Mesh sharedSpikeMesh = CreateDownwardCone(spikeLength, tileSize * .33f / n);
        for (int x = 0; x < columns; x++)
            for (int z = 0; z < rows; z++)
            {
                GameObject tileRootGO = new GameObject($"AthenaTile_{x:00}_{z:00}");
                tileRootGO.transform.SetParent(ceilingRoot.transform, false);
                Vector3 rest = new Vector3(x * tileSize - halfX, 0f, z * tileSize - halfZ);
                tileRootGO.transform.localPosition = rest;

                GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stone.name = "StoneCeiling";
                stone.transform.SetParent(tileRootGO.transform, false);
                stone.transform.localPosition = Vector3.zero;
                stone.transform.localScale = new Vector3(tileSize * .97f, tileThickness, tileSize * .97f);
                Collider collider = stone.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                Renderer renderer = stone.GetComponent<Renderer>();
                if (tileMaterial != null) renderer.sharedMaterial = tileMaterial;

                for (int sx = 0; sx < n; sx++)
                    for (int sz = 0; sz < n; sz++)
                    {
                        GameObject spike = new GameObject($"DownSpike_{sx}_{sz}");
                        spike.transform.SetParent(tileRootGO.transform, false);
                        spike.transform.localPosition = new Vector3(
                            ((sx + .5f) / n - .5f) * tileSize * .85f,
                            -tileThickness * .5f,
                            ((sz + .5f) / n - .5f) * tileSize * .85f);
                        MeshFilter filter = spike.AddComponent<MeshFilter>();
                        filter.sharedMesh = sharedSpikeMesh;
                        MeshRenderer spikeRenderer = spike.AddComponent<MeshRenderer>();
                        if (spikeMaterial != null) spikeRenderer.sharedMaterial = spikeMaterial;
                    }
                tiles.Add(new Tile
                {
                    root = tileRootGO.transform,
                    renderer = renderer,
                    localRest = rest,
                    block = new MaterialPropertyBlock(),
                    lowestLocalY = rest.y
                });
            }
        ceilingRoot.SetActive(false);
        if (restart) BeginWrath();
    }

    private IEnumerator TileLoop(Tile t)
    {
        yield return new WaitForSeconds(initialDelay + Random.Range(0f, firstDescentSpread));
        while (wrathActive && t.root != null)
        {
            // Wait until a small subset of tiles is active. Others stay up.
            while (wrathActive && activeTiles >= capacity) yield return new WaitForSeconds(.2f);
            if (!wrathActive) yield break;
            activeTiles++;
            t.reserved = true;
            ApplyTint(t, true);
            yield return new WaitForSeconds(warningSeconds);
            if (!wrathActive) yield break;

            float maxSafeTravel = Mathf.Max(0f, ceilingHeight - tileThickness * .5f
                - spikeLength - spikeTipFloorClearance);
            float travel = Mathf.Min(downDistance, maxSafeTravel);
            float lowY = t.localRest.y - travel;
            yield return MoveTile(t, lowY, descendDuration);
            if (!wrathActive) yield break;
            t.dangerous = true;
            yield return new WaitForSeconds(holdDownSeconds);
            t.dangerous = false;
            yield return MoveTile(t, t.localRest.y, riseDuration);
            ApplyTint(t, false);
            t.reserved = false;
            activeTiles = Mathf.Max(0, activeTiles - 1);
            yield return new WaitForSeconds(secondsBetweenDescents + Random.Range(0f, restJitter));
        }
    }

    private IEnumerator MoveTile(Tile t, float targetLocalY, float duration)
    {
        float startY = t.root.localPosition.y;
        float time = 0f;
        duration = Mathf.Max(.05f, duration);
        while (time < duration && wrathActive)
        {
            time += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / duration));
            Vector3 pos = t.root.localPosition;
            pos.y = Mathf.Lerp(startY, targetLocalY, k);
            t.root.localPosition = pos;
            yield return null;
        }
        if (wrathActive)
        {
            Vector3 pos = t.root.localPosition;
            pos.y = targetLocalY;
            t.root.localPosition = pos;
        }
    }

    private void Update()
    {
        if (!wrathActive || Time.time < lastHit + hitCooldown) return;
        if (player == null) return;
        Vector3 p = player.transform.position;
        foreach (Tile t in tiles)
        {
            if (!t.dangerous || t.root == null) continue;
            Vector3 tilePosition = t.root.position;
            if (Mathf.Abs(p.x - tilePosition.x) > tileSize * .5f + playerHitRadius ||
                Mathf.Abs(p.z - tilePosition.z) > tileSize * .5f + playerHitRadius)
                continue;
            float tipY = tilePosition.y - tileThickness * .5f - spikeLength;
            if (Mathf.Abs(p.y - tipY) > hitVerticalTolerance + playerHitRadius) continue;
            lastHit = Time.time;
            player.TakeDamage(damage, Vector3.down);
            return;
        }
    }

    private void ApplyTint(Tile t, bool warned)
    {
        if (t.renderer == null) return;
        t.renderer.GetPropertyBlock(t.block);
        if (warned)
        {
            t.block.SetColor("_BaseColor", warningTint);
            t.block.SetColor("_Color", warningTint);
            t.renderer.SetPropertyBlock(t.block);
        }
        else t.renderer.SetPropertyBlock(null);
    }

    private static Mesh CreateDownwardCone(float height, float radius)
    {
        const int sides = 5;
        Vector3[] vertices = new Vector3[sides + 2];
        vertices[0] = new Vector3(0f, -height, 0f);
        vertices[1] = Vector3.zero;
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            vertices[i + 2] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
        }
        int[] triangles = new int[sides * 6];
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides, index = i * 6;
            triangles[index] = 0; triangles[index + 1] = i + 2; triangles[index + 2] = j + 2;
            triangles[index + 3] = 1; triangles[index + 4] = j + 2; triangles[index + 5] = i + 2;
        }
        Mesh result = new Mesh { name = "ErisAthenaDownSpikeMesh" };
        result.vertices = vertices;
        result.triangles = triangles;
        result.RecalculateNormals();
        return result;
    }

    private void OnDisable() { if (Application.isPlaying) StopWrath(); }
    private void OnDestroy() { if (ceilingRoot != null) Destroy(ceilingRoot); }
}
