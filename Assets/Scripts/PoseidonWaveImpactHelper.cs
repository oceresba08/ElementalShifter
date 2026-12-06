using UnityEngine;

/// <summary>
/// Drop-in hook for an EXISTING major wave attack script.
/// It cannot automatically intercept another script's direct damage.
/// </summary>
public static class PoseidonWaveImpactHelper
{
    public static bool CoverBlocksDamage(Transform player, Vector3 incomingWaveTravelDirection,
                                         float shelterDistance = 14f)
    {
        return PoseidonWaveCover.IsPlayerSheltered(player, incomingWaveTravelDirection,
            shelterDistance);
    }

    public static void PushNearbyWreckage(Vector3 waveCenter, Vector3 incomingWaveTravelDirection,
                                          float radius = 12f, float impulse = 6f)
    {
        PoseidonWaveDebris.SweepNearby(waveCenter, incomingWaveTravelDirection,
            radius, impulse);
    }
}
