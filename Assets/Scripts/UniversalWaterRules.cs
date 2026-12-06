using UnityEngine;

/// <summary>
/// Shared per-project water defaults. Assign the same asset to forest, islands,
/// underworld, etc. No ElementSource required.
/// </summary>
[CreateAssetMenu(fileName = "Universal_Water_Rules", menuName = "Elemental Shifter/Universal Water Rules")]
public class UniversalWaterRules : ScriptableObject
{
    [Header("Elements (drag existing ElementData assets)")]
    public ElementData waterElement;
    public ElementData iceElement;

    [Header("Visuals (materials do not change TerrainData)")]
    public Material liquidMaterial;
    public Material iceMaterial;
    public Material depletedMaterial;
    public Color depletedTint = new Color(0.06f, 0.06f, 0.075f, 1f);
    public Color frozenTint = new Color(0.72f, 0.88f, 1f, 1f);

    [Header("Element energy per separate water body")]
    [Min(1)] public int randomPondGrants = 2;
    [Min(1)] public int permanentLakeGrants = 8;
    [Min(1)] public int riverGrants = 14;
    [Min(1)] public int oceanGrants = 40;
    [Min(0f)] public float touchCooldownSeconds = 1f;

    [Header("Weather")]
    public bool freezeInSnow = true;
    public bool thawInOtherWeather = true;

    [Header("Movement (optional per water body)")]
    [Min(0f)] public float shallowDrag = 3f;
    [Min(0f)] public float buoyancyAcceleration = 12.5f;
    [Min(0f)] public float verticalDamping = 3f;
    [Min(0f)] public float swimUpAcceleration = 8f;
    [Min(0f)] public float currentAcceleration = 3f;
    [Min(.1f)] public float deepWaterThreshold = 1.1f;
}
