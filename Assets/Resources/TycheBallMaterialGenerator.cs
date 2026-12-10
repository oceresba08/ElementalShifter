#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class TycheBallMaterialGenerator
{
    const string Root = "Assets/ElementalShifter/Resources/TycheBallMaterials";
    const int Size = 512;

    private sealed class Skin
    {
        public readonly string id, name, description;
        public readonly int price;
        public readonly float metallic, smoothness;
        public Skin(string id, string name, int price, float metallic, float smoothness, string description)
        { this.id=id; this.name=name; this.price=price; this.metallic=metallic; this.smoothness=smoothness; this.description=description; }
    }

    static readonly Skin[] Skins = {
        new Skin("bronze-ball", "Bronze Sphere", 35, .86f, .67f, "Polished ancient bronze with subtle weathering."),
        new Skin("marble-ball", "Marble Sphere", 55, .02f, .76f, "Ivory temple marble with delicate mineral veins."),
        new Skin("solar-relic", "Solar Relic", 85, .68f, .82f, "Apollo's radiant gold and amber sunbursts."),
        new Skin("abyssal-pearl", "Abyssal Pearl", 80, .35f, .89f, "Poseidon's deep ocean pearl with turquoise currents."),
        new Skin("soul-obsidian", "Soul Obsidian", 90, .40f, .83f, "Hades's black volcanic glass with spectral green fissures."),
        new Skin("midnight-opal", "Midnight Opal", 100, .32f, .86f, "Nyx's indigo night sky with scattered stars and opal clouds."),
        new Skin("wine-crystal", "Wine Crystal", 75, .22f, .91f, "Dionysus's rich wine-colored crystal with rose inclusions."),
        new Skin("discord-orb", "Discord Orb", 120, .42f, .82f, "Eris's violet relic with fractured, chaotic seams."),
        new Skin("verdant-jade", "Verdant Jade", 70, .08f, .75f, "Demeter's moss-green jade with pale mineral ribbons."),
        new Skin("thunder-gold", "Thunder Gold", 95, .72f, .76f, "Zeus's storm-blue alloy crossed by bright golden lightning."),
        new Skin("moonstone", "Moonstone", 85, .22f, .90f, "Artemis's milky silver stone with blue lunar sheen.")
    };

    [MenuItem("Tools/Elemental Shifter/Cosmetics/Generate Ball Materials")]
    public static void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Exit Play Mode", "Stop Play Mode before generating materials.", "OK"); return; }
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) { Debug.LogError("[TYCHE] Lit shader not found."); return; }
        EnsureFolder(Root);
        try
        {
            for (int i = 0; i < Skins.Length; i++)
            {
                EditorUtility.DisplayProgressBar("Tyche's Emporium", Skins[i].name, (float)i / Skins.Length);
                Create(Skins[i], shader);
            }
        }
        finally { EditorUtility.ClearProgressBar(); AssetDatabase.SaveAssets(); }
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Material>(Root + "/bronze-ball.mat");
        if (Selection.activeObject != null) EditorGUIUtility.PingObject(Selection.activeObject);
        Debug.Log("[TYCHE] Material generation finished. Existing materials and textures are preserved. Run Update Sphere Shop to add them to the catalog.");
    }

    [MenuItem("Tools/Elemental Shifter/Cosmetics/Generate AND Update MainMenu Shop")]
    public static void GenerateAndUpdate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Exit Play Mode", "Stop Play Mode before generating or updating the shop.", "OK");
            return;
        }
        MythicHubCatalog catalog = FindMainMenuCatalog();
        if (catalog == null) return;
        Generate();
        ApplySphereShop(catalog);
    }

    [MenuItem("Tools/Elemental Shifter/Cosmetics/Update Sphere Shop")]
    public static void UpdateSphereShop()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Exit Play Mode", "Stop Play Mode before updating the shop.", "OK");
            return;
        }
        MythicHubCatalog catalog = FindMainMenuCatalog();
        if (catalog != null) ApplySphereShop(catalog);
    }

    static MythicHubCatalog FindMainMenuCatalog()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.name != "MainMenu")
        {
            EditorUtility.DisplayDialog("Open MainMenu", "Open your MainMenu scene in Edit Mode and run this command again.", "OK");
            return null;
        }
        MythicHubCatalog result = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var hub in root.GetComponentsInChildren<MythicHubUI>(true))
            {
                if (hub.catalog == null) continue;
                if (result != null && result != hub.catalog)
                {
                    Debug.LogError("[TYCHE] Multiple different catalogs are assigned to MainMenu hubs. Assign one shared catalog before running this command.", hub);
                    return null;
                }
                result = hub.catalog;
            }
        }
        if (result == null)
        {
            EditorUtility.DisplayDialog("Missing catalog", "Assign Mythic_Hub_Catalog to the MythicHubUI component on MythicHubCanvas first.", "OK");
            return null;
        }
        if (!AssetDatabase.Contains(result))
        {
            Debug.LogError("[TYCHE] The MainMenu catalog must be a saved project asset.", result);
            return null;
        }
        return result;
    }

    static void ApplySphereShop(MythicHubCatalog catalog)
    {
        foreach (var skin in Skins)
            if (AssetDatabase.LoadAssetAtPath<Material>(Root + "/" + skin.id + ".mat") == null)
            { Debug.LogError("[TYCHE] Missing material for " + skin.name + ". Run Generate Ball Materials first."); return; }
        if (!EditorUtility.DisplayDialog("Update Tyche's cosmetics?", "MainMenu catalog: " + AssetDatabase.GetAssetPath(catalog) + "\n\nReplace the cosmetic list with the 11 spheres. Preserve existing sphere IDs and prices. Artifacts, obols and progression are untouched. Retired purchases are not refunded.", "Update shop", "Cancel")) return;
        Undo.RecordObject(catalog, "Update Tyche Sphere Shop");
        var old = catalog.shopItems ?? new List<TycheShopItem>();
        var replacement = new List<TycheShopItem>();
        foreach (var skin in Skins)
        {
            TycheShopItem item = old.Find(x => x != null && x.id == skin.id);
            if (item == null)
                item = new TycheShopItem { id = skin.id, displayName = skin.name, priceObols = skin.price };
            item.slot = MythicCosmeticSlot.Ball;
            item.description = skin.description;
            replacement.Add(item);
        }
        catalog.shopItems = replacement;
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Selection.activeObject = catalog;
        EditorGUIUtility.PingObject(catalog);
        Debug.Log("[TYCHE] Updated actual MainMenu catalog: " + AssetDatabase.GetAssetPath(catalog) + " | Shop items: " + catalog.shopItems.Count, catalog);
        EditorUtility.DisplayDialog("Shop updated", "11 sphere cosmetics saved to your MainMenu catalog. Enter Play Mode and open Tyche's shop to see them.", "OK");
    }

    static void Create(Skin skin, Shader shader)
    {
        string id = skin.id;
        string matPath = Root + "/" + id + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null) return;
        string texPath = Root + "/" + id + "-albedo.png";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (texture == null)
        {
            Texture2D generated = new Texture2D(Size, Size, TextureFormat.RGB24, false, false);
            Color32[] pixels = new Color32[Size * Size];
            // Sample a continuous 3D pattern on a sphere to avoid the longitude seam.
            for (int y = 0; y < Size; y++)
            {
                float theta = Mathf.PI * (y + .5f) / Size;
                float ring = Mathf.Sin(theta);
                for (int x = 0; x < Size; x++)
                {
                    float phi = 2f * Mathf.PI * (x + .5f) / Size;
                    Vector3 p = new Vector3(ring * Mathf.Cos(phi), Mathf.Cos(theta), ring * Mathf.Sin(phi));
                    pixels[y * Size + x] = Pattern(id, p);
                }
            }
            generated.SetPixels32(pixels);
            generated.Apply();
            File.WriteAllBytes(texPath, generated.EncodeToPNG());
            Object.DestroyImmediate(generated);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }
        if (texture == null) { Debug.LogError("[TYCHE] Failed to import " + texPath); return; }
        var mat = new Material(shader) { name = id };
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", skin.metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", skin.smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", skin.smoothness);
        AssetDatabase.CreateAsset(mat, matPath);
    }

    static Color Bronze(Vector3 p)
    {
        float coarse = Noise(p * 4f);
        float fine = Noise(p * 58f);
        float streak = Noise(new Vector3(p.x * 70f, p.y * 5f, p.z * 70f));
        Color dark = new Color(.39f, .20f, .095f);
        Color light = new Color(.77f, .49f, .25f);
        Color c = Color.Lerp(dark, light, Mathf.Clamp01(.22f + coarse * .65f + streak * .13f));
        c *= Mathf.Lerp(.88f, 1.08f, fine);
        c.a = 1f;
        return c;
    }

    static Color Marble(Vector3 p)
    {
        float broad = Noise(p * 2.6f);
        float detail = Noise(p * 9.5f);
        float warp = broad * 8f + detail * 2.4f + Noise(p * 21f) * .65f;
        float band = Mathf.Abs(Mathf.Sin(p.x * 8f + p.y * 11f + p.z * 3f + warp));
        float soft = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f, .25f, band));
        float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.008f, .065f, band));
        Color ivory = Color.Lerp(new Color(.79f,.78f,.75f), new Color(.99f,.97f,.93f), broad);
        Color c = Color.Lerp(ivory, new Color(.55f,.56f,.59f), soft * .68f);
        c = Color.Lerp(c, new Color(.29f,.32f,.36f), core * .72f);
        c.a = 1f;
        return c;
    }

    static Color Pattern(string id, Vector3 p)
    {
        if (id == "bronze-ball") return Bronze(p);
        if (id == "marble-ball") return Marble(p);
        float n = Noise(p * 3.7f);
        float detail = Noise(p * 13f);
        float fine = Noise(p * 48f);
        float warp = n * 7f + detail * 2f;
        float band = Mathf.Abs(Mathf.Sin(p.x * 9f + p.y * 7f + p.z * 4f + warp));
        float vein = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.025f, .19f, band));
        float cloud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, .68f, n));
        float crack = (id == "soul-obsidian" || id == "wine-crystal" || id == "discord-orb" || id == "thunder-gold") ? CellEdges(p * 5.2f) : 1f;
        float fissure = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.008f, .10f, crack));
        Color c;
        switch (id)
        {
            case "solar-relic":
                float rays = Mathf.Abs(Mathf.Sin(14f * Mathf.Atan2(p.z, p.x) + 4f * p.y + detail));
                float poleFade = Mathf.Clamp01((1f - Mathf.Abs(p.y)) * 5f);
                c = Color.Lerp(Hex(0x9D4315), Hex(0xF2B83C), cloud);
                c = Color.Lerp(c, Hex(0xFFF0A0), (1f - Mathf.SmoothStep(0f, 1f, rays)) * poleFade * .65f);
                break;
            case "abyssal-pearl":
                c = Color.Lerp(Hex(0x11294D), Hex(0x329DA5), cloud);
                c = Color.Lerp(c, Hex(0xBBF4DD), vein * .72f + .12f * fine);
                break;
            case "soul-obsidian":
                c = Color.Lerp(Hex(0x080D12), Hex(0x243C38), cloud);
                c = Color.Lerp(c, Hex(0x78DDB0), fissure * .93f);
                break;
            case "midnight-opal":
                c = Color.Lerp(Hex(0x100E26), Hex(0x6255A2), cloud);
                c = Color.Lerp(c, Hex(0x9DA9E3), Mathf.Pow(detail, 3f) * .65f);
                c = Color.Lerp(c, Hex(0xE9E6FF), Star(p * 42f));
                break;
            case "wine-crystal":
                c = Color.Lerp(Hex(0x3C0C38), Hex(0xA63070), cloud);
                c = Color.Lerp(c, Hex(0xF7A8D5), vein * .67f + fissure * .12f);
                break;
            case "discord-orb":
                c = Color.Lerp(Hex(0x25142F), Hex(0x873BC1), cloud);
                c = Color.Lerp(c, Hex(0xF2B9FF), fissure * .96f);
                c = Color.Lerp(c, Hex(0xE77DA8), vein * detail * .4f);
                break;
            case "verdant-jade":
                c = Color.Lerp(Hex(0x194432), Hex(0x79A85D), cloud);
                c = Color.Lerp(c, Hex(0xD5E9A4), vein * .48f);
                break;
            case "thunder-gold":
                c = Color.Lerp(Hex(0x333F65), Hex(0x8D8054), cloud);
                c = Color.Lerp(c, Hex(0xFFE276), fissure * .93f);
                c = Color.Lerp(c, Hex(0xFFF8D2), Mathf.Pow(fissure, 6f) * .85f);
                break;
            case "moonstone":
                c = Color.Lerp(Hex(0x667D9C), Hex(0xF3F1EB), cloud);
                c = Color.Lerp(c, Hex(0xBACFEB), vein * .38f);
                break;
            default: c = Color.white; break;
        }
        c *= Mathf.Lerp(.91f, 1.07f, fine);
        c.a = 1f;
        return c;
    }

    static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }

    // Deterministic 3D lattice. No Unity random state is modified.
    static float Hash(int x, int y, int z, uint salt)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2246822519u + salt;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0x00ffffffu) / 16777215f;
        }
    }
    static Vector3 CellPoint(int x, int y, int z)
    {
        return new Vector3(x + .15f + .7f * Hash(x,y,z,17u), y + .15f + .7f * Hash(x,y,z,71u), z + .15f + .7f * Hash(x,y,z,131u));
    }
    static float CellEdges(Vector3 p)
    {
        int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
        float first = float.PositiveInfinity, second = float.PositiveInfinity;
        for (int z = z0 - 1; z <= z0 + 1; z++)
            for (int y = y0 - 1; y <= y0 + 1; y++)
                for (int x = x0 - 1; x <= x0 + 1; x++)
                {
                    float d = (p - CellPoint(x,y,z)).sqrMagnitude;
                    if (d < first) { second = first; first = d; }
                    else if (d < second) second = d;
                }
        return Mathf.Sqrt(second) - Mathf.Sqrt(first);
    }
    static float Star(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
        if (Hash(x,y,z,277u) < .68f) return 0f;
        float d = Vector3.Distance(p, CellPoint(x,y,z));
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.045f, .19f, d));
    }

    static float Noise(Vector3 p)
    {
        return (Mathf.PerlinNoise(p.x + 17.3f, p.y + 9.7f) +
                Mathf.PerlinNoise(p.y + 41.2f, p.z + 3.1f) +
                Mathf.PerlinNoise(p.z + 63.8f, p.x + 27.6f)) / 3f;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
#endif
