using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Visual only. Attach to a UniversalWaterBody, not the generated surface.
[DisallowMultipleComponent]
[RequireComponent(typeof(UniversalWaterBody))]
[DefaultExecutionOrder(200)]
public sealed class UniversalUnderwaterMesh : MonoBehaviour
{
    [Header("References")]
    public Shader underwaterShader;
    public Camera gameplayCamera;
    [Tooltip("Optional: prevents underwater tint on dry terrain inside an ocean's footprint.")]
    public Terrain terrain;

    [Header("Volume geometry (world metres)")]
    [Min(.1f)] public float volumeDepth = 8f;
    [Min(0f)] public float surfaceInset = .03f;
    [Min(0f)] public float submergeThreshold = .06f;

    [Header("Underwater appearance")]
    public Color waterColor = new Color(.035f, .32f, .58f, 1f);
    [Range(0f, 1f)] public float undersideOpacity = .30f;
    [Range(0f, 1f)] public float minimumTint = .24f;
    [Range(0f, 1f)] public float maximumFog = .78f;
    [Min(0f)] public float fogDensity = .095f;
    [Tooltip("Requires URP Depth Texture copied before transparents. Disable for uniform blue tint.")]
    public bool distanceFog = true;
    [Min(.01f)] public float fadeDepth = .25f;

    [Header("Runtime (read only)")]
    [SerializeField] private bool cameraUnderwater;
    [SerializeField] private float cameraDepth;

    private const string SurfaceName = "_WaterSurfaceGenerated";
    private static readonly List<UniversalUnderwaterMesh> All = new List<UniversalUnderwaterMesh>();
    private Mesh sourceMesh, shellMesh, quadMesh;
    private Material shellMaterial, fogMaterial;
    private MeshRenderer shellRenderer, fogRenderer;
    private GameObject shellObject, fogObject;
    private Vector3[] top;
    private int[] triangles;
    private bool warnedShader, warnedMesh;
    private float builtDepth, builtInset;
    private Camera resolvedCamera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { All.Clear(); }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void Start() { TryBuild(); }
    private void OnDisable()
    {
        All.Remove(this);
        if (shellRenderer != null) shellRenderer.enabled = false;
        if (fogRenderer != null) fogRenderer.enabled = false;
        cameraUnderwater = false;
        cameraDepth = 0f;
    }
    private void OnDestroy()
    {
        Release(shellObject); Release(fogObject);
        Release(shellMesh); Release(quadMesh);
        Release(shellMaterial); Release(fogMaterial);
    }
    private static void Release(Object obj)
    {
        if (obj != null) Destroy(obj);
    }

    [ContextMenu("BUILD: Underwater Volume (Play Mode)")]
    public void RebuildUnderwaterVolume()
    {
        if (!Application.isPlaying) return;
        sourceMesh = null;
        TryBuild();
    }

    private void LateUpdate()
    {
        TryBuild();
        resolvedCamera = gameplayCamera != null ? gameplayCamera : Camera.main;
        cameraDepth = 0f;
        cameraUnderwater = resolvedCamera != null && TryCameraDepth(resolvedCamera.transform.position, out cameraDepth);
        bool render = cameraUnderwater && shellRenderer != null && IsSelectedWater(resolvedCamera, cameraDepth);
        if (shellRenderer != null) shellRenderer.enabled = render && undersideOpacity > 0f;
        if (fogRenderer != null) fogRenderer.enabled = render;
        if (!render) return;

        float fade = Mathf.Clamp01((cameraDepth - submergeThreshold) / Mathf.Max(.01f, fadeDepth));
        Vector3 cp = resolvedCamera.transform.position;
        // Keep the quad in the gameplay camera's frustum. The shader draws it in clip space.
        fogObject.transform.SetPositionAndRotation(cp + resolvedCamera.transform.forward *
            Mathf.Max(.5f, resolvedCamera.nearClipPlane + .25f), resolvedCamera.transform.rotation);
        fogObject.layer = VisibleLayer(resolvedCamera);
        shellObject.layer = VisibleLayer(resolvedCamera);
        Vector4 target = new Vector4(cp.x, cp.y, cp.z, 1f);
        shellMaterial.SetVector("_WaterCameraWS", target);
        shellMaterial.SetColor("_WaterColor", waterColor);
        shellMaterial.SetFloat("_Strength", fade);
        shellMaterial.SetFloat("_SurfaceAlpha", undersideOpacity);
        fogMaterial.SetVector("_WaterCameraWS", target);
        fogMaterial.SetColor("_WaterColor", waterColor);
        fogMaterial.SetFloat("_Strength", fade);
        fogMaterial.SetFloat("_MinTint", minimumTint);
        fogMaterial.SetFloat("_MaxFog", Mathf.Max(minimumTint, maximumFog));
        fogMaterial.SetFloat("_Density", fogDensity);
        fogMaterial.SetFloat("_UseDepth", distanceFog ? 1f : 0f);
    }

    private int VisibleLayer(Camera cam)
    {
        if ((cam.cullingMask & (1 << gameObject.layer)) != 0) return gameObject.layer;
        for (int i = 0; i < 32; i++) if ((cam.cullingMask & (1 << i)) != 0) return i;
        return gameObject.layer;
    }

    private bool IsSelectedWater(Camera cam, float depth)
    {
        // At a lake/river/ocean intersection apply only one tint, preferring the highest surface.
        int myIndex = All.IndexOf(this);
        for (int i = 0; i < All.Count; i++)
        {
            UniversalUnderwaterMesh other = All[i];
            if (other == null || other == this || !other.isActiveAndEnabled || other.shellRenderer == null) continue;
            Camera c = other.gameplayCamera != null ? other.gameplayCamera : Camera.main;
            if (c != cam || !other.TryCameraDepth(cam.transform.position, out float d)) continue;
            if (d > depth + .001f || (Mathf.Abs(d - depth) <= .001f && i < myIndex)) return false;
        }
        return true;
    }

    private void TryBuild()
    {
        Transform surface = transform.Find(SurfaceName);
        MeshFilter filter = surface != null ? surface.GetComponent<MeshFilter>() : null;
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        if (mesh == null) return; // UniversalWaterBody creates this in Start.
        if (mesh == sourceMesh && shellRenderer != null && Mathf.Approximately(builtDepth, volumeDepth) && Mathf.Approximately(builtInset, surfaceInset)) return;
        Shader shader = underwaterShader != null ? underwaterShader : Shader.Find("ElementalShifter/UnderwaterVolumeURP");
        if (shader == null || !shader.isSupported)
        {
            if (!warnedShader) { Debug.LogWarning("[UNDERWATER] Import and assign UnderwaterVolumeURP.shader.", this); warnedShader = true; }
            return;
        }
        if (!mesh.isReadable)
        {
            if (!warnedMesh) { Debug.LogWarning("[UNDERWATER] Water surface mesh must be readable.", this); warnedMesh = true; }
            return;
        }

        Vector3[] verts = mesh.vertices;
        int[] indices = mesh.triangles;
        int n = verts.Length;
        if (n < 3 || indices.Length < 3) return;
        var newTop = new Vector3[n];
        var allVerts = new List<Vector3>(n * 2);
        var world = new Vector3[n];
        float depth = Mathf.Max(.1f, volumeDepth);
        for (int i = 0; i < n; i++)
        {
            world[i] = surface.TransformPoint(verts[i]);
            newTop[i] = transform.InverseTransformPoint(world[i]);
            allVerts.Add(transform.InverseTransformPoint(world[i] - Vector3.up * surfaceInset));
        }
        for (int i = 0; i < n; i++) allVerts.Add(transform.InverseTransformPoint(world[i] - Vector3.up * (depth + surfaceInset)));
        var topIndices = new List<int>(indices.Length);
        var shellIndices = new List<int>(indices.Length * 2);
        var edges = new Dictionary<ulong, Edge>();
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            int a = indices[i], b = indices[i + 1], c = indices[i + 2];
            float y = Vector3.Cross(world[b] - world[a], world[c] - world[a]).y;
            if (Mathf.Abs(y) < .000001f) continue;
            if (y < 0f) { int swap = b; b = c; c = swap; }
            topIndices.Add(a); topIndices.Add(b); topIndices.Add(c);
            shellIndices.Add(a); shellIndices.Add(b); shellIndices.Add(c);
            shellIndices.Add(a + n); shellIndices.Add(c + n); shellIndices.Add(b + n);
            CountEdge(edges, a, b); CountEdge(edges, b, c); CountEdge(edges, c, a);
        }
        if (topIndices.Count == 0) return;
        foreach (Edge e in edges.Values)
        {
            if (e.count != 1) continue;
            int a = e.a, b = e.b;
            shellIndices.Add(a); shellIndices.Add(a + n); shellIndices.Add(b);
            shellIndices.Add(b); shellIndices.Add(a + n); shellIndices.Add(b + n);
        }
        if (shellObject == null)
        {
            shellObject = new GameObject("_UnderwaterVolumeGenerated", typeof(MeshFilter), typeof(MeshRenderer));
            shellObject.transform.SetParent(transform, false);
            shellRenderer = shellObject.GetComponent<MeshRenderer>();
            ConfigureRenderer(shellRenderer);
        }
        var nextMesh = new Mesh { name = "Underwater_ClosedVolume" };
        if (allVerts.Count > 65535) nextMesh.indexFormat = IndexFormat.UInt32;
        nextMesh.SetVertices(allVerts); nextMesh.SetTriangles(shellIndices, 0);
        nextMesh.RecalculateNormals(); nextMesh.RecalculateBounds();
        shellObject.GetComponent<MeshFilter>().sharedMesh = nextMesh;
        Release(shellMesh); shellMesh = nextMesh;
        if (shellMaterial == null)
        {
            shellMaterial = new Material(shader) { name = "Underwater shell (runtime)", renderQueue = 2995 };
            shellMaterial.SetFloat("_ScreenMode", 0f);
            shellMaterial.SetInt("_Cull", (int)CullMode.Front);
            shellMaterial.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            shellRenderer.sharedMaterial = shellMaterial;
        }
        if (fogObject == null) CreateFogQuad(shader);
        top = newTop; triangles = topIndices.ToArray(); sourceMesh = mesh;
        builtDepth = volumeDepth; builtInset = surfaceInset;
        if (terrain == null)
        {
            UniversalWaterGameplay gameplay = GetComponent<UniversalWaterGameplay>();
            if (gameplay != null) terrain = gameplay.depthTerrain;
        }
    }

    private sealed class Edge { public int a, b, count; }
    private static void CountEdge(Dictionary<ulong, Edge> edges, int a, int b)
    {
        ulong key = ((ulong)(uint)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
        if (edges.TryGetValue(key, out Edge e)) e.count++;
        else edges.Add(key, new Edge { a = a, b = b, count = 1 });
    }

    private void CreateFogQuad(Shader shader)
    {
        fogObject = new GameObject("_UnderwaterCameraTint", typeof(MeshFilter), typeof(MeshRenderer));
        fogObject.transform.SetParent(transform, false);
        quadMesh = new Mesh { name = "Underwater_FullscreenQuad" };
        quadMesh.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0) };
        quadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        quadMesh.bounds = new Bounds(Vector3.zero, new Vector3(4, 4, 2));
        fogObject.GetComponent<MeshFilter>().sharedMesh = quadMesh;
        fogRenderer = fogObject.GetComponent<MeshRenderer>(); ConfigureRenderer(fogRenderer);
        fogMaterial = new Material(shader) { name = "Underwater camera tint (runtime)", renderQueue = 3150 };
        fogMaterial.SetFloat("_ScreenMode", 1f);
        fogMaterial.SetInt("_Cull", (int)CullMode.Off);
        fogMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
        fogRenderer.sharedMaterial = fogMaterial;
    }

    private static void ConfigureRenderer(MeshRenderer r)
    {
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.allowOcclusionWhenDynamic = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.enabled = false;
    }

    // Test actual triangle footprint (rather than a bounding box), including river bends.
    private bool TryCameraDepth(Vector3 cameraPos, out float depth)
    {
        depth = 0f;
        if (top == null || triangles == null) return false;
        Vector3 p = transform.InverseTransformPoint(cameraPos);
        float highest = float.NegativeInfinity;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = top[triangles[i]], b = top[triangles[i + 1]], c = top[triangles[i + 2]];
            float bx = b.x - a.x, bz = b.z - a.z, cx = c.x - a.x, cz = c.z - a.z;
            float det = bx * cz - bz * cx;
            if (Mathf.Abs(det) < .000001f) continue;
            float px = p.x - a.x, pz = p.z - a.z;
            float u = (px * cz - pz * cx) / det, v = (bx * pz - bz * px) / det;
            if (u < -.0001f || v < -.0001f || u + v > 1.0001f) continue;
            float y = a.y + u * (b.y - a.y) + v * (c.y - a.y);
            float surfaceY = transform.TransformPoint(new Vector3(p.x, y, p.z)).y;
            if (surfaceY > highest) highest = surfaceY;
        }
        if (float.IsNegativeInfinity(highest)) return false;
        depth = highest - cameraPos.y;
        if (depth < submergeThreshold || depth > Mathf.Max(.1f, volumeDepth)) return false;
        // Avoid applying a tint to dry terrain within a broad ocean footprint.
        if (terrain != null && terrain.terrainData != null)
        {
            Vector3 q = cameraPos - terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (q.x >= 0f && q.z >= 0f && q.x <= size.x && q.z <= size.z)
            {
                float ground = terrain.SampleHeight(cameraPos) + terrain.transform.position.y;
                if (ground >= highest - .02f) return false;
            }
        }
        return true;
    }
}
