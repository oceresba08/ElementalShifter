using UnityEngine;

/// <summary>Directional shelter volume. Call IsPlayerSheltered before every major wave impact.</summary>
public class PoseidonWaveCover : MonoBehaviour
{
    public bool blocksMajorWaves = true;
    [Min(0f)] public float playerCheckHeight = 0.7f;
    [Min(0.5f)] public float maximumShelterDistance = 14f;

    [Header("Forgiving Shelter Detection (world units)")]
    [Min(0f)] public float sidewaysTolerance = 2f;
    [Min(0f)] public float verticalTolerance = 1.5f;
    [Min(0f)] public float contactPadding = 0.25f;
    public bool logShelterChecks = false;
    public bool drawDebugRays = false;

    [Header("Protection Field")]
    [Tooltip("Optional hull-only collider. Otherwise use solid colliders on this object and children.")]
    public Collider hullCollider;
    [Tooltip("Print both successful and failed checks, at most twice per second. Disable after testing.")]
    public bool diagnoseWaveCalls = true;
    private static float nextDiagnostic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDiagnostics() { nextDiagnostic = 0f; }

    public static bool IsPlayerSheltered(Transform player, Vector3 waveTravelDirection,
        float defaultMaxDistance = 14f)
    {
        if (player == null) return false;
        Vector3 along = Vector3.ProjectOnPlane(waveTravelDirection, Vector3.up);
        if (along.sqrMagnitude < 0.0001f)
        {
            Report("NOT PROTECTED: wave supplied a zero horizontal travel direction.", player, false);
            return false;
        }
        along.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, along);
        Vector3 point = player.position;
        Rigidbody body = player.GetComponentInParent<Rigidbody>();
        if (body != null) point = body.worldCenterOfMass;
        PoseidonWaveCover[] covers = FindObjectsByType<PoseidonWaveCover>(FindObjectsSortMode.None);
        int active = 0, validHulls = 0;
        bool diagnostic = false;
        string nearestReason = "no valid solid hull collider";
        float nearestDistance = float.PositiveInfinity;
        foreach (PoseidonWaveCover cover in covers)
        {
            if (cover == null || !cover.isActiveAndEnabled || !cover.blocksMajorWaves ||
                cover.gameObject.scene != player.gameObject.scene) continue;
            active++;
            diagnostic |= cover.diagnoseWaveCalls || cover.logShelterChecks;
            float reach = Mathf.Min(Mathf.Max(0f, defaultMaxDistance),
                Mathf.Max(0f, cover.maximumShelterDistance));
            if (reach <= 0f) continue;
            Collider[] hulls = cover.hullCollider != null
                ? new Collider[] { cover.hullCollider } : cover.GetComponentsInChildren<Collider>(false);
            foreach (Collider hull in hulls)
            {
                if (hull == null || !hull.enabled || hull.isTrigger || !hull.gameObject.activeInHierarchy ||
                    hull.transform.IsChildOf(player) || player.IsChildOf(hull.transform) ||
                    hull.GetComponentInParent<PoseidonWaveCover>() != cover) continue;
                validHulls++;
                bool safe = cover.InField(hull, point, along, side, reach, out string reason);
                float proximity = (hull.bounds.ClosestPoint(point) - point).sqrMagnitude;
                if (proximity < nearestDistance)
                {
                    nearestDistance = proximity;
                    nearestReason = cover.name + ": " + reason;
                }
                if (cover.drawDebugRays)
                    Debug.DrawLine(point, hull.bounds.center, safe ? Color.green : Color.red, 1f);
                if (!safe) continue;
                if (diagnostic) Report("PROTECTED by " + cover.name + "; travel=" + along, player, false);
                return true;
            }
        }
        if (diagnostic || active == 0)
            Report("NOT PROTECTED; covers=" + active + ", solid hulls=" + validHulls +
                ", nearest=" + nearestReason + "; travel=" + along, player, false);
        return false;
    }

    private bool InField(Collider hull, Vector3 player, Vector3 along, Vector3 side,
        float reach, out string reason)
    {
        // Project the actual oriented box corners; other colliders use world bounds.
        // This is deliberately a generous gameplay field, not exact mesh occlusion.
        BoxCollider box = hull as BoxCollider;
        Bounds bounds = hull.bounds;
        Vector3 center = box != null ? box.transform.TransformPoint(box.center) : bounds.center;
        Vector3 half = box != null ? box.size * 0.5f : bounds.extents;
        float depth = 0f, width = 0f, height = 0f;
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 offset = Vector3.Scale(half, new Vector3(x, y, z));
                    if (box != null) offset = box.transform.TransformVector(offset);
                    depth = Mathf.Max(depth, Mathf.Abs(Vector3.Dot(offset, along)));
                    width = Mathf.Max(width, Mathf.Abs(Vector3.Dot(offset, side)));
                    height = Mathf.Max(height, Mathf.Abs(offset.y));
                }
        Vector3 delta = player - center;
        float downstream = Vector3.Dot(delta, along);
        float lateral = Mathf.Abs(Vector3.Dot(delta, side));
        // Never allow the upstream half, even with contact padding.
        if (downstream <= 0.001f) { reason = "exposed/upstream side"; return false; }
        if (downstream > depth + reach + contactPadding) { reason = "too far behind hull"; return false; }
        if (lateral > width + sidewaysTolerance + contactPadding) { reason = "outside sideways field"; return false; }
        float vertical = Mathf.Min(Mathf.Abs(delta.y), Mathf.Abs(delta.y + playerCheckHeight));
        if (vertical > height + verticalTolerance + contactPadding) { reason = "outside vertical field"; return false; }
        reason = "inside downstream field";
        return true;
    }

    private static void Report(string message, Transform player, bool unthrottled)
    {
        if (!unthrottled && Time.unscaledTime < nextDiagnostic) return;
        nextDiagnostic = Time.unscaledTime + 0.5f;
        Debug.Log("[POSEIDON COVER V3] " + message, player);
    }
}
