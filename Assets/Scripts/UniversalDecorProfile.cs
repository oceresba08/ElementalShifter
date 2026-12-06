using System;
using System.Collections.Generic;
using UnityEngine;

public enum UniversalDecorKind
{
    NormalScenery,
    AmbientElemental,
    FunctionalElementSource
}

public enum UniversalDecorPlacementMode
{
    EditorStatic,
    RuntimeCosmetic
}

public enum UniversalDecorWaterPlacement
{
    AvoidWater,
    PreferShoreline,
    AnywhereOnDryGround
}

[Serializable]
public class UniversalDecorPrefabOption
{
    [Tooltip("Drag a prefab asset from the Project window, not a scene instance.")]
    public GameObject prefab;
    [Min(1)] public int weight = 1;
    [Tooltip("Estimated footprint radius, in Unity world units. Increase for trees/buildings.")]
    [Min(.1f)] public float footprintRadius = 1.5f;
    public Vector2 uniformScale = new Vector2(.9f, 1.15f);
    public float verticalOffset = 0f;
    public bool randomYaw = true;
    public bool alignToSlope = false;
}

[Serializable]
public class UniversalDecorGroup
{
    public string groupName = "New group";
    public bool enabled = true;
    public UniversalDecorKind kind = UniversalDecorKind.NormalScenery;
    public UniversalDecorPlacementMode placementMode = UniversalDecorPlacementMode.EditorStatic;
    [Tooltip("Total objects across this whole group, NOT per prefab entry.")]
    [Min(0)] public int count = 30;
    [Tooltip("Empty means anywhere on the terrain. Nonempty matches a UniversalDecorZone ID in the scene.")]
    public string allowedZoneId = "";
    [Tooltip("Random clumps of objects, like a natural grove or patch of mushrooms.")]
    public bool useClusters = false;
    [Min(1)] public int clusterCount = 5;
    [Min(1f)] public float clusterRadius = 18f;
    [Range(0f, 90f)] public float maximumSlopeDegrees = 28f;
    [Min(0f)] public float extraSpacing = .25f;
    [Header("Water Proximity (uses shared WorldPlacementCoordinator)")]
    [Tooltip("AvoidWater keeps extra distance from shores; PreferShoreline targets a dry band near water; Anywhere still disallows physical water overlap.")]
    public UniversalDecorWaterPlacement waterPlacement = UniversalDecorWaterPlacement.AvoidWater;
    [Min(0f)] public float extraWaterClearance = 2f;
    [Tooltip("Extra distance beyond object's own radius / coordinator safety margin.")]
    [Min(0f)] public float shorelineMinDistance = 0f;
    [Tooltip("Maximum distance from the water edge. For reeds/bank rocks, try 14.")]
    [Min(0.1f)] public float shorelineMaxDistance = 14f;
    [Tooltip("Use on the source group ONLY if you have genuine ElementSource prefabs. Ambient elements do not consume charges.")]
    public ElementId ambientElement = ElementId.Nature;
    [Header("Optional Touch-to-Transform Variants")]
    [Tooltip("0 = never; 0.2 = 20% of spawned decorations in this group become glowing touch-to-transform objects. Others remain ordinary scenery. Does NOT add ElementSource.")]
    [Range(0f, 1f)] public float elementalTouchChance = 0f;
    [Tooltip("Drag an ElementData asset, such as Nature or Fire. Required only when Elemental Touch Chance > 0.")]
    public ElementData touchElement;
    [Tooltip("Prefab with an actual ParticleSystem, such as green spores. Required unless the base decoration prefab already has a ParticleSystem.")]
    public GameObject elementalParticlePrefab;
    [Tooltip("Local collider radius of the area the player touches. Scales with the prefab.")]
    [Min(0.1f)] public float touchRadius = 1.8f;
    [Tooltip("Height of the touch area above the object's pivot, in local units.")]
    public float touchHeight = 0.8f;
    [Tooltip("Minimum seconds before an already used glowing object can grant another successful change.")]
    [Min(0f)] public float touchReuseSeconds = 8f;
    [Header("Elemental Decoration Depletion")]
    [Tooltip("How many SUCCESSFUL player transformations each magical decoration allows before depletion. Each instance starts with this many uses.")]
    [Min(1)] public int touchMaxGrants = 1;
    [Tooltip("Turn the whole decorated object dark when it runs out of elemental energy. Does not affect other generated objects.")]
    public bool turnBlackWhenDepleted = true;
    [Tooltip("Default is nearly black; use pure black (0,0,0) for fully depleted plants.")]
    public Color depletedColor = Color.black;
    [Tooltip("Stops only this decoration's particle effects when depleted.")]
    public bool stopParticlesWhenDepleted = true;
    [Tooltip("Switches off decorative lights on this object when depleted.")]
    public bool disableLightsWhenDepleted = true;
    public List<UniversalDecorPrefabOption> prefabs = new List<UniversalDecorPrefabOption>();
}

[CreateAssetMenu(fileName = "DecorProfile_NewLevel", menuName = "Elemental Shifter/Universal Decor Profile")]
public class UniversalDecorProfile : ScriptableObject
{
    [Tooltip("Groups are applied in order. Put large objects first, tiny objects last.")]
    public List<UniversalDecorGroup> groups = new List<UniversalDecorGroup>();

    [ContextMenu("PRESET: Add Forest Starter Groups (Only If Empty)")]
    public void AddForestStarterGroups()
    {
        if (groups == null) groups = new List<UniversalDecorGroup>();
        if (groups.Count > 0)
        {
            Debug.LogWarning("[DECOR] Profile already has groups. The preset will not overwrite them.", this);
            return;
        }
        groups.Add(Starter("CanopyTrees", UniversalDecorKind.NormalScenery, UniversalDecorPlacementMode.EditorStatic, 220, true, 10, 25f));
        groups.Add(Starter("BushesFerns", UniversalDecorKind.NormalScenery, UniversalDecorPlacementMode.EditorStatic, 160, true, 12, 18f));
        groups.Add(Starter("LogsAndRocks", UniversalDecorKind.NormalScenery, UniversalDecorPlacementMode.EditorStatic, 65, false, 1, 1f));
        groups.Add(Starter("MajorLandmarks", UniversalDecorKind.NormalScenery, UniversalDecorPlacementMode.EditorStatic, 5, false, 1, 1f));
        var nature = Starter("NatureMushrooms", UniversalDecorKind.AmbientElemental, UniversalDecorPlacementMode.RuntimeCosmetic, 35, true, 5, 12f);
        nature.ambientElement = ElementId.Nature;
        groups.Add(nature);
        var wind = Starter("WindWisps", UniversalDecorKind.AmbientElemental, UniversalDecorPlacementMode.RuntimeCosmetic, 15, false, 1, 1f);
        wind.ambientElement = ElementId.Wind;
        groups.Add(wind);
        var fire = Starter("FireEmbers", UniversalDecorKind.AmbientElemental, UniversalDecorPlacementMode.RuntimeCosmetic, 12, true, 4, 12f);
        fire.ambientElement = ElementId.Fire;
        groups.Add(fire);
        var water = Starter("WaterDetails", UniversalDecorKind.AmbientElemental, UniversalDecorPlacementMode.RuntimeCosmetic, 10, false, 1, 1f);
        water.ambientElement = ElementId.Water;
        groups.Add(water);
        var earth = Starter("EarthCrystals", UniversalDecorKind.AmbientElemental, UniversalDecorPlacementMode.RuntimeCosmetic, 10, false, 1, 1f);
        earth.ambientElement = ElementId.Earth;
        groups.Add(earth);
        var sources = Starter("OPTIONAL_RealElementSources", UniversalDecorKind.FunctionalElementSource, UniversalDecorPlacementMode.EditorStatic, 8, false, 1, 1f);
        sources.enabled = false;
        groups.Add(sources);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("[DECOR] Forest starter groups added. Assign YOUR prefabs and tune counts before generating.", this);
    }

    private static UniversalDecorGroup Starter(string name, UniversalDecorKind kind,
        UniversalDecorPlacementMode mode, int count, bool clustered, int clusters, float radius)
    {
        return new UniversalDecorGroup
        {
            groupName = name,
            kind = kind,
            placementMode = mode,
            count = count,
            useClusters = clustered,
            clusterCount = clusters,
            clusterRadius = radius
        };
    }
}
