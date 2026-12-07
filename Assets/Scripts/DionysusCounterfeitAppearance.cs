using System.Collections.Generic;
using UnityEngine;

// Scene-level visual treatment only: the existing DionysusFakeSource owns the
// actual penalties, ElementSource owns charges, and the ledger excludes fakes.
[DisallowMultipleComponent]
public class DionysusCounterfeitAppearance : MonoBehaviour
{
    [Range(1f, 1.5f)] public float saturationMultiplier = 1.15f;
    [Range(1f, 1.5f)] public float brightnessMultiplier = 1.10f;
    public bool brightenModel = true;
    public bool brightenParticles = true;
    [Min(.1f)] public float scanInterval = .5f;
    private float nextScan;
    private readonly Dictionary<Material, Material> variants = new Dictionary<Material, Material>();
    private readonly HashSet<Material> generated = new HashSet<Material>();
    private readonly HashSet<ParticleSystem> tintedParticles = new HashSet<ParticleSystem>();

    private void Start() => Scan();
    private void Update()
    {
        if (Time.time < nextScan) return;
        nextScan = Time.time + Mathf.Max(.1f, scanInterval);
        Scan();
    }
    private void Scan()
    {
        tintedParticles.RemoveWhere(p => p == null);
        foreach (var fake in FindObjectsByType<DionysusFakeSource>(FindObjectsSortMode.None))
        {
            if (fake == null || !fake.isActiveAndEnabled || fake.gameObject.scene != gameObject.scene) continue;
            var source = fake.GetComponent<ElementSource>();
            // Never interfere with black depletion or invisible weather-locked sources.
            if (source == null || source.IsWaterProxy || !source.IsAvailable || source.IsDepleted) continue;
            if (brightenModel)
            {
                if (source.persistentRenderers != null)
                    foreach (var r in source.persistentRenderers) BrightenRenderer(r);
                foreach (var r in source.GetComponentsInChildren<Renderer>(true))
                    if (r is MeshRenderer || r is SkinnedMeshRenderer) BrightenRenderer(r);
            }
            if (brightenParticles)
            {
                Transform root = source.effectsAnchor != null ? source.effectsAnchor : source.transform;
                foreach (var p in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (p == null || !p.gameObject.activeInHierarchy || !tintedParticles.Add(p)) continue;
                    var main = p.main;
                    var colors = main.startColor;
                    switch (colors.mode)
                    {
                        case ParticleSystemGradientMode.Color: colors.color = Boost(colors.color); break;
                        case ParticleSystemGradientMode.TwoColors:
                            colors.colorMin = Boost(colors.colorMin); colors.colorMax = Boost(colors.colorMax); break;
                        case ParticleSystemGradientMode.Gradient:
                        case ParticleSystemGradientMode.RandomColor: colors.gradient = BoostGradient(colors.gradient); break;
                        case ParticleSystemGradientMode.TwoGradients:
                            colors.gradientMin = BoostGradient(colors.gradientMin); colors.gradientMax = BoostGradient(colors.gradientMax); break;
                    }
                    main.startColor = colors;
                }
            }
        }
    }
    private Color Boost(Color color)
    {
        float alpha = color.a;
        float peak = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        if (peak <= .0001f) return color; // black stays black
        Color normalized = color / Mathf.Max(1f, peak);
        Color.RGBToHSV(normalized, out float h, out float s, out float v);
        Color result = Color.HSVToRGB(h, Mathf.Clamp01(s * saturationMultiplier), v, true);
        result *= Mathf.Max(1f, peak) * brightnessMultiplier;
        result.a = alpha;
        return result;
    }
    private Gradient BoostGradient(Gradient original)
    {
        if (original == null) return original;
        var keys = original.colorKeys;
        for (int i = 0; i < keys.Length; i++) keys[i].color = Boost(keys[i].color);
        var g = new Gradient(); g.mode = original.mode; g.SetKeys(keys, original.alphaKeys); return g;
    }
    private void BrightenRenderer(Renderer r)
    {
        if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.gameObject.activeInHierarchy) return;
        var slots = r.sharedMaterials; bool changed = false;
        for (int i = 0; i < slots.Length; i++)
        {
            Material original = slots[i];
            if (original == null || generated.Contains(original)) continue;
            if (!original.HasProperty("_BaseColor") && !original.HasProperty("_Color") && !original.HasProperty("_EmissionColor")) continue;
            if (!variants.TryGetValue(original, out Material variant))
            {
                variant = new Material(original) { name = original.name + " (Counterfeit runtime)" };
                foreach (string prop in new[] { "_BaseColor", "_Color", "_EmissionColor" })
                    if (variant.HasProperty(prop)) variant.SetColor(prop, Boost(original.GetColor(prop)));
                variants.Add(original, variant); generated.Add(variant);
            }
            slots[i] = variant; changed = true;
        }
        if (changed) r.sharedMaterials = slots;
    }
    private void OnDestroy()
    {
        foreach (Material m in generated) if (m != null) Destroy(m);
    }
}
