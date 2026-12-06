using System;
using System.Collections.Generic;
using UnityEngine;

// Athena uses movable mesh tiles, not terrain. This is separate from UniversalDecorProfile.
public enum AthenaDecorFace { Floor, Wall, Ceiling }

[Serializable]
public class AthenaTileDecorOption
{
    [Tooltip("Drag a PREFAB asset here. Leave empty until you find suitable Greek-themed art.")]
    public GameObject prefab;
    [Min(1)] public int weight = 1;
    public Vector2 scaleRange = new Vector2(0.85f, 1.15f);
    [Tooltip("Extra rotation applied after orienting the prefab's local +Y toward the tile face.")]
    public Vector3 additionalEulerRotation = Vector3.zero;
    [Tooltip("Extra distance outward from the inward-facing tile surface.")]
    public float extraFaceOffset = 0f;
}

[Serializable]
public class AthenaTileDecorGroup
{
    public string groupName = "Greek Wall Reliefs";
    public bool enabled = false;
    public AthenaDecorFace face = AthenaDecorFace.Wall;
    [Range(0f, 1f)] public float chancePerTile = 0.2f;
    [Min(0)] public int maxObjects = 12;
    [Min(0f)] public float edgeMargin = 0.5f;
    [Min(0f)] public float surfaceOffset = 0.08f;
    public bool randomRotationAroundNormal = false;
    [Tooltip("Leave ON for moving platforms: only trigger colliders are retained.")]
    public bool disableSolidColliders = true;
    [Tooltip("Leave ON: existing ElementSource or elemental spawn anchors take priority on tiles.")]
    public bool avoidTilesWithElementSources = true;
    [Header("Optional glowing touch-to-transform versions")]
    [Range(0f, 1f)] public float elementalChance = 0f;
    public ElementData touchElement;
    [Tooltip("ParticleSystem prefab shown only on magical copies. Plain props will not grant elements.")]
    public GameObject particlesPrefab;
    [Min(1)] public int elementalGrants = 1;
    [Min(0.1f)] public float touchRadius = 1.3f;
    public float touchHeight = 0.3f;
    [Min(0f)] public float touchCooldown = 2f;
    [Header("Prefab variants")]
    public List<AthenaTileDecorOption> prefabs = new List<AthenaTileDecorOption>();
}

[CreateAssetMenu(fileName = "Athena_Tile_Decor_Profile", menuName = "Elemental Shifter/Athena Tile Decor Profile")]
public class AthenaTileDecorProfile : ScriptableObject
{
    [Tooltip("Separate from terrain decor profiles. Assign floor, wall and ceiling prefabs here.")]
    public List<AthenaTileDecorGroup> groups = new List<AthenaTileDecorGroup>();
    [Header("Runtime distribution")]
    public bool newSeedEachPlay = true;
    public int fixedSeed = 7107;
    [Tooltip("Keep ON so sources from AthenaGeneratedSurfaceSpawner and decorative props don't fight for the same tile.")]
    public bool onlyOneDecorPerTile = true;

    [ContextMenu("PRESET: Add Athena Greek Groups (Only If Empty)")]
    public void AddAthenaGreekGroups()
    {
        if (groups == null) groups = new List<AthenaTileDecorGroup>();
        if (groups.Count != 0)
        {
            Debug.LogWarning("[ATHENA DECOR] Profile already contains groups. Preset did not overwrite them.", this);
            return;
        }
        Add("FloorMosaicInlays", AthenaDecorFace.Floor, .16f, 16, false);
        Add("FloorAmphoraeAndOfferingBowls", AthenaDecorFace.Floor, .12f, 10, true);
        Add("FloorOliveSprigsAndPapyri", AthenaDecorFace.Floor, .18f, 14, true);
        Add("WallDoricFriezesAndMeanders", AthenaDecorFace.Wall, .20f, 20, false);
        Add("WallOwlReliefsAndAegisShields", AthenaDecorFace.Wall, .13f, 12, false);
        Add("WallBronzeSconcesAndLanterns", AthenaDecorFace.Wall, .10f, 10, false);
        Add("CeilingHangingOilLamps", AthenaDecorFace.Ceiling, .10f, 8, false);
        Add("CeilingGlowingWisdomGlyphs", AthenaDecorFace.Ceiling, .12f, 10, false);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("[ATHENA DECOR] Added 8 Greek-themed floor/wall/ceiling groups. Assign prefab assets and enable desired groups.", this);
    }

    private void Add(string name, AthenaDecorFace face, float chance, int max, bool spin)
    {
        AthenaTileDecorGroup group = new AthenaTileDecorGroup
        {
            groupName = name,
            face = face,
            chancePerTile = chance,
            maxObjects = max,
            enabled = false,
            randomRotationAroundNormal = spin,
            prefabs = new List<AthenaTileDecorOption> { new AthenaTileDecorOption() }
        };
        groups.Add(group);
    }
}
