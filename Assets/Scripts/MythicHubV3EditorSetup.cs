#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Safe in-place upgrade. Does not reconstruct V1/V2 UI or modify saves.</summary>
public static class MythicHubV3EditorSetup
{
    static readonly Color Stone = new Color(.105f,.14f,.18f,1f);
    static readonly Color Gold = new Color(.89f,.7f,.39f,1f);
    static readonly Color Ink = new Color(.055f,.08f,.11f,.97f);
    static readonly Color Ivory = new Color(.96f,.92f,.84f,1f);
    [MenuItem("Tools/Elemental Shifter/UI Hub/V3 - 1. Balance Tyche and Populate Sets")]
    static void ConfigureCatalog()
    {
        string[] guids = AssetDatabase.FindAssets("t:MythicHubCatalog");
        if (guids.Length == 0) { Debug.LogError("[UI V3] Create your V1 catalog first."); return; }
        var catalog=AssetDatabase.LoadAssetAtPath<MythicHubCatalog>(AssetDatabase.GUIDToAssetPath(guids[0]));
        if(catalog==null)return;
        Undo.RecordObject(catalog,"Configure Tyche V3");
        if(catalog.artifactSpinCost==35)catalog.artifactSpinCost=30;
        catalog.artifactDirectPrice=115;
        catalog.marketOfferCount=4;
        catalog.firstRefreshCost=8;
        catalog.refreshCostIncrease=7;
        catalog.maxRefreshCost=100;
        if(catalog.artifactSetBonuses==null)catalog.artifactSetBonuses=new List<MythicArtifactSetBonusDefinition>();
        AddSet(catalog,"DEMETER",MythicArtifactStat.MaxHP,.20f,"Harvest's Blessing: +20% HP.");
        AddSet(catalog,"ZEUS",MythicArtifactStat.JumpStrength,.18f,"Sky Sovereign: +18% jump.");
        AddSet(catalog,"POSEIDON",MythicArtifactStat.MovementSpeed,.15f,"Tidecaller: +15% move speed.");
        AddSet(catalog,"HADES",MythicArtifactStat.Attack,.17f,"Underworld's Toll: +17% ATK.");
        AddSet(catalog,"ARTEMIS",MythicArtifactStat.MovementSpeed,.17f,"Moon Hunt: +17% move speed.");
        AddSet(catalog,"APOLLO",MythicArtifactStat.UltimateDamage,.18f,"Radiant Hymn: +18% ultimate damage.");
        AddSet(catalog,"ATHENA",MythicArtifactStat.MaxHP,.23f,"Aegis Protection: +23% HP.");
        AddSet(catalog,"NYX",MythicArtifactStat.JumpStrength,.20f,"Nightfall Step: +20% jump.");
        AddSet(catalog,"DIONYSUS",MythicArtifactStat.SkillDamage,.17f,"Revelry's Gift: +17% skill damage.");
        AddSet(catalog,"ERIS",MythicArtifactStat.HeavyCharge,.23f,"Discordant Impact: +23% charge damage.");
        string spritePath="Assets/ElementalShifter/UI/V3_BallPreview.png";
        var importer=AssetImporter.GetAtPath(spritePath) as TextureImporter;
        if(importer!=null && importer.textureType!=TextureImporterType.Sprite)
        { importer.textureType=TextureImporterType.Sprite; importer.SaveAndReimport(); }
        var ball=AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if(catalog.ballPreviewSprite==null)catalog.ballPreviewSprite=ball;
        EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
        Selection.activeObject=catalog;
        Debug.Log("[UI V3] Catalog configured. V2 owned items and progress are retained.");
    }
    static Sprite EnsureSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        { importer.textureType = TextureImporterType.Sprite; importer.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static void AddSet(MythicHubCatalog catalog,string god,MythicArtifactStat type,float value,string desc)
    {
        if(catalog.FindSetBonus(god)!=null)return;
        catalog.artifactSetBonuses.Add(new MythicArtifactSetBonusDefinition {
            godName=god,stat=type,bonus=value,description=desc });
    }
    [MenuItem("Tools/Elemental Shifter/UI Hub/V3 - 2. Upgrade Open MainMenu (Keep Scene)")]
    static void UpgradeMenu()
    {
        if(Application.isPlaying){Debug.LogWarning("[UI V3] Exit Play Mode first.");return;}
        Scene scene=SceneManager.GetActiveScene();
        if(scene.name!="MainMenu") { Debug.LogWarning("[UI V3] Open MainMenu first.");return;}
        var hub=UnityEngine.Object.FindFirstObjectByType<MythicHubUI>(FindObjectsInactive.Include);
        if(hub==null||hub.previewArtifactsTab==null||hub.shopArtifactsTab==null)
        {Debug.LogError("[UI V3] Need the existing V2 MainMenu first. Check it is compiled and upgraded.");return;}
        Undo.RecordObject(hub,"Upgrade Mythic Hub V3");
        SetupLoadout(hub);
        SetupShop(hub);
        SetupCodex(hub);
        EditorUtility.SetDirty(hub);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject=hub.gameObject;
        Debug.Log("[UI V3] Added 5 circular artifact slots, filtered inventory, Tyche direct market, and artifact codex.");
    }
    static void SetupLoadout(MythicHubUI hub)
    {
        Transform root=hub.previewArtifactsTab.transform;
        if(hub.artifactCircleSlots==null||hub.artifactCircleSlots.Length!=5)hub.artifactCircleSlots=new Button[5];
        if(hub.loadoutSummary!=null)Move(hub.loadoutSummary.rectTransform,new Vector2(.03f,.93f),new Vector2(.98f,1f));
        for(int i=0;i<5;i++)
        {
            float x=.02f+i*.19f;
            var image=Image(root,"V3_ArtifactSlot_"+(i+1),new Vector2(x,.79f),new Vector2(x+.16f,.925f),Stone);
            var sprite=EnsureSprite("Assets/ElementalShifter/UI/V3_CircleSlot.png");
            if(sprite!=null)image.sprite=sprite;
            var button=image.GetComponent<Button>()??image.gameObject.AddComponent<Button>();
            hub.artifactCircleSlots[i]=button;
            var text=Label(image.transform,"SlotCaption",(i+1)+"\nEMPTY",18,Vector2.zero,Vector2.one,Ivory);
            text.alignment=TextAlignmentOptions.Center;
        }
        hub.artifactFilterButton=Button(root,"V3_GodFilter","FILTER GOD  ▸",new Vector2(.49f,.69f),new Vector2(.98f,.785f));
        hub.artifactFilterLabel=hub.artifactFilterButton.GetComponentInChildren<TMP_Text>();
        hub.artifactBallPreview=Image(root,"V3_BallPreview",new Vector2(.10f,.47f),new Vector2(.38f,.77f),Color.white);
        var ballSprite=hub.catalog!=null?hub.catalog.ballPreviewSprite:null;
        if(ballSprite==null)ballSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ElementalShifter/UI/V3_BallPreview.png");
        if(ballSprite!=null)hub.artifactBallPreview.sprite=ballSprite;
        hub.artifactBallStats=Label(root,"V3_BallStats","HP   100\nATK   17",17,new Vector2(.035f,.02f),new Vector2(.46f,.455f),Ivory);
        if(hub.artifactLoadoutList!=null && hub.artifactLoadoutList.parent is RectTransform)
            Move((RectTransform)hub.artifactLoadoutList.parent,new Vector2(.49f,.28f),new Vector2(.98f,.685f));
        hub.artifactSelectedDetails=Label(root,"V3_SelectedStats","Select a relic to inspect stats.",16,
            new Vector2(.49f,.01f),new Vector2(.98f,.26f),Gold);
        if(hub.previewVisitShopButton!=null)
            Move(hub.previewVisitShopButton.GetComponent<RectTransform>(),new Vector2(.49f,.005f),new Vector2(.98f,.08f));
        // move selection description above shop button
        Move(hub.artifactSelectedDetails.rectTransform,new Vector2(.49f,.09f),new Vector2(.98f,.27f));
    }
    static void SetupShop(MythicHubUI hub)
    {
        Transform root=hub.shopArtifactsTab.transform;
        hub.tycheWheelViewButton=Button(root,"V3_WheelView","WHEEL OF FORTUNE",new Vector2(.04f,.89f),new Vector2(.49f,1f));
        hub.tycheDirectViewButton=Button(root,"V3_MarketView","ROTATING RELICS",new Vector2(.51f,.89f),new Vector2(.96f,1f));
        if(hub.wheelDisc!=null)Move(hub.wheelDisc,new Vector2(.24f,.44f),new Vector2(.76f,.83f));
        Transform pointer=root.Find("V2_WheelPointer");
        if(pointer is RectTransform)Move((RectTransform)pointer,new Vector2(.45f,.80f),new Vector2(.55f,.89f));
        if(hub.wheelSpinCostText!=null)Move(hub.wheelSpinCostText.rectTransform,new Vector2(.16f,.27f),new Vector2(.84f,.36f));
        if(hub.wheelOddsText!=null)Move(hub.wheelOddsText.rectTransform,new Vector2(.09f,.34f),new Vector2(.91f,.43f));
        if(hub.spinWheelButton!=null)Move(hub.spinWheelButton.GetComponent<RectTransform>(),new Vector2(.16f,.16f),new Vector2(.84f,.27f));
        if(hub.wheelResultText!=null)Move(hub.wheelResultText.rectTransform,new Vector2(.07f,.02f),new Vector2(.93f,.15f));
        if(hub.artifactWheelList!=null)hub.artifactWheelList.gameObject.SetActive(false);
        hub.tycheDirectPage=Panel(root,"V3_DirectMarketPage",new Vector2(.015f,.025f),new Vector2(.985f,.88f),Ink);
        Transform page=hub.tycheDirectPage.transform;
        Label(page,"MarketHeader","TYCHE'S ROTATING RELICS",25,new Vector2(.04f,.90f),new Vector2(.96f,.99f),Gold);
        hub.tycheRefreshButton=Button(page,"V3_Refresh","REFRESH",new Vector2(.55f,.79f),new Vector2(.96f,.89f));
        hub.tycheRefreshLabel=hub.tycheRefreshButton.GetComponentInChildren<TMP_Text>();
        Label(page,"RefreshHint","Refresh cost rises each time, resets after completing a chapter.",14,new Vector2(.04f,.79f),new Vector2(.54f,.89f),Ivory);
        hub.tycheDirectOffers=Scroll(page,"V3_MarketList",new Vector2(.04f,.18f),new Vector2(.96f,.77f));
        hub.tycheMarketMessage=Label(page,"V3_MarketMessage","Direct purchases guarantee the relic type; stats are still rolled.",16,
            new Vector2(.05f,.01f),new Vector2(.96f,.16f),Gold);
        hub.tycheDirectPage.SetActive(false);
    }
    static void SetupCodex(MythicHubUI hub)
    {
        if(hub.codexPanel==null)return;
        if(hub.codexElementsButton!=null)Move(hub.codexElementsButton.GetComponent<RectTransform>(),new Vector2(.04f,.77f),new Vector2(.245f,.84f));
        if(hub.codexFusionButton!=null)Move(hub.codexFusionButton.GetComponent<RectTransform>(),new Vector2(.275f,.77f),new Vector2(.48f,.84f));
        if(hub.codexObjectsButton!=null)Move(hub.codexObjectsButton.GetComponent<RectTransform>(),new Vector2(.51f,.77f),new Vector2(.715f,.84f));
        hub.codexArtifactsButton=Button(hub.codexPanel.transform,"V3_CodexArtifacts","ARTIFACTS",new Vector2(.745f,.77f),new Vector2(.95f,.84f));
    }
    static RectTransform Rect(Transform parent,string name,Vector2 min,Vector2 max)
    {
        Transform found=parent.Find(name);
        RectTransform rect=found!=null?found.GetComponent<RectTransform>():null;
        if(rect==null)
        {
            GameObject go=new GameObject(name,typeof(RectTransform));
            go.transform.SetParent(parent,false);
            rect=(RectTransform)go.transform;
            Undo.RegisterCreatedObjectUndo(go,"Create UI V3");
        }
        Move(rect,min,max);return rect;
    }
    static void Move(RectTransform r,Vector2 min,Vector2 max)
    {
        if(r==null)return;
        r.anchorMin=min;r.anchorMax=max;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
    }
    static GameObject Panel(Transform parent,string name,Vector2 min,Vector2 max,Color color)
    {
        RectTransform rt=Rect(parent,name,min,max);
        Image bg=rt.GetComponent<Image>()??rt.gameObject.AddComponent<Image>();bg.color=color;
        return rt.gameObject;
    }
    static Image Image(Transform parent,string name,Vector2 min,Vector2 max,Color color)
        =>Panel(parent,name,min,max,color).GetComponent<Image>();
    static TextMeshProUGUI Label(Transform parent,string name,string content,int fontSize,Vector2 min,Vector2 max,Color color)
    {
        RectTransform rect=Rect(parent,name,min,max);
        var label=rect.GetComponent<TextMeshProUGUI>()??rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text=content;label.fontSize=fontSize;label.color=color;
        label.textWrappingMode=TextWrappingModes.Normal;
        label.overflowMode=TextOverflowModes.Ellipsis;
        label.alignment=TextAlignmentOptions.TopLeft;label.raycastTarget=false;
        return label;
    }
    static Button Button(Transform parent,string name,string label,Vector2 min,Vector2 max)
    {
        var go=Panel(parent,name,min,max,Stone);
        var button=go.GetComponent<Button>()??go.AddComponent<Button>();
        var caption=Label(go.transform,"Caption",label,20,Vector2.zero,Vector2.one,Ivory);
        caption.alignment=TextAlignmentOptions.Center;
        return button;
    }
    static Transform Scroll(Transform parent,string name,Vector2 min,Vector2 max)
    {
        var go=Panel(parent,name,min,max,Ink);
        if(go.GetComponent<RectMask2D>()==null)go.AddComponent<RectMask2D>();
        var scroll=go.GetComponent<ScrollRect>()??go.AddComponent<ScrollRect>();
        scroll.vertical=true;scroll.horizontal=false;
        RectTransform content=Rect(go.transform,"Content",new Vector2(0,1),new Vector2(1,1));
        content.pivot=new Vector2(.5f,1f);content.sizeDelta=new Vector2(0f,10f);
        var group=content.GetComponent<VerticalLayoutGroup>()??content.gameObject.AddComponent<VerticalLayoutGroup>();
        group.padding=new RectOffset(10,10,10,10);group.spacing=8;
        group.childControlHeight=true;group.childForceExpandHeight=false;
        group.childControlWidth=true;group.childForceExpandWidth=true;
        var fitter=content.GetComponent<ContentSizeFitter>()??content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        scroll.content=content;scroll.viewport=go.GetComponent<RectTransform>();
        return content;
    }
}
#endif
