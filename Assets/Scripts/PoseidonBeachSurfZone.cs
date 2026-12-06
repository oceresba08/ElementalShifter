using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gentle tide wash for beaches. Does NOT replace a UniversalWaterBody or Poseidon's
/// major damaging waves. Place one zone along each beach, with local +Z toward land.
/// A trigger pushes the player/debris back and forth; optional foam lines visually
/// roll up onto the sand. No TerrainData changes and no surface collisions.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class PoseidonBeachSurfZone : MonoBehaviour
{
    [Header("Ocean / Beach")]
    public UniversalWaterBody ocean;
    public UniversalWaterGameplay oceanGameplay;
    [Min(2f)] public float beachWidth = 45f;
    [Min(2f)] public float washDepth = 14f;
    [Min(1f)] public float triggerHeight = 4f;
    [Tooltip("Rotate this object's local +Z arrow from ocean toward the beach.")]
    public bool pushPlayers = true;
    public bool pushFloatingDebris = true;
    [Min(0f)] public float pushAcceleration = 1.7f;
    [Min(1f)] public float tidePeriodSeconds = 4.8f;

    [Header("Visual Mini Waves")]
    public bool createFoamLines = true;
    [Tooltip("Assign a pale transparent URP Unlit foam material. Without one, the push still works.")]
    public Material foamMaterial;
    [Range(1, 8)] public int foamLineCount = 3;
    [Min(0.04f)] public float foamLineWidth = 0.3f;
    [Tooltip("Height above the ocean mesh at which the foam appears.")]
    public float foamHeightAboveWater = 0.08f;
    public bool hideFoamAndPushWhenFrozen = true;
    public bool logContacts = false;

    private BoxCollider trigger;
    private readonly HashSet<Rigidbody> bodies = new HashSet<Rigidbody>();
    private readonly List<LineRenderer> foamLines = new List<LineRenderer>();
    private const string FoamRootName = "_GeneratedFoamLines_Runtime";

    private void Awake()
    {
        SetupTrigger();
    }

    private void Start()
    {
        if (oceanGameplay == null && ocean != null)
            oceanGameplay = ocean.GetComponent<UniversalWaterGameplay>();
        if (createFoamLines) CreateFoam();
    }

    private void OnValidate()
    {
        if (!Application.isPlaying) SetupTrigger();
    }

    private void SetupTrigger()
    {
        trigger = GetComponent<BoxCollider>();
        if (trigger == null) return;
        trigger.isTrigger = true;
        trigger.size = new Vector3(Mathf.Max(2f, beachWidth),
            Mathf.Max(1f, triggerHeight), Mathf.Max(2f, washDepth));
        trigger.center = Vector3.zero;
    }

    private void OnTriggerEnter(Collider other)
    {
        Register(other);
    }
    private void OnTriggerStay(Collider other)
    {
        Register(other); // Handles objects that begin play already inside the zone.
    }
    private void OnTriggerExit(Collider other)
    {
        Rigidbody body = other.attachedRigidbody;
        if (body == null) body = other.GetComponentInParent<Rigidbody>();
        if (body != null) bodies.Remove(body);
    }

    private void Register(Collider other)
    {
        if (other == null) return;
        Rigidbody body = other.attachedRigidbody;
        if (body == null) body = other.GetComponentInParent<Rigidbody>();
        if (body == null || body.isKinematic) return;
        bool player = body.GetComponent<PlayerElements>() != null;
        bool wreck = body.GetComponent<PoseidonWaveDebris>() != null;
        if ((player && pushPlayers) || (wreck && pushFloatingDebris))
        {
            if (bodies.Add(body) && logContacts)
                Debug.Log("[SURF] " + body.name + " entered " + name, body);
        }
    }

    private void FixedUpdate()
    {
        if (OceanFrozen()) return;
        float phase = Time.time * Mathf.PI * 2f / Mathf.Max(1f, tidePeriodSeconds);
        float oscillation = Mathf.Sin(phase);
        Vector3 direction = transform.forward;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        direction.Normalize();
        // Tiny push in both directions; physics handles mass-independent acceleration.
        foreach (Rigidbody body in bodies)
        {
            if (body == null || body.isKinematic) continue;
            body.AddForce(direction * (oscillation * pushAcceleration), ForceMode.Acceleration);
        }
        bodies.RemoveWhere(body => body == null || !body.gameObject.activeInHierarchy);
    }

    private bool OceanFrozen()
    {
        return hideFoamAndPushWhenFrozen && oceanGameplay != null && oceanGameplay.IsFrozen;
    }

    private void LateUpdate()
    {
        if (foamLines.Count == 0) return;
        bool show = !OceanFrozen();
        float y = ocean != null
            ? ocean.transform.position.y + ocean.surfaceHeightOffset + foamHeightAboveWater
            : transform.position.y + foamHeightAboveWater;
        Vector3 right = transform.right;
        Vector3 forward = transform.forward;
        right.y = 0f; forward.y = 0f;
        right.Normalize(); forward.Normalize();
        float half = beachWidth * 0.5f;
        for (int i = 0; i < foamLines.Count; i++)
        {
            LineRenderer line = foamLines[i];
            if (line == null) continue;
            line.enabled = show;
            if (!show) continue;
            float fraction = Mathf.Repeat(Time.time / Mathf.Max(1f, tidePeriodSeconds) +
                (float)i / foamLines.Count, 1f);
            float offsetZ = (fraction - 0.5f) * washDepth;
            Vector3 midpoint = new Vector3(transform.position.x, y, transform.position.z) +
                forward * offsetZ;
            line.SetPosition(0, midpoint - right * half);
            line.SetPosition(1, midpoint + right * half);
        }
    }

    [ContextMenu("SURF: Rebuild Foam Lines (Play Mode)")]
    public void CreateFoam()
    {
        if (!Application.isPlaying) return;
        Transform previous = transform.Find(FoamRootName);
        if (previous != null) Destroy(previous.gameObject);
        foamLines.Clear();
        if (foamMaterial == null)
        {
            Debug.LogWarning("[SURF] Assign Foam Material to see foam wavelets. Physics surf still functions.", this);
            return;
        }
        GameObject root = new GameObject(FoamRootName);
        root.transform.SetParent(transform, false);
        for (int i = 0; i < foamLineCount; i++)
        {
            GameObject child = new GameObject("FoamCrest_" + (i + 1).ToString("00"));
            child.transform.SetParent(root.transform, false);
            LineRenderer line = child.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = foamLineWidth;
            line.material = foamMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 2;
            line.SetPosition(0, transform.position);
            line.SetPosition(1, transform.position);
            foamLines.Add(line);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(beachWidth, triggerHeight, washDepth));
        Gizmos.color = Color.white;
        Gizmos.DrawLine(Vector3.zero, Vector3.forward * (washDepth * 0.6f));
    }
}
