#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Non-destructive V4 upgrade for a V3 MainMenu and existing catalog.</summary>
public static class MythicHubV4EditorSetup
{
    static readonly Color Ink=new Color(.075f,.10f,.14f,1f);
    static readonly Color Gold=new Color(.91f,.73f,.44f,1f);
    static readonly Color Ivory=new Color(.97f,.94f,.86f,1f);
    static readonly Color Stone=new Color(.15f,.19f,.24f,1f);

    [MenuItem("Tools/Elemental Shifter/UI Hub/V4 - 1. Clean Shop and Upgrade Open MainMenu")]
    public static void UpgradeMenu()
    {
        if (Application.isPlaying || SceneManager.GetActiveScene().name != "MainMenu")
        { Debug.LogWarning("[UI V4] Exit Play Mode and open MainMenu first."); return; }
        MythicHubUI hub=UnityEngine.Object.FindFirstObjectByType<MythicHubUI>(FindObjectsInactive.Include);
        if(hub==null||hub.shopPanel==null||hub.codexPanel==null||hub.previewArtifactsTab==null||hub.shopArtifactsTab==null)
        { Debug.LogError("[UI V4] V3 MainMenu is required. Check previous V3 setup and scene references."); return; }
        Undo.RecordObject(hub,"Upgrade UI Hub V4");
        ShopLayout(hub);
        PreviewBall(hub);
        CodexControls(hub);
        EditorUtility.SetDirty(hub);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Selection.activeGameObject=hub.gameObject;
        Debug.Log("[UI V4] Shop layout, preview sprite, Codex search/filter saved in your existing MainMenu.");
    }
    static void ShopLayout(MythicHubUI hub)
    {
        if(hub.shopArtifactsTabButton!=null)
        {
            TMP_Text t=hub.shopArtifactsTabButton.GetComponentInChildren<TMP_Text>(true);
            if(t!=null)t.text="ARTIFACTS";
            Move(hub.shopArtifactsTabButton.GetComponent<RectTransform>(),new Vector2(.685f,.72f),new Vector2(.955f,.795f));
        }
        if(hub.shopCosmeticsTabButton!=null)
            Move(hub.shopCosmeticsTabButton.GetComponent<RectTransform>(),new Vector2(.395f,.72f),new Vector2(.665f,.795f));
        if(hub.shopBalance!=null)Move(hub.shopBalance.rectTransform,new Vector2(.51f,.80f),new Vector2(.91f,.88f));
        if(hub.tychePortrait!=null)Move(hub.tychePortrait.rectTransform,new Vector2(.04f,.21f),new Vector2(.325f,.79f));
        if(hub.tychePortraitHint!=null)Move(hub.tychePortraitHint.rectTransform,new Vector2(.085f,.41f),new Vector2(.285f,.60f));
        Move(hub.shopArtifactsTab.GetComponent<RectTransform>(),new Vector2(.36f,.135f),new Vector2(.97f,.71f));
        if(hub.shopCosmeticsTab!=null)
            Move(hub.shopCosmeticsTab.GetComponent<RectTransform>(),new Vector2(.36f,.135f),new Vector2(.97f,.71f));
        if(hub.tycheWheelViewButton!=null)
            Move(hub.tycheWheelViewButton.GetComponent<RectTransform>(),new Vector2(.035f,.88f),new Vector2(.49f,.985f));
        if(hub.tycheDirectViewButton!=null)
            Move(hub.tycheDirectViewButton.GetComponent<RectTransform>(),new Vector2(.51f,.88f),new Vector2(.965f,.985f));
        if(hub.wheelDisc!=null)
        {
            RectTransform r=hub.wheelDisc;
            Undo.RecordObject(r,"Fix Tyche Wheel Size");
            r.anchorMin=r.anchorMax=new Vector2(.27f,.505f);
            r.pivot=new Vector2(.5f,.5f);
            r.sizeDelta=new Vector2(360,360);
            r.anchoredPosition=Vector2.zero;
            Image im=r.GetComponent<Image>();if(im!=null)im.preserveAspect=true;
        }
        Transform pointer=hub.shopArtifactsTab.transform.Find("V2_WheelPointer");
        if(pointer!=null && pointer is RectTransform)
            Move((RectTransform)pointer,new Vector2(.24f,.81f),new Vector2(.30f,.895f));
        if(hub.wheelOddsText!=null)
        {
            Move(hub.wheelOddsText.rectTransform,new Vector2(.59f,.65f),new Vector2(.965f,.835f));
            hub.wheelOddsText.fontSize=18;
            hub.wheelOddsText.alignment=TextAlignmentOptions.TopLeft;
        }
        if(hub.wheelSpinCostText!=null)
        {
            Move(hub.wheelSpinCostText.rectTransform,new Vector2(.59f,.535f),new Vector2(.965f,.63f));
            hub.wheelSpinCostText.alignment=TextAlignmentOptions.Center;
            hub.wheelSpinCostText.fontSize=23;
        }
        if(hub.spinWheelButton!=null)
            Move(hub.spinWheelButton.GetComponent<RectTransform>(),new Vector2(.595f,.405f),new Vector2(.965f,.52f));
        if(hub.wheelResultText!=null)
        {
            Move(hub.wheelResultText.rectTransform,new Vector2(.59f,.10f),new Vector2(.975f,.39f));
            hub.wheelResultText.fontSize=20;
            hub.wheelResultText.alignment=TextAlignmentOptions.TopLeft;
            hub.wheelResultText.overflowMode=TextOverflowModes.Ellipsis;
        }
        if(hub.artifactWheelList!=null && hub.artifactWheelList.parent!=null)
            hub.artifactWheelList.parent.gameObject.SetActive(false);
        if(hub.tycheDirectPage!=null)
            Move(hub.tycheDirectPage.GetComponent<RectTransform>(),new Vector2(.01f,.015f),new Vector2(.99f,.865f));
    }
    static void PreviewBall(MythicHubUI hub)
    {
        if(hub.artifactBallPreview==null)return;
        Sprite ball=FindBallSprite();
        if(ball==null){Debug.LogWarning("[UI V4] V3_BallPreview.png not found. Import it into Assets/ElementalShifter/UI.");return;}
        Undo.RecordObject(hub.artifactBallPreview,"Fix Artifact Ball Sprite");
        hub.artifactBallPreview.sprite=ball;
        hub.artifactBallPreview.type=Image.Type.Simple;
        hub.artifactBallPreview.preserveAspect=true;
        hub.artifactBallPreview.color=Color.white;
        Move(hub.artifactBallPreview.rectTransform,new Vector2(.07f,.41f),new Vector2(.44f,.775f));
        if(hub.artifactBallStats!=null)
            Move(hub.artifactBallStats.rectTransform,new Vector2(.035f,.055f),new Vector2(.47f,.405f));
        if(hub.artifactSelectedDetails!=null)
            Move(hub.artifactSelectedDetails.rectTransform,new Vector2(.49f,.10f),new Vector2(.98f,.30f));
        if(hub.artifactLoadoutList!=null && hub.artifactLoadoutList.parent is RectTransform)
            Move((RectTransform)hub.artifactLoadoutList.parent,new Vector2(.49f,.31f),new Vector2(.98f,.675f));
        if(hub.catalog!=null)
        {
            Undo.RecordObject(hub.catalog,"Assign Artifact Ball Preview");
            hub.catalog.ballPreviewSprite=ball;
            EditorUtility.SetDirty(hub.catalog);
            AssetDatabase.SaveAssets();
        }
    }
    static Sprite FindBallSprite()
    {
        string path="Assets/ElementalShifter/UI/V3_BallPreview.png";
        if(AssetDatabase.LoadAssetAtPath<Texture2D>(path)==null)
        {
            string[] guids=AssetDatabase.FindAssets("V3_BallPreview t:Texture2D");
            if(guids.Length>0)path=AssetDatabase.GUIDToAssetPath(guids[0]);
        }
        TextureImporter importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if(importer==null)return null;
        if(importer.textureType!=TextureImporterType.Sprite || importer.spriteImportMode!=SpriteImportMode.Single)
        {
            importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static void CodexControls(MythicHubUI hub)
    {
        RectTransform codexRoot=hub.codexPanel.GetComponent<RectTransform>();
        if(hub.codexList!=null && hub.codexList.parent is RectTransform)
            Move((RectTransform)hub.codexList.parent,new Vector2(.11f,.14f),new Vector2(.89f,.655f));
        hub.codexSearchInput=CreateInput(codexRoot,"V4_CodexSearch",new Vector2(.11f,.665f),new Vector2(.635f,.752f));
        hub.codexFilterButton=CreateButton(codexRoot,"V4_CodexFilter",new Vector2(.65f,.665f),new Vector2(.89f,.752f));
        hub.codexFilterText=hub.codexFilterButton.GetComponentInChildren<TMP_Text>(true);
        hub.codexFilterText.text="FILTER: ALL  ▸";
    }
    static TMP_InputField CreateInput(Transform parent,string name,Vector2 min,Vector2 max)
    {
        RectTransform r=EnsureRect(parent,name,min,max);
        Image bg=r.GetComponent<Image>()??r.gameObject.AddComponent<Image>(); bg.color=Stone;
        TMP_InputField field=r.GetComponent<TMP_InputField>()??r.gameObject.AddComponent<TMP_InputField>();
        RectTransform viewport=EnsureRect(r,"Viewport",new Vector2(.04f,.02f),new Vector2(.96f,.98f));
        if(viewport.GetComponent<RectMask2D>()==null)viewport.gameObject.AddComponent<RectMask2D>();
        TextMeshProUGUI text=EnsureLabel(viewport,"Text","",22,Ivory);
        TextMeshProUGUI placeholder=EnsureLabel(viewport,"Placeholder","SEARCH CODEX ...",21,Gold);
        placeholder.fontStyle=FontStyles.Italic;
        field.targetGraphic=bg;field.textViewport=viewport;field.textComponent=text;field.placeholder=placeholder;
        field.lineType=TMP_InputField.LineType.SingleLine;
        return field;
    }
    static Button CreateButton(Transform parent,string name,Vector2 min,Vector2 max)
    {
        RectTransform r=EnsureRect(parent,name,min,max);
        Image bg=r.GetComponent<Image>()??r.gameObject.AddComponent<Image>();bg.color=Stone;
        Button b=r.GetComponent<Button>()??r.gameObject.AddComponent<Button>();
        EnsureLabel(r,"Caption","FILTER: ALL  ▸",21,Ivory).alignment=TextAlignmentOptions.Center;
        return b;
    }
    static TextMeshProUGUI EnsureLabel(Transform parent,string name,string text,int size,Color color)
    {
        RectTransform r=EnsureRect(parent,name,Vector2.zero,Vector2.one);
        var label=r.GetComponent<TextMeshProUGUI>()??r.gameObject.AddComponent<TextMeshProUGUI>();
        label.text=text;label.fontSize=size;label.color=color;label.textWrappingMode=TextWrappingModes.Normal;
        label.alignment=TextAlignmentOptions.MidlineLeft;label.raycastTarget=false;
        return label;
    }
    static RectTransform EnsureRect(Transform parent,string name,Vector2 min,Vector2 max)
    {
        Transform existing=parent.Find(name);
        RectTransform r=existing!=null?existing.GetComponent<RectTransform>():null;
        if(r==null)
        {
            var go=new GameObject(name,typeof(RectTransform));
            go.transform.SetParent(parent,false);
            r=(RectTransform)go.transform;
            Undo.RegisterCreatedObjectUndo(go,"Add UI Hub V4");
        }
        Move(r,min,max);return r;
    }
    static void Move(RectTransform r,Vector2 min,Vector2 max)
    {
        if(r==null)return;
        Undo.RecordObject(r,"Reposition UI V4");
        r.anchorMin=min;r.anchorMax=max;
        r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/V4 - 2. Add More Themis Laws To Catalog")]
    public static void AddThemisRules()
    {
        MythicHubCatalog catalog=FindCatalog();
        if(catalog==null){Debug.LogError("[THEMIS] Mythic Hub Catalog not found.");return;}
        Undo.RecordObject(catalog,"Expand Themis Challenges");
        int added=0;
        if(catalog.levels!=null)
            foreach(var level in catalog.levels)
            {
                if(level==null)continue;
                if(level.rules==null)level.rules=new List<ThemisRuleDefinition>();
                added+=AddRule(level,"coins-5","Charon's Offering","Collect at least five obols during the trial.",ThemisRuleKind.CollectMinimumObols,5,10,0);
                added+=AddRule(level,"shift-5","The Measured Vessel","Complete the trial with no more than five transformations.",ThemisRuleKind.MaximumTransformations,5,12,3);
                added+=AddRule(level,"voids-2","The Hunter's Tally","Defeat at least two elemental Voids.",ThemisRuleKind.MinimumVoidsDefeated,2,10,2);
                added+=AddRule(level,"preserve-sources","Keeper of Balance","Finish with no elemental sources completely depleted.",ThemisRuleKind.MaximumSourcesDepleted,0,14,4);
                int time=level.number==10?340:300;
                var timed=new ThemisRuleDefinition {id="swift-judgment",title="Swift Judgment",description="Finish the trial in "+time+" seconds or less.",kind=ThemisRuleKind.FinishUnderSeconds,timeLimitSeconds=time,bonusObols=15,failurePenaltyObols=4};
                if(!level.rules.Exists(r=>r!=null&&r.id==timed.id)){level.rules.Add(timed);added++;}
            }
        EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
        Selection.activeObject=catalog;
        Debug.Log("[THEMIS] Added "+added+" new, trackable challenges. Existing rules were preserved.");
    }
    static int AddRule(MythicLevelDefinition level,string id,string title,string desc,ThemisRuleKind kind,int target,int reward,int penalty)
    {
        if(level.rules.Exists(r=>r!=null&&r.id==id))return 0;
        level.rules.Add(new ThemisRuleDefinition {id=id,title=title,description=desc,kind=kind,targetCount=target,
            bonusObols=reward,failurePenaltyObols=penalty});
        return 1;
    }
    static MythicHubCatalog FindCatalog()
    {
        foreach(var guid in AssetDatabase.FindAssets("t:MythicHubCatalog"))
        {
            var c=AssetDatabase.LoadAssetAtPath<MythicHubCatalog>(AssetDatabase.GUIDToAssetPath(guid));
            if(c!=null)return c;
        }
        return null;
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/V4 - 4. Create Bronze Obol Prefab")]
    public static void CreateObolPrefab()
    {
        GameObject prefab=EnsureObolPrefab();
        if(prefab!=null){Selection.activeObject=prefab;Debug.Log("[OBOLS] Ready: "+AssetDatabase.GetAssetPath(prefab));}
    }
    static GameObject EnsureObolPrefab()
    {
        foreach(string guid in AssetDatabase.FindAssets("ObolPickup t:Prefab"))
        {
            GameObject existing=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if(existing!=null && existing.GetComponentInChildren<MythicObolPickup>(true)!=null)return existing;
        }
        EnsureFolder("Assets/ElementalShifter");
        EnsureFolder("Assets/ElementalShifter/Prefabs");
        string path="Assets/ElementalShifter/Prefabs/ObolPickup.prefab";
        if(AssetDatabase.LoadAssetAtPath<GameObject>(path)!=null)
        {Debug.LogWarning("[OBOLS] Path already occupied by a prefab without MythicObolPickup: "+path);return null;}
        GameObject obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name="ObolPickup";
        obj.transform.localScale=new Vector3(.65f,.095f,.65f);
        Collider col=obj.GetComponent<Collider>();if(col!=null)col.isTrigger=true;
        Rigidbody rb=obj.AddComponent<Rigidbody>();rb.useGravity=false;rb.isKinematic=true;
        MythicObolPickup pickup=obj.AddComponent<MythicObolPickup>();pickup.value=2;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader==null)shader=Shader.Find("Standard");
        if(shader!=null)
        {
            Material bronze=new Material(shader){name="ObolBronzeMat"};
            Color tint=new Color(.83f,.57f,.24f,1);
            if(bronze.HasProperty("_BaseColor"))bronze.SetColor("_BaseColor",tint);
            if(bronze.HasProperty("_Color"))bronze.SetColor("_Color",tint);
            if(bronze.HasProperty("_Metallic"))bronze.SetFloat("_Metallic",.65f);
            string materialPath="Assets/ElementalShifter/Prefabs/ObolBronzeMat.mat";
            if(AssetDatabase.LoadAssetAtPath<Material>(materialPath)==null)AssetDatabase.CreateAsset(bronze,materialPath);
            else UnityEngine.Object.DestroyImmediate(bronze);
            Material mat=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            obj.GetComponent<MeshRenderer>().sharedMaterial=mat;
        }
        GameObject saved=PrefabUtility.SaveAsPrefabAsset(obj,path);
        UnityEngine.Object.DestroyImmediate(obj);
        AssetDatabase.SaveAssets();
        return saved;
    }
    static void EnsureFolder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        int slash=path.LastIndexOf('/');
        if(slash<0)return;
        string parent=path.Substring(0,slash);
        if(!AssetDatabase.IsValidFolder(parent))EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent,path.Substring(slash+1));
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/V4 - 3. Add Obol Spawner To Open Level")]
    public static void SetupObols()
    {
        if(Application.isPlaying || !SceneManager.GetActiveScene().name.StartsWith("Level",StringComparison.OrdinalIgnoreCase))
        {Debug.LogWarning("[OBOLS] Exit Play Mode and open a level scene.");return;}
        GameObject root=GameObject.Find("ObolSpawnSystem");
        if(root==null){root=new GameObject("ObolSpawnSystem");Undo.RegisterCreatedObjectUndo(root,"Create Obol Spawn System");}
        MythicObolScatter scatter=root.GetComponent<MythicObolScatter>()??Undo.AddComponent<MythicObolScatter>(root);
        Undo.RecordObject(scatter,"Configure Obol Spawner");
        if(scatter.terrain==null)scatter.terrain=Terrain.activeTerrain;
        if(scatter.playerSpawn==null){var player=GameObject.Find("Player");if(player!=null)scatter.playerSpawn=player.transform;}
        if(scatter.protectedGodStatue==null){var statue=GameObject.Find("GreekStatue");if(statue!=null)scatter.protectedGodStatue=statue.transform;}
        if(scatter.obolPrefab==null)scatter.obolPrefab=EnsureObolPrefab();
        if(root.GetComponent<MythicObolHUD>()==null)Undo.AddComponent<MythicObolHUD>(root);
        EditorUtility.SetDirty(scatter);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject=root;
        if(scatter.obolPrefab==null)Debug.LogWarning("[OBOLS] Create the ObolPickup prefab via UI Hub > 5 - Create Test Obol Pickup Prefab, then assign it to ObolSpawnSystem.");
        else Debug.Log("[OBOLS] ObolSpawnSystem ready. Use its component 3-dot menu: GENERATE: Place Obols (Edit Mode). Save the level afterward.");
    }
}
#endif
