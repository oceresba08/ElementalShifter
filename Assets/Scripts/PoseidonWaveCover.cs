using UnityEngine;

/// <summary>
/// Place on solid shipwreck hull pieces with NON-trigger colliders.
/// Wave damage scripts must call IsPlayerSheltered BEFORE applying damage.
/// </summary>
public class PoseidonWaveCover : MonoBehaviour
{
    public bool blocksMajorWaves = true;
    [Min(0.25f)] public float playerCheckHeight = 0.7f;
    [Min(0.5f)] public float maximumShelterDistance = 14f;

    /// <param name="waveTravelDirection">Direction the threatening wave moves TOWARDS the player.</param>
    public static bool IsPlayerSheltered(Transform player, Vector3 waveTravelDirection, float defaultMaxDistance = 14f)
    {
        if (player == null) return false;
        Vector3 along = waveTravelDirection;
        along.y = 0f;
        if (along.sqrMagnitude < 0.0001f) return false;
        along.Normalize();

        // The wave arrives from OPPOSITE its movement direction. A solid
        // cover collider between that side and the player shields the player.
        Vector3 origin = player.position + Vector3.up * 0.7f;
        RaycastHit[] hits = Physics.RaycastAll(origin, -along,
            Mathf.Max(1f, defaultMaxDistance), ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(player)) continue;
            PoseidonWaveCover cover = hit.collider.GetComponentInParent<PoseidonWaveCover>();
            if (cover == null || !cover.isActiveAndEnabled || !cover.blocksMajorWaves) continue;
            if (hit.distance <= cover.maximumShelterDistance) return true;
        }
        return false;
    }
}
