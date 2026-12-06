using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// OPTIONAL: attach to a moving MAJOR wave prefab/visual root to push nearby
/// PoseidonWaveDebris as that wave travels. Uses a trigger-independent sweep box.
/// One impact per debris piece per wave so forces don't explode each frame.
/// This does NOT alter player damage; call PoseidonWaveCover in damage script.
/// </summary>
public class PoseidonWaveSweepProbe : MonoBehaviour
{
    [Tooltip("Travel direction is local +Z unless an explicit direction is assigned.")]
    public bool useTransformForward = true;
    public Vector3 travelDirection = Vector3.forward;
    public Vector3 sweepBoxLocalCenter = new Vector3(0f, 1.5f, 0f);
    public Vector3 sweepBoxHalfExtents = new Vector3(20f, 2f, 1.5f);
    [Min(0f)] public float debrisImpulse = 7f;
    private readonly HashSet<PoseidonWaveDebris> swept = new HashSet<PoseidonWaveDebris>();

    private void FixedUpdate()
    {
        Vector3 direction = useTransformForward ? transform.forward : travelDirection;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        Collider[] hits = Physics.OverlapBox(transform.TransformPoint(sweepBoxLocalCenter),
            sweepBoxHalfExtents, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider hit in hits)
        {
            if (hit == null) continue;
            PoseidonWaveDebris item = hit.GetComponentInParent<PoseidonWaveDebris>();
            if (item != null && swept.Add(item)) item.HitByMajorWave(direction, debrisImpulse);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(sweepBoxLocalCenter, sweepBoxHalfExtents * 2f);
    }
}
