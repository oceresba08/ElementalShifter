using System.Collections.Generic;
using UnityEngine;

// Add to fixed cover prefab roots only. The major-wave damage script must
// call IsProtected with the actual wave travel direction before damage/push.
[DisallowMultipleComponent]
public class PoseidonDirectionalShelter : MonoBehaviour
{
    [Tooltip("Solid hull collider, not the mast or a trigger. Empty = use solid child colliders.")]
    public Collider hullCollider;
    [Min(0f)] public float shelterDistance = 6f;
    [Min(0f)] public float sidewaysTolerance = 0.9f;
    [Min(0f)] public float verticalTolerance = 0.8f;
    [Tooltip("Height added to the player's transform for the center sample. A ball's pivot is usually already at its center.")]
    public float playerCheckHeight = 0f;
    public bool logBlockedWaves = true;
    public bool drawDebugRays = false;

    private static readonly HashSet<PoseidonDirectionalShelter> zones = new HashSet<PoseidonDirectionalShelter>();
    private Collider[] cachedColliders;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() { zones.Clear(); }
    private void OnEnable() { RefreshColliders(); zones.Add(this); }
    private void OnDisable() { zones.Remove(this); }
    private void OnTransformChildrenChanged() { RefreshColliders(); }
    public void RefreshColliders() { cachedColliders = GetComponentsInChildren<Collider>(false); }

    public static bool IsProtected(Transform player, Vector3 waveTravelDirection)
    {
        if (player == null) return false;
        return IsProtected(player.position, waveTravelDirection, player.gameObject.scene);
    }

    public static bool IsProtected(Vector3 playerPosition, Vector3 waveTravelDirection, UnityEngine.SceneManagement.Scene scene)
    {
        Vector3 forward = Vector3.ProjectOnPlane(waveTravelDirection, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) return false;
        forward.Normalize();
        foreach (PoseidonDirectionalShelter zone in zones)
        {
            if (zone == null || !zone.isActiveAndEnabled || zone.gameObject.scene != scene) continue;
            if (!zone.ContainsShelteredPlayer(playerPosition, forward)) continue;
            if (zone.logBlockedWaves) Debug.Log("[POSEIDON] Major wave blocked by " + zone.name, zone);
            return true;
        }
        return false;
    }

    private bool ContainsShelteredPlayer(Vector3 playerPosition, Vector3 forward)
    {
        Vector3 origin = playerPosition + Vector3.up * playerCheckHeight;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        if (hullCollider != null) return HitsHull(hullCollider, origin, forward, right);
        if (cachedColliders == null) RefreshColliders();
        foreach (Collider c in cachedColliders)
            if (HitsHull(c, origin, forward, right)) return true;
        return false;
    }

    private bool HitsHull(Collider c, Vector3 origin, Vector3 forward, Vector3 right)
    {
        if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) return false;
        Bounds b = c.bounds;
        // Do not let a lateral/vertical tolerance sample grant cover to a player
        // who is on the upstream half of the hull.
        if (Vector3.Dot(origin - b.center, forward) <= 0f) return false;
        float distance = Mathf.Max(0f, shelterDistance);
        if (distance <= 0f) return false;
        // Reject distant colliders cheaply. Use bounds only for broad phase;
        // actual protection requires a hit on the solid hull collider.
        Bounds expanded = b;
        expanded.Expand(2f * (distance + sidewaysTolerance + verticalTolerance));
        if (!expanded.Contains(origin)) return false;
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                Vector3 sample = origin + right * (x * sidewaysTolerance) + Vector3.up * (y * verticalTolerance);
                Ray ray = new Ray(sample, -forward);
                bool hit = c.Raycast(ray, out RaycastHit info, distance);
                if (drawDebugRays) Debug.DrawRay(sample, -forward * (hit ? info.distance : distance), hit ? Color.green : Color.red, 0.3f);
                if (hit) return true;
            }
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.25f, 0.9f, 0.5f, 0.8f);
        if (hullCollider != null) DrawReach(hullCollider);
        else foreach (Collider c in GetComponentsInChildren<Collider>(false)) DrawReach(c);
    }
    private void DrawReach(Collider c)
    {
        if (c == null || !c.enabled || c.isTrigger) return;
        Bounds b = c.bounds;
        b.Expand(new Vector3(2f * (shelterDistance + sidewaysTolerance), 2f * verticalTolerance, 2f * (shelterDistance + sidewaysTolerance)));
        // Maximum reach in any direction, NOT an omnidirectional safe zone.
        Gizmos.DrawWireCube(b.center, b.size);
    }
}
