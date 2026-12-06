using UnityEngine;

/// <summary>
/// Water configuration ASSET, separate from decoration profiles.
/// Stores randomized pond parameters and shared water presentation/gameplay references.
/// Permanent lakes/rivers/oceans remain authored scene objects, never duplicated by this asset.
/// </summary>
[CreateAssetMenu(fileName = "Forest_Water_Profile", menuName = "Elemental Shifter/Universal Water Profile")]
public class UniversalWaterProfile : ScriptableObject
{
    [Header("Shared Water")]
    public UniversalWaterRules waterRules;
    public Material pondMaterial;

    [Header("Random Shallow Ponds")]
    [Min(0)] public int pondCount = 4;
    public Vector2 radiusRange = new Vector2(4f, 9f);
    [Min(0f)] public float surfaceOffset = 0.08f;
    [Min(0f)] public float maximumHeightDifferenceAcrossPond = 0.45f;
    [Min(0f)] public float minimumPondSeparation = 8f;
    [Min(0f)] public float terrainBorderPadding = 10f;
    [Min(1)] public int attemptsPerPond = 120;

    [Header("Shared Safety Distances")]
    [Min(0f)] public float playerClearance = 18f;
    [Min(0f)] public float sourceClearance = 7f;
    [Min(0f)] public float addedStatueClearance = 8f;
    [Min(0f)] public float decorationClearance = 1.5f;
    public bool avoidPermanentWater = true;
    [Min(0f)] public float permanentWaterEdgeClearance = 4f;

    [Header("Elemental Pond Gameplay")]
    public bool enableWaterGameplayOnPonds = true;
    [Tooltip("0 uses Water Rules > Random Pond Grants.")]
    [Min(0)] public int grantsPerPondOverride = 0;

    [Header("Motion / Randomization")]
    public bool driftPondsDuringPlay = true;
    [Min(0f)] public float driftRadius = 0.8f;
    [Min(0.01f)] public float driftSpeed = 0.4f;
    public bool generateOnStart = true;
    public bool newSeedEachPlay = true;
    public int fixedSeed = 54321;
}
