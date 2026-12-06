using UnityEngine;

/// <summary>
/// Optional buoyant debris. Can be attached to loose washed-up pieces or floating
/// shipwreck parts. Large cover pieces should NOT have this script.
/// </summary>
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

    private Rigidbody rb;
    private Vector3 initialPosition;
    private float bobPhase;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        initialPosition = transform.position;
        bobPhase = Random.Range(0f, 6.28f);
        if (floatsOnOcean)
        {
            rb.isKinematic = false;
            rb.useGravity = false;
        }
    }

    public void Configure(UniversalWaterBody water, bool floating)
    {
        ocean = water;
        floatsOnOcean = floating;
        if (ocean != null) waterSurfaceY = ocean.transform.position.y + ocean.surfaceHeightOffset;
        initialPosition = transform.position;
        if (rb == null) rb = GetComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.useGravity = !floating;
    }

    private void FixedUpdate()
    {
        if (!floatsOnOcean || rb == null || rb.isKinematic) return;
        float seaY = ocean != null ? ocean.transform.position.y + ocean.surfaceHeightOffset : waterSurfaceY;
        float desiredY = seaY + floatOffset +
            Mathf.Sin(Time.time * surfaceBobSpeed + bobPhase) * surfaceBobAmplitude;
        float vY = rb.linearVelocity.y;
        rb.AddForce(Vector3.up * ((desiredY - rb.position.y) * buoyancyStrength - vY * verticalDamping),
            ForceMode.Acceleration);

        Vector3 velocity = rb.linearVelocity;
        rb.AddForce(new Vector3(-velocity.x, 0f, -velocity.z) * horizontalDamping,
            ForceMode.Acceleration);
        Vector3 delta = rb.position - initialPosition;
        delta.y = 0f;
        if (delta.magnitude > maxDistanceFromSpawn)
            rb.AddForce(-delta.normalized * Mathf.Min(delta.magnitude - maxDistanceFromSpawn, 8f),
                ForceMode.Acceleration);
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        if (horizontal.magnitude > maxHorizontalSpeed)
        {
            horizontal = horizontal.normalized * maxHorizontalSpeed;
            rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
        }
    }

    public void HitByMajorWave(Vector3 travelDirection, float impulse = 6f)
    {
        if (rb == null || rb.isKinematic) return;
        Vector3 direction = travelDirection;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        rb.AddForce(direction.normalized * Mathf.Max(0f, impulse) + Vector3.up * 0.7f,
            ForceMode.VelocityChange);
    }

    public static void SweepNearby(Vector3 point, Vector3 travelDirection, float radius, float impulse)
    {
        Collider[] nearby = Physics.OverlapSphere(point, Mathf.Max(0.5f, radius),
            ~0, QueryTriggerInteraction.Ignore);
        System.Collections.Generic.HashSet<PoseidonWaveDebris> seen =
            new System.Collections.Generic.HashSet<PoseidonWaveDebris>();
        foreach (Collider hit in nearby)
        {
            if (hit == null) continue;
            PoseidonWaveDebris debris = hit.GetComponentInParent<PoseidonWaveDebris>();
            if (debris != null && seen.Add(debris)) debris.HitByMajorWave(travelDirection, impulse);
        }
    }
}
