using UnityEngine;

// Attach to ElementalVoid_AthenaPhysics ROOT, not the labyrinth.
[RequireComponent(typeof(Rigidbody))]
public class AthenaVoidRescue : MonoBehaviour
{
    [Header("Room")]
    public AthenaTileManager room;
    public Transform optionalCenterOverride;
    public float roomExitMargin = 3f;

    [Header("Stuck Detection")]
    public bool rescueWhenStuck = true;
    public float stuckAfterSeconds = 6f;
    public float minimumProgressDistance = 0.6f;
    public float rescueCooldown = 4f;

    [Header("Debug")]
    public Vector3 calculatedCenter;
    public int rescueCount;
    public bool logRescues = true;

    private Rigidbody rb;
    private AthenaSurfaceMotor motor;
    private AthenaPhysicsMovement ai;
    private ElementalVoidSiphon siphon;
    private Vector3 lastProgressPoint;
    private float stuckTime;
    private float nextRescueTime;
    private bool initialized;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        motor = GetComponent<AthenaSurfaceMotor>();
        ai = GetComponent<AthenaPhysicsMovement>();
        siphon = GetComponent<ElementalVoidSiphon>();
        if (room == null) room = FindFirstObjectByType<AthenaTileManager>();
    }

    void Start()
    {
        ComputeCenter();
        lastProgressPoint = rb.position;
        initialized = room != null || optionalCenterOverride != null;
        if (!initialized) Debug.LogWarning("Assign AthenaTileManager on AthenaVoidRescue.", this);
    }

    void FixedUpdate()
    {
        if (!initialized || Time.time < nextRescueTime) return;
        if (optionalCenterOverride != null) calculatedCenter = optionalCenterOverride.position;
        else if (room != null) ComputeCenter();

        if (OutsideRoom()) { Rescue("left room bounds"); return; }
        if (!rescueWhenStuck) return;

        // Do not count the intentional pause while draining a source.
        bool absorbing = siphon != null && siphon.IsSeeking &&
            siphon.TargetSource != null &&
            Vector3.Distance(rb.position, siphon.TargetSource.transform.position)
                <= siphon.drainRange;
        bool wantsMotion = ai != null &&
            (ai.currentState == AthenaPhysicsMovement.MoveState.SeekSource ||
             ai.currentState == AthenaPhysicsMovement.MoveState.Chase ||
             ai.currentState == AthenaPhysicsMovement.MoveState.Patrol);
        if (absorbing || !wantsMotion || (motor != null && !motor.IsAttached))
        {
            stuckTime = 0f;
            lastProgressPoint = rb.position;
            return;
        }

        // Checks meaningful displacement over time, not movement every frame.
        if (Vector3.Distance(rb.position, lastProgressPoint) >= minimumProgressDistance)
        {
            stuckTime = 0f;
            lastProgressPoint = rb.position;
        }
        else
        {
            stuckTime += Time.fixedDeltaTime;
            if (stuckTime >= stuckAfterSeconds) Rescue("stuck on geometry");
        }
    }

    void ComputeCenter()
    {
        if (room == null) return;
        float width = room.gridWidth * (room.tileSize + room.tileSpacing) - room.tileSpacing;
        float length = room.gridLength * (room.tileSize + room.tileSpacing) - room.tileSpacing;
        Vector3 center = room.transform.position;
        if (!room.centerGrid)
        {
            center.x += (room.gridWidth - 1) * (room.tileSize + room.tileSpacing) * 0.5f;
            center.z += (room.gridLength - 1) * (room.tileSize + room.tileSpacing) * 0.5f;
        }
        center.y += room.wallHeightTiles * room.tileSize * 0.5f;
        calculatedCenter = center;
    }

    bool OutsideRoom()
    {
        if (optionalCenterOverride != null)
            return Vector3.Distance(rb.position, calculatedCenter) >
                Mathf.Max(10f, roomExitMargin + 25f);
        if (room == null) return false;
        Vector3 d = rb.position - calculatedCenter;
        float w = room.gridWidth * (room.tileSize + room.tileSpacing) * 0.5f;
        float l = room.gridLength * (room.tileSize + room.tileSpacing) * 0.5f;
        float h = room.wallHeightTiles * room.tileSize * 0.5f;
        return Mathf.Abs(d.x) > w + roomExitMargin ||
               Mathf.Abs(d.z) > l + roomExitMargin ||
               Mathf.Abs(d.y) > h + roomExitMargin;
    }

    [ContextMenu("Test Rescue To Center")]
    public void TestRescue() { if (Application.isPlaying) Rescue("manual test"); }

    void Rescue(string reason)
    {
        nextRescueTime = Time.time + Mathf.Max(0.2f, rescueCooldown);
        stuckTime = 0f;
        if (siphon != null) siphon.SetSeeking(false);
        if (motor != null) motor.ResetAfterRescue();
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = calculatedCenter;
        rb.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        lastProgressPoint = calculatedCenter;
        rescueCount++;
        if (logRescues) Debug.Log("[ATHENA VOID] Rescued to room center: " + reason, this);
    }
}
