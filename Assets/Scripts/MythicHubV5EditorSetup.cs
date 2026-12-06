#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Non-destructive upgrades for the existing V4 MainMenu and level scenes.</summary>
public static class MythicHubV5EditorSetup
{
    static readonly Color Dark = new Color(.14f,.18f,.22f,1f);
    static readonly Color Gold = new Color(.88f,.72f,.43f,1f);
    static readonly Color Pale = new Color(.95f,.92f,.82f,1f);

    [MenuItem("Tools/Elemental Shifter/UI Hub/V5 - 1. Fix Tyche's Wheel In Open MainMenu")]
    public static void FixWheel()
    {
        if (Application.isPlaying || SceneManager.GetActiveScene().name != "MainMenu")
        { Debug.LogWarning("[V5] Exit Play Mode and open the MainMenu scene."); return; }
        MythicHubUI hub = Object.FindFirstObjectByType<MythicHubUI>(FindObjectsInactive.Include);
        if (hub == null || hub.shopArtifactsTab == null || hub.wheelDisc == null)
        { Debug.LogError("[V5] The V4 MainMenu with MythicHubUI and WheelDisc must exist."); return; }
        Undo.RecordObject(hub, "Wire V5 Wheel Controls");
        var root = hub.shopArtifactsTab.transform;
        var disc = hub.wheelDisc;
        // Previous upgrades sometimes left the disc nested under a stretched
        // container, making its anchors appear in the wrong part of the screen.
        if (disc.parent != root) Undo.SetTransformParent(disc, root, "Place Wheel Under Shop Tab");
        Undo.RecordObject(disc, "Resize Featured Wheel");
        disc.anchorMin = disc.anchorMax = new Vector2(.26f,.46f);
        disc.pivot = new Vector2(.5f,.5f);
        disc.sizeDelta = new Vector2(360,360);
        disc.anchoredPosition = Vector2.zero;
        var image = disc.GetComponent<Image>();
        if (image != null) { image.preserveAspect = true; image.raycastTarget = true; }
        MythicWheelSliceInspector inspect = disc.GetComponent<MythicWheelSliceInspector>();
        if (inspect == null) inspect = Undo.AddComponent<MythicWheelSliceInspector>(disc.gameObject);
        inspect.hub = hub;
        hub.wheelSliceInspector = inspect;
        // The two navigation buttons remain across the top of the artifact area.
        Move(hub.tycheWheelViewButton, new Vector2(.035f,.89f),new Vector2(.49f,.985f));
        Move(hub.tycheDirectViewButton,new Vector2(.51f,.89f),new Vector2(.965f,.985f));
        Move(hub.wheelOddsText,new Vector2(.55f,.785f),new Vector2(.975f,.88f));
        Move(hub.wheelSpinCostText,new Vector2(.55f,.455f),new Vector2(.975f,.53f));
        Move(hub.spinWheelButton,new Vector2(.55f,.34f),new Vector2(.975f,.445f));
        Move(hub.wheelResultText,new Vector2(.55f,.03f),new Vector2(.975f,.185f));
        if (hub.wheelOddsText != null) { hub.wheelOddsText.fontSize = 19; hub.wheelOddsText.alignment = TextAlignmentOptions.TopLeft; }
        if (hub.wheelResultText != null) { hub.wheelResultText.fontSize = 20; hub.wheelResultText.alignment = TextAlignmentOptions.TopLeft; }
        Transform pointer = root.Find("V2_WheelPointer");
        if (pointer is RectTransform p)
        {
            Undo.RecordObject(p, "Align Wheel Pointer");
            p.anchorMin = p.anchorMax = new Vector2(.26f,.90f);
            p.pivot = new Vector2(.5f,.5f);
            p.sizeDelta = new Vector2(52,45);
            p.anchoredPosition = Vector2.zero;
            foreach (Graphic g in p.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        }
        hub.wheelSelectionInfo = EnsureText(root,"V5_FeaturedArtifactDetails",
            new Vector2(.55f,.55f),new Vector2(.975f,.775f),19,
            "CLICK ANY WHEEL WEDGE\nSee its god, collection, effect, and possible stats.");
        var refresh = EnsureButton(root,"V5_RefreshWheel",
            new Vector2(.55f,.205f),new Vector2(.975f,.32f),"REFRESH WHEEL");
        hub.wheelRefreshButton = refresh;
        hub.wheelRefreshLabel = refresh.GetComponentInChildren<TMP_Text>(true);
        if (hub.artifactWheelList != null && hub.artifactWheelList.parent != null)
            hub.artifactWheelList.parent.gameObject.SetActive(false);
        EditorUtility.SetDirty(hub);
        EditorUtility.SetDirty(inspect);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("[V5] Wheel is interactive and has separate preview / spin / paid-refresh controls.");
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/V5 - 2. Generate Ground Obols Now")]
    public static void GenerateGroundObols()
    {
        if (Application.isPlaying) { Debug.LogWarning("[OBOLS] Exit Play Mode first."); return; }
        var scatter = Object.FindFirstObjectByType<MythicObolScatter>();
        if (scatter == null) { Debug.LogError("[OBOLS] No ObolSpawnSystem found. Run V4 - 3. Add Obol Spawner To Open Level first."); return; }
        scatter.GenerateInEditor();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[OBOLS] Expand ObolSpawnSystem > _PlacedObols_Editor to see placed coins. Save scene.");
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/V5 - 3. Set Up Athena Tile Obols")]
    public static void SetupAthenaObols()
    {
        if (Application.isPlaying || !SceneManager.GetActiveScene().name.Contains("Labyrinth"))
        { Debug.LogWarning("[ATHENA OBOLS] Exit Play Mode and open Level7_Labyrinth first."); return; }
        var existing = Object.FindFirstObjectByType<MythicAthenaTileObolSpawner>(FindObjectsInactive.Include);
        if (existing == null)
        {
            var root = new GameObject("AthenaObolSystem");
            Undo.RegisterCreatedObjectUndo(root,"Add Athena Obol System");
            existing = Undo.AddComponent<MythicAthenaTileObolSpawner>(root);
        }
        if (existing.obolPrefab == null)
        {
            foreach (string guid in AssetDatabase.FindAssets("ObolPickup t:Prefab"))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (go != null && go.GetComponentInChildren<MythicObolPickup>(true) != null)
                { existing.obolPrefab = go; break; }
            }
        }
        if (existing.obolPrefab == null)
            Debug.LogWarning("[ATHENA OBOLS] Create the ObolPickup prefab via the V4 menu, then drag it into AthenaObolSystem.");
        if (Object.FindFirstObjectByType<MythicHubRunTracker>() == null)
            Debug.LogWarning("[ATHENA OBOLS] No MythicHubRunTracker found. Add it so coins credit obols.");
        EditorUtility.SetDirty(existing);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = existing.gameObject;
        Debug.Log("[ATHENA OBOLS] Ready. Press Play: coins spawn on safe moving tiles and follow their parents.");
    }

    static void Move(Component c,Vector2 min,Vector2 max)
    {
        if (c == null) return;
        var r = c.GetComponent<RectTransform>();
        if (r == null) return;
        Undo.RecordObject(r,"Position Wheel UI");
        r.anchorMin=min;r.anchorMax=max;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
    }
    static RectTransform Rect(Transform parent,string name,Vector2 min,Vector2 max)
    {
        Transform found=parent.Find(name);
        RectTransform r=found == null ? null : found.GetComponent<RectTransform>();
        if (r == null)
        {
            GameObject go=new GameObject(name,typeof(RectTransform));
            go.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(go,"Create V5 UI");
            r=(RectTransform)go.transform;
        }
        r.anchorMin=min;r.anchorMax=max;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
        return r;
    }
    static TextMeshProUGUI EnsureText(Transform parent,string name,Vector2 min,Vector2 max,int font,string content)
    {
        RectTransform r=Rect(parent,name,min,max);
        TextMeshProUGUI t=r.GetComponent<TextMeshProUGUI>();
        if(t==null)t=Undo.AddComponent<TextMeshProUGUI>(r.gameObject);
        t.text=content;t.fontSize=font;t.color=Pale;
        t.textWrappingMode=TextWrappingModes.Normal;
        t.alignment=TextAlignmentOptions.TopLeft;t.raycastTarget=false;
        return t;
    }
    static Button EnsureButton(Transform parent,string name,Vector2 min,Vector2 max,string text)
    {
        RectTransform r=Rect(parent,name,min,max);
        Image bg=r.GetComponent<Image>();if(bg==null)bg=Undo.AddComponent<Image>(r.gameObject);
        bg.color=Dark;bg.raycastTarget=true;
        Button b=r.GetComponent<Button>();if(b==null)b=Undo.AddComponent<Button>(r.gameObject);
        TextMeshProUGUI label=EnsureText(r,"Caption",Vector2.zero,Vector2.one,22,text);
        label.alignment=TextAlignmentOptions.Center;label.color=Gold;
        return b;
    }
}
#endif
