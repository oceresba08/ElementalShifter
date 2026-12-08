using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public class MirrorBallReflectionProbe : MonoBehaviour
{
    public Renderer ballRenderer;
    public LayerMask captureLayers = ~0;
    [Min(8f)] public float influenceSize = 50f;
    [Min(10f)] public float captureDistance = 120f;
    [Min(.05f)] public float minimumNearClip = .2f;
    [Min(.25f)] public float refreshSeconds = 1.5f;
    public bool onlyWhenMirrorEquipped = true;
    public enum ProbeResolution { Low64 = 64, Medium128 = 128, High256 = 256 }
    public ProbeResolution resolution = ProbeResolution.Medium128;

    [Header("Direct Capture")]
    public bool logCaptures = true;
    public ReflectionProbeTimeSlicingMode timeSlicing = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
    [SerializeField] private string captureStatus = "Not running";
    [SerializeField] private Texture capturedScene;
    [SerializeField] private int completedCaptures;

    private ReflectionProbe probe;
    private Renderer boundRenderer;
    private MaterialPropertyBlock block;
    private int renderId = -1;
    private float nextCapture, captureStarted;
    private bool warned;
    private const string MirrorShader = "Elemental Shifter/Mirror Ball";
    private static readonly int CubeID = Shader.PropertyToID("_MirrorSceneCube");
    private static readonly int HDRID = Shader.PropertyToID("_MirrorSceneHDR");
    private static readonly int ReadyID = Shader.PropertyToID("_MirrorCaptureReady");

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        if (ballRenderer == null) ballRenderer = GetComponent<Renderer>();
        if (ballRenderer == null) ballRenderer = GetComponentInChildren<Renderer>();
        captureStatus = "Waiting for mirror material";
        completedCaptures = 0;
        warned = false;
        block = new MaterialPropertyBlock();
    }

    private static bool IsMirror(Material m)
    {
        return m != null && m.shader != null && m.shader.name == MirrorShader && m.HasProperty(ReadyID);
    }

    private bool IsMirrorEquipped()
    {
        foreach (Material m in ballRenderer.sharedMaterials)
            if (IsMirror(m)) return true;
        return false;
    }

    private void CreateProbe()
    {
        GameObject go = new GameObject("MirrorBall_RealtimeProbe");
        go.transform.position = ballRenderer.bounds.center;
        probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = timeSlicing;
        probe.resolution = (int)resolution;
        probe.hdr = true;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        probe.boxProjection = false;
        probe.importance = 100;
        probe.intensity = 1f;
        boundRenderer = ballRenderer;
        renderId = -1;
        nextCapture = 0;
        ApplyProbeSettings();
    }

    private void ApplyProbeSettings()
    {
        probe.transform.position = ballRenderer.bounds.center;
        probe.transform.rotation = Quaternion.identity;
        probe.cullingMask = captureLayers.value;
        probe.size = Vector3.one * Mathf.Max(8f, influenceSize);
        probe.center = Vector3.zero;
        // A near plane outside the ball avoids capturing its own surface.
        // For larger aura meshes use a dedicated excluded visual layer instead.
        probe.nearClipPlane = Mathf.Max(minimumNearClip, ballRenderer.bounds.extents.magnitude + .1f);
        probe.farClipPlane = Mathf.Max(captureDistance, probe.nearClipPlane + 1f);
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying) return;
        if (ballRenderer == null)
        {
            ReleaseProbe();
            captureStatus = "No ball renderer assigned";
            return;
        }
        if (boundRenderer != null && boundRenderer != ballRenderer) ReleaseProbe();
        bool mirror = IsMirrorEquipped();
        if (onlyWhenMirrorEquipped && !mirror)
        {
            ReleaseProbe();
            captureStatus = "Mirror V2 shader not equipped on assigned renderer";
            return;
        }
        if (probe == null) CreateProbe();
        if (renderId >= 0)
        {
            if (!probe.IsFinishedRendering(renderId))
            {
                if (Time.unscaledTime - captureStarted > 10f)
                {
                    captureStatus = "Capture pending >10s; check realtime probe support";
                    if (!warned)
                    {
                        Debug.LogWarning("[MIRROR BALL] Probe capture is still pending. Check Quality settings / active URP renderer.", this);
                        warned = true;
                    }
                }
                return;
            }
            renderId = -1;
            Texture tex = probe.texture;
            if (tex == null || tex.dimension != TextureDimension.Cube)
            {
                captureStatus = "Capture finished but no cubemap returned";
                if (!warned) Debug.LogWarning("[MIRROR BALL] No usable cubemap returned by the realtime probe.", this);
                warned = true;
            }
            else
            {
                capturedScene = tex;
                completedCaptures++;
                captureStatus = "Scene cubemap ready: " + tex.width + " x " + tex.height;
                if (logCaptures && (completedCaptures == 1 || warned))
                    Debug.Log("[MIRROR BALL] " + captureStatus + "; renderer=" + ballRenderer.name, this);
                warned = false;
            }
        }
        // Refresh the property block even if another script has modified it.
        if (capturedScene != null && mirror)
            BindCapture(ballRenderer, capturedScene, probe.textureHDRDecodeValues, true);
        if (Time.unscaledTime < nextCapture) return;
        ApplyProbeSettings();
        renderId = probe.RenderProbe();
        captureStarted = Time.unscaledTime;
        nextCapture = captureStarted + Mathf.Max(.25f, refreshSeconds);
        if (renderId < 0)
        {
            captureStatus = "RenderProbe did not schedule a capture";
            if (!warned) Debug.LogWarning("[MIRROR BALL] RenderProbe did not schedule a capture. Check realtime reflection probe support.", this);
            warned = true;
        }
        else if (capturedScene == null) captureStatus = "Capturing surrounding scene...";
    }

    private void BindCapture(Renderer target, Texture cube, Vector4 hdr, bool ready)
    {
        if (target == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        // Preserve unrelated properties such as elemental tint.
        block.Clear();
        target.GetPropertyBlock(block);
        SetCaptureProperties(block, cube, hdr, ready);
        target.SetPropertyBlock(block);
        // Existing per-material blocks override the renderer-level block.
        Material[] mats = target.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            block.Clear();
            target.GetPropertyBlock(block, i);
            if (block.isEmpty) continue;
            if (ready && !IsMirror(mats[i])) continue;
            SetCaptureProperties(block, cube, hdr, ready);
            target.SetPropertyBlock(block, i);
        }
    }

    private static void SetCaptureProperties(MaterialPropertyBlock b, Texture cube, Vector4 hdr, bool ready)
    {
        if (cube != null) b.SetTexture(CubeID, cube);
        b.SetVector(HDRID, hdr);
        b.SetFloat(ReadyID, ready ? 1f : 0f);
    }

    private void ReleaseProbe()
    {
        if (boundRenderer != null && probe != null)
            BindCapture(boundRenderer, null, Vector4.one, false);
        if (probe != null) Destroy(probe.gameObject);
        probe = null;
        boundRenderer = null;
        capturedScene = null;
        renderId = -1;
    }

    private void OnDisable() { ReleaseProbe(); }
    private void OnDestroy() { ReleaseProbe(); }
}
