using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Creates an independent Athena tile decoration profile and wires it to Level7.</summary>
public static class AthenaTileDecorSetupMenu
{
    private const string Folder = "Assets/GreekWorldProfiles/AthenaTiles";
    private const string AssetPath = Folder + "/Athena_Tile_Decor_Profile.asset";

    [MenuItem("Tools/Elemental Shifter/Athena Tile Decor/1 - Create Athena Tile Profile")]
    public static void CreateProfile()
    {
        EnsureFolders();
        AthenaTileDecorProfile profile = AssetDatabase.LoadAssetAtPath<AthenaTileDecorProfile>(AssetPath);
        if (profile == null)
        {
            if (AssetDatabase.LoadMainAssetAtPath(AssetPath) != null)
            {
                Debug.LogError("[ATHENA DECOR] A different asset already exists at " + AssetPath);
                return;
            }
            profile = ScriptableObject.CreateInstance<AthenaTileDecorProfile>();
            profile.AddAthenaGreekGroups();
            AssetDatabase.CreateAsset(profile, AssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        else if (profile.groups == null || profile.groups.Count == 0)
        {
            profile.AddAthenaGreekGroups();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }
        Selection.activeObject = profile;
        EditorGUIUtility.PingObject(profile);
        Debug.Log("[ATHENA DECOR] Profile ready: " + AssetPath + ". All groups disabled until prefabs are assigned.");
    }

    [MenuItem("Tools/Elemental Shifter/Athena Tile Decor/2 - Configure Open Labyrinth Scene")]
    public static void ConfigureOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ATHENA DECOR] Exit Play Mode first.");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "Level7_Labyrinth")
        {
            EditorUtility.DisplayDialog("Athena Tile Decor", "Open Level7_Labyrinth before running this setup.", "OK");
            return;
        }
        AthenaTileDecorProfile profile = AssetDatabase.LoadAssetAtPath<AthenaTileDecorProfile>(AssetPath);
        if (profile == null)
        {
            CreateProfile();
            profile = AssetDatabase.LoadAssetAtPath<AthenaTileDecorProfile>(AssetPath);
            if (profile == null) return;
        }
        GameObject systems = FindNamed(scene, "Systems");
        if (systems == null)
        {
            systems = new GameObject("Systems");
            Undo.RegisterCreatedObjectUndo(systems, "Create Athena Systems");
        }
        GameObject spawnerObject = FindNamed(scene, "AthenaTileDecorSystem");
        if (spawnerObject == null)
        {
            spawnerObject = new GameObject("AthenaTileDecorSystem");
            Undo.RegisterCreatedObjectUndo(spawnerObject, "Create Athena Tile Decor System");
            Undo.SetTransformParent(spawnerObject.transform, systems.transform, "Parent Athena Tile Decor System");
        }
        AthenaTileDecorSpawner spawner = spawnerObject.GetComponent<AthenaTileDecorSpawner>();
        if (spawner == null) spawner = Undo.AddComponent<AthenaTileDecorSpawner>(spawnerObject);
        Undo.RecordObject(spawner, "Assign Athena tile decor profile");
        spawner.profile = profile;
        if (spawner.tileManager == null) spawner.tileManager = FindInScene<AthenaTileManager>(scene);
        spawner.generateOnStart = true;
        EditorUtility.SetDirty(spawner);

        // A generic terrain/PhysicsGround decorator is not appropriate for moving Athena tiles.
        UniversalDecorGenerator oldDecor = FindInScene<UniversalDecorGenerator>(scene);
        if (oldDecor != null && oldDecor.enabled)
        {
            Undo.RecordObject(oldDecor, "Disable generic decor on Athena");
            oldDecor.enabled = false;
            EditorUtility.SetDirty(oldDecor);
        }
        // Preserve any scene objects; only disable an unused terrain-based pond spawner.
        UniversalRandomPondSpawner oldPonds = FindInScene<UniversalRandomPondSpawner>(scene);
        if (oldPonds != null && oldPonds.enabled)
        {
            Undo.RecordObject(oldPonds, "Disable random terrain ponds on Athena");
            oldPonds.enabled = false;
            EditorUtility.SetDirty(oldPonds);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = spawnerObject;
        Debug.Log("[ATHENA DECOR] Ready. AthenaTileDecorSystem is assigned. Generic decor and terrain pond spawner are disabled (not deleted). Your existing AthenaGeneratedSurfaceSpawner remains unchanged.", spawnerObject);
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (T component in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (component != null && component.gameObject.scene == scene) return component;
        return null;
    }

    private static GameObject FindNamed(Scene scene, string target)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == target) return child.gameObject;
        return null;
    }

    private static void EnsureFolders()
    {
        EnsureFolder("Assets", "GreekWorldProfiles");
        EnsureFolder("Assets/GreekWorldProfiles", "AthenaTiles");
    }
    private static void EnsureFolder(string parent, string folder)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + folder))
            AssetDatabase.CreateFolder(parent, folder);
    }
}
