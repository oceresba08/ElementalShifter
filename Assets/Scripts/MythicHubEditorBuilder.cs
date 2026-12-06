#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MythicHubEditorBuilder
{
    const string Folder = "Assets/ElementalShifter/UI";
    const string CatalogPath = Folder + "/Mythic_Hub_Catalog.asset";
    static readonly Color Ink = new Color(.055f,.065f,.085f,1f);
    static readonly Color Panel = new Color(.105f,.12f,.155f,.98f);
    static readonly Color Bronze = new Color(.62f,.43f,.20f,1f);
    static readonly Color Light = new Color(.96f,.91f,.81f,1f);
    static readonly Color Teal = new Color(.31f,.65f,.66f,1f);

    [MenuItem("Tools/Elemental Shifter/UI Hub/1 - Create Catalog (10 Gods)")]
    public static void CreateCatalog()
    {
        EnsureFolder("Assets/ElementalShifter"); EnsureFolder(Folder);
        var catalog = AssetDatabase.LoadAssetAtPath<MythicHubCatalog>(CatalogPath);
        if (catalog != null) { Selection.activeObject = catalog; Debug.Log("[UI HUB] Existing catalog kept. No changes made."); return; }
        catalog = ScriptableObject.CreateInstance<MythicHubCatalog>();
        catalog.prologue = "When the world began to lose its elements, the gods called it a mortal failing. " +
            "Forests thinned, seas stirred, and the heavens themselves grew restless.\n\n" +
            "You are the small vessel sent between their domains: a sphere capable of carrying each element without belonging to any. " +
            "To restore balance, you must face ten divine trials. Yet every power borrowed from the world leaves a trace behind.\n\n" +
            "The first trial belongs to Demeter.";
        catalog.epilogue = "Eris's discord finally quiets. The storms settle, and the stolen elements begin to find their way home.\n\n" +
            "The gods have witnessed what their trials demanded of the world. Balance is not a trophy one may keep; " +
            "it is a promise renewed with every choice.\n\n" +
            "Your journey has ended, but the world's restoration has only begun.";
        string[] names = {"Level1_Forest","Level2_Mountain","Level3_Island","Level4_Underworld","Level5_Field","Level6_Abode","Level7_Labyrinth","Level8_Town","Level9_Vineyard","Level10_Colosseum"};
        string[] titles = {"Demeter's Forest","Zeus's Mountain","Poseidon's Islands","Hades's Underworld","Artemis's Fields","Apollo's Abode","Athena's Labyrinth","Nyx's Ruined Town","Dionysus's Vineyard","Eris's Colosseum"};
        string[] gods = {"DEMETER","ZEUS","POSEIDON","HADES","ARTEMIS","APOLLO","ATHENA","NYX","DIONYSUS","ERIS"};
        string[] stories = {
            "Among Demeter's groves, the elements are disappearing. Follow their traces before the forest's guardian turns against you.",
            "Climb the mountain where Zeus commands the sky. Even the air may become a trial beneath his watchful thunder.",
            "The scattered islands shelter a wrecked Greek ship. Seek a path through tides, broken hulls, and Poseidon's temper.",
            "Descend beyond the living world. Hades guards the dead, and his buried halls remember every trespass.",
            "Cross Artemis's open fields beneath the moon. The hunt is never one-sided.",
            "Enter Apollo's radiant sanctuary, where a beautiful sky can conceal a punishing rain of fire.",
            "Athena's trial is a moving labyrinth. Floors rise, walls shift, and the path itself tests your judgment.",
            "Under Nyx's darkness, a ruined Greek town hides traps and strange shapes at the edge of the light.",
            "Dionysus welcomes you into a vineyard of shifting colors and uncertain senses. Trust your instincts carefully.",
            "In the final colosseum, Eris turns discord into a weapon, borrowing the wrath of every god you have faced."
        };
        string[] wraths = {
            "Explosive flowers and a forest's mounting anger threaten any who exhaust its gifts.",
            "Thunder and lightning turn the mountain into a perilous ascent.",
            "Powerful waves sweep across the islands, washing away exposed travelers.",
            "The dead reach upward as the Underworld becomes a graveyard of grasping hands.",
            "Precision strikes punish anyone who ignores the hunter's warning.",
            "Fiery celestial impacts descend from above.",
            "Moving walls, floors, ceilings, and spreading spikes alter the battlefield.",
            "Shadows deepen, holes appear, and pendulums swing through darkness.",
            "Control reversals and uncanny color shifts cloud your senses.",
            "Eris summons reinforcements and imitates three other gods' Wraths."
        };
        for (int i = 0; i < 10; i++)
        {
            var level = new MythicLevelDefinition { number = i + 1, sceneName = names[i], chapterTitle = titles[i], godName = gods[i], story = stories[i], godsWrath = wraths[i], firstClearObols = 30 + i * 5, replayClearObols = 10 };
            level.rules.Add(new ThemisRuleDefinition { id = "no-water-" + (i+1), title = "Respect the Waters", description = "Complete this trial without absorbing any Water ElementSource.", kind = ThemisRuleKind.AvoidWaterSources, bonusObols = 16, failurePenaltyObols = 4 });
            level.rules.Add(new ThemisRuleDefinition { id = "wrath-" + (i+1), title = "Witness Divine Wrath", description = "Allow this god's Wrath to begin and survive until victory.", kind = ThemisRuleKind.SurviveGodsWrath, bonusObols = 22, failurePenaltyObols = 4 });
            catalog.levels.Add(level);
        }
        string[] elementNames = {"Fire","Water","Earth","Nature","Wind","Paper","Mud","Steam","Bloom","Lightning","Ice"};
        string[] elementExplanations = {
            "A swift offensive form. Flare Rush charges forward; Inferno Nova releases repeated fire pulses.",
            "A restorative form. Restorative Jet heals and attacks; Tidal Regenesis provides wider restorative waves.",
            "A heavy form focused on force and stagger. Stone Crash and Titan Quake punish nearby enemies.",
            "A healing form. Root Renewal and Living Sanctuary sustain the player amid danger.",
            "A ranged form. Air Cutter and Tempest Fan launch cutting wind projectiles.",
            "An agile trickster form. Razor Pages and Paper Cyclone strike with enchanted paper.",
            "A fused form that slows enemies with Mud Trap and Quagmire.",
            "A fused form using Steam Screen and Pressure Release for close-area attacks.",
            "A fused form balancing healing and damage with Bloom Burst and Spring Awakening.",
            "A storm-dependent form using Chain Lightning and Thunder Judgment.",
            "A snow-dependent form using Frost Lock and Absolute Zero."
        };
        string[] objectHints = {
            "Campfires, burning braziers, elemental flames",
            "Water pools, fountains, rivers, lakes, oceans",
            "Stone outcrops, crystals, earthen decorations",
            "Glowing bushes, magical plants, woodland flowers",
            "Wind wisps, gusts, updrafts",
            "Enchanted paper, scrolls and banners",
            "Mud patches and rain-soaked earth",
            "Steam vents, hot springs, heated water",
            "Magical blossoms and flowering plants",
            "Lightning hazards during storm weather",
            "Snow-weather frozen water and ice crystals"
        };
        var elements = AssetDatabase.FindAssets("t:ElementData").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ElementData>).Where(x => x != null).ToList();
        for (int i = 0; i < elementNames.Length; i++)
        {
            string name = elementNames[i];
            var matched = elements.Find(x => x.id.ToString() == name);
            catalog.codex.Add(new MythicCodexEntry { id = "element-" + name.ToLowerInvariant(), type = CodexEntryType.Element,
                displayName = name, resultElement = matched,
                description = elementExplanations[i], foundInObjects = objectHints[i] });
            catalog.codex.Add(new MythicCodexEntry { id = "object-" + name.ToLowerInvariant(), type = CodexEntryType.ObjectSource,
                displayName = name + " objects", resultElement = matched, description = "Objects that can grant " + name + ". Some are ordinary scenery, others glow and deplete when collected.", foundInObjects = objectHints[i] });
        }
        foreach (string fusion in new[]{"Mud", "Steam", "Bloom"})
            catalog.codex.Add(new MythicCodexEntry { id="fusion-"+fusion.ToLowerInvariant(), type=CodexEntryType.Fusion, displayName=fusion,
                resultElement=elements.Find(x=>x.id.ToString()==fusion), description="Assign ingredient A and B using the actual ElementDatabase fusion table. Do not guess the recipe." });
        catalog.shopItems.Add(new TycheShopItem {id="bronze-ball", displayName="Bronze Sphere", slot=MythicCosmeticSlot.Ball, priceObols=35, description="A polished ancient bronze ball finish (visual asset to assign later)."});
        catalog.shopItems.Add(new TycheShopItem {id="marble-ball", displayName="Marble Sphere", slot=MythicCosmeticSlot.Ball, priceObols=55, description="A marble-pattern finish inspired by Greek sanctuaries."});
        catalog.shopItems.Add(new TycheShopItem {id="laurel-trail", displayName="Laurel Trail", slot=MythicCosmeticSlot.Trail, priceObols=45, description="A trail of laurel leaves (effect asset to assign later)."});
        catalog.shopItems.Add(new TycheShopItem {id="aegis-hands", displayName="Aegis Gloves", slot=MythicCosmeticSlot.Hand, priceObols=60, description="Bronze and blue hand cosmetics (mesh/material asset to assign later)."});
        AssetDatabase.CreateAsset(catalog, CatalogPath); AssetDatabase.SaveAssets();
        Selection.activeObject = catalog;
        Debug.Log("[UI HUB] Created Catalog: 10 levels, 11 elements, object suggestions, fusion placeholders, four shop items.");
    }
    static void EnsureFolder(string folder) { if (AssetDatabase.IsValidFolder(folder)) return; string parent=Path.GetDirectoryName(folder).Replace('\\','/'); if(!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(folder)); }

    [MenuItem("Tools/Elemental Shifter/UI Hub/2 - Build MainMenu Scene")]
    public static void BuildMainMenu()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<MythicHubCatalog>(CatalogPath);
        if (catalog == null) { EditorUtility.DisplayDialog("Missing catalog", "Run step 1 first.", "OK"); return; }
        string path = "Assets/Scenes/MainMenu.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) { EditorUtility.DisplayDialog("Already exists", "MainMenu.unity already exists. This builder will not overwrite it. Open your scene and customize the Canvas.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnsureFolder("Assets/Scenes");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject canvasGo = new GameObject("MythicHubCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(MythicHubUI));
        Canvas canvas=canvasGo.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=5;
        CanvasScaler scaler=canvasGo.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
        GameObject es=new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
        var hub=canvasGo.GetComponent<MythicHubUI>();hub.catalog=catalog;
        hub.mainPanel=MakePanel(canvasGo.transform,"MainMenu",Ink);
        Text(hub.mainPanel.transform,"Logo","ELEMENTAL SHIFTER",42,new Vector2(.1f,.71f),new Vector2(.9f,.91f),TextAlignmentOptions.Center,Bronze);
        Text(hub.mainPanel.transform,"Subheading","TEN GODS  •  TEN TRIALS  •  ONE WORLD",20,new Vector2(.2f,.66f),new Vector2(.8f,.74f),TextAlignmentOptions.Center,Light);
        string[] nav={"CONTINUE","LEVEL SELECT","ELEMENTAL CODEX","TYCHE'S SHOP","SETTINGS","QUIT"};
        Button[] navButtons=new Button[6];
        for(int i=0;i<6;i++)navButtons[i]=MakeButton(hub.mainPanel.transform,nav[i],new Vector2(.37f,.56f-i*.085f),new Vector2(.63f,.63f-i*.085f));
        hub.continueButton=navButtons[0];hub.levelSelectButton=navButtons[1];hub.codexButton=navButtons[2];hub.shopButton=navButtons[3];hub.settingsButton=navButtons[4];hub.quitButton=navButtons[5];
        hub.levelPanel=MakePanel(canvasGo.transform,"LevelSelect",Ink);
        Text(hub.levelPanel.transform,"Heading","SELECT YOUR DIVINE TRIAL",44,new Vector2(.1f,.87f),new Vector2(.9f,.98f),TextAlignmentOptions.Center,Bronze);
        hub.levelList=MakeScroll(hub.levelPanel.transform,"Chapters",new Vector2(.12f,.13f),new Vector2(.88f,.86f));
        hub.levelBackButton=MakeButton(hub.levelPanel.transform,"BACK",new Vector2(.03f,.03f),new Vector2(.16f,.10f));
        hub.previewPanel=MakePanel(canvasGo.transform,"GodPreview",Ink);
        hub.godPortrait=MakeImage(hub.previewPanel.transform,"GodPortrait",new Vector2(.045f,.13f),new Vector2(.435f,.88f),new Color(.16f,.19f,.24f,1));hub.godPortrait.preserveAspect=true;
        hub.portraitHint=Text(hub.previewPanel.transform,"PortraitHint","GOD PORTRAIT\nASSIGN SPRITE IN CATALOG",22,new Vector2(.12f,.40f),new Vector2(.365f,.60f),TextAlignmentOptions.Center,Light);
        hub.previewChapterTitle=Text(hub.previewPanel.transform,"ChapterTitle","CHAPTER",39,new Vector2(.47f,.85f),new Vector2(.97f,.96f),TextAlignmentOptions.Left,Bronze);
        hub.previewGodName=Text(hub.previewPanel.transform,"GodName","GOD",26,new Vector2(.47f,.78f),new Vector2(.97f,.86f),TextAlignmentOptions.Left,Teal);
        hub.previewStoryTabButton=MakeButton(hub.previewPanel.transform,"STORY",new Vector2(.48f,.71f),new Vector2(.69f,.78f));
        hub.previewThemisTabButton=MakeButton(hub.previewPanel.transform,"THEMIS'S RULES",new Vector2(.70f,.71f),new Vector2(.94f,.78f));
        hub.previewStoryTab=NewRect(hub.previewPanel.transform,"StoryTab",new Vector2(.47f,.19f),new Vector2(.96f,.70f)).gameObject;
        hub.previewStory=Text(hub.previewStoryTab.transform,"StoryText","Story description",23,new Vector2(0,.58f),new Vector2(1,1),TextAlignmentOptions.TopLeft,Light);
        hub.previewElements=Text(hub.previewStoryTab.transform,"AvailableElements","Elements",23,new Vector2(0,.35f),new Vector2(1,.56f),TextAlignmentOptions.TopLeft,Teal);
        hub.previewWrath=Text(hub.previewStoryTab.transform,"WrathText","Wrath",22,new Vector2(0,.02f),new Vector2(1,.33f),TextAlignmentOptions.TopLeft,Light);
        hub.previewThemisTab=NewRect(hub.previewPanel.transform,"ThemisTab",new Vector2(.47f,.19f),new Vector2(.96f,.70f)).gameObject;
        hub.themisList=MakeScroll(hub.previewThemisTab.transform,"ThemisRules",Vector2.zero,Vector2.one);
        hub.previewLockNotice=Text(hub.previewPanel.transform,"LockNotice","",20,new Vector2(.47f,.10f),new Vector2(.81f,.17f),TextAlignmentOptions.Center,Bronze);
        hub.previewPlayButton=MakeButton(hub.previewPanel.transform,"PLAY",new Vector2(.82f,.075f),new Vector2(.955f,.16f));
        hub.previewBackButton=MakeButton(hub.previewPanel.transform,"BACK",new Vector2(.047f,.03f),new Vector2(.21f,.10f));
        hub.settingsPanel=MakePanel(canvasGo.transform,"Settings",Ink);
        Text(hub.settingsPanel.transform,"Heading","SETTINGS",48,new Vector2(.15f,.82f),new Vector2(.85f,.96f),TextAlignmentOptions.Center,Bronze);
        hub.masterSlider=MakeSlider(hub.settingsPanel.transform,"MASTER VOLUME",.68f);
        hub.musicSlider=MakeSlider(hub.settingsPanel.transform,"MUSIC VOLUME",.57f);
        hub.sfxSlider=MakeSlider(hub.settingsPanel.transform,"EFFECTS VOLUME",.46f);
        Text(hub.settingsPanel.transform,"FullscreenLabel","FULLSCREEN",26,new Vector2(.31f,.31f),new Vector2(.56f,.38f),TextAlignmentOptions.Left,Light);
        hub.fullscreenToggle=MakeToggle(hub.settingsPanel.transform,new Vector2(.6f,.315f),new Vector2(.645f,.37f));
        hub.qualityText=Text(hub.settingsPanel.transform,"QualityLabel","QUALITY",28,new Vector2(.39f,.20f),new Vector2(.62f,.28f),TextAlignmentOptions.Center,Light);
        hub.qualityDownButton=MakeButton(hub.settingsPanel.transform,"<",new Vector2(.31f,.20f),new Vector2(.37f,.28f));
        hub.qualityUpButton=MakeButton(hub.settingsPanel.transform,">",new Vector2(.64f,.20f),new Vector2(.70f,.28f));
        hub.settingsBackButton=MakeButton(hub.settingsPanel.transform,"BACK",new Vector2(.04f,.04f),new Vector2(.18f,.11f));
        hub.codexPanel=MakePanel(canvasGo.transform,"Codex",Ink);
        hub.codexTitle=Text(hub.codexPanel.transform,"Heading","ELEMENTAL CODEX",46,new Vector2(.08f,.86f),new Vector2(.92f,.97f),TextAlignmentOptions.Center,Bronze);
        hub.codexElementsButton=MakeButton(hub.codexPanel.transform,"ELEMENTS",new Vector2(.12f,.77f),new Vector2(.35f,.84f));
        hub.codexFusionButton=MakeButton(hub.codexPanel.transform,"FUSIONS",new Vector2(.385f,.77f),new Vector2(.615f,.84f));
        hub.codexObjectsButton=MakeButton(hub.codexPanel.transform,"OBJECTS & SOURCES",new Vector2(.65f,.77f),new Vector2(.89f,.84f));
        hub.codexList=MakeScroll(hub.codexPanel.transform,"CodexEntries",new Vector2(.11f,.14f),new Vector2(.89f,.76f));
        hub.codexBackButton=MakeButton(hub.codexPanel.transform,"BACK",new Vector2(.04f,.04f),new Vector2(.18f,.11f));
        hub.shopPanel=MakePanel(canvasGo.transform,"TycheShop",Ink);
        Text(hub.shopPanel.transform,"Heading","TYCHE'S EMPORIUM",45,new Vector2(.10f,.86f),new Vector2(.90f,.97f),TextAlignmentOptions.Center,Bronze);
        hub.tychePortrait=MakeImage(hub.shopPanel.transform,"TychePortrait",new Vector2(.055f,.20f),new Vector2(.42f,.83f),new Color(.16f,.19f,.24f,1));
        hub.tychePortraitHint=Text(hub.shopPanel.transform,"PortraitHint","TYCHE\nGODDESS OF FORTUNE\nADD PORTRAIT HERE",25,new Vector2(.11f,.43f),new Vector2(.365f,.61f),TextAlignmentOptions.Center,Light);
        hub.shopBalance=Text(hub.shopPanel.transform,"Obols","OBOLS",28,new Vector2(.48f,.76f),new Vector2(.91f,.85f),TextAlignmentOptions.Center,Teal);
        hub.shopList=MakeScroll(hub.shopPanel.transform,"ShopItems",new Vector2(.47f,.18f),new Vector2(.95f,.75f));
        hub.shopBackButton=MakeButton(hub.shopPanel.transform,"BACK",new Vector2(.04f,.04f),new Vector2(.18f,.11f));
        hub.storyPanel=MakePanel(canvasGo.transform,"StoryInterlude",Color.black);
        hub.storyHeading=Text(hub.storyPanel.transform,"StoryHeading","BEFORE THE GODS",44,new Vector2(.12f,.74f),new Vector2(.88f,.88f),TextAlignmentOptions.Center,Bronze);
        hub.storyBody=Text(hub.storyPanel.transform,"StoryBody","Story goes here",31,new Vector2(.18f,.24f),new Vector2(.82f,.72f),TextAlignmentOptions.Center,Light);
        hub.storyContinueButton=MakeButton(hub.storyPanel.transform,"CONTINUE",new Vector2(.39f,.095f),new Vector2(.61f,.17f));
        hub.resultsPanel=MakePanel(canvasGo.transform,"Results",Ink);
        hub.resultsHeading=Text(hub.resultsPanel.transform,"ResultsHeading","TRIAL COMPLETE",46,new Vector2(.12f,.80f),new Vector2(.88f,.92f),TextAlignmentOptions.Center,Bronze);
        hub.resultsBody=Text(hub.resultsPanel.transform,"ResultsBody","RESULTS",27,new Vector2(.22f,.19f),new Vector2(.78f,.78f),TextAlignmentOptions.TopLeft,Light);
        hub.resultBackButton=MakeButton(hub.resultsPanel.transform,"LEVEL SELECT",new Vector2(.38f,.06f),new Vector2(.62f,.14f));
        EditorSceneManager.SaveScene(scene,path);
        Selection.activeObject=canvasGo;
        EditorUtility.DisplayDialog("UI Hub created", "MainMenu scene created at Assets/Scenes/MainMenu.unity. Open it, press Play, and test the panels. Add the scene names to Build Settings with menu step 4.", "OK");
    }
    static RectTransform NewRect(Transform parent,string name,Vector2 min,Vector2 max)
    {
        GameObject go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
        RectTransform rt=(RectTransform)go.transform;rt.anchorMin=min;rt.anchorMax=max;rt.offsetMin=Vector2.zero;rt.offsetMax=Vector2.zero;return rt;
    }
    static GameObject MakePanel(Transform parent,string name,Color c)
    { var rt=NewRect(parent,name,Vector2.zero,Vector2.one);var image=rt.gameObject.AddComponent<Image>();image.color=c;return rt.gameObject; }
    static Image MakeImage(Transform parent,string name,Vector2 min,Vector2 max,Color c)
    {var rt=NewRect(parent,name,min,max);var image=rt.gameObject.AddComponent<Image>();image.color=c;return image;}
    static TextMeshProUGUI Text(Transform parent,string name,string words,float fontSize,Vector2 min,Vector2 max,TextAlignmentOptions align,Color color)
    {var rt=NewRect(parent,name,min,max);var t=rt.gameObject.AddComponent<TextMeshProUGUI>();t.text=words;t.fontSize=fontSize;t.color=color;t.alignment=align;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Ellipsis;t.raycastTarget=false;return t;}
    static Button MakeButton(Transform parent,string label,Vector2 min,Vector2 max)
    {
        var bg=MakeImage(parent,"Button_"+label.Replace(' ','_'),min,max,Panel);
        Button b=bg.gameObject.AddComponent<Button>();ColorBlock colors=b.colors;colors.highlightedColor=new Color(.8f,.8f,.8f,1);colors.pressedColor=Bronze;b.colors=colors;
        Text(bg.transform,"Text",label,25,Vector2.zero,Vector2.one,TextAlignmentOptions.Center,Light);
        return b;
    }
    static Slider MakeSlider(Transform parent,string label,float y)
    {
        Text(parent,label,label,26,new Vector2(.30f,y-.015f),new Vector2(.53f,y+.06f),TextAlignmentOptions.Left,Light);
        var rt=NewRect(parent,label+"Slider",new Vector2(.53f,y),new Vector2(.72f,y+.048f));
        Image bg=rt.gameObject.AddComponent<Image>();bg.color=new Color(.24f,.26f,.3f,1);
        Slider s=rt.gameObject.AddComponent<Slider>();s.minValue=0;s.maxValue=1;s.value=.8f;
        var fill=MakeImage(rt,"Fill",new Vector2(0,.15f),new Vector2(1,.85f),Bronze);s.fillRect=fill.rectTransform;
        var handle=MakeImage(rt,"Handle",new Vector2(.45f,-.2f),new Vector2(.55f,1.2f),Light);s.handleRect=handle.rectTransform;
        s.targetGraphic=handle;s.direction=Slider.Direction.LeftToRight;return s;
    }
    static Toggle MakeToggle(Transform parent,Vector2 min,Vector2 max)
    {
        var image=MakeImage(parent,"FullscreenToggle",min,max,Panel);
        Toggle toggle=image.gameObject.AddComponent<Toggle>();
        Image mark=MakeImage(image.transform,"Checkmark",new Vector2(.22f,.22f),new Vector2(.78f,.78f),Teal);
        toggle.targetGraphic=image;toggle.graphic=mark;toggle.isOn=true;return toggle;
    }
    static Transform MakeScroll(Transform parent,string name,Vector2 min,Vector2 max)
    {
        var viewport=MakeImage(parent,name,min,max,new Color(.075f,.08f,.11f,1));viewport.gameObject.AddComponent<RectMask2D>();
        ScrollRect scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;
        RectTransform content=NewRect(viewport.transform,"Content",new Vector2(0,1),new Vector2(1,1));
        content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(0,50);
        var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(16,16,16,16);layout.spacing=8;layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childControlWidth=true;layout.childForceExpandWidth=true;
        var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport=viewport.rectTransform;scroll.content=content;
        return content;
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/5 - Create Test Obol Pickup Prefab")]
    public static void CreateObolPrefab()
    {
        EnsureFolder("Assets/ElementalShifter/Prefabs");
        string path="Assets/ElementalShifter/Prefabs/ObolPickup.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) {Selection.activeObject=AssetDatabase.LoadAssetAtPath<GameObject>(path);return;}
        GameObject coin=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        coin.name="ObolPickup";coin.transform.localScale=new Vector3(.65f,.08f,.65f);
        var collider=coin.GetComponent<Collider>(); if (collider != null) collider.isTrigger=true;
        var rb=coin.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
        coin.AddComponent<MythicObolPickup>();
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader==null)shader=Shader.Find("Standard");
        if(shader!=null)
        {
            Material mat=new Material(shader);mat.name="ObolBronzeMat";
            Color bronze=new Color(.83f,.59f,.25f,1);
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",bronze);
            if(mat.HasProperty("_Color"))mat.SetColor("_Color",bronze);
            mat.SetFloat("_Metallic",.7f);
            AssetDatabase.CreateAsset(mat,"Assets/ElementalShifter/Prefabs/ObolBronzeMat.mat");
            coin.GetComponent<MeshRenderer>().sharedMaterial=mat;
        }
        GameObject prefab=PrefabUtility.SaveAsPrefabAsset(coin,path);
        UnityEngine.Object.DestroyImmediate(coin);
        AssetDatabase.SaveAssets();Selection.activeObject=prefab;
        Debug.Log("[UI HUB] Created simple obol pickup at "+path);
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/3 - Add Run Tracker To Open Level")]
    public static void AddRunTracker()
    {
        Scene scene=SceneManager.GetActiveScene();string name=scene.name;
        if (!name.StartsWith("Level",StringComparison.OrdinalIgnoreCase)) { EditorUtility.DisplayDialog("Not a level", "Open one of your Level1_Forest through Level10_Colosseum scenes first.", "OK");return; }
        string digits=new string(name.Substring(5).TakeWhile(char.IsDigit).ToArray());
        int number;
        if (!int.TryParse(digits,out number) || number<1 || number>10) {Debug.LogWarning("[UI HUB] Cannot extract chapter from scene "+name);return;}
        MythicHubRunTracker t=UnityEngine.Object.FindFirstObjectByType<MythicHubRunTracker>();
        if (t==null)
        {
            GameObject go=new GameObject("MythicHubRunTracker");Undo.RegisterCreatedObjectUndo(go,"Create hub tracker");t=Undo.AddComponent<MythicHubRunTracker>(go);
        }
        t.chapter=number;t.catalog=AssetDatabase.LoadAssetAtPath<MythicHubCatalog>(CatalogPath);
        if (number == 10)
        {
            var eris=UnityEngine.Object.FindFirstObjectByType<ErisVictoryDirector>();
            if (eris != null)
            {
                bool exists=false;
                for(int i=0;i<eris.onVictory.GetPersistentEventCount();i++)
                    if(eris.onVictory.GetPersistentTarget(i)==t && eris.onVictory.GetPersistentMethodName(i)==nameof(MythicHubRunTracker.ReportVictory))exists=true;
                if(!exists) UnityEventTools.AddPersistentListener(eris.onVictory,t.ReportVictory);
                EditorUtility.SetDirty(eris);
            }
        }
        EditorUtility.SetDirty(t);EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[UI HUB] Run tracker linked to "+name+". Forest/EnvironmentWrathDirector events are automatic; custom directors must call ReportVictory/Defeat/NotifyWrathStarted.");
    }

    [MenuItem("Tools/Elemental Shifter/UI Hub/4 - Put MainMenu And Levels In Build Settings")]
    public static void AddScenes()
    {
        var catalogue=AssetDatabase.LoadAssetAtPath<MythicHubCatalog>(CatalogPath);
        if(catalogue==null){Debug.LogError("[UI HUB] Create catalog first.");return;}
        var existing=EditorBuildSettings.scenes.ToList();
        string[] names=(new[]{catalogue.mainMenuScene}).Concat(catalogue.levels.Select(x=>x.sceneName)).ToArray();
        var desired=new List<EditorBuildSettingsScene>();
        foreach(string name in names)
        {
            string[] matches=AssetDatabase.FindAssets("t:Scene").Select(AssetDatabase.GUIDToAssetPath).Where(p=>Path.GetFileNameWithoutExtension(p)==name).ToArray();
            if(matches.Length==0){Debug.LogWarning("[UI HUB] Missing scene: "+name);continue;}
            if(matches.Length>1)Debug.LogWarning("[UI HUB] Duplicate scene names: "+name+". Using "+matches[0]);
            desired.Add(new EditorBuildSettingsScene(matches[0],true));
        }
        foreach(var item in existing)if(!desired.Any(x=>x.path==item.path))desired.Add(item);
        EditorBuildSettings.scenes=desired.ToArray();
        Debug.Log("[UI HUB] Build Settings scene list updated, MainMenu first.");
    }
}
#endif
