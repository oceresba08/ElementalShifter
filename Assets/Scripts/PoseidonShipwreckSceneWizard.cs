//if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Editor helper; does not touch other levels or existing profiles.</summary>
public static class PoseidonShipwreckSceneWizard
{
    private const string Root = "Assets/GreekWorldProfiles/Poseidon";
    private const string ProfilePath = Root + "/Poseidon_Shipwreck_Profile.asset";

    [MenuItem("Tools/Elemental Shifter/Poseidon/1 - Create Shipwreck Profile")]
    public static void CreateProfile()
    {
        if (!AssetDatabase.IsValidFolder("Assets/GreekWorldProfiles"))
            AssetDatabase.CreateFolder("Assets", "GreekWorldProfiles");
        if (!AssetDatabase.IsValidFolder(Root))
            AssetDatabase.CreateFolder("Assets/GreekWorldProfiles", "Poseidon");
        PoseidonShipwreckProfile profile = AssetDatabase.LoadAssetAtPath<PoseidonShipwreckProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<PoseidonShipwreckProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[POSEIDON] Created shipwreck profile with empty prefab slots: " + ProfilePath);
        }
        else Debug.Log("[POSEIDON] Existing profile preserved: " + ProfilePath);
        Selection.activeObject = profile;
        EditorGUIUtility.PingObject(profile);
    }

    [MenuItem("Tools/Elemental Shifter/Poseidon/2 - Set Up Open Island Scene")]
    public static void SetupIsland()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.name.ToLowerInvariant().Contains("island"))
        {
            Debug.LogWarning("[POSEIDON] Open Level3_Island first. No objects created in " + scene.name);
            return;
        }
        CreateProfile();
        PoseidonShipwreckProfile profile = AssetDatabase.LoadAssetAtPath<PoseidonShipwreckProfile>(ProfilePath);
        UniversalWaterBody ocean = null;
        foreach (UniversalWaterBody water in Object.FindObjectsByType<UniversalWaterBody>(FindObjectsSortMode.None))
        {
            if (water != null && water.gameObject.scene == scene &&
                water.shape == UniversalWaterBody.WaterShape.Ocean)
            { ocean = water; break; }
        }
        GameObject wreckRoot = GameObject.Find("PoseidonShipwreckSystem");
        if (wreckRoot == null)
        {
            wreckRoot = new GameObject("PoseidonShipwreckSystem");
            Undo.RegisterCreatedObjectUndo(wreckRoot, "Create Poseidon Shipwreck System");
        }
        PoseidonShipwreckSpawner spawner = wreckRoot.GetComponent<PoseidonShipwreckSpawner>();
        if (spawner == null) spawner = Undo.AddComponent<PoseidonShipwreckSpawner>(wreckRoot);
        Undo.RecordObject(spawner, "Assign Poseidon Wreckage Profile");
        if (spawner.profile == null) spawner.profile = profile;
        if (spawner.ocean == null) spawner.ocean = ocean;
        if (spawner.islandTerrain == null) spawner.islandTerrain = Object.FindFirstObjectByType<Terrain>();
        if (spawner.playerSpawn == null)
        {
            PlayerElements player = Object.FindFirstObjectByType<PlayerElements>();
            if (player != null) spawner.playerSpawn = player.transform;
        }
        GameObject surfRoot = GameObject.Find("BeachSurfZones");
        if (surfRoot == null)
        {
            surfRoot = new GameObject("BeachSurfZones");
            Undo.RegisterCreatedObjectUndo(surfRoot, "Create Beach Surf Zones");
        }
        Transform zone = surfRoot.transform.Find("BeachSurf_01");
        if (zone == null)
        {
            GameObject go = new GameObject("BeachSurf_01");
            Undo.RegisterCreatedObjectUndo(go, "Create Beach Surf Zone");
            go.transform.SetParent(surfRoot.transform, false);
            if (ocean != null) go.transform.position = ocean.transform.position;
            zone = go.transform;
        }
        PoseidonBeachSurfZone surf = zone.GetComponent<PoseidonBeachSurfZone>();
        if (surf == null) surf = Undo.AddComponent<PoseidonBeachSurfZone>(zone.gameObject);
        Undo.RecordObject(surf, "Assign Poseidon Ocean To Surf Zone");
        if (surf.ocean == null) surf.ocean = ocean;
        if (surf.oceanGameplay == null && ocean != null)
            surf.oceanGameplay = ocean.GetComponent<UniversalWaterGameplay>();
        EditorUtility.SetDirty(spawner);
        EditorUtility.SetDirty(surf);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeObject = wreckRoot;
        Debug.Log("[POSEIDON] Created or reused ShipwreckSystem and BeachSurf_01. " +
                  "MOVE ShipwreckSystem to the wreck site and BeachSurf_01 onto the BEACH. " +
                  "Rotate surf's +Z arrow toward land. Assign prefab assets and a foam material.");
        if (ocean == null)
            Debug.LogWarning("[POSEIDON] No UniversalWaterBody with Shape=Ocean found. Create one and assign it to both components.");
    }
}
//endif
