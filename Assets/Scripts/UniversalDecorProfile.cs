using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum UniversalDecorKind
{
    NormalScenery = 0,
    // Compatibility only: old assets and scripts may still contain value 1.
    // The profile inspector and generator never create this type.
    AmbientElemental = 1,
    FunctionalElementSource = 2,
    CounterfeitSource = 3
}

public enum UniversalDecorPlacementMode { EditorStatic, RuntimeCosmetic }
public enum UniversalDecorWaterPlacement { AvoidWater, PreferShoreline, AnywhereOnDryGround }

[Serializable]
public class UniversalDecorPrefabOption
{
    public GameObject prefab;
    [Min(1)] public int weight = 1;
    [Tooltip("Manual radius at multiplier 1. Used if automatic footprint is disabled or no mesh is found.")]
    [Min(.1f)] public float footprintRadius = 1.5f;
    public Vector2 uniformScale = new Vector2(.9f, 1.15f);
    [Tooltip("World units after ground snapping. Negative values sink the model slightly.")]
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
    [Min(0)] public int count = 30;
    public string allowedZoneId = "";
    public bool useClusters = false;
    [Min(1)] public int clusterCount = 5;
    [Min(1f)] public float clusterRadius = 18f;
    [Range(0f, 90f)] public float maximumSlopeDegrees = 28f;
    [Min(0f)] public float extraSpacing = .25f;

    public UniversalDecorWaterPlacement waterPlacement = UniversalDecorWaterPlacement.AvoidWater;
    [Min(0f)] public float extraWaterClearance = 2f;
    [Min(0f)] public float shorelineMinDistance = 0f;
    [Min(.1f)] public float shorelineMaxDistance = 14f;

    [Tooltip("Measure visible mesh bounds rather than relying on a manually estimated radius.")]
    public bool automaticFootprint = true;
    [Tooltip("1 reserves the full measured radius. Reduce only if the canopy can safely overlap.")]
    [Min(.1f)] public float footprintMultiplier = 1f;
    public bool snapBottomToGround = true;

    // Keep old serialized names so assigned elements, particle assets and settings survive.
    public ElementData touchElement;
    [Min(1)] public int touchMaxGrants = 3;
    [Min(.1f)] public float touchRadius = 1f;
    public float touchHeight = .6f;
    [Min(0f)] public float touchReuseSeconds = .8f;
    public bool sourceCountsForWrath = true;
    public bool sourceRequiresWeather = false;
    public WeatherType sourceRequiredWeather = WeatherType.Storm;
    public bool extinguishDuringWetWeather = false;
    public GameObject elementalParticlePrefab;
    [Min(.1f)] public float elementalParticleScale = 2.5f;
    public float elementalParticleHeight = .8f;
    public GameObject unavailableEffectPrefab;
    [HideInInspector] public bool turnBlackWhenDepleted = true;
    [HideInInspector] public Color depletedColor = Color.black;
    [Tooltip("Disable built-in particles/lights on plain source models so only the managed aura plays.")]
    public bool disableEmbeddedSourceEffects = true;
    [Tooltip("Newly created source models become pass-through. Their collection trigger remains enabled.")]
    public bool sourcePassThrough = true;

    // Legacy data kept hidden to preserve serialized values and external references.
    [HideInInspector] public ElementId ambientElement = ElementId.Nature;
    [HideInInspector] public float elementalTouchChance = 0f;
    [HideInInspector] public bool stopParticlesWhenDepleted = true;
    [HideInInspector] public bool disableLightsWhenDepleted = true;
    public List<UniversalDecorPrefabOption> prefabs = new List<UniversalDecorPrefabOption>();

    public bool IsCounterfeit => kind == UniversalDecorKind.CounterfeitSource;
    public bool IsSource => kind == UniversalDecorKind.FunctionalElementSource || IsCounterfeit;
}

[CreateAssetMenu(fileName = "DecorProfile_NewLevel", menuName = "Elemental Shifter/Universal Decor Profile")]
public class UniversalDecorProfile : ScriptableObject
{
    [Tooltip("Groups are applied in order. Put large objects first, sources before tiny details.")]
    public List<UniversalDecorGroup> groups = new List<UniversalDecorGroup>();

    [Header("Counterfeit Sources (Dionysus Only)")]
    [Tooltip("Assign one existing configured DionysusFakeSource component from a prefab asset. All counterfeit groups reuse its penalty settings; its model and element are NOT copied.")]
    public DionysusFakeSource counterfeitTemplate;

    // Do not silently convert a whole former 25% touch group into real resources.
    // Old ambient groups stay scenery until explicitly switched to Elemental Source.
    public void NormalizeLegacyGroups()
    {
        if (groups == null) return;
        foreach (UniversalDecorGroup group in groups)
        {
            if (group == null) continue;
            if (!group.IsSource) group.kind = UniversalDecorKind.NormalScenery;
            if (group.IsSource) group.placementMode = UniversalDecorPlacementMode.EditorStatic;
        }
    }

    private void OnValidate() => NormalizeLegacyGroups();

    [ContextMenu("PRESET: Add Forest Starter Groups (Only If Empty)")]
    public void AddForestStarterGroups()
    {
        if (groups == null) groups = new List<UniversalDecorGroup>();
        if (groups.Count > 0)
        {
            Debug.LogWarning("[DECOR] Profile already has groups; no preset was applied.", this);
            return;
        }
        groups.Add(Starter("MajorLandmarks", 4, false, 1, 1f));
        groups.Add(Starter("CanopyTrees", 100, true, 10, 25f));
        groups.Add(Starter("LogsAndRocks", 40, false, 1, 1f));
        groups.Add(Source("NatureSources", 10, false));
        groups.Add(Source("EarthSources", 8, false));
        groups.Add(Source("FireSources", 6, true));
        groups.Add(Source("PaperSources", 4, false));
        groups.Add(Source("WindSources", 4, false));
        groups.Add(Starter("BushesFerns", 120, true, 12, 18f));
        groups.Add(Starter("Mushrooms", 50, true, 8, 12f));
        groups.Add(Starter("WaterDetails", 15, false, 1, 1f));
#if UNITY_EDITOR
        EditorUtility.SetDirty(this);
#endif
        Debug.Log("[DECOR] Starter groups added. Assign prefabs and ElementData assets; enable source groups when ready.", this);
    }

    private static UniversalDecorGroup Starter(string name, int count, bool clustered, int clusters, float radius)
    {
        return new UniversalDecorGroup
        {
            groupName = name,
            count = count,
            useClusters = clustered,
            clusterCount = clusters,
            clusterRadius = radius
        };
    }
    private static UniversalDecorGroup Source(string name, int count, bool wet)
    {
        var group = Starter(name, count, false, 1, 1f);
        group.kind = UniversalDecorKind.FunctionalElementSource;
        group.extinguishDuringWetWeather = wet;
        group.enabled = false;
        return group;
    }
}

#if UNITY_EDITOR
// Three choices, contextual source settings; legacy enum values remain unchanged.
[CustomPropertyDrawer(typeof(UniversalDecorGroup))]
public class UniversalDecorGroupV6Drawer : PropertyDrawer
{
    private struct Field
    {
        public string name, label;
        public Field(string n, string l = null) { name = n; label = l; }
    }

    private static List<Field> Fields(SerializedProperty p)
    {
        int kind = p.FindPropertyRelative("kind").intValue;
        bool counterfeit = kind == 3;
        bool source = kind == 2 || counterfeit;
        var fields = new List<Field> {
            new Field("groupName"), new Field("enabled"), new Field("kind"),
            new Field("placementMode"), new Field("count"), new Field("allowedZoneId"),
            new Field("useClusters") };
        if (p.FindPropertyRelative("useClusters").boolValue)
        { fields.Add(new Field("clusterCount")); fields.Add(new Field("clusterRadius")); }
        fields.AddRange(new [] { new Field("maximumSlopeDegrees"), new Field("extraSpacing"),
            new Field("automaticFootprint"), new Field("footprintMultiplier"), new Field("snapBottomToGround"),
            new Field("waterPlacement"), new Field("extraWaterClearance") });
        if (p.FindPropertyRelative("waterPlacement").intValue == 1)
        { fields.Add(new Field("shorelineMinDistance")); fields.Add(new Field("shorelineMaxDistance")); }
        if (source)
        {
            fields.AddRange(new [] { new Field("touchElement", "Element"), new Field("touchMaxGrants", "Starting Charges"),
                new Field("touchRadius", "Collection Radius (World)"), new Field("touchHeight", "Collection Height (World)"),
                new Field("touchReuseSeconds", "Absorb Cooldown"), new Field("sourceCountsForWrath", "Counts For Wrath"),
                new Field("sourceRequiresWeather", "Requires Weather") });
            if (counterfeit)
            {
                fields.RemoveAll(f => f.name == "touchMaxGrants" || f.name == "sourceCountsForWrath");
            }
            if (p.FindPropertyRelative("sourceRequiresWeather").boolValue) fields.Add(new Field("sourceRequiredWeather", "Required Weather"));
            fields.AddRange(new [] { new Field("extinguishDuringWetWeather", "Extinguish In Wet Weather"),
                new Field("elementalParticlePrefab", "Particle Prefab"), new Field("elementalParticleScale", "Particle Scale"),
                new Field("elementalParticleHeight", "Particle Height (World)"), new Field("unavailableEffectPrefab"),
                new Field("disableEmbeddedSourceEffects"), new Field("sourcePassThrough") });
        }
        fields.Add(new Field("prefabs"));
        return fields;
    }
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float height = EditorGUIUtility.singleLineHeight;
        if (!property.isExpanded) return height;
        foreach (Field field in Fields(property))
        {
            var child = property.FindPropertyRelative(field.name);
            height += EditorGUIUtility.standardVerticalSpacing + EditorGUI.GetPropertyHeight(child, true);
        }
        return height;
    }
    public override void OnGUI(Rect rect, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(rect, label, property);
        float line = EditorGUIUtility.singleLineHeight;
        Rect r = new Rect(rect.x, rect.y, rect.width, line);
        string name = property.FindPropertyRelative("groupName").stringValue;
        property.isExpanded = EditorGUI.Foldout(r, property.isExpanded,
            string.IsNullOrEmpty(name) ? label : new GUIContent(name), true);
        if (property.isExpanded)
        {
            EditorGUI.indentLevel++;
            foreach (Field field in Fields(property))
            {
                var child = property.FindPropertyRelative(field.name);
                r.y += r.height + EditorGUIUtility.standardVerticalSpacing;
                r.height = EditorGUI.GetPropertyHeight(child, true);
                if (field.name == "kind")
                {
                    int selected = child.intValue == 3 ? 2 : child.intValue == 2 ? 1 : 0;
                    EditorGUI.BeginChangeCheck();
                    int choice = EditorGUI.Popup(r, "Kind", selected, new[] { "Normal Scenery", "Elemental Source", "Counterfeit Source" });
                    if (EditorGUI.EndChangeCheck()) child.intValue = choice == 2 ? 3 : choice == 1 ? 2 : 0;
                }
                else if (field.name == "placementMode" && property.FindPropertyRelative("kind").intValue >= 2)
                {
                    child.intValue = 0;
                    using (new EditorGUI.DisabledScope(true)) EditorGUI.PropertyField(r, child, true);
                }
                else if (field.label == null) EditorGUI.PropertyField(r, child, true);
                else EditorGUI.PropertyField(r, child, new GUIContent(field.label, child.tooltip), true);
            }
            EditorGUI.indentLevel--;
        }
        EditorGUI.EndProperty();
    }
}
#endif
