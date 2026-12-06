using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// OPTIONAL EDITOR-ONLY terrain sculpting for permanent UniversalWaterBody lakes/rivers.
/// Duplicates TerrainData to a new asset before the first carve and never edits the
/// original. All waterways are recalculated from that original on every rebuild.
/// Attach ONCE to WaterSystem, not to individual waters or runtime pond spawners.
/// </summary>
[DisallowMultipleComponent]
public class UniversalWaterTerrainCarver : MonoBehaviour
{
    [Header("Terrain (one sculptor per Terrain)")]
    public Terrain terrain;
    [Tooltip("Generated working TerrainData assets are placed here in the Unity project.")]
    public string workingTerrainFolder = "Assets/GeneratedWaterTerrain";
    [SerializeField, Tooltip("Auto-captured on first carve. The original data is never modified.")]
    private TerrainData originalTerrainData;
    [SerializeField, Tooltip("Owned copy used for water carving. Keep this asset with your project.")]
    private TerrainData waterTerrainData;

    [Header("Carving defaults (overridden per body by Shoreline Decor)")]
    public float lakeDepth = 2f;
    public float riverDepth = 1.2f;
    [Min(0.2f)] public float bankWidth = 4f;
    [Min(0.01f)] public float waterEdgeDepth = 0.2f;
    [Min(0.2f)] public float underwaterSlopeWidth = 4f;

    [Header("Safety")]
    public bool warnIfStatueOverlapsWater = true;
    [Tooltip("Print a warning when the ground cannot be lowered due to the Terrain's minimum height.")]
    public bool warnWhenTerrainBottomReached = true;
    [Header("Debug")]
    public bool printSummary = true;

    private sealed class ShoreDefinition
    {
        public UniversalWaterBody water;
        public float depth, bank, edge, shelf;
        public Vector3[] points;
        public Rect boundsXZ;
    }

    [ContextMenu("ANALYZE: Permanent Water Bodies (Edit Mode)")]
    public void Analyze()
    {
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogWarning("[WATER CARVE] Assign the correct Terrain on WaterSystem.", this);
            return;
        }
        List<ShoreDefinition> definitions = FindPermanentWater();
        Debug.Log("[WATER CARVE] " + definitions.Count + " valid permanent lake/river bodies. " +
            "Terrain=" + terrain.name + ", Heightmap=" + terrain.terrainData.heightmapResolution +
            ", Terrain base Y=" + terrain.transform.position.y +
            ", Original captured=" + (originalTerrainData != null) + ".", this);
        foreach (ShoreDefinition spec in definitions)
            Debug.Log("[WATER CARVE] " + spec.water.name + ": depth=" + spec.depth +
                ", bank width=" + spec.bank + ", water shape=" + spec.water.shape, spec.water);
        CheckStatueOverlap(definitions);
    }

    [ContextMenu("CARVE: All Permanent Lakes and Rivers (Edit Mode)")]
    public void CarveAll()
    {
#if UNITY_EDITOR
        if (Application.isPlaying)
        {
            Debug.LogWarning("[WATER CARVE] Carving is edit-mode ONLY.", this);
            return;
        }
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogError("[WATER CARVE] Assign Terrain before carving.", this);
            return;
        }
        List<ShoreDefinition> definitions = FindPermanentWater();
        if (definitions.Count == 0)
        {
            Debug.LogWarning("[WATER CARVE] No permanent lake/river found under this WaterSystem. " +
                "Add UniversalWaterBody and choose PondOrLake or River.", this);
            return;
        }
        if (!EnsureWorkingTerrainCopy()) return;

        // Always recompute from untouched original, never from last carved result.
        TerrainData source = originalTerrainData;
        TerrainData destination = waterTerrainData;
        if (source == null || destination == null || source.heightmapResolution != destination.heightmapResolution)
        {
            Debug.LogError("[WATER CARVE] Original/working terrain is missing or their resolutions differ. " +
                "Use Restore Original and check your TerrainData assets.", this);
            return;
        }
        CheckStatueOverlap(definitions);
        int resolution = source.heightmapResolution;
        float[,] heights = source.GetHeights(0, 0, resolution, resolution);
        Vector3 origin = terrain.transform.position;
        Vector3 size = source.size;
        int modified = 0, clamped = 0;
        float xUnit = size.x / (resolution - 1f);
        float zUnit = size.z / (resolution - 1f);
        for (int z = 0; z < resolution; z++)
        {
            float worldZ = origin.z + z * zUnit;
            for (int x = 0; x < resolution; x++)
            {
                float worldX = origin.x + x * xUnit;
                float originalWorld = origin.y + heights[z, x] * size.y;
                float bestWorld = originalWorld;
                Vector3 p = new Vector3(worldX, 0f, worldZ);
                foreach (ShoreDefinition s in definitions)
                {
                    if (!s.boundsXZ.Contains(new Vector2(worldX, worldZ))) continue;
                    if (!EvaluateShore(s, p, out float signedDistance, out float surfaceY) ||
                        signedDistance >= s.bank) continue;
                    float target;
                    if (signedDistance <= 0f)
                    {
                        float t = Smooth(Mathf.Clamp01((-signedDistance) / s.shelf));
                        target = surfaceY - Mathf.Lerp(s.edge, s.depth, t);
                    }
                    else
                    {
                        // Join the natural ground gently across the OUTSIDE bank.
                        float t = Smooth(Mathf.Clamp01(signedDistance / s.bank));
                        target = Mathf.Lerp(surfaceY - s.edge, originalWorld, t);
                    }
                    bestWorld = Mathf.Min(bestWorld, target); // never raise terrain
                }
                if (bestWorld >= originalWorld - 0.0005f) continue;
                float normalized = (bestWorld - origin.y) / size.y;
                if (normalized < 0f) clamped++;
                heights[z, x] = Mathf.Clamp01(normalized);
                modified++;
            }
        }
        UnityEditor.Undo.RecordObject(destination, "Carve permanent water shorelines");
        destination.SetHeights(0, 0, heights);
        UnityEditor.EditorUtility.SetDirty(destination);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        UnityEditor.AssetDatabase.SaveAssets();
        if (printSummary)
            Debug.Log("[WATER CARVE] Carved " + definitions.Count + " bodies / " + modified +
                " heightmap samples. Working TerrainData=" + UnityEditor.AssetDatabase.GetAssetPath(destination) +
                ". Original TerrainData was NOT changed.", this);
        if (warnWhenTerrainBottomReached && clamped > 0)
            Debug.LogWarning("[WATER CARVE] " + clamped + " samples hit Terrain's lowest possible height (local 0). " +
                "That area cannot be carved deeper without first raising its original heightmap. " +
                "Water above a flat Terrain at its absolute base may look shallow.", this);
#else
        Debug.LogWarning("[WATER CARVE] Terrain carving is available only in the Unity Editor.", this);
#endif
    }

    [ContextMenu("RESTORE: Original TerrainData (Edit Mode)")]
    public void RestoreOriginal()
    {
#if UNITY_EDITOR
        if (Application.isPlaying || terrain == null || originalTerrainData == null) return;
        UnityEditor.Undo.RecordObject(terrain, "Restore original terrain");
        terrain.terrainData = originalTerrainData;
        TerrainCollider originalCollider = terrain.GetComponent<TerrainCollider>();
        if (originalCollider != null)
        {
            UnityEditor.Undo.RecordObject(originalCollider, "Restore terrain collider");
            originalCollider.terrainData = originalTerrainData;
            UnityEditor.EditorUtility.SetDirty(originalCollider);
        }
        UnityEditor.EditorUtility.SetDirty(terrain);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        Debug.Log("[WATER CARVE] Restored ORIGINAL TerrainData. Working copy remains on disk for safety. " +
            "Use CARVE again to recompute from the original.", this);
#endif
    }

#if UNITY_EDITOR
    private bool EnsureWorkingTerrainCopy()
    {
        if (originalTerrainData == null)
        {
            if (waterTerrainData != null && terrain.terrainData == waterTerrainData)
            {
                Debug.LogError("[WATER CARVE] Missing original TerrainData. Restore it from a backup before carving.", this);
                return false;
            }
            originalTerrainData = terrain.terrainData;
        }
        if (waterTerrainData == null)
        {
            string folder = string.IsNullOrWhiteSpace(workingTerrainFolder)
                ? "Assets/GeneratedWaterTerrain" : workingTerrainFolder.TrimEnd('/');
            if (!folder.StartsWith("Assets/")) folder = "Assets/GeneratedWaterTerrain";
            string[] folders = folder.Split('/');
            string current = folders[0];
            for (int i = 1; i < folders.Length; i++)
            {
                string next = current + "/" + folders[i];
                if (!UnityEditor.AssetDatabase.IsValidFolder(next))
                    UnityEditor.AssetDatabase.CreateFolder(current, folders[i]);
                current = next;
            }
            waterTerrainData = Instantiate(originalTerrainData);
            waterTerrainData.name = originalTerrainData.name + "_WaterShorelines";
            string path = UnityEditor.AssetDatabase.GenerateUniqueAssetPath(folder + "/" + waterTerrainData.name + ".asset");
            UnityEditor.AssetDatabase.CreateAsset(waterTerrainData, path);
            UnityEditor.AssetDatabase.SaveAssets();
        }
        if (waterTerrainData == originalTerrainData)
        {
            Debug.LogError("[WATER CARVE] Refusing to carve: original and working TerrainData are the same asset.", this);
            return false;
        }
        if (terrain.terrainData != waterTerrainData)
        {
            UnityEditor.Undo.RecordObject(terrain, "Assign carved TerrainData copy");
            terrain.terrainData = waterTerrainData;
            UnityEditor.EditorUtility.SetDirty(terrain);
        }
        TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
        if (terrainCollider != null && terrainCollider.terrainData != waterTerrainData)
        {
            UnityEditor.Undo.RecordObject(terrainCollider, "Assign carved terrain collider");
            terrainCollider.terrainData = waterTerrainData;
            UnityEditor.EditorUtility.SetDirty(terrainCollider);
        }
        UnityEditor.EditorUtility.SetDirty(this);
        return true;
    }
#endif

    private List<ShoreDefinition> FindPermanentWater()
    {
        List<ShoreDefinition> specs = new List<ShoreDefinition>();
        foreach (UniversalWaterBody body in GetComponentsInChildren<UniversalWaterBody>(true))
        {
            if (body == null || body.shape == UniversalWaterBody.WaterShape.Ocean) continue;
            // Runtime ponds are deliberately never sculpted.
            if (body.GetComponentInParent<UniversalRandomPondSpawner>() != null) continue;
            UniversalWaterShorelineDecor decor = body.GetComponent<UniversalWaterShorelineDecor>();
            if (decor != null && !decor.includeInTerrainCarving) continue;
            ShoreDefinition spec = new ShoreDefinition();
            spec.water = body;
            spec.bank = Mathf.Max(0.2f, decor != null ? decor.bankWidth : bankWidth);
            spec.depth = Mathf.Max(0.1f, decor != null ? decor.carveDepth :
                body.shape == UniversalWaterBody.WaterShape.River ? riverDepth : lakeDepth);
            spec.edge = Mathf.Min(spec.depth, Mathf.Max(0.01f, decor != null ? decor.waterEdgeDepth : waterEdgeDepth));
            spec.shelf = Mathf.Max(.2f, decor != null ? decor.underwaterSlopeWidth : underwaterSlopeWidth);
            if (body.shape == UniversalWaterBody.WaterShape.PondOrLake)
            {
                Vector3 c = body.transform.position;
                float bound = Mathf.Max(body.pondRadii.x * Mathf.Abs(body.transform.lossyScale.x),
                    body.pondRadii.y * Mathf.Abs(body.transform.lossyScale.z)) + spec.bank + 3f;
                spec.boundsXZ = new Rect(c.x - bound, c.z - bound, 2f * bound, 2f * bound);
            }
            else
            {
                List<Vector3> points = new List<Vector3>();
                if (body.riverPoints != null)
                    foreach (Transform waypoint in body.riverPoints)
                        if (waypoint != null) points.Add(waypoint.position);
                if (points.Count < 2) continue;
                spec.points = points.ToArray();
                float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
                foreach (Vector3 p in spec.points)
                {
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                    z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                }
                float pad = body.riverWidth * .5f + spec.bank + 3f;
                spec.boundsXZ = Rect.MinMaxRect(x0 - pad, z0 - pad, x1 + pad, z1 + pad);
            }
            specs.Add(spec);
        }
        return specs;
    }

    private static bool EvaluateShore(ShoreDefinition spec, Vector3 world, out float signedDistance, out float surfaceY)
    {
        UniversalWaterBody body = spec.water;
        signedDistance = float.MaxValue;
        surfaceY = body.transform.position.y;
        if (body.shape == UniversalWaterBody.WaterShape.PondOrLake)
        {
            Vector3 p = body.transform.InverseTransformPoint(world);
            float rx = Mathf.Max(.25f, body.pondRadii.x), rz = Mathf.Max(.25f, body.pondRadii.y);
            float ratio = Mathf.Sqrt(p.x * p.x / (rx * rx) + p.z * p.z / (rz * rz));
            signedDistance = (ratio - 1f) * Mathf.Min(rx * Mathf.Abs(body.transform.lossyScale.x),
                rz * Mathf.Abs(body.transform.lossyScale.z));
            surfaceY = body.transform.TransformPoint(new Vector3(0f, body.surfaceHeightOffset, 0f)).y;
            return true;
        }
        if (spec.points == null || spec.points.Length < 2) return false;
        float distanceSq = float.MaxValue;
        for (int i = 0; i < spec.points.Length - 1; i++)
        {
            Vector3 a = spec.points[i], b = spec.points[i + 1];
            Vector2 delta = new Vector2(b.x - a.x, b.z - a.z);
            float d = delta.sqrMagnitude;
            if (d < .0001f) continue;
            Vector2 ap = new Vector2(world.x - a.x, world.z - a.z);
            float t = Mathf.Clamp01(Vector2.Dot(ap, delta) / d);
            Vector2 close = new Vector2(a.x, a.z) + delta * t;
            float sq = (close - new Vector2(world.x, world.z)).sqrMagnitude;
            if (sq >= distanceSq) continue;
            distanceSq = sq;
            surfaceY = Mathf.Lerp(a.y, b.y, t) + body.transform.TransformVector(Vector3.up * body.surfaceHeightOffset).y;
        }
        if (distanceSq == float.MaxValue) return false;
        signedDistance = Mathf.Sqrt(distanceSq) - Mathf.Max(.5f, body.riverWidth) * .5f;
        return true;
    }

    private void CheckStatueOverlap(List<ShoreDefinition> defs)
    {
        if (!warnIfStatueOverlapsWater) return;
        foreach (PermanentGodStatueClearing statue in FindObjectsByType<PermanentGodStatueClearing>(FindObjectsSortMode.None))
            foreach (ShoreDefinition d in defs)
            {
                if (statue == null || !d.boundsXZ.Contains(new Vector2(statue.transform.position.x, statue.transform.position.z))) continue;
                if (!EvaluateShore(d, statue.transform.position, out float signed, out _) ||
                    signed > statue.clearanceRadius + d.bank) continue;
                Debug.LogWarning("[WATER CARVE] " + d.water.name + " overlaps the protected Greek statue clearing. " +
                    "Move the lake/river or its points away before carving.", d.water);
            }
    }

    private static float Smooth(float t) { return t * t * (3f - 2f * t); }
}
