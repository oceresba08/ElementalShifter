using System;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ElementSource : MonoBehaviour
{
    [Header("Shared weather transformations")]
    [Tooltip("Optional override. Otherwise loads Resources/ElementalWeatherRules.")]
    public ElementalWeatherRules weatherTransformRules;
    private GodWrathController lightningGod;
    private bool lastZeusWrath;
    private bool IsLightningSource => originalElement != null && originalElement.id == ElementId.Lightning;
    private bool ZeusWrathActive => lightningGod != null && lightningGod.god == GodWrathController.GreekGod.Zeus && lightningGod.WrathActive && (lightningGod.levelDirector == null || !lightningGod.levelDirector.Finished);

    private void FindLightningGod()
    {
        if (!IsLightningSource) return;
        foreach (GodWrathController candidate in FindObjectsByType<GodWrathController>(FindObjectsSortMode.None))
            if (candidate != null && candidate.gameObject.scene == gameObject.scene && candidate.god == GodWrathController.GreekGod.Zeus)
            { lightningGod = candidate; break; }
    }
    private bool automaticWeatherReplacement;
    private GameObject automaticWeatherAura;

    [Header("Default element")]
    public ElementData grantsElement;
    public bool requiresWeather;
    public WeatherType onlyDuring = WeatherType.Storm;
    public bool extinguishedByRainOrSnow;
    [Tooltip("Fire is unavailable in Rain, Storm and Snow even on older source prefabs. Disable only for a deliberately weatherproof fire.")]
    public bool automaticallyExtinguishFire = true;

    [Header("Embedded Elemental Visuals (optional)")]
    [Tooltip("Already-present elemental particles, not the separately spawned Default Aura Prefab.")]
    public ParticleSystem[] embeddedFireParticles;
    public Light[] embeddedFireLights;
    [Tooltip("Only elemental effect meshes (flames, sparks, magic). Never assign the physical source model.")]
    public Renderer[] fireOnlyRenderers;
    [Tooltip("Find active elemental particles and lights under this source at Awake. Generated prefabs also receive explicit references from the generator.")]
    public bool autoFindEmbeddedFireVisuals = true;

    [Header("Permanent object (never hidden)")]
    public Renderer[] persistentRenderers;
    [Tooltip("Only temporary flame/energy mesh renderers. NEVER logs, rocks, water basin, etc.")]
    public Renderer[] renderersToHide;

    [Header("Existing Rain / Storm replacement")]
    public ElementData wetReplacementElement;
    public bool replaceDuringRain = true;
    public bool replaceDuringStorm = true;
    public bool replaceDuringSnow = false;
    public bool replacementOverridesWeatherRestriction = true;

    [Header("Additional weather replacements")]
    [Tooltip("Optional override, e.g. Water -> Ice in snow.")]
    public ElementData snowReplacementElement;
    [Tooltip("Optional explicit rain element. If empty, uses Wet Replacement Element.")]
    public ElementData rainReplacementElement;
    [Tooltip("Optional explicit storm element. If empty, uses Wet Replacement Element.")]
    public ElementData stormReplacementElement;

    [Header("Element and collectible effects")]
    public Transform effectsAnchor;
    public GameObject defaultAuraPrefab;
    public GameObject wetAuraPrefab;
    public GameObject snowAuraPrefab;
    public GameObject stormAuraPrefab;
    [Tooltip("e.g. steam/smoke above extinguished logs. Visible when element cannot be collected.")]
    public GameObject unavailableEffectPrefab;
    public GameObject collectibleMarkerPrefab;
    public bool markerOnlyWhenAvailable = true;
    [Tooltip("Generated sources use the independent effects anchor scale for all particle systems.")]
    public bool forceHierarchyParticleScaling = false;

    [Header("Optional source mesh tint")]
    public Renderer tintRenderer;
    public bool tintWhenWet;
    public Color normalColor = Color.white;
    public Color wetColor = new Color(.43f, .29f, .18f, 1f);
    public bool tintWhenSnow;
    public Color snowColor = new Color(.7f, .9f, 1f, 1f);
    public bool tintWhenStorm;
    public Color stormColor = new Color(.38f, .43f, .6f, 1f);

    [Header("Depleted source appearance")]
    [Tooltip("Keep the physical source visible but give it a depleted appearance at zero charges.")]
    public bool tintWhenDepleted = true;
    [Tooltip("Also tint every assigned persistent renderer when depleted, without changing its normal color.")]
    public bool tintAllPersistentRenderersOnDepletion = false;
    [Tooltip("Editable depleted tint. Dark gray by default.")]
    public Color depletedColor = new Color(0.22f, 0.22f, 0.24f, 1f);
    [Tooltip("Optional opaque black material for shaders that need a custom replacement. If empty, a shared runtime black material is used.")]
    public Material depletedBlackMaterial;
    [SerializeField, Tooltip("Debug display only; editing does not change actual charges. Resets on scene load.")]
    private int remainingChargesDebug;
    private static Material sharedDepletedBlack;
    private bool blackApplied;

    [Header("Resource depletion")]
    [Min(1)] public int startingCharges = 3;
    [Min(0f)] public float absorbCooldown = .8f;
    public bool countsForWrath = true;
    [Header("Debugging")]
    public bool logCollectionAttempts = false;

    public event Action<ElementSource> Depleted;
    public event Action<PlayerElements, ElementData>
    CollectedByPlayer;
    private int landCharges;
    public int RemainingCharges { get => IsWaterProxy ? waterResource.ResourceChargesRemaining : landCharges; private set => landCharges = value; }
    public bool IsDepleted => RemainingCharges <= 0;
    public bool IsAvailable => isActiveAndEnabled && (IsWaterProxy ? waterResource.CanVoidDrain : !IsDepleted && weatherAvailable && grantsElement != null);
    private UniversalWaterGameplay waterResource;
    private bool primaryWaterProxy;
    private bool waterDepletionNotified;
    public bool IsWaterProxy => waterResource != null;
    public void ConfigureWaterProxy(UniversalWaterGameplay owner, bool primary)
    {
        waterResource = owner; primaryWaterProxy = primary; countsForWrath = false;
        SyncWaterProxy();
    }
    public void SyncWaterProxy()
    {
        if (!IsWaterProxy) return;
        grantsElement = waterResource.CurrentWaterElement;
        startingCharges = waterResource.StartingGrants;
        remainingChargesDebug = RemainingCharges;
        if (primaryWaterProxy && IsDepleted && !waterDepletionNotified)
        { waterDepletionNotified = true; Depleted?.Invoke(this); }
        else if (!IsDepleted) waterDepletionNotified = false;
    }
    public bool IsWetForm { get; private set; }
    public ElementData DefaultElement => IsWaterProxy ? waterResource.OriginalWaterElement : originalElement;
    public WeatherType CurrentWeather { get; private set; }

    private Collider sourceTrigger;
    private bool weatherAvailable;
    private float nextAbsorb;
    private ElementData originalElement;
    private GameObject auraInstance, markerInstance, unavailableInstance;
    private GameObject activeAuraPrefab;
    private MaterialPropertyBlock tintBlock;
    private WeatherManager subscribedWeather;
    private bool weatherInitialized;
    private bool collectedDuringContact;
    private GameObject activeMarkerPrefab;
    private GameObject activeUnavailablePrefab;
    private bool embeddedFireVisible = true;
    private readonly System.Collections.Generic.List<ParticleSystem> managedFireParticles = new System.Collections.Generic.List<ParticleSystem>();
    private readonly System.Collections.Generic.List<Light> managedFireLights = new System.Collections.Generic.List<Light>();
    private readonly System.Collections.Generic.List<Renderer> managedFireMeshes = new System.Collections.Generic.List<Renderer>();

    private void Awake()
    {
        sourceTrigger = GetComponent<Collider>();
        if (IsWaterProxy) { if (sourceTrigger != null) sourceTrigger.enabled = false; SyncWaterProxy(); return; }
        sourceTrigger.isTrigger = true;
        originalElement = grantsElement;
        FindLightningGod();
        if (weatherTransformRules == null)
            weatherTransformRules = Resources.Load<ElementalWeatherRules>("ElementalWeatherRules");
        RemainingCharges = Mathf.Max(1, startingCharges);
        remainingChargesDebug = RemainingCharges;
        tintBlock = new MaterialPropertyBlock();
        CacheEmbeddedFireVisuals();
    }

    private bool OriginalIsFire => originalElement != null && originalElement.id == ElementId.Fire;

    private void CacheEmbeddedFireVisuals()
    {
        // Legacy field names retained; all element types now use these references.
        if (embeddedFireParticles != null)
            foreach (var ps in embeddedFireParticles) AddFireParticle(ps);
        if (embeddedFireLights != null)
            foreach (var light in embeddedFireLights) AddFireLight(light);
        if (autoFindEmbeddedFireVisuals)
        {
            foreach (var ps in GetComponentsInChildren<ParticleSystem>(true)) AddFireParticle(ps);
            foreach (var light in GetComponentsInChildren<Light>(true)) AddFireLight(light);
        }
        if (fireOnlyRenderers != null)
            foreach (var renderer in fireOnlyRenderers)
                if (renderer != null && renderer.enabled && !managedFireMeshes.Contains(renderer))
                    managedFireMeshes.Add(renderer);
    }

    private void AddFireParticle(ParticleSystem ps)
    {
        if (ps == null || !ps.gameObject.activeInHierarchy || managedFireParticles.Contains(ps)) return;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        // Do not relight particles that the generator intentionally disabled.
        if (renderer != null && !renderer.enabled) return;
        if (!ps.emission.enabled || (!ps.main.playOnAwake && !ps.isPlaying)) return;
        managedFireParticles.Add(ps);
    }

    private void AddFireLight(Light light)
    {
        if (light != null && light.enabled && light.gameObject.activeInHierarchy && !managedFireLights.Contains(light))
            managedFireLights.Add(light);
    }

    private void SetEmbeddedFireVisible(bool visible)
    {
        if (embeddedFireVisible == visible) return;
        embeddedFireVisible = visible;
        foreach (var ps in managedFireParticles)
        {
            if (ps == null) continue;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null) renderer.enabled = visible;
            if (visible && ps.gameObject.activeInHierarchy) ps.Play(false);
            else ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        foreach (var light in managedFireLights)
            if (light != null) light.enabled = visible;
        foreach (var renderer in managedFireMeshes)
            if (renderer != null) renderer.enabled = visible;
    }

    [ContextMenu("DEBUG: Print Source Weather Status (Play Mode)")]
    public void DebugPrintSourceWeatherStatus()
    {
        if (!Application.isPlaying) return;
        Debug.Log($"[SOURCE] {name}: manager={(WeatherManager.Instance != null ? WeatherManager.Instance.Current.ToString() : "MISSING")}, local={CurrentWeather}, element={grantsElement}, available={IsAvailable}, charges={RemainingCharges}, managed embedded particles={managedFireParticles.Count}, flame meshes={managedFireMeshes.Count}, aura={(auraInstance != null ? auraInstance.name : "none")}", this);
    }

    private void Start()
    {
        if (IsWaterProxy) return;
        BindWeather(true);
    }

    private void Update()
    {
        if (IsWaterProxy) { SyncWaterProxy(); return; }
        // Also handles a manager that starts later or is replaced during a scene transition.
        if (!weatherInitialized || subscribedWeather != WeatherManager.Instance)
            BindWeather(true);
        else if ((subscribedWeather != null && CurrentWeather != subscribedWeather.Current) ||
                 (IsLightningSource && lastZeusWrath != ZeusWrathActive))
            Refresh(subscribedWeather != null ? subscribedWeather.Current : CurrentWeather);
    }

    private void BindWeather(bool refresh)
    {
        WeatherManager current = WeatherManager.Instance;
        if (subscribedWeather != current)
        {
            if (subscribedWeather != null) subscribedWeather.WeatherChanged -= Refresh;
            subscribedWeather = current;
            if (subscribedWeather != null) subscribedWeather.WeatherChanged += Refresh;
        }
        weatherInitialized = true;
        if (refresh) Refresh(current != null ? current.Current : WeatherType.Clear);
    }

    private void OnDestroy()
    {
        if (subscribedWeather != null) subscribedWeather.WeatherChanged -= Refresh;
    }

    public void Refresh(WeatherType weather)
    {
        if (IsWaterProxy) { SyncWaterProxy(); return; }
        CurrentWeather = weather;
        lastZeusWrath = ZeusWrathActive;
        // A changed weather-form may be collected on the next valid contact.
        ElementData previousElement = grantsElement;
        bool rain = weather == WeatherType.Rain;
        bool snow = weather == WeatherType.Snow;
        bool storm = weather == WeatherType.Storm;

        ElementData replacement = null;
        if (rain)
        {
            replacement = rainReplacementElement != null
                ? rainReplacementElement
                : replaceDuringRain ? wetReplacementElement : null;
        }
        else if (snow)
        {
            replacement = snowReplacementElement != null
                ? snowReplacementElement
                : replaceDuringSnow ? wetReplacementElement : null;
        }
        else if (storm)
        {
            replacement = stormReplacementElement != null
                ? stormReplacementElement
                : replaceDuringStorm ? wetReplacementElement : null;
        }

        // Shared rules are authoritative for Earth, Nature and Water when configured.
        automaticWeatherReplacement = false;
        automaticWeatherAura = null;
        if (weatherTransformRules != null)
        {
            ElementData sharedReplacement = weatherTransformRules.GetReplacement(
                originalElement, weather, out automaticWeatherAura);
            if (sharedReplacement != null)
            {
                replacement = sharedReplacement;
                automaticWeatherReplacement = true;
            }
        }
        // Lightning is a dedicated storm resource; weather never changes it into another element.
        if (IsLightningSource)
        {
            replacement = null;
            automaticWeatherReplacement = false;
            automaticWeatherAura = null;
        }
        IsWetForm = replacement != null;
        grantsElement = replacement != null ? replacement : originalElement;
        if (grantsElement != previousElement)
        {
            collectedDuringContact = false;
            nextAbsorb = 0f;
        }

        bool wet = rain || snow || storm;
        bool blockFire = automaticallyExtinguishFire && wet &&
            grantsElement != null && grantsElement.id == ElementId.Fire;

        bool defaultAllowed =
            (!requiresWeather || weather == onlyDuring) &&
            (!extinguishedByRainOrSnow || (!rain && !snow && !storm));
        weatherAvailable = (replacement != null &&
            replacementOverridesWeatherRestriction) || defaultAllowed;

        // Explicit wet-form replacements (e.g. Steam) still work, but a
        // Fire element itself cannot remain collectible in wet weather.
        if (blockFire) weatherAvailable = false;
        // Independent of the old per-source Requires Weather settings.
        if (IsLightningSource)
            weatherAvailable = storm || ZeusWrathActive;
        else if (grantsElement != null && grantsElement.id == ElementId.Lightning)
            weatherAvailable = weatherAvailable && storm;

        bool available = IsAvailable;
        if (!available) collectedDuringContact = false;
        if (sourceTrigger != null) sourceTrigger.enabled = available;

        // Persistent source meshes remain visible regardless of availability.
        // Hide ONLY transient visual meshes, never the physical object.
        if (renderersToHide != null)
            foreach (Renderer r in renderersToHide)
                if (r != null) r.enabled = available && !automaticWeatherReplacement && (!OriginalIsFire || (grantsElement != null && grantsElement.id == ElementId.Fire));

        SetEmbeddedFireVisible(available && !automaticWeatherReplacement && (!OriginalIsFire || (grantsElement != null && grantsElement.id == ElementId.Fire)));

        GameObject aura = ChooseAura(weather, replacement);
        SetEffect(ref auraInstance, available ? aura : null, ref activeAuraPrefab);

        GameObject marker = collectibleMarkerPrefab != null &&
            (!markerOnlyWhenAvailable || available) && (!IsLightningSource || available) && !IsDepleted
            ? collectibleMarkerPrefab : null;
        SetEffect(ref markerInstance, marker, ref activeMarkerPrefab);
        SetEffect(ref unavailableInstance,
            !available && !IsDepleted && !IsLightningSource && (!OriginalIsFire || unavailableEffectPrefab != aura)
                ? unavailableEffectPrefab : null,
            ref activeUnavailablePrefab);
        if (IsDepleted)
        {
            StopAllEmbeddedEffects();
            ApplyDepletedBlack();
        }
        else UpdateTint(weather);
    }

    private GameObject ChooseAura(WeatherType weather, ElementData replacement)
    {
        if (automaticWeatherReplacement && replacement != null)
            return automaticWeatherAura != null ? automaticWeatherAura : replacement.loopingAuraPrefab;
        if (replacement == null) return defaultAuraPrefab != null
            ? defaultAuraPrefab : originalElement != null ? originalElement.loopingAuraPrefab : null;

        if (weather == WeatherType.Snow)
            return snowAuraPrefab != null ? snowAuraPrefab : replacement.loopingAuraPrefab;
        if (weather == WeatherType.Storm && stormReplacementElement != null)
            return stormAuraPrefab != null ? stormAuraPrefab : replacement.loopingAuraPrefab;
        if (weather == WeatherType.Storm && stormAuraPrefab != null)
            return stormAuraPrefab;
        return wetAuraPrefab != null ? wetAuraPrefab : replacement.loopingAuraPrefab;
    }

    private void SetEffect(ref GameObject instance, GameObject desired, ref GameObject previous)
    {
        if (instance != null && previous != desired)
        {
            instance.SetActive(false);
            Destroy(instance);
            instance = null;
        }
        if (desired == null && instance != null)
        {
            instance.SetActive(false);
            Destroy(instance);
            instance = null;
        }
        if (instance == null && desired != null)
            instance = Spawn(desired);
        previous = desired;
    }

    private GameObject Spawn(GameObject prefab)
    {
        Transform parent = effectsAnchor != null ? effectsAnchor : transform;
        GameObject obj = Instantiate(prefab, parent);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localRotation = Quaternion.identity;
        if (forceHierarchyParticleScaling)
        {
            // Source effects are visual only; they must not block the player or AI.
            foreach (Collider col in obj.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (ParticleSystem ps in obj.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
        }
        return obj;
    }

    private void StopAllEmbeddedEffects()
    {
        if (embeddedFireParticles != null)
            foreach (var ps in embeddedFireParticles) StopParticle(ps);
        if (embeddedFireLights != null)
            foreach (var light in embeddedFireLights) if (light != null) light.enabled = false;
        if (autoFindEmbeddedFireVisuals)
        {
            foreach (var ps in GetComponentsInChildren<ParticleSystem>(true)) StopParticle(ps);
            foreach (var light in GetComponentsInChildren<Light>(true)) light.enabled = false;
        }
        if (fireOnlyRenderers != null)
            foreach (var renderer in fireOnlyRenderers) if (renderer != null) renderer.enabled = false;
        if (renderersToHide != null)
            foreach (var renderer in renderersToHide) if (renderer != null) renderer.enabled = false;
    }

    private static void StopParticle(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var emission = ps.emission; emission.enabled = false;
        var main = ps.main; main.playOnAwake = false;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        if (renderer != null) renderer.enabled = false;
    }

    private Material GetBlackMaterial()
    {
        if (depletedBlackMaterial != null) return depletedBlackMaterial;
        if (sharedDepletedBlack != null) return sharedDepletedBlack;
        // URP Unlit makes the depleted state unmistakable, even on textured/emissive models.
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) return null;
        sharedDepletedBlack = new Material(shader) { name = "Runtime_DepletedBlack", hideFlags = HideFlags.DontSave };
        if (sharedDepletedBlack.HasProperty("_BaseColor")) sharedDepletedBlack.SetColor("_BaseColor", Color.black);
        if (sharedDepletedBlack.HasProperty("_Color")) sharedDepletedBlack.SetColor("_Color", Color.black);
        if (sharedDepletedBlack.HasProperty("_EmissionColor")) sharedDepletedBlack.SetColor("_EmissionColor", Color.black);
        return sharedDepletedBlack;
    }

    private void ApplyDepletedBlack()
    {
        if (blackApplied) return;
        blackApplied = true;
        var meshes = new System.Collections.Generic.HashSet<Renderer>();
        if (persistentRenderers != null)
            foreach (Renderer r in persistentRenderers) if (r != null) meshes.Add(r);
        if (tintRenderer != null) meshes.Add(tintRenderer);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) meshes.Add(r);
        Material black = GetBlackMaterial();
        foreach (Renderer r in meshes)
        {
            if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            if (fireOnlyRenderers != null && Array.IndexOf(fireOnlyRenderers, r) >= 0) continue;
            if (renderersToHide != null && Array.IndexOf(renderersToHide, r) >= 0) continue;
            if (black == null) { ApplyTint(r, Color.black); continue; }
            // Replace the materials on this instance only; original shared assets stay untouched.
            Material[] slots = r.sharedMaterials;
            r.SetPropertyBlock(null);
            for (int i = 0; i < slots.Length; i++)
            {
                r.SetPropertyBlock(null, i);
                slots[i] = black;
            }
            r.sharedMaterials = slots;
        }
    }

    [ContextMenu("TEST: Drain One Charge (Play Mode)")]
    private void TestDrainOneCharge()
    {
        if (!Application.isPlaying) return;
        if (!TryDrainCharge()) Debug.LogWarning("[SOURCE] Cannot drain an unavailable source.", this);
        DebugPrintSourceWeatherStatus();
    }

    private void UpdateTint(WeatherType weather)
    {
        if (tintAllPersistentRenderersOnDepletion && tintWhenDepleted && IsDepleted && persistentRenderers != null)
        {
            foreach (Renderer renderer in persistentRenderers)
                if (renderer != null) ApplyTint(renderer, depletedColor);
        }
        if (tintRenderer == null) return;
        // Depletion overrides weather tint and stays until the source is reset.
        Color color = IsDepleted && tintWhenDepleted ? depletedColor : normalColor;
        if (!IsDepleted || !tintWhenDepleted)
        {
            if (weather == WeatherType.Snow && tintWhenSnow) color = snowColor;
            else if (weather == WeatherType.Storm && tintWhenStorm) color = stormColor;
            else if (weather == WeatherType.Storm && tintWhenWet && IsWetForm) color = wetColor;
            else if (weather == WeatherType.Rain && tintWhenWet) color = wetColor;
        }
        ApplyTint(tintRenderer, color);
    }

    private void ApplyTint(Renderer renderer, Color color)
    {
        if (tintBlock == null) tintBlock = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(tintBlock);
        tintBlock.SetColor("_BaseColor", color);
        tintBlock.SetColor("_Color", color);
        if (IsDepleted) tintBlock.SetColor("_EmissionColor", Color.black);
        renderer.SetPropertyBlock(tintBlock);
        // Indexed material blocks override the renderer-wide block, so update
        // any that already exist without touching shared materials.
        int materialCount = renderer.sharedMaterials.Length;
        for (int i = 0; i < materialCount; i++)
        {
            renderer.GetPropertyBlock(tintBlock, i);
            if (tintBlock.isEmpty) continue;
            tintBlock.SetColor("_BaseColor", color);
            tintBlock.SetColor("_Color", color);
            if (IsDepleted) tintBlock.SetColor("_EmissionColor", Color.black);
            renderer.SetPropertyBlock(tintBlock, i);
        }
    }

    public bool TryDrainCharge()
    {
        if (!IsAvailable) return false;
        if (IsWaterProxy) return waterResource.TryDrainByVoid();
        ConsumeCharge();
        return true;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryCollectFromPlayer(other);
    }

    // If Absorb rejected the initial contact (e.g. shifting was disabled),
    // retry while the player stays within the trigger. One successful
    // collection is allowed per contact, so standing still cannot empty it.
    private void OnTriggerStay(Collider other)
    {
        TryCollectFromPlayer(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<PlayerElements>() != null)
            collectedDuringContact = false;
    }

    private void TryCollectFromPlayer(Collider other)
    {
        if (IsWaterProxy || !isActiveAndEnabled) return;

        PlayerElements player = other.GetComponentInParent<PlayerElements>();
        if (player == null) return;


        ElementData equipped = player.Current;

        if (equipped != null && grantsElement != null &&
            (equipped == grantsElement ||
             equipped.id == grantsElement.id))
        {
            return;
        }


        if (!IsAvailable)
        {
            if (logCollectionAttempts && Time.time >= nextAbsorb)
            {
                Debug.Log($"{name}: unavailable (weather={CurrentWeather}, depleted={IsDepleted}, element={grantsElement})", this);
                nextAbsorb = Time.time + 1f;
            }
            return;
        }

        if (collectedDuringContact || Time.time < nextAbsorb)
            return;

        bool accepted = player.Absorb(grantsElement);
        nextAbsorb = Time.time + Mathf.Max(0.15f, absorbCooldown);

        if (logCollectionAttempts)
            Debug.Log($"{name}: player Absorb({grantsElement.name}) returned {accepted}; charges before={RemainingCharges}", this);

        if (!accepted) return;

        collectedDuringContact = true;

        CollectedByPlayer?.Invoke(player, grantsElement);

        ConsumeCharge();
    }

    private void ConsumeCharge()
    {
        if (!IsAvailable) return;
        RemainingCharges--;
        remainingChargesDebug = RemainingCharges;
        if (IsDepleted)
        {
            // Complete the visual transition before a listener can finish/pause the trial.
            Refresh(WeatherManager.Instance != null
                ? WeatherManager.Instance.Current : WeatherType.Clear);
            Depleted?.Invoke(this);
        }
    }
}
