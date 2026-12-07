using System.Collections.Generic;
using UnityEngine;

// Selects a fixed, random subset of existing ordinary generated decorations for each run.
// No extra physical models, no re-rolls or refills when weather changes.
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public class RandomLightningDecor : MonoBehaviour
{
    [Header("References")]
    public UniversalDecorGenerator decorGenerator;
    public bool useAthenaTiles = false;
    public ElementData lightningElement;
    public GameObject yellowLightningParticles;

    [Header("Eligible scenery")]
    [Tooltip("Matches the group prefix of generated scenery. Empty list allows all normal generated decor.")]
    public string[] eligibleGroupNames = { "LogsAndRocks", "BushesFerns" };
    [Min(0)] public int lightningSourceCount = 6;
    [Min(1)] public int chargesPerSource = 3;
    public bool countsForWrath = true;
    public bool makeSourcesPassThrough = false;

    [Header("World-space interaction and effects")]
    [Min(.1f)] public float collectionRadius = 1.2f;
    public float collectionHeight = .6f;
    [Min(0)] public float absorbCooldown = .8f;
    [Min(.1f)] public float particleScale = 2.5f;
    public float particleHeight = 1.2f;
    public bool addYellowLight = true;
    public Color glowColor = new Color(1f, .83f, .12f);
    [Min(0)] public float lightIntensity = 2f;
    [Min(.1f)] public float lightRange = 4f;
    [SerializeField] private int actualLightningSources;
    private bool prepared;

    private void Awake() { if (!useAthenaTiles) PrepareSources(); }

    private void PrepareSources()
    {
        if (!Application.isPlaying || prepared) return;
        prepared = true;
        if (lightningSourceCount <= 0) return;
        if (lightningElement == null || lightningElement.id != ElementId.Lightning)
        { Debug.LogWarning("[LIGHTNING DECOR] Assign the Lightning ElementData asset.", this); return; }
        if (decorGenerator == null)
            foreach (var candidate in FindObjectsByType<UniversalDecorGenerator>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == gameObject.scene) { decorGenerator = candidate; break; }
        if (decorGenerator == null)
        { Debug.LogWarning("[LIGHTNING DECOR] Assign WorldDecoration.", this); return; }
        Transform layout = decorGenerator.transform.Find("_GeneratedDecor_EditorLayout");
        if (layout == null)
        { Debug.LogWarning("[LIGHTNING DECOR] Generate All Decor In Editor first.", this); return; }
        var candidates = new List<DecorGeneratedFootprint>();
        foreach (var marker in layout.GetComponentsInChildren<DecorGeneratedFootprint>())
        {
            if (marker == null || marker.kind != UniversalDecorKind.NormalScenery ||
                marker.GetComponentInChildren<ElementSource>(true) != null || marker.GetComponentInChildren<WeatherChanger>(true) != null || !Allowed(marker.name)) continue;
            bool hasMesh = marker.GetComponentInChildren<MeshRenderer>() != null || marker.GetComponentInChildren<SkinnedMeshRenderer>() != null;
            if (hasMesh) candidates.Add(marker);
        }
        int n = Mathf.Min(lightningSourceCount, candidates.Count);
        var random = new System.Random(System.Guid.NewGuid().GetHashCode());
        for (int i = 0; i < n; i++)
        {
            int j = random.Next(i, candidates.Count);
            var item = candidates[j]; candidates[j] = candidates[i]; candidates[i] = item;
            AddSource(item.transform, Vector3.up);
            item.kind = UniversalDecorKind.FunctionalElementSource;
        }
        actualLightningSources = n;
        Debug.Log($"[LIGHTNING DECOR] Selected {n}/{lightningSourceCount} ordinary decorations. Dormant until storm or Zeus's Wrath.", this);
        if (n < lightningSourceCount) Debug.LogWarning("[LIGHTNING DECOR] Not enough eligible normal scenery. Check group names and generated counts.", this);
    }

    private bool Allowed(string objectName)
    {
        if (eligibleGroupNames == null || eligibleGroupNames.Length == 0) return true;
        foreach (string group in eligibleGroupNames)
            if (!string.IsNullOrWhiteSpace(group) && objectName.StartsWith("Decor_" + group + "_", System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // Called once by AthenaGeneratedSurfaceSpawner after its tile props exist.
    public void PrepareAthenaSources(List<Transform> objects)
    {
        if (!Application.isPlaying || !useAthenaTiles || prepared) return;
        prepared = true;
        if (lightningElement == null || lightningElement.id != ElementId.Lightning)
        { Debug.LogWarning("[LIGHTNING DECOR] Assign Lightning ElementData.", this); return; }
        var candidates = new List<Transform>();
        foreach (var t in objects)
            if (t != null && Allowed(t.name) && t.GetComponentInChildren<ElementSource>(true) == null &&
                (t.GetComponentInChildren<MeshRenderer>() != null || t.GetComponentInChildren<SkinnedMeshRenderer>() != null)) candidates.Add(t);
        int n = Mathf.Min(lightningSourceCount, candidates.Count);
        var random = new System.Random(System.Guid.NewGuid().GetHashCode());
        for (int i = 0; i < n; i++)
        {
            int j = random.Next(i, candidates.Count); var t = candidates[j]; candidates[j] = candidates[i]; candidates[i] = t;
            // Parent is the surface anchor, so effects follow walls and ceilings.
            AddSource(t, t.parent != null ? t.parent.up : t.up, t.parent);
        }
        actualLightningSources = n;
        Debug.Log($"[LIGHTNING DECOR] Athena: {n}/{lightningSourceCount} tile props selected.", this);
    }

    private void AddSource(Transform marker, Vector3 up, Transform tileAnchor = null)
    {
        var meshes = new List<Renderer>();
        foreach (Renderer r in marker.GetComponentsInChildren<Renderer>())
            if (r is MeshRenderer || r is SkinnedMeshRenderer) meshes.Add(r);
        if (makeSourcesPassThrough)
            foreach (Collider c in marker.GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.enabled = false;
        Transform parent = tileAnchor != null ? tileAnchor : marker;
        Vector3 ground = parent.position;
        var root = new GameObject("RandomLightningSource");
        root.SetActive(false); // Assign all serialized fields BEFORE ElementSource.Awake.
        root.transform.SetParent(parent, false);
        root.transform.position = ground + up * collectionHeight;
        root.transform.rotation = Quaternion.FromToRotation(Vector3.up, up);
        Vector3 p = parent.lossyScale;
        root.transform.localScale = new Vector3(1f / Mathf.Max(.0001f, Mathf.Abs(p.x)), 1f / Mathf.Max(.0001f, Mathf.Abs(p.y)), 1f / Mathf.Max(.0001f, Mathf.Abs(p.z)));
        var collider = root.AddComponent<SphereCollider>();
        collider.isTrigger = true; collider.radius = collectionRadius;
        var anchor = new GameObject("LightningEffects");
        anchor.transform.SetParent(root.transform, false);
        anchor.transform.position = ground + up * particleHeight;
        anchor.transform.localScale = Vector3.one * particleScale;
        var source = root.AddComponent<ElementSource>();
        source.grantsElement = lightningElement;
        source.startingCharges = Mathf.Max(1, chargesPerSource);
        source.absorbCooldown = absorbCooldown;
        source.countsForWrath = countsForWrath;
        source.requiresWeather = true;
        source.onlyDuring = WeatherType.Storm;
        source.effectsAnchor = anchor.transform;
        source.defaultAuraPrefab = yellowLightningParticles;
        source.forceHierarchyParticleScaling = true;
        source.persistentRenderers = meshes.ToArray();
        source.tintWhenDepleted = true;
        source.tintAllPersistentRenderersOnDepletion = true;
        source.depletedColor = Color.black;
        if (addYellowLight)
        {
            var light = anchor.AddComponent<Light>();
            light.type = LightType.Point; light.color = glowColor; light.intensity = lightIntensity; light.range = lightRange;
            light.shadows = LightShadows.None;
            source.embeddedFireLights = new[] { light };
        }
        root.SetActive(true);
    }
}
