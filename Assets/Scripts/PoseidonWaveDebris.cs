using UnityEngine;
using System.Collections.Generic;

/// <summary>Movable wreckage with solid collision, water buoyancy and fall recovery.</summary>
[RequireComponent(typeof(Rigidbody))]
public class PoseidonWaveDebris : MonoBehaviour
{
    public bool floatsOnOcean = true;
    public UniversalWaterBody ocean;
    public float waterSurfaceY = 0f;
    [Min(0f)] public float floatOffset = 0.15f;
    [Min(0f)] public float buoyancyStrength = 14f;
    [Min(0f)] public float verticalDamping = 5f;
    [Min(0f)] public float surfaceBobAmplitude = 0.1f;
    [Min(0.01f)] public float surfaceBobSpeed = 1.4f;
    [Min(0f)] public float horizontalDamping = 0.3f;
    [Min(0f)] public float maxDistanceFromSpawn = 28f;
    [Min(0.5f)] public float maxHorizontalSpeed = 6f;

    [Header("Debris Safety")]
    public Terrain islandTerrain;
    public bool floatWashedUpDebrisInOcean = true;
    public bool recoverFallenDebris = true;
    [Min(1f)] public float recoveryDepth = 5f;
    [Min(0f)] public float recoveryClearance = 0.25f;
    public bool logRecovery = false;
    [SerializeField] private bool currentlyAfloat;

    private Rigidbody rb;
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private float bobPhase;
    private float nextRecovery;
    private bool initialized;
    private Collider[] solidColliders;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        InitializePhysics();
    }

    // Preserve original two-argument API for existing callers.
    public void Configure(UniversalWaterBody water, bool floating)
    {
        Configure(water, floating, islandTerrain);
    }

    public void Configure(UniversalWaterBody water, bool floating, Terrain terrain)
    {
        ocean = water;
        floatsOnOcean = floating;
        islandTerrain = terrain;
        if (ocean != null) waterSurfaceY = SeaHeight();
        if (rb == null) rb = GetComponent<Rigidbody>();
        InitializePhysics();
    }

    private void InitializePhysics()
    {
        // Also protects manually placed raw-model debris, not only the spawner.
        EnsureSolidCollider(gameObject, true);
        solidColliders = GetComponentsInChildren<Collider>(false);
        if (islandTerrain == null) islandTerrain = Terrain.activeTerrain;
        initialPosition = transform.position;
        initialRotation = transform.rotation;
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        rb.isKinematic = false;
        rb.detectCollisions = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        currentlyAfloat = floatsOnOcean;
        rb.useGravity = !currentlyAfloat;
        initialized = true;
    }

    // Reuses existing valid collision shapes; raw FBX models get a fitted box.
    // Dynamic rigidbodies cannot use non-convex MeshColliders.
    public static Collider EnsureSolidCollider(GameObject root, bool dynamicBody)
    {
        if (root == null) return null;
        Rigidbody rootBody = root.GetComponent<Rigidbody>();
        Collider first = null;
        foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
        {
            if (!col.enabled || !col.gameObject.activeInHierarchy || col.isTrigger) continue;
            Rigidbody owner = col.attachedRigidbody;
            if (owner != null && owner != rootBody) continue;
            if (dynamicBody && col is MeshCollider mesh && !mesh.convex)
            {
                // Replace unsupported solid meshes with a conservative fitted box.
                col.enabled = false;
                continue;
            }
            if (first == null) first = col;
        }
        if (first != null) return first;

        Bounds local = new Bounds(Vector3.zero, Vector3.zero);
        bool found = false;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(false))
        {
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
            if (!renderer.enabled) continue;
            Bounds b = renderer.localBounds;
            Matrix4x4 toRoot = root.transform.worldToLocalMatrix * renderer.localToWorldMatrix;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 p = toRoot.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(x, y, z)));
                        if (!found) { local = new Bounds(p, Vector3.zero); found = true; }
                        else local.Encapsulate(p);
                    }
        }
        if (!found) return null;
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = local.center;
        box.size = Vector3.Max(local.size, Vector3.one * 0.02f);
        box.isTrigger = false;
        return box;
    }

    public static bool TrySolidBounds(GameObject root, out Bounds bounds)
    {
        bounds = new Bounds(root.transform.position, Vector3.zero);
        bool found = false;
        foreach (Collider col in root.GetComponentsInChildren<Collider>(false))
        {
            if (!col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy) continue;
            if (!found) { bounds = col.bounds; found = true; }
            else bounds.Encapsulate(col.bounds);
        }
        return found;
    }

    private float SeaHeight()
    {
        return ocean != null ? ocean.transform.position.y + ocean.surfaceHeightOffset : waterSurfaceY;
    }

    private bool TryTerrainHeight(Vector3 p, out float height)
    {
        height = 0f;
        if (islandTerrain == null || islandTerrain.terrainData == null) return false;
        Vector3 origin = islandTerrain.transform.position;
        Vector3 size = islandTerrain.terrainData.size;
        if (p.x < origin.x || p.z < origin.z || p.x > origin.x + size.x || p.z > origin.z + size.z) return false;
        height = islandTerrain.SampleHeight(p) + origin.y;
        return true;
    }

    private bool WithinOcean(Vector3 point)
    {
        if (ocean == null) return floatsOnOcean;
        Vector3 p = ocean.transform.InverseTransformPoint(point);
        return Mathf.Abs(p.x) <= ocean.oceanSize.x * 0.5f && Mathf.Abs(p.z) <= ocean.oceanSize.y * 0.5f;
    }

    private bool GetBodyBounds(out Bounds bounds)
    {
        bounds = new Bounds(rb.position, Vector3.zero);
        bool found = false;
        if (solidColliders == null) return false;
        foreach (Collider col in solidColliders)
        {
            if (col == null || !col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy || col.attachedRigidbody != rb) continue;
            if (!found) { bounds = col.bounds; found = true; }
            else bounds.Encapsulate(col.bounds);
        }
        return found;
    }

    private void FixedUpdate()
    {
        if (!initialized || rb == null || rb.isKinematic) return;
        float seaY = SeaHeight();
        Vector3 position = rb.position;
        bool hasGround = TryTerrainHeight(position, out float groundY);
        bool hasBounds = GetBodyBounds(out Bounds bodyBounds);
        float bottom = hasBounds ? bodyBounds.min.y : position.y;
        bool overWater = WithinOcean(position) && (!hasGround || groundY < seaY - 0.05f);
        bool canFloat = floatsOnOcean || floatWashedUpDebrisInOcean;
        // Grounded debris stays physical. Washed-up pieces become buoyant only
        // when they actually reach water; floating pieces can beach on dry land.
        currentlyAfloat = canFloat && overWater && (floatsOnOcean || bottom <= seaY + 0.15f);
        rb.useGravity = !currentlyAfloat;

        float supportY = currentlyAfloat ? seaY : (hasGround ? groundY : initialPosition.y);
        if (recoverFallenDebris && Time.time >= nextRecovery &&
            (position.y < supportY - recoveryDepth || (hasGround && position.y < groundY - recoveryDepth)))
        {
            Recover();
            return;
        }

        Vector3 velocity = rb.linearVelocity;
        if (currentlyAfloat)
        {
            float desiredCenter = seaY + floatOffset + Mathf.Sin(Time.time * surfaceBobSpeed + bobPhase) * surfaceBobAmplitude;
            float centerY = hasBounds ? bodyBounds.center.y : position.y;
            rb.AddForce(Vector3.up * ((desiredCenter - centerY) * buoyancyStrength - velocity.y * verticalDamping), ForceMode.Acceleration);
            rb.AddForce(new Vector3(-velocity.x, 0f, -velocity.z) * horizontalDamping, ForceMode.Acceleration);
            Vector3 delta = position - initialPosition;
            delta.y = 0f;
            if (maxDistanceFromSpawn > 0f && delta.magnitude > maxDistanceFromSpawn)
                rb.AddForce(-delta.normalized * Mathf.Min(delta.magnitude - maxDistanceFromSpawn, 8f), ForceMode.Acceleration);
        }
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        if (horizontal.magnitude > maxHorizontalSpeed)
        {
            horizontal = horizontal.normalized * maxHorizontalSpeed;
            rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
        }
    }

    private void Recover()
    {
        // Return to the originally validated spawn rather than teleport onto an
        // arbitrary cliff or underneath an island. Keep all original gameplay forces.
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = initialPosition + Vector3.up * recoveryClearance;
        rb.rotation = initialRotation;
        rb.WakeUp();
        nextRecovery = Time.time + 1f;
        if (logRecovery) Debug.Log("[POSEIDON DEBRIS] Recovered " + name + " from below map/water.", this);
    }

    public void HitByMajorWave(Vector3 travelDirection, float impulse = 6f)
    {
        if (rb == null || rb.isKinematic) return;
        Vector3 direction = travelDirection;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        rb.AddForce(direction.normalized * Mathf.Max(0f, impulse) + Vector3.up * 0.7f, ForceMode.VelocityChange);
    }

    public static void SweepNearby(Vector3 point, Vector3 travelDirection, float radius, float impulse)
    {
        Collider[] nearby = Physics.OverlapSphere(point, Mathf.Max(0.5f, radius), ~0, QueryTriggerInteraction.Ignore);
        HashSet<PoseidonWaveDebris> seen = new HashSet<PoseidonWaveDebris>();
        foreach (Collider hit in nearby)
        {
            if (hit == null) continue;
            PoseidonWaveDebris debris = hit.GetComponentInParent<PoseidonWaveDebris>();
            if (debris != null && seen.Add(debris)) debris.HitByMajorWave(travelDirection, impulse);
        }
    }
}
