using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Visual-only water surface for a fixed pond/lake, waypoint river, or ocean.
/// Designed to work in URP, HDRP or Built-in with a material appropriate to the project.
/// Does not change TerrainData, NavMesh, player physics or ElementSource counts.
/// </summary>
[DisallowMultipleComponent]
public class UniversalWaterBody : MonoBehaviour
{
    public enum WaterShape { PondOrLake, River, Ocean }

    [Header("Water Type")]
    public WaterShape shape = WaterShape.PondOrLake;
    [Tooltip("Assign a material that works with your render pipeline. Transparent URP water is a good choice.")]
    public Material waterMaterial;

    [Header("Pond / Lake (surface size)")]
    public Vector2 pondRadii = new Vector2(9f, 7f);
    [Range(12, 96)] public int pondSegments = 40;
    [Range(1, 12)] public int pondRings = 5;

    [Header("River (waypoints in world space)")]
    [Tooltip("Assign 2 or more empty Transforms placed along the river's route, in order.")]
    public Transform[] riverPoints;
    [Min(0.5f)] public float riverWidth = 8f;
    [Range(1, 12)] public int riverSubdivisionsPerSegment = 4;

    [Header("Ocean / Sea")]
    public Vector2 oceanSize = new Vector2(600f, 600f);
    [Range(1, 32)] public int oceanMeshDivisions = 12;

    [Header("Appearance")]
    [Tooltip("Local offset above this GameObject's Y position. For ponds, place the object at the desired water surface height.")]
    public float surfaceHeightOffset = 0f;
    [Tooltip("Gently animates the mesh's surface, not the terrain or the entire water body.")]
    public bool animateSurface = true;
    [Range(0f, 0.3f)] public float rippleHeight = 0.045f;
    [Min(0.01f)] public float rippleFrequency = 0.5f;
    [Min(0f)] public float rippleSpeed = 1.7f;
    [Tooltip("Scrolls the water material's main UV if its shader supports a main texture.")]
    public bool scrollMaterialUVs = true;
    public Vector2 uvScrollPerSecond = new Vector2(0.015f, 0.025f);

    [Header("Protect Permanent Geography From Decor")]
    [Tooltip("Adds UniversalDecorZone exclusions for this pond or river. DO NOT enable for oceans surrounding islands.")]
    public bool protectFromDecor = true;
    [Min(0f)] public float extraDecorClearance = 3f;

    private const string SurfaceName = "_WaterSurfaceGenerated";
    private const string ExclusionName = "_WaterDecorExclusions";
    private MeshFilter generatedFilter;
    private MeshRenderer generatedRenderer;
    private Mesh runtimeMesh;
    private Vector3[] originalVertices;
    private Material perInstanceMaterial;
    private bool warnedMaterial;

    [ContextMenu("BUILD: Water Surface (Editor / Play)")]
    public void BuildWaterSurface()
    {
        GameObject surface = FindOrCreateChild(SurfaceName, transform);
        generatedFilter = surface.GetComponent<MeshFilter>();
        if (generatedFilter == null) generatedFilter = surface.AddComponent<MeshFilter>();
        generatedRenderer = surface.GetComponent<MeshRenderer>();
        if (generatedRenderer == null) generatedRenderer = surface.AddComponent<MeshRenderer>();

        Mesh mesh;
        switch (shape)
        {
            case WaterShape.River:
                mesh = BuildRiverMesh();
                break;
            case WaterShape.Ocean:
                mesh = BuildOceanMesh();
                break;
            default:
                mesh = BuildPondMesh();
                break;
        }
        if (mesh == null)
        {
            Debug.LogWarning("[WATER] Needs at least 2 assigned river points. No water mesh built for " + name, this);
            return;
        }

        // The generated mesh has no collider; water surfaces do not block the player or voids.
        Mesh previous = generatedFilter.sharedMesh;
        generatedFilter.sharedMesh = mesh;
        runtimeMesh = mesh;
        originalVertices = mesh.vertices;
        generatedRenderer.shadowCastingMode = ShadowCastingMode.Off;
        generatedRenderer.receiveShadows = false;
        if (waterMaterial != null)
            generatedRenderer.sharedMaterial = waterMaterial;
        else if (!warnedMaterial)
        {
            warnedMaterial = true;
            Debug.LogWarning("[WATER] Assign a URP-compatible water material to " + name + ". The mesh is generated, but may not look like water yet.", this);
        }
        if (previous != null && previous != mesh && previous.name.StartsWith("UniversalWater_"))
        {
            if (Application.isPlaying) Destroy(previous);
            else DestroyImmediate(previous);
        }

        if (!Application.isPlaying)
            RebuildDecorationExclusions();

#if UNITY_EDITOR
        if (!Application.isPlaying && gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private void Start()
    {
        // Ensures water still displays if an editor-created procedural mesh didn't survive a reload.
        if (generatedFilter == null)
        {
            Transform child = transform.Find(SurfaceName);
            if (child != null)
            {
                generatedFilter = child.GetComponent<MeshFilter>();
                generatedRenderer = child.GetComponent<MeshRenderer>();
            }
        }
        if (generatedFilter == null || generatedFilter.sharedMesh == null)
            BuildWaterSurface();
        else
        {
            // Don't mutate an editor mesh or asset when animating it in Play Mode.
            Mesh copy = Instantiate(generatedFilter.sharedMesh);
            copy.name = "UniversalWater_RuntimeMesh";
            generatedFilter.sharedMesh = copy;
            runtimeMesh = copy;
            originalVertices = copy.vertices;
        }
        if (scrollMaterialUVs && generatedRenderer != null && generatedRenderer.sharedMaterial != null)
            perInstanceMaterial = generatedRenderer.material;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (animateSurface && runtimeMesh != null && originalVertices != null && rippleHeight > 0f)
        {
            Vector3[] points = new Vector3[originalVertices.Length];
            float t = Time.time * rippleSpeed;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = originalVertices[i];
                p.y += Mathf.Sin((p.x + p.z) * rippleFrequency + t) * rippleHeight;
                points[i] = p;
            }
            runtimeMesh.vertices = points;
            runtimeMesh.RecalculateNormals();
            runtimeMesh.RecalculateBounds();
        }
        if (scrollMaterialUVs && perInstanceMaterial != null)
        {
            string prop = perInstanceMaterial.HasProperty("_BaseMap") ? "_BaseMap" :
                          perInstanceMaterial.HasProperty("_MainTex") ? "_MainTex" : null;
            if (prop != null)
                perInstanceMaterial.SetTextureOffset(prop, Time.time * uvScrollPerSecond);
        }
    }

    private Mesh BuildPondMesh()
    {
        int sides = Mathf.Clamp(pondSegments, 12, 96);
        int rings = Mathf.Clamp(pondRings, 1, 12);
        float rx = Mathf.Max(0.25f, pondRadii.x);
        float rz = Mathf.Max(0.25f, pondRadii.y);
        List<Vector3> vertices = new List<Vector3>(1 + sides * rings);
        List<Vector2> uvs = new List<Vector2>(1 + sides * rings);
        List<int> triangles = new List<int>();
        vertices.Add(new Vector3(0f, surfaceHeightOffset, 0f));
        uvs.Add(new Vector2(.5f, .5f));
        for (int r = 1; r <= rings; r++)
        {
            float f = r / (float)rings;
            for (int k = 0; k < sides; k++)
            {
                float a = (Mathf.PI * 2f / sides) * k;
                float x = Mathf.Cos(a) * f, z = Mathf.Sin(a) * f;
                vertices.Add(new Vector3(x * rx, surfaceHeightOffset, z * rz));
                uvs.Add(new Vector2((x + 1f) * .5f, (z + 1f) * .5f));
            }
        }
        for (int k = 0; k < sides; k++)
        {
            int current = 1 + k, next = 1 + (k + 1) % sides;
            triangles.Add(0); triangles.Add(next); triangles.Add(current);
        }
        for (int r = 1; r < rings; r++)
        {
            int inner = 1 + (r - 1) * sides, outer = 1 + r * sides;
            for (int k = 0; k < sides; k++)
            {
                int n = (k + 1) % sides;
                int a = inner + k, b = inner + n, c = outer + k, d = outer + n;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }
        }
        return MakeMesh("UniversalWater_PondMesh", vertices, uvs, triangles);
    }

    private Mesh BuildOceanMesh()
    {
        int n = Mathf.Clamp(oceanMeshDivisions, 1, 32);
        float sx = Mathf.Max(1f, oceanSize.x), sz = Mathf.Max(1f, oceanSize.y);
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++)
            {
                float u = x / (float)n, v = z / (float)n;
                vertices.Add(new Vector3((u - .5f) * sx, surfaceHeightOffset, (v - .5f) * sz));
                uvs.Add(new Vector2(u * 20f, v * 20f));
            }
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int a = z * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        return MakeMesh("UniversalWater_OceanMesh", vertices, uvs, triangles);
    }

    private Mesh BuildRiverMesh()
    {
        List<Vector3> points = new List<Vector3>();
        if (riverPoints == null) return null;
        for (int i = 0; i < riverPoints.Length; i++)
            if (riverPoints[i] != null) points.Add(transform.InverseTransformPoint(riverPoints[i].position));
        if (points.Count < 2) return null;
        int steps = Mathf.Clamp(riverSubdivisionsPerSegment, 1, 12);
        List<Vector3> samples = new List<Vector3>();
        for (int i = 0; i < points.Count - 1; i++)
            for (int j = 0; j < steps; j++)
                samples.Add(Vector3.Lerp(points[i], points[i + 1], j / (float)steps));
        samples.Add(points[points.Count - 1]);
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        float traveled = 0f;
        for (int i = 0; i < samples.Count; i++)
        {
            Vector3 before = samples[Mathf.Max(0, i - 1)];
            Vector3 after = samples[Mathf.Min(samples.Count - 1, i + 1)];
            Vector3 tangent = after - before;
            tangent.y = 0f;
            if (tangent.sqrMagnitude < .001f) tangent = Vector3.forward;
            tangent.Normalize();
            Vector3 right = new Vector3(tangent.z, 0f, -tangent.x) * (Mathf.Max(.5f, riverWidth) * .5f);
            Vector3 p = samples[i] + Vector3.up * surfaceHeightOffset;
            if (i > 0) traveled += Vector3.Distance(samples[i - 1], samples[i]);
            vertices.Add(p - right); vertices.Add(p + right);
            uvs.Add(new Vector2(0f, traveled * .12f));
            uvs.Add(new Vector2(1f, traveled * .12f));
            if (i == 0) continue;
            int a = (i - 1) * 2, b = a + 1, c = i * 2, d = c + 1;
            triangles.Add(a); triangles.Add(c); triangles.Add(b);
            triangles.Add(b); triangles.Add(c); triangles.Add(d);
        }
        return MakeMesh("UniversalWater_RiverMesh", vertices, uvs, triangles);
    }

    private static Mesh MakeMesh(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        Mesh mesh = new Mesh { name = name };
        if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void RebuildDecorationExclusions()
    {
        Transform old = transform.Find(ExclusionName);
        if (old != null) DestroyImmediate(old.gameObject);
        if (!protectFromDecor || shape == WaterShape.Ocean) return;
        GameObject root = new GameObject(ExclusionName);
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        if (shape == WaterShape.PondOrLake)
        {
            GameObject zoneObject = new GameObject("NoDecor_Pond");
            zoneObject.transform.SetParent(root.transform, false);
            UniversalDecorZone zone = zoneObject.AddComponent<UniversalDecorZone>();
            zone.blockAllDecoration = true;
            zone.shape = UniversalDecorZone.Shape.Circle;
            zone.radius = Mathf.Max(pondRadii.x, pondRadii.y) + extraDecorClearance;
            zone.extraClearance = 0f;
        }
        else if (riverPoints != null)
        {
            for (int i = 0; i < riverPoints.Length - 1; i++)
            {
                if (riverPoints[i] == null || riverPoints[i + 1] == null) continue;
                Vector3 start = riverPoints[i].position, end = riverPoints[i + 1].position;
                Vector3 dir = end - start;
                dir.y = 0f;
                if (dir.sqrMagnitude < .01f) continue;
                GameObject zoneObject = new GameObject("NoDecor_RiverSegment_" + i);
                zoneObject.transform.SetParent(root.transform, true);
                zoneObject.transform.position = (start + end) * .5f;
                zoneObject.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                UniversalDecorZone zone = zoneObject.AddComponent<UniversalDecorZone>();
                zone.blockAllDecoration = true;
                zone.shape = UniversalDecorZone.Shape.Rectangle;
                zone.rectangleSize = new Vector2(riverWidth + 2 * extraDecorClearance,
                    dir.magnitude + 2 * extraDecorClearance);
                zone.extraClearance = 0f;
            }
        }
    }

    private static GameObject FindOrCreateChild(string name, Transform parent)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing.gameObject;
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child;
    }
}
