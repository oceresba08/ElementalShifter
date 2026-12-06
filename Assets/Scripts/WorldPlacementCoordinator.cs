using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared, scene-local PLACEMENT CHECKS only. Never generates or deletes decor/water,
/// never alters TerrainData, and never moves statues.
/// Both generators keep their own profiles and gameplay components.
/// Add one to a scene's Systems/WorldPlacement GameObject.
/// </summary>
[DisallowMultipleComponent]
public class WorldPlacementCoordinator : MonoBehaviour
{
    [Header("Shared Spacing")]
    [Min(0f)] public float waterEdgeSafety = 1f;
    [Min(0f)] public float generatedDecorSafety = 1f;
    [Min(0f)] public float statueExtraSafety = 0f;
    [Tooltip("Ocean surfaces under islands should not suppress all island decorations.")]
    public bool ignoreOceansForPlacement = true;
    public bool logDiagnostics = false;

    private readonly List<UniversalWaterBody> waterBodies = new List<UniversalWaterBody>();
    private readonly List<DecorGeneratedFootprint> decor = new List<DecorGeneratedFootprint>();
    private readonly List<PermanentGodStatueClearing> statues = new List<PermanentGodStatueClearing>();
    private readonly List<UniversalDecorZone> zones = new List<UniversalDecorZone>();

    [ContextMenu("REFRESH: Shared Placement Cache")]
    public void RefreshCache()
    {
        waterBodies.Clear(); decor.Clear(); statues.Clear(); zones.Clear();
        foreach (UniversalWaterBody body in FindObjectsByType<UniversalWaterBody>(FindObjectsSortMode.None))
            if (body != null && body.gameObject.scene == gameObject.scene && body.isActiveAndEnabled)
                waterBodies.Add(body);
        foreach (DecorGeneratedFootprint item in FindObjectsByType<DecorGeneratedFootprint>(FindObjectsSortMode.None))
            if (item != null && item.gameObject.scene == gameObject.scene)
                decor.Add(item);
        foreach (PermanentGodStatueClearing item in FindObjectsByType<PermanentGodStatueClearing>(FindObjectsSortMode.None))
            if (item != null && item.gameObject.scene == gameObject.scene && item.isActiveAndEnabled)
                statues.Add(item);
        foreach (UniversalDecorZone item in FindObjectsByType<UniversalDecorZone>(FindObjectsSortMode.None))
            if (item != null && item.gameObject.scene == gameObject.scene && item.isActiveAndEnabled)
                zones.Add(item);
        if (logDiagnostics)
            Debug.Log("[PLACEMENT] Cached " + waterBodies.Count + " water bodies, " +
                      decor.Count + " decor footprints, " + statues.Count + " statues, " +
                      zones.Count + " zones.", this);
    }

    /// <summary>Water edges are >=0 outside water, negative inside.</summary>
    public bool TryGetNearestWaterEdge(Vector3 point, out float signedEdgeDistance)
    {
        signedEdgeDistance = float.PositiveInfinity;
        bool found = false;
        foreach (UniversalWaterBody body in waterBodies)
        {
            if (body == null || !body.isActiveAndEnabled) continue;
            if (ignoreOceansForPlacement && body.shape == UniversalWaterBody.WaterShape.Ocean) continue;
            float d = EdgeDistanceXZ(point, body);
            if (float.IsInfinity(d)) continue;
            found = true;
            if (d < signedEdgeDistance) signedEdgeDistance = d;
        }
        return found;
    }

    /// <summary>Called by decoration generator after slope, bounds and ordinary obstacle tests.</summary>
    public bool CanPlaceDecor(Vector3 point, float footprint,
                              UniversalDecorWaterPlacement preference,
                              float avoidExtraDistance, float nearMin, float nearMax)
    {
        bool found = TryGetNearestWaterEdge(point, out float edge);
        if (!found) return preference != UniversalDecorWaterPlacement.PreferShoreline;
        float requiredDryDistance = Mathf.Max(0f, footprint) + waterEdgeSafety;
        if (edge < requiredDryDistance) return false; // No physical overlap in ANY mode.

        if (preference == UniversalDecorWaterPlacement.AvoidWater)
            return edge >= requiredDryDistance + Mathf.Max(0f, avoidExtraDistance);
        if (preference == UniversalDecorWaterPlacement.PreferShoreline)
            return edge >= requiredDryDistance + Mathf.Max(0f, nearMin) &&
                   edge <= Mathf.Max(requiredDryDistance, nearMax);
        return true; // Anywhere: still no water overlap.
    }

    /// <summary>Extra common safety for a proposed RANDOM pond; ignores existing generated pond children.</summary>
    public bool CanPlacePond(Vector3 point, float radius)
    {
        float footprint = Mathf.Max(0f, radius);
        foreach (PermanentGodStatueClearing statue in statues)
        {
            if (statue != null && DistanceXZ(point, statue.transform.position) <
                footprint + statue.clearanceRadius + statueExtraSafety)
                return false;
        }
        foreach (DecorGeneratedFootprint item in decor)
        {
            if (item != null && DistanceXZ(point, item.transform.position) <
                footprint + item.radius + generatedDecorSafety) return false;
        }
        foreach (UniversalDecorZone zone in zones)
            if (zone != null && zone.blockAllDecoration && zone.Contains(point, footprint)) return false;
        foreach (UniversalWaterBody body in waterBodies)
        {
            if (body == null || !body.isActiveAndEnabled) continue;
            if (body.GetComponentInParent<UniversalRandomPondSpawner>() != null) continue;
            if (ignoreOceansForPlacement && body.shape == UniversalWaterBody.WaterShape.Ocean) continue;
            if (EdgeDistanceXZ(point, body) < footprint + waterEdgeSafety) return false;
        }
        return true;
    }

    public static float EdgeDistanceXZ(Vector3 point, UniversalWaterBody water)
    {
        if (water == null) return float.PositiveInfinity;
        if (water.shape == UniversalWaterBody.WaterShape.Ocean)
        {
            // Oceans are intentionally handled as underlying sea level. Islands can grow on top.
            return float.PositiveInfinity;
        }
        if (water.shape == UniversalWaterBody.WaterShape.PondOrLake)
        {
            // Transform into the water object's XZ plane. Works with rotated/scaled oval lakes.
            Vector3 p = water.transform.InverseTransformPoint(point);
            float rx = Mathf.Max(0.1f, water.pondRadii.x);
            float rz = Mathf.Max(0.1f, water.pondRadii.y);
            float norm = Mathf.Sqrt((p.x * p.x) / (rx * rx) + (p.z * p.z) / (rz * rz));
            float horizontal = Mathf.Sqrt(p.x * p.x + p.z * p.z);
            float localSigned = norm < 0.0001f ? -Mathf.Min(rx, rz) :
                horizontal * (1f - 1f / norm);
            Vector3 scale = water.transform.lossyScale;
            return localSigned * Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        }
        if (water.shape == UniversalWaterBody.WaterShape.River && water.riverPoints != null)
        {
            Transform previous = null;
            float best = float.PositiveInfinity;
            foreach (Transform next in water.riverPoints)
            {
                if (next == null) continue;
                if (previous != null)
                    best = Mathf.Min(best, DistancePointToSegmentXZ(point, previous.position, next.position));
                previous = next;
            }
            if (float.IsInfinity(best)) return best;
            float s = Mathf.Max(Mathf.Abs(water.transform.lossyScale.x),
                                Mathf.Abs(water.transform.lossyScale.z));
            return best - 0.5f * water.riverWidth * s;
        }
        return float.PositiveInfinity;
    }

    public static float DistanceXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static float DistancePointToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
        Vector2 ap = new Vector2(p.x - a.x, p.z - a.z);
        float t = ab.sqrMagnitude < 0.00001f ? 0f : Mathf.Clamp01(Vector2.Dot(ab, ap) / ab.sqrMagnitude);
        return Vector2.Distance(new Vector2(p.x, p.z), new Vector2(a.x, a.z) + ab * t);
    }

    [ContextMenu("DEBUG: Print Shared Placement Status")]
    public void PrintStatus()
    {
        RefreshCache();
        Debug.Log("[PLACEMENT] Water=" + waterBodies.Count +
                  ", Decor=" + decor.Count + ", Statues=" + statues.Count +
                  ", Zones=" + zones.Count + ".", this);
    }
}
