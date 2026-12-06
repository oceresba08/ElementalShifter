#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Non-destructive V2 editor upgrade. Run the original UI Hub 1/2 commands first.
/// This tool upgrades the EXISTING MainMenu scene in place, keeping saved catalog,
/// chapter buttons, audio wiring, portrait slots and old gameplay scenes intact.
/// </summary>
public static class MythicHubV2EditorSetup
{
    static readonly Color Ink = new Color(.032f,.049f,.069f,1);
    static readonly Color BlueStone = new Color(.083f,.112f,.15f, .97f);
    static readonly Color Gold = new Color(.86f,.7f,.40f,1);
    static readonly Color Ivory = new Color(.96f,.92f,.82f,1);
    static readonly Color Sea = new Color(.39f,.78f,.77f,1);
    static readonly Color Crimson = new Color(.54f,.19f,.22f,1);

    [MenuItem("Tools/Elemental Shifter/UI Hub/V2 - 1. Populate God Artifact Wheel")]
    public static void PopulateArtifacts()
    {
        MythicHubCatalog catalog = FindCatalog();
        if (catalog == null) { Debug.LogError("[UI V2] First run UI Hub > 1 - Create Catalog (10 Gods)."); return; }
        if (catalog.artifacts == null) catalog.artifacts = new List<MythicArtifactDefinition>();
        // Existing custom rewards are never overwritten.
        Add(catalog,"demeter-seed","Seed of Persephone","DEMETER","The Verdant Covenant",MythicArtifactStat.SkillDamage,.09f,"Spring's renewal sharpens elemental attacks.");
        Add(catalog,"demeter-sickle","Golden Wheat Clasp","DEMETER","The Verdant Covenant",MythicArtifactStat.MovementSpeed,.07f,"A harvest charm carried through the fields.");
        Add(catalog,"zeus-feather","Aetos Feather","ZEUS","Regalia of the Storm-King",MythicArtifactStat.JumpStrength,.10f,"A feather from Zeus's sacred eagle.");
        Add(catalog,"zeus-bolt","Thunder-Bronze Brooch","ZEUS","Regalia of the Storm-King",MythicArtifactStat.UltimateDamage,.09f,"Bronze that hums with distant thunder.");
        Add(catalog,"poseidon-conch","Triton's Conch","POSEIDON","The Tidebound Treasury",MythicArtifactStat.MovementSpeed,.08f,"A conch polished by the relentless sea.");
        Add(catalog,"poseidon-knot","Seafarer's Knot","POSEIDON","The Tidebound Treasury",MythicArtifactStat.HeavyCharge,.10f,"A sailor's braided charm for enduring rough waters.");
        Add(catalog,"hades-obol","Charon's Dark Obol","HADES","Stygian Inheritance",MythicArtifactStat.PhysicalDamage,.10f,"A coin said to have crossed the river below.");
        Add(catalog,"hades-gem","Pomegranate Garnet","HADES","Stygian Inheritance",MythicArtifactStat.SkillDamage,.07f,"A jewel of the queen of the Underworld.");
        Add(catalog,"artemis-arrow","Silver Arrowhead","ARTEMIS","The Moon-Hunt Reliquary",MythicArtifactStat.MovementSpeed,.10f,"A silent hunter never wastes a step.");
        Add(catalog,"artemis-moon","Crescent Hairpin","ARTEMIS","The Moon-Hunt Reliquary",MythicArtifactStat.JumpStrength,.08f,"A sliver of moonlight caught in silver.");
        Add(catalog,"apollo-lyre","Lyre String of Dawn","APOLLO","Laurels of the Oracle",MythicArtifactStat.UltimateDamage,.10f,"Its tension follows the rhythm of sunlight.");
        Add(catalog,"apollo-laurel","Delphic Laurel Pin","APOLLO","Laurels of the Oracle",MythicArtifactStat.SkillDamage,.09f,"A leaf from a sacred laurel branch.");
        Add(catalog,"athena-owl","Owl's Bronze Eye","ATHENA","The Aegis Archive",MythicArtifactStat.PhysicalDamage,.08f,"An emblem of strategy and clear sight.");
        Add(catalog,"athena-aegis","Aegis Scale","ATHENA","The Aegis Archive",MythicArtifactStat.HeavyCharge,.09f,"A sliver from a legendary guardian's shield.");
        Add(catalog,"nyx-veil","Night-Veil Clasp","NYX","Keepsakes of the First Night",MythicArtifactStat.JumpStrength,.09f,"A cold clasp that conceals a shadow's edge.");
        Add(catalog,"nyx-star","Fallen Star Pin","NYX","Keepsakes of the First Night",MythicArtifactStat.UltimateDamage,.08f,"One quiet spark from the primordial night.");
        Add(catalog,"dionysus-ivy","Ivy-Wound Thyrsus","DIONYSUS","The Reveler's Curios",MythicArtifactStat.MovementSpeed,.09f,"A vine-wrapped token from an endless procession.");
        Add(catalog,"dionysus-mask","Satyr's Laughing Mask","DIONYSUS","The Reveler's Curios",MythicArtifactStat.SkillDamage,.10f,"A festival mask that invites daring decisions.");
        Add(catalog,"eris-apple","Apple of Discord","ERIS","The Discordant Hoard",MythicArtifactStat.PhysicalDamage,.12f,"A gilded apple that once divided the divine.");
        Add(catalog,"eris-shard","Fractured Oath Ring","ERIS","The Discordant Hoard",MythicArtifactStat.HeavyCharge,.12f,"A broken ring that refuses to hold one shape.");
        EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets(); Selection.activeObject = catalog;
        Debug.Log("[UI V2] Artifact wheel ready: " + catalog.artifacts.Count + " artifact entries. Art slots are optional.");
    }
    [MenuItem("Tools/Elemental Shifter/UI Hub/V2 - 3. Verify UI Support In Open Level")]
    public static void VerifyLevel()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || !scene.name.StartsWith("Level",StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("Open a level scene", "Exit Play Mode and open Level1_Forest or another gameplay scene.", "OK");
            return;
        }
        MythicHubRunTracker tracker = UnityEngine.Object.FindFirstObjectByType<MythicHubRunTracker>();
        if (tracker == null)
        {
            Debug.LogWarning("[UI V2] Run tracker missing. Use original UI Hub menu > 3 - Add Run Tracker To Open Level, then rerun this check.");
            return;
        }
        if (tracker.catalog == null) { tracker.catalog = FindCatalog(); EditorUtility.SetDirty(tracker); EditorSceneManager.MarkSceneDirty(scene); }
        Debug.Log("[UI V2] " + scene.name + ": Run tracker present. At Play, it adds Escape settings and all equipped artifact bonuses to the player. Catalog assigned: " + (tracker.catalog != null));
    }
    static void Add(MythicHubCatalog catalog,string id,string name,string god,string set,MythicArtifactStat stat,float value,string description)
    {
        if (catalog.artifacts.Any(x => x != null && x.id == id)) return;
        catalog.artifacts.Add(new MythicArtifactDefinition { id=id,displayName=name,godName=god,setName=set,stat=stat,bonus=value,description=description,wheelWeight=10 });
    }
    static MythicHubCatalog FindCatalog()
    {
        string[] guids = AssetDatabase.FindAssets("t:MythicHubCatalog");
        foreach (string guid in guids)
        {
            MythicHubCatalog found = AssetDatabase.LoadAssetAtPath<MythicHubCatalog>(AssetDatabase.GUIDToAssetPath(guid));
            if (found != null) return found;
        }
        return null;
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/V2 - 2. Upgrade Open MainMenu (Keep Existing Scene)")]
    public static void UpgradeMenu()
    {
        if (Application.isPlaying) { Debug.LogWarning("[UI V2] Exit Play Mode first."); return; }
        if (SceneManager.GetActiveScene().name != "MainMenu")
        { EditorUtility.DisplayDialog("Open MainMenu first", "Open your existing MainMenu scene and run this command there. This tool does not overwrite another scene.","OK"); return; }
        MythicHubUI hub = UnityEngine.Object.FindFirstObjectByType<MythicHubUI>(FindObjectsInactive.Include);
        if (hub == null || hub.mainPanel == null || hub.previewPanel == null || hub.shopPanel == null)
        { Debug.LogError("[UI V2] Existing MythicHubUI not found. First run original UI Hub > 2 - Build MainMenu Scene."); return; }
        // Keep original screen references. Idempotent new nodes are reused if present.
        UpgradeTitle(hub);
        UpgradePreview(hub);
        UpgradeTyche(hub);
        UpgradeResults(hub);
        AddGlobalSettings(hub);
        EditorUtility.SetDirty(hub); EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("[UI V2] MainMenu upgraded in place. Original chapter/save/catalog data preserved.");
        Selection.activeObject = hub.gameObject;
    }
    static void UpgradeTitle(MythicHubUI hub)
    {
        Image mainBg = hub.mainPanel.GetComponent<Image>();
        if (mainBg != null) mainBg.color = Ink;
        Image art = MakeImage(hub.mainPanel.transform,"V2_TitleBackdrop",Vector2.zero,Vector2.one,Ink);
        string[] guids = AssetDatabase.FindAssets("MythicTitleBackdrop t:Texture2D");
        if (guids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) art.sprite = sprite;
        }
        art.transform.SetSiblingIndex(0);
        Image leftBar = MakeImage(hub.mainPanel.transform,"V2_TitleGoldStripe",new Vector2(.058f,.19f),new Vector2(.062f,.84f),Gold);
        leftBar.transform.SetSiblingIndex(1);
        Image menuPlate = MakeImage(hub.mainPanel.transform,"V2_NavigationPlate",new Vector2(.695f,.13f),new Vector2(.955f,.92f),new Color(.035f,.055f,.075f,.86f));
        menuPlate.transform.SetSiblingIndex(2);
        TMP_Text title=hub.mainPanel.transform.Find("Logo")?.GetComponent<TMP_Text>();
        if (title != null)
        {
            title.text="ELEMENTAL\nSHIFTER";title.fontSize=82;
            title.alignment=TextAlignmentOptions.MidlineLeft;
            Move(title.rectTransform,new Vector2(.095f,.49f),new Vector2(.69f,.82f));
            title.color=new Color(.96f,.83f,.52f,1);
        }
        TMP_Text sub=hub.mainPanel.transform.Find("Subheading")?.GetComponent<TMP_Text>();
        if (sub != null)
        {
            sub.text="A TRIAL OF TEN GODS\nTHE WORLD REMEMBERS EVERY ELEMENT";
            sub.fontSize=22;sub.color=Ivory;sub.alignment=TextAlignmentOptions.Left;
            Move(sub.rectTransform,new Vector2(.095f,.38f),new Vector2(.62f,.52f));
        }
        Label(hub.mainPanel.transform,"V2_TitleEyebrow","AN ANCIENT GREEK ELEMENTAL ODYSSEY",22,new Vector2(.095f,.82f),new Vector2(.62f,.89f),Sea);
        Label(hub.mainPanel.transform,"V2_TitleFooter","DEVELOPED FOR ELEMENTAL SHIFTER  •  THE TEN DIVINE TRIALS",17,new Vector2(.08f,.075f),new Vector2(.75f,.12f),Ivory);
        Button[] navigation={hub.continueButton,hub.levelSelectButton,hub.codexButton,hub.shopButton,hub.settingsButton,hub.quitButton};
        for (int i=0;i<navigation.Length;i++)
        {
            if (navigation[i]==null)continue;
            Move(navigation[i].GetComponent<RectTransform>(),new Vector2(.735f,.74f-i*.105f),new Vector2(.925f,.825f-i*.105f));
            Image bg=navigation[i].GetComponent<Image>();if(bg!=null)bg.color=i==0?new Color(.45f,.35f,.20f,.98f):BlueStone;
            TMP_Text label=navigation[i].GetComponentInChildren<TMP_Text>(); if(label!=null) { label.fontSize=25;label.color=Ivory; }
        }
    }
    static void UpgradePreview(MythicHubUI hub)
    {
        Move(hub.previewStoryTabButton.GetComponent<RectTransform>(),new Vector2(.48f,.715f),new Vector2(.625f,.785f));
        Move(hub.previewThemisTabButton.GetComponent<RectTransform>(),new Vector2(.79f,.715f),new Vector2(.95f,.785f));
        hub.previewArtifactTabButton = MakeButton(hub.previewPanel.transform,"V2_ArtifactTabButton","ARTIFACTS",new Vector2(.635f,.715f),new Vector2(.78f,.785f));
        hub.previewArtifactsTab = Panel(hub.previewPanel.transform,"V2_ArtifactTab",new Color(0,0,0,0),new Vector2(.47f,.19f),new Vector2(.96f,.70f));
        hub.loadoutSummary = Label(hub.previewArtifactsTab.transform,"V2_LoadoutSummary","YOUR ARTIFACTS  0 / 5",23,new Vector2(.02f,.80f),new Vector2(.98f,1f),Gold);
        hub.artifactLoadoutList = Scroll(hub.previewArtifactsTab.transform,"V2_LoadoutList",new Vector2(.02f,.13f),new Vector2(.98f,.79f));
        hub.previewVisitShopButton = MakeButton(hub.previewArtifactsTab.transform,"V2_VisitShop","VISIT TYCHE'S SHOP",new Vector2(.57f,.01f),new Vector2(.98f,.115f));
        hub.previewArtifactsTab.SetActive(false);
    }
    static void UpgradeTyche(MythicHubUI hub)
    {
        hub.shopCosmeticsTabButton=MakeButton(hub.shopPanel.transform,"V2_CosmeticsButton","COSMETICS",new Vector2(.47f,.72f),new Vector2(.70f,.79f));
        hub.shopArtifactsTabButton=MakeButton(hub.shopPanel.transform,"V2_ArtifactsButton","ARTIFACT WHEEL",new Vector2(.72f,.72f),new Vector2(.95f,.79f));
        hub.shopCosmeticsTab=Panel(hub.shopPanel.transform,"V2_CosmeticsTab",new Color(0,0,0,0),new Vector2(.47f,.145f),new Vector2(.95f,.70f));
        if (hub.shopList != null)
        {
            hub.shopList.parent.SetParent(hub.shopCosmeticsTab.transform,false);
            Move(hub.shopList.parent.GetComponent<RectTransform>(),Vector2.zero,Vector2.one);
        }
        hub.shopArtifactsTab=Panel(hub.shopPanel.transform,"V2_ArtifactsTab",new Color(0,0,0,0),new Vector2(.47f,.145f),new Vector2(.95f,.70f));
        Image disc=MakeImage(hub.shopArtifactsTab.transform,"V2_WheelDisc",new Vector2(.045f,.35f),new Vector2(.47f,.92f),new Color(.30f,.24f,.16f,1));
        hub.wheelDisc=disc.rectTransform;
        AspectRatioFitter aspect = disc.gameObject.GetComponent<AspectRatioFitter>();
        if (aspect == null) aspect = disc.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio = 1f;
        Sprite face = LoadUiSprite("MythicWheelFace");
        Sprite slice = LoadUiSprite("MythicWheelWedge");
        if (face != null) { disc.sprite = face; disc.color = Color.white; }
        // Eight visually alternating wedges. Outcome follows weighted list, not pointer angle.
        for(int i=0;i<8;i++)
        {
            Image wedge=MakeImage(disc.transform,"Wedge"+i,Vector2.zero,Vector2.one,i%2==0?new Color(.64f,.48f,.26f,1):new Color(.24f,.36f,.40f,1));
            if (slice != null)
            {
                wedge.sprite = slice;
                wedge.type = Image.Type.Simple;
            }
            else
            {
                wedge.type=Image.Type.Filled;wedge.fillMethod=Image.FillMethod.Radial360;
                wedge.fillAmount=.125f;wedge.fillOrigin=2;wedge.fillClockwise=true;
            }
            wedge.rectTransform.localRotation=Quaternion.Euler(0,0,i*45f);
        }
        Label(disc.transform,"V2_WheelCenter","ΤΥΧΗ",30,new Vector2(.22f,.41f),new Vector2(.78f,.59f),Ivory);
        Label(hub.shopArtifactsTab.transform,"V2_WheelPointer","▼",38,new Vector2(.225f,.91f),new Vector2(.29f,1f),Gold);
        hub.wheelSpinCostText=Label(hub.shopArtifactsTab.transform,"V2_SpinCost","SPIN • 35 OBOLS",21,new Vector2(.045f,.23f),new Vector2(.47f,.33f),Ivory);
        hub.spinWheelButton=MakeButton(hub.shopArtifactsTab.transform,"V2_SpinButton","SPIN FOR AN ARTIFACT",new Vector2(.045f,.10f),new Vector2(.47f,.21f));
        hub.wheelResultText=Label(hub.shopArtifactsTab.transform,"V2_WheelResult","Tyche awaits your offering.",21,new Vector2(.03f,.01f),new Vector2(.48f,.10f),Gold);
        hub.artifactWheelList=Scroll(hub.shopArtifactsTab.transform,"V2_ArtifactWheelList",new Vector2(.52f,.21f),new Vector2(.98f,.98f));
        hub.wheelOddsText=Label(hub.shopArtifactsTab.transform,"V2_WheelOdds","Rewards shown with transparent odds",16,new Vector2(.51f,.01f),new Vector2(.99f,.20f),Ivory);
        hub.shopArtifactsTab.SetActive(false);
    }
    static void UpgradeResults(MythicHubUI hub)
    {
        if (hub.resultsHeading != null) hub.resultsHeading.gameObject.SetActive(false);
        if (hub.resultsBody != null) hub.resultsBody.gameObject.SetActive(false);
        if (hub.resultBackButton != null) Move(hub.resultBackButton.GetComponent<RectTransform>(),new Vector2(.08f,.045f),new Vector2(.27f,.12f));
        hub.victoryResultsPanel=Panel(hub.resultsPanel.transform,"V2_VictoryResults",new Color(.055f,.12f,.11f,1),new Vector2(.04f,.14f),new Vector2(.96f,.94f));
        Label(hub.victoryResultsPanel.transform,"V2_VictoryHeading","TRIAL CONQUERED",56,new Vector2(.10f,.83f),new Vector2(.90f,.96f),Gold);
        Label(hub.victoryResultsPanel.transform,"V2_VictorySubtitle","The gods have witnessed your resolve.",22,new Vector2(.10f,.76f),new Vector2(.9f,.83f),Ivory);
        Card(hub.victoryResultsPanel.transform,"V2_VictoryStatsCard",new Vector2(.07f,.18f),new Vector2(.36f,.73f));
        Card(hub.victoryResultsPanel.transform,"V2_VictoryRewardCard",new Vector2(.39f,.18f),new Vector2(.68f,.73f));
        Card(hub.victoryResultsPanel.transform,"V2_VictoryChallengeCard",new Vector2(.71f,.18f),new Vector2(.95f,.73f));
        hub.victoryStatsText=Label(hub.victoryResultsPanel.transform,"V2_VictoryStats","RUN STATS",25,new Vector2(.09f,.22f),new Vector2(.34f,.68f),Ivory);
        hub.victoryRewardsText=Label(hub.victoryResultsPanel.transform,"V2_VictoryRewards","REWARDS",25,new Vector2(.41f,.22f),new Vector2(.66f,.68f),Gold);
        hub.victoryChallengeText=Label(hub.victoryResultsPanel.transform,"V2_VictoryChallenges","THEMIS'S VERDICT",22,new Vector2(.73f,.23f),new Vector2(.93f,.68f),Ivory);
        hub.victoryRetryButton=MakeButton(hub.victoryResultsPanel.transform,"V2_VictoryRetry","RETRY",new Vector2(.41f,.045f),new Vector2(.61f,.14f));
        hub.victoryNextButton=MakeButton(hub.victoryResultsPanel.transform,"V2_NextChapter","NEXT CHAPTER",new Vector2(.65f,.045f),new Vector2(.91f,.14f));
        hub.defeatResultsPanel=Panel(hub.resultsPanel.transform,"V2_DefeatResults",new Color(.13f,.055f,.07f,1),new Vector2(.04f,.14f),new Vector2(.96f,.94f));
        Label(hub.defeatResultsPanel.transform,"V2_DefeatHeading","THE TRIAL ENDURES",56,new Vector2(.10f,.83f),new Vector2(.90f,.96f),new Color(1f,.53f,.46f,1));
        Label(hub.defeatResultsPanel.transform,"V2_DefeatSubtitle","Your journey is not over. Return wiser.",22,new Vector2(.10f,.76f),new Vector2(.9f,.83f),Ivory);
        Card(hub.defeatResultsPanel.transform,"V2_DefeatStatsCard",new Vector2(.07f,.19f),new Vector2(.46f,.72f));
        Card(hub.defeatResultsPanel.transform,"V2_DefeatRewardCard",new Vector2(.49f,.19f),new Vector2(.95f,.72f));
        hub.defeatReasonText=Label(hub.defeatResultsPanel.transform,"V2_DefeatReason","Your next attempt can begin immediately.",22,new Vector2(.12f,.72f),new Vector2(.90f,.79f),new Color(1f,.73f,.68f,1));
        hub.defeatStatsText=Label(hub.defeatResultsPanel.transform,"V2_DefeatStats","RUN STATS",27,new Vector2(.10f,.23f),new Vector2(.43f,.67f),Ivory);
        hub.defeatRewardsText=Label(hub.defeatResultsPanel.transform,"V2_DefeatRewards","OBOLS",26,new Vector2(.52f,.38f),new Vector2(.92f,.66f),Gold);
        hub.defeatChallengeText=Label(hub.defeatResultsPanel.transform,"V2_DefeatChallenge","THEMIS'S VERDICT",21,new Vector2(.52f,.22f),new Vector2(.92f,.39f),Ivory);
        hub.defeatRetryButton=MakeButton(hub.defeatResultsPanel.transform,"V2_DefeatRetry","RETRY TRIAL",new Vector2(.62f,.047f),new Vector2(.90f,.14f));
        hub.defeatResultsPanel.SetActive(false);
    }
    static void AddGlobalSettings(MythicHubUI hub)
    {
        var parents = new[]{hub.levelPanel,hub.previewPanel,hub.codexPanel,hub.shopPanel,hub.resultsPanel,hub.storyPanel};
        foreach (GameObject panel in parents)
        {
            if (panel == null) continue;
            Button settings = MakeButton(panel.transform,"V2_GlobalSettings","⚙ SETTINGS",new Vector2(.83f,.946f),new Vector2(.97f,.995f));
            // Must use a persistent event in Edit Mode.
            if (settings.onClick.GetPersistentEventCount() == 0)
                UnityEventTools.AddPersistentListener(settings.onClick,hub.OpenSettings);
        }
    }
    static Sprite LoadUiSprite(string name)
    {
        string[] ids = AssetDatabase.FindAssets(name + " t:Texture2D");
        if (ids.Length == 0) return null;
        string path = AssetDatabase.GUIDToAssetPath(ids[0]);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static void Card(Transform parent,string name,Vector2 min,Vector2 max)
    {
        Panel(parent,name,BlueStone,min,max);
    }
    static void Move(RectTransform rect,Vector2 min,Vector2 max)
    {
        if(rect==null)return;
        rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;
    }
    static RectTransform Rect(Transform parent,string name,Vector2 min,Vector2 max)
    {
        Transform found=parent.Find(name);RectTransform r;
        if(found!=null){r=found.GetComponent<RectTransform>();if(r==null)r=found.gameObject.AddComponent<RectTransform>();}
        else {GameObject go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);r=(RectTransform)go.transform;}
        Move(r,min,max);return r;
    }
    static GameObject Panel(Transform parent,string name,Color c,Vector2 min,Vector2 max)
    {
        RectTransform rect=Rect(parent,name,min,max);Image image=rect.GetComponent<Image>();if(image==null)image=rect.gameObject.AddComponent<Image>();image.color=c;return rect.gameObject;
    }
    static Image MakeImage(Transform parent,string name,Vector2 min,Vector2 max,Color c)
    {
        return Panel(parent,name,c,min,max).GetComponent<Image>();
    }
    static TextMeshProUGUI Label(Transform parent,string name,string content,float font,Vector2 min,Vector2 max,Color color)
    {
        RectTransform rt=Rect(parent,name,min,max);TextMeshProUGUI txt=rt.GetComponent<TextMeshProUGUI>();if(txt==null)txt=rt.gameObject.AddComponent<TextMeshProUGUI>();
        txt.text=content;txt.fontSize=font;txt.color=color;txt.alignment=TextAlignmentOptions.TopLeft;
        txt.textWrappingMode=TextWrappingModes.Normal;txt.overflowMode=TextOverflowModes.Ellipsis;txt.raycastTarget=false;
        return txt;
    }
    static Button MakeButton(Transform parent,string name,string label,Vector2 min,Vector2 max)
    {
        Image bg=MakeImage(parent,name,min,max,BlueStone);
        Button button=bg.GetComponent<Button>();if(button==null)button=bg.gameObject.AddComponent<Button>();
        ColorBlock block=button.colors;block.highlightedColor=new Color(.8f,.7f,.55f,1);block.pressedColor=Gold;button.colors=block;
        TextMeshProUGUI labelText=Label(bg.transform,"Caption",label,24,Vector2.zero,Vector2.one,Ivory);
        labelText.alignment=TextAlignmentOptions.Center;
        return button;
    }
    static Transform Scroll(Transform parent,string name,Vector2 min,Vector2 max)
    {
        Image viewport=MakeImage(parent,name,min,max,new Color(.045f,.065f,.085f,.89f));
        if(viewport.GetComponent<RectMask2D>()==null) viewport.gameObject.AddComponent<RectMask2D>();
        ScrollRect scroll=viewport.GetComponent<ScrollRect>();if(scroll==null) scroll=viewport.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;
        RectTransform content=Rect(viewport.transform,"Content",new Vector2(0,1),new Vector2(1,1));
        content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(0,50);
        VerticalLayoutGroup layout=content.GetComponent<VerticalLayoutGroup>();if(layout==null)layout=content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding=new RectOffset(12,12,12,12);layout.spacing=8;layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childControlWidth=true;layout.childForceExpandWidth=true;
        ContentSizeFitter fitter=content.GetComponent<ContentSizeFitter>();if(fitter==null)fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        scroll.content=content;scroll.viewport=viewport.rectTransform;
        return content;
    }
}
#endif
