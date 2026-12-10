using System.Collections.Generic;
using UnityEngine;

// Scene-level appearance only. No halos, extra particles, new shaders, or model tint.
// ElementSource remains responsible for weather, availability, and depletion.
[DisallowMultipleComponent]
public class DionysusCounterfeitAppearance : MonoBehaviour
{
    [Header("Existing elemental particles only")]
    [Tooltip("Live test: 0 hides counterfeit particles, 1 restores original appearance, 2-3 brightens, 8 exaggerates. Adjust during Play Mode.")]
    [Range(0f, 8f)] public float brightnessMultiplier = 2.2f;
    [Tooltip("Lighten saturated particle colors toward white without changing their hue angle. Zero disables this.")]
    [Range(0f, .6f)] public float colorLift = .25f;
    [Tooltip("Increases particle opacity, preserving transparent edges and zero alpha.")]
    [Range(1f, 2f)] public float opacityMultiplier = 1.25f;
    public bool brightenParticles = true;
    [Tooltip("Optional testing only: restart existing emitting particle systems when the slider changes so newly tinted particles appear immediately. May briefly interrupt the aura.")]
    public bool restartParticlesOnBrightnessChange = false;
    [Min(.1f)] public float scanInterval = .2f;

    [Header("Runtime (read only)")]
    [SerializeField] private int counterfeitsFound;
    [SerializeField] private int availableCounterfeits;
    [SerializeField] private int brightenedParticleRenderers;
    [SerializeField] private int renderersWithoutSupportedColor;
    [SerializeField] private int tintedParticleSystems;
    [SerializeField] private string exampleCounterfeit;
    [SerializeField] private float appliedBrightness = 1f;
    [SerializeField] private int hiddenForBrightnessTest;
    private readonly Dictionary<ParticleSystemRenderer, bool> originalVisibility = new Dictionary<ParticleSystemRenderer, bool>();
    private sealed class ParticleColors
    {
        public ParticleSystem.MinMaxGradient start;
        public ParticleSystem.MinMaxGradient lifetime;
        public bool lifetimeEnabled;
    }
    private readonly Dictionary<ParticleSystem, ParticleColors> particleOriginals = new Dictionary<ParticleSystem, ParticleColors>();
    private readonly HashSet<ParticleSystem> activeParticles = new HashSet<ParticleSystem>();
    private readonly List<ParticleSystem> staleParticles = new List<ParticleSystem>();

    private static readonly string[] TintProperties = { "_BaseColor", "_TintColor", "_Color" };
    private const string EmissionProperty = "_EmissionColor";
    private readonly Dictionary<Material, Material> variants = new Dictionary<Material, Material>();
    private readonly Dictionary<Material, Material> originals = new Dictionary<Material, Material>();
    private readonly HashSet<ParticleSystemRenderer> touched = new HashSet<ParticleSystemRenderer>();
    private readonly HashSet<ParticleSystemRenderer> eligible = new HashSet<ParticleSystemRenderer>();
    private readonly List<ParticleSystemRenderer> stale = new List<ParticleSystemRenderer>();
    private float nextScan;
    private float lastLift = -1f, lastOpacity = -1f, lastBrightness = -1f;
    private float Gain => Mathf.Clamp(brightnessMultiplier, 0f, 8f);
    private float LiftAmount => Mathf.Clamp01(colorLift * Mathf.Max(0f, Gain - 1f) / 1.2f);
    private float AlphaGain => Gain < 1f ? Gain : Mathf.Lerp(1f, opacityMultiplier, Mathf.Clamp01((Gain - 1f) / 1.2f));

    private void OnEnable() { nextScan = 0f; }

    private void LateUpdate()
    {
        if (!Application.isPlaying || Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + Mathf.Max(.1f, scanInterval);
        Scan();
    }

    private void Scan()
    {
        eligible.Clear(); activeParticles.Clear();
        exampleCounterfeit = "None available";
        counterfeitsFound = availableCounterfeits = brightenedParticleRenderers = renderersWithoutSupportedColor = 0;
        if (brightenParticles)
        {
            foreach (var fake in FindObjectsByType<DionysusFakeSource>(FindObjectsSortMode.None))
            {
                if (fake == null || !fake.isActiveAndEnabled || fake.gameObject.scene != gameObject.scene) continue;
                var source = fake.GetComponent<ElementSource>();
                if (source == null || source.IsWaterProxy) continue;
                counterfeitsFound++;
                if (!source.IsAvailable || source.IsDepleted) continue;
                availableCounterfeits++;
                if (availableCounterfeits == 1) exampleCounterfeit = source.transform.parent != null ? source.transform.parent.name : source.name;
                // Generated effectsAnchor is often a sibling of the ElementSource trigger.
                Transform root = source.effectsAnchor != null ? source.effectsAnchor : source.transform;
                foreach (var p in root.GetComponentsInChildren<ParticleSystem>(false)) AddParticle(p);
                if (source.embeddedFireParticles != null)
                    foreach (var p in source.embeddedFireParticles) AddParticle(p);
            }
        }

        // Revert only our own variants when a source is disabled, depleted, or replaced.
        stale.Clear();
        foreach (var r in touched)
            if (r == null || !eligible.Contains(r)) stale.Add(r);
        foreach (var r in stale)
        {
            if (r != null) RestoreRenderer(r);
            touched.Remove(r);
        }
        // Zero is an explicit visibility test; do not rely on the shader tint.
        hiddenForBrightnessTest = 0;
        stale.Clear();
        foreach (var pair in originalVisibility)
            if (pair.Key == null || !eligible.Contains(pair.Key) || Gain > 0f) stale.Add(pair.Key);
        foreach (var r in stale)
        {
            if (r != null) r.forceRenderingOff = originalVisibility[r];
            originalVisibility.Remove(r);
        }
        foreach (var r in eligible)
        {
            if (Gain <= 0f)
            {
                if (!originalVisibility.ContainsKey(r)) originalVisibility.Add(r, r.forceRenderingOff);
                r.forceRenderingOff = true;
                hiddenForBrightnessTest++;
            }
            if (BrightenRenderer(r)) { touched.Add(r); brightenedParticleRenderers++; }
            else renderersWithoutSupportedColor++;
        }
        staleParticles.Clear();
        foreach (var pair in particleOriginals)
            if (pair.Key == null || !activeParticles.Contains(pair.Key)) staleParticles.Add(pair.Key);
        foreach (var p in staleParticles)
        {
            if (p != null) RestoreParticle(p, particleOriginals[p]);
            particleOriginals.Remove(p);
        }
        bool brightnessChanged = !Mathf.Approximately(lastBrightness, Gain);
        bool changed = brightnessChanged || !Mathf.Approximately(lastLift, colorLift) || !Mathf.Approximately(lastOpacity, opacityMultiplier);
        foreach (var p in activeParticles)
        {
            bool alreadyTracked = particleOriginals.ContainsKey(p);
            if (changed || !alreadyTracked) TintParticle(p);
            if (alreadyTracked && brightnessChanged && restartParticlesOnBrightnessChange && Gain > 0f && p.isEmitting)
            {
                p.Clear(false);
                // Keep the existing emission state; new particles use the updated colors.
            }
        }
        lastLift = colorLift; lastOpacity = opacityMultiplier; lastBrightness = Gain;
        appliedBrightness = brightenParticles ? Gain : 1f;
        tintedParticleSystems = activeParticles.Count;
        // Recompute from unmodified original colors, never compound the multiplier.
        foreach (var pair in variants)
            if (pair.Key != null && pair.Value != null) ApplyBrightness(pair.Key, pair.Value);
    }

    private void AddParticle(ParticleSystem p)
    {
        if (p == null || !p.gameObject.activeInHierarchy) return;
        var r = p.GetComponent<ParticleSystemRenderer>();
        if (r != null && r.enabled) { eligible.Add(r); activeParticles.Add(p); }
    }

    private Color LiftParticleColor(Color c, bool boostAlpha = true)
    {
        // Keep the original hue; use a pastel highlight for fully saturated colors.
        // Black stays black, and transparent particles stay transparent.
        float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        if (peak > .0001f)
        {
            float target = Mathf.Max(peak, 1f);
            c.r = Mathf.Lerp(c.r, target, LiftAmount);
            c.g = Mathf.Lerp(c.g, target, LiftAmount);
            c.b = Mathf.Lerp(c.b, target, LiftAmount);
        }
        if (boostAlpha) c.a = Mathf.Clamp01(c.a * AlphaGain);
        return c;
    }

    private Gradient LiftGradient(Gradient original, bool boostAlpha)
    {
        if (original == null) return null;
        var result = new Gradient();
        var colors = original.colorKeys;
        var alpha = original.alphaKeys;
        for (int i = 0; i < colors.Length; i++) colors[i].color = LiftParticleColor(colors[i].color, false);
        if (boostAlpha)
            for (int i = 0; i < alpha.Length; i++) alpha[i].alpha = Mathf.Clamp01(alpha[i].alpha * AlphaGain);
        result.SetKeys(colors, alpha);
        result.mode = original.mode;
        return result;
    }

    private ParticleSystem.MinMaxGradient Lift(ParticleSystem.MinMaxGradient original, bool boostAlpha)
    {
        switch (original.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(LiftParticleColor(original.color, boostAlpha));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(LiftParticleColor(original.colorMin, boostAlpha), LiftParticleColor(original.colorMax, boostAlpha));
            case ParticleSystemGradientMode.TwoGradients:
                return new ParticleSystem.MinMaxGradient(LiftGradient(original.gradientMin, boostAlpha), LiftGradient(original.gradientMax, boostAlpha));
            default:
                var result = new ParticleSystem.MinMaxGradient(LiftGradient(original.gradient, boostAlpha));
                result.mode = original.mode;
                return result;
        }
    }

    private void TintParticle(ParticleSystem p)
    {
        if (!particleOriginals.TryGetValue(p, out ParticleColors original))
        {
            var lifetime = p.colorOverLifetime;
            original = new ParticleColors { start = p.main.startColor, lifetime = lifetime.color, lifetimeEnabled = lifetime.enabled };
            particleOriginals.Add(p, original);
        }
        var main = p.main;
        var overLife = p.colorOverLifetime;
        // Some effects use a colored start tint and a white lifetime gradient,
        // others reverse that arrangement. Lift both RGB tints, but boost alpha once.
        main.startColor = Lift(original.start, !original.lifetimeEnabled);
        if (original.lifetimeEnabled) overLife.color = Lift(original.lifetime, true);
    }

    private static void RestoreParticle(ParticleSystem p, ParticleColors original)
    {
        var main = p.main; main.startColor = original.start;
        if (original.lifetimeEnabled)
        { var lifetime = p.colorOverLifetime; lifetime.color = original.lifetime; }
    }

    [ContextMenu("DEBUG: Report Counterfeit Appearance (Play Mode)")]
    private void Report()
    {
        if (!Application.isPlaying) { Debug.Log("[COUNTERFEIT] Enter Play Mode to inspect live sources.", this); return; }
        Scan();
        Debug.Log($"[COUNTERFEIT] Found={counterfeitsFound}, available={availableCounterfeits}, particles={tintedParticleSystems}, supported materials={brightenedParticleRenderers}, unsupported={renderersWithoutSupportedColor}, brightness={appliedBrightness:F2}, hidden={hiddenForBrightnessTest}, example={exampleCounterfeit}", this);
    }

    private static bool HasSupportedColor(Material m)
    {
        if (m == null) return false;
        foreach (string property in TintProperties) if (m.HasProperty(property)) return true;
        return m.HasProperty(EmissionProperty);
    }

    private Color Boost(Color c)
    {
        float gain = Gain;
        // HDR gain plus a small color lift survives shaders that clamp HDR tints.
        Color lifted = LiftParticleColor(c);
        return new Color(lifted.r * gain, lifted.g * gain, lifted.b * gain, c.a);
    }

    private void ApplyBrightness(Material original, Material variant)
    {
        // Some shaders expose both _Color and _BaseColor. Modify each from its
        // original value, not from an already boosted color. Prefer URP's base tint.
        foreach (string property in TintProperties)
        {
            if (!original.HasProperty(property) || !variant.HasProperty(property)) continue;
            variant.SetColor(property, Boost(original.GetColor(property)));
            break;
        }
        if (original.HasProperty(EmissionProperty) && variant.HasProperty(EmissionProperty))
            variant.SetColor(EmissionProperty, Boost(original.GetColor(EmissionProperty)));
    }

    private bool BrightenRenderer(ParticleSystemRenderer r)
    {
        var slots = r.sharedMaterials;
        bool changed = false, supported = false;
        for (int i = 0; i < slots.Length; i++)
        {
            Material m = slots[i];
            if (m == null) continue;
            if (originals.ContainsKey(m)) { supported = true; continue; }
            if (!HasSupportedColor(m)) continue;
            supported = true;
            if (!variants.TryGetValue(m, out Material variant) || variant == null)
            {
                variant = new Material(m) { name = m.name + " (Counterfeit brighter runtime)", hideFlags = HideFlags.DontSave };
                ApplyBrightness(m, variant);
                variants[m] = variant;
                originals[variant] = m;
            }
            slots[i] = variant;
            changed = true;
        }
        if (changed) r.sharedMaterials = slots;
        return supported;
    }

    private void RestoreRenderer(ParticleSystemRenderer r)
    {
        var slots = r.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && originals.TryGetValue(slots[i], out Material original))
            { slots[i] = original; changed = true; }
        }
        if (changed) r.sharedMaterials = slots;
    }

    private void OnDisable()
    {
        foreach (var pair in originalVisibility) if (pair.Key != null) pair.Key.forceRenderingOff = pair.Value;
        originalVisibility.Clear();
        hiddenForBrightnessTest = 0; appliedBrightness = 1f;
        foreach (var r in touched) if (r != null) RestoreRenderer(r);
        foreach (var pair in particleOriginals) if (pair.Key != null) RestoreParticle(pair.Key, pair.Value);
        particleOriginals.Clear(); activeParticles.Clear(); staleParticles.Clear();
        tintedParticleSystems = 0; lastLift = lastOpacity = lastBrightness = -1f;
        touched.Clear(); eligible.Clear(); stale.Clear();
        foreach (var m in variants.Values) if (m != null) Destroy(m);
        variants.Clear(); originals.Clear();
        counterfeitsFound = availableCounterfeits = brightenedParticleRenderers = renderersWithoutSupportedColor = 0;
    }
}
