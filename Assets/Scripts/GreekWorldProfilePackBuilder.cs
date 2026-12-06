// GreekWorldProfilePackBuilder.cs
// Copy to Assets/Editor/ in your Unity 6 project. Runs ONLY in the Unity Editor.
// Designed for Universal World Placement V5 profiles. Does NOT modify the existing generators.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class GreekWorldProfilePackBuilder
{
    private const string RootFolder = "Assets/GreekWorldProfiles";
    private const string DecorFolder = RootFolder + "/Decor";
    private const string WaterFolder = RootFolder + "/Water";

    private static readonly string[] Scenes =
    {
        "Level2_Mountain", "Level3_Island", "Level4_Underworld",
        "Level5_Field", "Level6_Abode", "Level7_Labyrinth",
        "Level8_Town", "Level9_Vineyard", "Level10_Colosseum"
    };

    // Water profiles configure RANDOM PONDS only. Lakes, rivers and oceans remain scene-authored.
    private static readonly int[] PondCounts = { 0, 0, 0, 3, 0, 0, 1, 2, 0 };
    private static readonly Vector2[] PondRadii =
    {
        new Vector2(3f, 6f), new Vector2(3f, 6f), new Vector2(2f, 4f),
        new Vector2(3f, 7f), new Vector2(3f, 6f), new Vector2(2f, 3f),
        new Vector2(2.5f, 4.5f), new Vector2(2.5f, 5f), new Vector2(2f, 3f)
    };

    [MenuItem("Tools/Elemental Shifter/Greek World Profiles/1 - Create Missing Level Profiles")]
    public static void CreateAllProfiles()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[GREEK PROFILES] Exit Play Mode first.");
            return;
        }
        EnsureFolders();
        UniversalWaterRules sharedRules = FindSharedWaterRules();
        Dictionary<string, ElementData> elements = FindUniqueElementData();
        int newDecor = 0, newWater = 0;
        for (int i = 0; i < Scenes.Length; i++)
        {
            string decorPath = DecorPath(i);
            if (AssetDatabase.LoadAssetAtPath<UniversalDecorProfile>(decorPath) == null)
            {
                // Existing files are never overwritten, even if someone created a different asset there.
                if (AssetDatabase.LoadMainAssetAtPath(decorPath) == null)
                {
                    UniversalDecorProfile profile = ScriptableObject.CreateInstance<UniversalDecorProfile>();
                    profile.groups = BuildGroups(i, elements);
                    AssetDatabase.CreateAsset(profile, decorPath);
                    newDecor++;
                }
                else Debug.LogWarning("[GREEK PROFILES] File exists with unexpected type: " + decorPath);
            }

            string waterPath = WaterPath(i);
            if (AssetDatabase.LoadAssetAtPath<UniversalWaterProfile>(waterPath) == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(waterPath) == null)
                {
                    UniversalWaterProfile water = ScriptableObject.CreateInstance<UniversalWaterProfile>();
                    water.waterRules = sharedRules;
                    water.pondMaterial = sharedRules != null ? sharedRules.liquidMaterial : null;
                    water.pondCount = PondCounts[i];
                    water.radiusRange = PondRadii[i];
                    water.generateOnStart = water.pondCount > 0;
                    water.newSeedEachPlay = true;
                    water.fixedSeed = 54321 + (i + 2) * 101;
                    water.driftPondsDuringPlay = water.pondCount > 0;
                    water.minimumPondSeparation = 7f;
                    water.terrainBorderPadding = 8f;
                    water.playerClearance = 18f;
                    water.addedStatueClearance = 8f;
                    water.avoidPermanentWater = true;
                    AssetDatabase.CreateAsset(water, waterPath);
                    newWater++;
                }
                else Debug.LogWarning("[GREEK PROFILES] File exists with unexpected type: " + waterPath);
            }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorUtility.FocusProjectWindow();
        Object result = AssetDatabase.LoadAssetAtPath<Object>(DecorPath(0));
        if (result != null) Selection.activeObject = result;
        Debug.Log("[GREEK PROFILES] Created " + newDecor + " decor + " + newWater +
                  " water assets. Existing profiles untouched. Add prefab options and enable groups when ready." +
                  (sharedRules == null ? " No shared Water Rules found; assign it to the new water profiles later." : ""));
    }

    [MenuItem("Tools/Elemental Shifter/Greek World Profiles/2 - Assign Matching Profiles To Open Scene")]
    public static void AssignToOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[GREEK PROFILES] Exit Play Mode before editing scene objects.");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        int index = Array.IndexOf(Scenes, scene.name);
        if (index < 0)
        {
            EditorUtility.DisplayDialog("Greek World Profiles",
                "Open one of the Level2_Mountain through Level10_Colosseum scenes first.", "OK");
            return;
        }
        UniversalDecorProfile decorProfile = AssetDatabase.LoadAssetAtPath<UniversalDecorProfile>(DecorPath(index));
        UniversalWaterProfile waterProfile = AssetDatabase.LoadAssetAtPath<UniversalWaterProfile>(WaterPath(index));
        if (decorProfile == null || waterProfile == null)
        {
            EditorUtility.DisplayDialog("Greek World Profiles",
                "Click menu option 1 (Create Missing Level Profiles) first.", "OK");
            return;
        }

        GameObject systems = FindNamedObject(scene, "Systems");
        if (systems == null) systems = NewObject("Systems", null);
        GameObject placementObj = FindNamedObject(scene, "WorldPlacement");
        if (placementObj == null) placementObj = NewObject("WorldPlacement", systems.transform);
        WorldPlacementCoordinator coordinator = placementObj.GetComponent<WorldPlacementCoordinator>();
        if (coordinator == null) coordinator = Undo.AddComponent<WorldPlacementCoordinator>(placementObj);

        GameObject decorObj = FindNamedObject(scene, "WorldDecoration");
        if (decorObj == null) decorObj = NewObject("WorldDecoration", systems.transform);
        UniversalDecorGenerator decor = decorObj.GetComponent<UniversalDecorGenerator>();
        if (decor == null) decor = Undo.AddComponent<UniversalDecorGenerator>(decorObj);
        Undo.RecordObject(decor, "Assign Greek decor profile");
        decor.profile = decorProfile;
        decor.placementCoordinator = coordinator;

        Terrain terrain = FindSceneComponent<Terrain>(scene);
        GameObject player = FindNamedObject(scene, "Player");
        if (player != null && decor.playerSpawn == null) decor.playerSpawn = player.transform;
        if (terrain != null)
        {
            decor.surfaceMode = UniversalDecorGenerator.SurfaceMode.UnityTerrain;
            decor.targetTerrain = terrain;
        }
        else
        {
            // On geometry-only levels (notably Athena's labyrinth) placement must be reviewed.
            decor.surfaceMode = UniversalDecorGenerator.SurfaceMode.PhysicsGround;
            decor.groundMask = LayerMask.GetMask("Ground");
            GameObject area = FindNamedObject(scene, "ArenaCenter");
            if (area != null && decor.areaCenter == null) decor.areaCenter = area.transform;
        }
        EditorUtility.SetDirty(decor);

        GameObject waterSystem = FindNamedObject(scene, "WaterSystem");
        if (waterSystem == null) waterSystem = NewObject("WaterSystem", null);
        GameObject randomPonds = FindNamedObject(scene, "RandomPonds");
        if (randomPonds == null) randomPonds = NewObject("RandomPonds", waterSystem.transform);
        UniversalRandomPondSpawner spawner = randomPonds.GetComponent<UniversalRandomPondSpawner>();
        if (spawner == null) spawner = Undo.AddComponent<UniversalRandomPondSpawner>(randomPonds);
        Undo.RecordObject(spawner, "Assign Greek water profile");
        spawner.waterProfile = waterProfile;
        spawner.useWaterProfile = terrain != null;
        spawner.placementCoordinator = coordinator;
        if (terrain != null) spawner.terrain = terrain;
        if (player != null && spawner.playerSpawn == null) spawner.playerSpawn = player.transform;
        GameObject statue = FindNamedObject(scene, "GreekStatue");
        if (statue != null && spawner.protectedGodStatue == null) spawner.protectedGodStatue = statue.transform;
        // No Terrain means no safe random pond placement. Do not leave Start() trying to spawn.
        spawner.generateOnStart = terrain != null && waterProfile.pondCount > 0;
        spawner.pondCount = terrain != null ? waterProfile.pondCount : 0;
        spawner.waterRules = waterProfile.waterRules;
        if (waterProfile.pondMaterial != null) spawner.waterMaterial = waterProfile.pondMaterial;
        EditorUtility.SetDirty(spawner);

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[GREEK PROFILES] Connected decor + random pond profiles in " + scene.name +
                  ". No objects were generated, no existing water surfaces changed. " +
                  (terrain == null ? "No Terrain: Physics Ground must be configured for decor. Ponds will need terrain; disable the spawner if not needed. " : "") +
                  (index == 5 ? "ATHENA: attach decor to moving tiles through your tile-anchor system instead of generic ground placement." : ""));
        Selection.activeGameObject = decorObj;
    }

    private static GameObject NewObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create Greek world setup");
        if (parent != null) Undo.SetTransformParent(go.transform, parent, "Parent Greek world setup");
        return go;
    }

    private static T FindSceneComponent<T>(Scene scene) where T : Component
    {
        T[] all = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (T item in all) if (item.gameObject.scene == scene) return item;
        return null;
    }

    private static GameObject FindNamedObject(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                if (tr.gameObject.name == name) return tr.gameObject;
        return null;
    }

    private static void EnsureFolders()
    {
        EnsureFolder("Assets", "GreekWorldProfiles");
        EnsureFolder(RootFolder, "Decor");
        EnsureFolder(RootFolder, "Water");
    }
    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }
    private static string DecorPath(int i) { return DecorFolder + "/" + Scenes[i] + "_Decor_Profile.asset"; }
    private static string WaterPath(int i) { return WaterFolder + "/" + Scenes[i] + "_Water_Profile.asset"; }

    private static UniversalWaterRules FindSharedWaterRules()
    {
        string[] guids = AssetDatabase.FindAssets("t:UniversalWaterRules");
        UniversalWaterRules fallback = null;
        foreach (string guid in guids)
        {
            UniversalWaterRules item = AssetDatabase.LoadAssetAtPath<UniversalWaterRules>(AssetDatabase.GUIDToAssetPath(guid));
            if (item == null) continue;
            if (item.name == "Universal_Water_Rules") return item;
            if (guids.Length == 1) fallback = item;
        }
        return fallback; // Avoid choosing among multiple different Water Rules assets.
    }

    private static Dictionary<string, ElementData> FindUniqueElementData()
    {
        Dictionary<string, ElementData> unique = new Dictionary<string, ElementData>();
        HashSet<string> ambiguous = new HashSet<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:ElementData"))
        {
            ElementData data = AssetDatabase.LoadAssetAtPath<ElementData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data == null) continue;
            string id = data.id.ToString();
            if (unique.ContainsKey(id)) { ambiguous.Add(id); continue; }
            unique.Add(id, data);
        }
        foreach (string id in ambiguous) unique.Remove(id);
        return unique;
    }

    // Groups begin DISABLED with an empty prefab slot. There are no assets to place yet.
    // Enable a group only after assigning the relevant prefab(s).
    private static UniversalDecorGroup AddGroup(string name, int count, float radius, string style,
                                                  string elementName, float suggestedTouchChance,
                                                  Dictionary<string, ElementData> elements)
    {
        UniversalDecorGroup g = new UniversalDecorGroup();
        g.groupName = name;
        g.enabled = false;
        g.count = count;
        g.kind = style == "magic" ? UniversalDecorKind.AmbientElemental : UniversalDecorKind.NormalScenery;
        g.placementMode = style == "magic" ? UniversalDecorPlacementMode.RuntimeCosmetic : UniversalDecorPlacementMode.EditorStatic;
        g.useClusters = style == "clusters";
        g.clusterCount = style == "clusters" ? 7 : 1;
        g.clusterRadius = style == "clusters" ? 18f : 8f;
        g.maximumSlopeDegrees = style == "big" ? 15f : 30f;
        g.extraSpacing = style == "big" ? 3f : 0.25f;
        g.waterPlacement = style == "shore" ? UniversalDecorWaterPlacement.PreferShoreline :
                           UniversalDecorWaterPlacement.AvoidWater;
        g.shorelineMinDistance = 0f;
        g.shorelineMaxDistance = 12f;
        g.extraWaterClearance = style == "big" ? 4f : 1.5f;
        g.prefabs = new List<UniversalDecorPrefabOption>();
        g.prefabs.Add(new UniversalDecorPrefabOption
        {
            prefab = null,
            weight = 1,
            footprintRadius = radius,
            uniformScale = new Vector2(0.90f, 1.10f),
            randomYaw = true
        });
        if (!string.IsNullOrEmpty(elementName))
        {
            ElementId id;
            if (Enum.TryParse<ElementId>(elementName, out id)) g.ambientElement = id;
            ElementData data;
            if (elements.TryGetValue(elementName, out data))
            {
                g.touchElement = data;
                // ParticleSystem prefab still must be assigned for touch-to-transform.
                g.elementalTouchChance = suggestedTouchChance;
            }
            else
            {
                // No compatible ElementData found; leave chance at zero until it is assigned.
                g.elementalTouchChance = 0f;
            }
            g.touchMaxGrants = 1;
            g.turnBlackWhenDepleted = true;
            g.stopParticlesWhenDepleted = true;
        }
        return g;
    }

    private static List<UniversalDecorGroup> BuildGroups(int i, Dictionary<string, ElementData> elements)
    {
        List<UniversalDecorGroup> result = new List<UniversalDecorGroup>();
        switch (i)
        {
            case 0: // Level2_Mountain: Zeus
                result.Add(AddGroup("AlpineCypressAndPines", 65, 3.5f, "clusters", "", 0f, elements));
                result.Add(AddGroup("OlympianDoricColumnRuins", 22, 3f, "static", "", 0f, elements));
                result.Add(AddGroup("LightningScorchedTrees", 14, 2.5f, "static", "", 0f, elements));
                result.Add(AddGroup("MountainBouldersAndCairns", 70, 2.7f, "clusters", "", 0f, elements));
                result.Add(AddGroup("SummitAltarsAndTripods", 6, 6f, "big", "", 0f, elements));
                result.Add(AddGroup("BronzeEaglesAndThunderEmblems", 14, 2f, "static", "", 0f, elements));
                result.Add(AddGroup("WindTornVotiveRibbons", 24, 0.8f, "magic", "Wind", 0.2f, elements));
                result.Add(AddGroup("LightningChargedVotiveStelae", 18, 1.2f, "magic", "Lightning", 0.25f, elements));
                result.Add(AddGroup("TempleStepsAndBrokenFriezes", 25, 2.5f, "static", "", 0f, elements));
                break;
            case 1: // Level3_Island: Poseidon
                result.Add(AddGroup("CoastalOliveAndCypress", 46, 3.5f, "clusters", "", 0f, elements));
                result.Add(AddGroup("CoastalCliffsAndSeaRocks", 64, 3.3f, "static", "", 0f, elements));
                result.Add(AddGroup("SeaWornDoricColumns", 20, 3f, "static", "", 0f, elements));
                result.Add(AddGroup("TridentShrinesAndAltars", 6, 8f, "big", "", 0f, elements));
                result.Add(AddGroup("AmphoraeFishingNetsAndRopes", 36, 1.4f, "static", "", 0f, elements));
                result.Add(AddGroup("HarborDocksAndMooringPosts", 8, 7f, "big", "", 0f, elements));
                result.Add(AddGroup("ShellsSeaGrassAndDriftwood", 70, 0.7f, "clusters", "", 0f, elements));
                result.Add(AddGroup("SeaMistAndFoamParticles", 28, 0.7f, "magic", "Water", 0.18f, elements));
                result.Add(AddGroup("SeaBlessedVotiveShells", 18, 1.2f, "magic", "Water", 0.22f, elements));
                break;
            case 2: // Level4_Underworld: Hades
                result.Add(AddGroup("BasaltAndObsidianOutcrops", 65, 3.2f, "clusters", "", 0f, elements));
                result.Add(AddGroup("FuneraryStelaeAndGraveMarkers", 34, 1.6f, "static", "", 0f, elements));
                result.Add(AddGroup("StoneSarcophagiAndTombs", 16, 4f, "big", "", 0f, elements));
                result.Add(AddGroup("BlackCypressGrove", 42, 2.8f, "clusters", "", 0f, elements));
                result.Add(AddGroup("StyxStoneLandingAndPiers", 5, 7f, "big", "", 0f, elements));
                result.Add(AddGroup("ObolsAndBurialOfferings", 45, 0.7f, "static", "", 0f, elements));
                result.Add(AddGroup("SoulLanternsAndBraziers", 25, 1.4f, "magic", "Fire", 0.18f, elements));
                result.Add(AddGroup("RiverMistAndShadowWisps", 28, 0.6f, "magic", "Water", 0.15f, elements));
                result.Add(AddGroup("DarkEarthCrystals", 15, 1.6f, "magic", "Earth", 0.2f, elements));
                break;
            case 3: // Level5_Field: Artemis
                result.Add(AddGroup("FieldGrassAndWildFlowers", 110, 0.8f, "clusters", "", 0f, elements));
                result.Add(AddGroup("OliveAndCypressGroves", 50, 3.5f, "clusters", "", 0f, elements));
                result.Add(AddGroup("RockOutcropsAndFallenBranches", 50, 2.5f, "static", "", 0f, elements));
                result.Add(AddGroup("ArtemisMoonAltarsAndColumns", 7, 6f, "big", "", 0f, elements));
                result.Add(AddGroup("HuntingCampBowsAndQuivers", 18, 2f, "static", "", 0f, elements));
                result.Add(AddGroup("DeerAndStagSculptures", 14, 3f, "static", "", 0f, elements));
                result.Add(AddGroup("MoonblossomsAndGlowingFlowers", 34, 0.8f, "magic", "Nature", 0.28f, elements));
                result.Add(AddGroup("MoonlightWindWisps", 22, 0.5f, "magic", "Wind", 0.16f, elements));
                result.Add(AddGroup("StreamsideReedsAndPebbles", 24, 0.6f, "shore", "", 0f, elements));
                break;
            case 4: // Level6_Abode: Apollo
                result.Add(AddGroup("LaurelTreesAndOliveGardens", 45, 2.8f, "clusters", "", 0f, elements));
                result.Add(AddGroup("GoldenSunTemplesAndDoricColumns", 25, 4.3f, "static", "", 0f, elements));
                result.Add(AddGroup("OracleTripodsAndOfferingBowls", 20, 1.5f, "static", "", 0f, elements));
                result.Add(AddGroup("LyresMusicStandsAndMosaics", 28, 1.7f, "static", "", 0f, elements));
                result.Add(AddGroup("ReflectingPoolStoneEdges", 8, 4f, "big", "", 0f, elements));
                result.Add(AddGroup("MarbleStepsAndBrokenFriezes", 26, 2.5f, "static", "", 0f, elements));
                result.Add(AddGroup("SunRayOrbsAndGoldenDust", 28, 0.8f, "magic", "Fire", 0.2f, elements));
                result.Add(AddGroup("LaurelBloomAndHealingVines", 25, 0.9f, "magic", "Nature", 0.28f, elements));
                result.Add(AddGroup("BraidedVotiveGarlands", 13, 1f, "static", "", 0f, elements));
                break;
            case 5: // Level7_Labyrinth: Athena
                result.Add(AddGroup("DoricWallFriezesAndLintels", 35, 2.2f, "static", "", 0f, elements));
                result.Add(AddGroup("StoneVasesAndStorageAmphorae", 34, 1.1f, "static", "", 0f, elements));
                result.Add(AddGroup("OwlAndOliveEmblemStatues", 15, 1.6f, "static", "", 0f, elements));
                result.Add(AddGroup("AegisShieldAndSpearDisplays", 20, 2.3f, "static", "", 0f, elements));
                result.Add(AddGroup("MosaicFloorPatterns", 30, 1.4f, "static", "", 0f, elements));
                result.Add(AddGroup("HangingBronzeLamps", 16, 1f, "static", "", 0f, elements));
                result.Add(AddGroup("OwlAndAegisCarvedGlyphs", 22, 0.6f, "magic", "Lightning", 0.2f, elements));
                result.Add(AddGroup("FloatingPaperScrollFragments", 28, 0.8f, "magic", "Paper", 0.18f, elements));
                break;
            case 6: // Level8_Town: Nyx
                result.Add(AddGroup("RuinedGreekHousesAndStoas", 30, 6f, "big", "", 0f, elements));
                result.Add(AddGroup("CrumblingColumnsAndPorticoes", 40, 3f, "static", "", 0f, elements));
                result.Add(AddGroup("ClayAmphoraeAndMarketStalls", 45, 1.6f, "static", "", 0f, elements));
                result.Add(AddGroup("DarkFountainsAndWells", 7, 5.5f, "big", "", 0f, elements));
                result.Add(AddGroup("CypressAndTwistedOlives", 28, 3f, "clusters", "", 0f, elements));
                result.Add(AddGroup("StarEngravedVotiveStones", 26, 1.2f, "magic", "Earth", 0.2f, elements));
                result.Add(AddGroup("ShadowMotesAndMidnightMist", 30, 0.6f, "magic", "Wind", 0.15f, elements));
                result.Add(AddGroup("DarkVinesAndNightBlooms", 26, 1f, "magic", "Nature", 0.25f, elements));
                break;
            case 7: // Level9_Vineyard: Dionysus
                result.Add(AddGroup("GrapeVinesAndTrellises", 100, 2.4f, "clusters", "", 0f, elements));
                result.Add(AddGroup("OliveTreesAndCypress", 48, 3.2f, "clusters", "", 0f, elements));
                result.Add(AddGroup("StoneTerracesAndPressHouses", 18, 6f, "big", "", 0f, elements));
                result.Add(AddGroup("AmphoraeKraterAndStorageJars", 55, 1.3f, "static", "", 0f, elements));
                result.Add(AddGroup("TheaterMasksAndFestivalAltars", 22, 2f, "static", "", 0f, elements));
                result.Add(AddGroup("GrapeBasketsAndFallenBranches", 40, 1f, "static", "", 0f, elements));
                result.Add(AddGroup("GlowingGrapesAndEnchantedVines", 36, 0.9f, "magic", "Nature", 0.28f, elements));
                result.Add(AddGroup("PurpleConfettiAndWindBanners", 23, 0.7f, "magic", "Wind", 0.14f, elements));
                result.Add(AddGroup("CanalBankReedsAndWetSoil", 22, 0.8f, "shore", "", 0f, elements));
                break;
            case 8: // Level10_Colosseum: Eris
                result.Add(AddGroup("ArenaStoneSeatingAndSteps", 18, 6f, "big", "", 0f, elements));
                result.Add(AddGroup("BrokenDoricColumnsAndCapitals", 25, 3f, "static", "", 0f, elements));
                result.Add(AddGroup("ShatteredGodStatues", 10, 4f, "big", "", 0f, elements));
                result.Add(AddGroup("GreekShieldSpearAndHelmetDebris", 46, 1.1f, "static", "", 0f, elements));
                result.Add(AddGroup("OfferingBraziersAndStoneAltars", 16, 2f, "static", "", 0f, elements));
                result.Add(AddGroup("CrackedMarbleAndMosaicFragments", 48, 1f, "static", "", 0f, elements));
                result.Add(AddGroup("DiscordCrystalsAndBrokenStelae", 24, 0.9f, "magic", "Lightning", 0.18f, elements));
                result.Add(AddGroup("ScatteredVotiveRibbonsAndAsh", 24, 0.7f, "magic", "Wind", 0.16f, elements));
                break;
        }
        return result;
    }
}
