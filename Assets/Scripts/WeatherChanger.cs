using System;
using System.Collections.Generic;
using UnityEngine;

// Replacement for the existing WeatherChanger. Keep the same filename/meta file.
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class WeatherChanger : MonoBehaviour
{
    [Header("Weather")]
    public WeatherType newWeather = WeatherType.Rain;
    [Min(.1f)] public float lastsSeconds = 45f;
    [Min(0f)] public float pickupCooldown = 2f;
    [Header("Finite environmental resource")]
    [Min(1)] public int startingCharges = 3;
    [Tooltip("Include this cloud in the level's total environmental resource count.")]
    public bool countAsResource = true;
    [UnityEngine.Serialization.FormerlySerializedAs("countsForWrath")]
    [Tooltip("Allow this cloud to contribute to preferred-resource Wrath rules.")]
    public bool countForPreferredWrath = true;

    // Compatibility with RandomWeatherCloudSpawner and earlier callers.
    public bool countsForWrath
    {
        get => countForPreferredWrath;
        set => countForPreferredWrath = value;
    }
    [Tooltip("Optional element association for god-specific resource rules; no form is granted.")]
    public ElementData preferredElement;
    [SerializeField] private int remainingCharges;
    public int RemainingCharges => remainingCharges;
    public bool IsDepleted => remainingCharges <= 0;
    public bool IsAvailable => isActiveAndEnabled && !IsDepleted;
    public ElementData DefaultElement => preferredElement;
    public event Action<WeatherChanger> Depleted;

    [Header("Appearance")]
    public bool tintByWeather = true;
    public Color clearColor = new Color(1f, .81f, .30f);
    public Color snowColor = new Color(.72f, .94f, 1f);
    public Color rainColor = new Color(.24f, .55f, 1f);
    public Color stormColor = new Color(.62f, .24f, .95f);
    public Color depletedColor = new Color(.09f, .09f, .12f);
    public Renderer[] cloudRenderers;
    public ParticleSystem[] cloudParticles;
    public Light[] cloudLights;
    public bool logEvents = false;

    private Collider pickup;
    private MaterialPropertyBlock tint;
    private readonly HashSet<Collider> contacts = new HashSet<Collider>();
    private float nextPickup;
    private bool initialized;

    private void Awake()
    {
        pickup = GetComponent<Collider>();
        pickup.isTrigger = true;
        remainingCharges = Mathf.Max(1, startingCharges);
        tint = new MaterialPropertyBlock();
        if (cloudRenderers == null || cloudRenderers.Length == 0)
            cloudRenderers = GetComponentsInChildren<Renderer>(true);
        if (cloudParticles == null || cloudParticles.Length == 0)
            cloudParticles = GetComponentsInChildren<ParticleSystem>(true);
        if (cloudLights == null || cloudLights.Length == 0)
            cloudLights = GetComponentsInChildren<Light>(true);
        initialized = true;
        RefreshAppearance();
    }

    public void RefreshAppearance()
    {
        if (!initialized) return;
        Color c = IsDepleted ? depletedColor : WeatherColor();
        foreach (Renderer r in cloudRenderers)
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            if (!tintByWeather && !IsDepleted) continue;
            // Per-renderer overrides, never mutate the shared material assets.
            r.GetPropertyBlock(tint);
            tint.SetColor("_BaseColor", c);
            tint.SetColor("_Color", c);
            tint.SetColor("_EmissionColor", IsDepleted ? Color.black : c * .32f);
            r.SetPropertyBlock(tint);
            tint.Clear();
        }
        foreach (ParticleSystem ps in cloudParticles)
        {
            if (ps == null) continue;
            if (IsDepleted) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            else if (tintByWeather) { var main = ps.main; main.startColor = c; }
        }
        foreach (Light light in cloudLights)
        {
            if (light == null) continue;
            if (IsDepleted) light.enabled = false;
            else if (tintByWeather) light.color = c;
        }
        if (IsDepleted && pickup != null) pickup.enabled = false;
    }

    private Color WeatherColor()
    {
        switch (newWeather)
        {
            case WeatherType.Clear: return clearColor;
            case WeatherType.Snow: return snowColor;
            case WeatherType.Rain: return rainColor;
            case WeatherType.Storm: return stormColor;
            default: return Color.white;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerElements>() == null) return;
        contacts.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
        bool newVisit = contacts.Count == 0;
        contacts.Add(other);
        if (newVisit) TryActivate();
    }
    private void OnTriggerExit(Collider other) => contacts.Remove(other);
    private void OnDisable() => contacts.Clear();

    public bool TryActivate()
    {
        if (!Application.isPlaying || !IsAvailable || Time.timeScale <= 0f || Time.time < nextPickup) return false;
        if (WeatherManager.Instance == null) return false;
        // A finished scene should never consume more resources.
        foreach (var director in FindObjectsByType<EnvironmentWrathDirector>(FindObjectsSortMode.None))
            if (director.gameObject.scene == gameObject.scene && director.Finished) return false;
        // Use the forecast's priority/restore logic rather than competing with it.
        bool applied = LevelWeatherForecast.TryCloudOverride(this, newWeather, lastsSeconds);
        if (!applied) WeatherManager.Instance.ChangeWeather(newWeather, Mathf.Max(.1f, lastsSeconds));
        nextPickup = Time.time + Mathf.Max(0f, pickupCooldown);
        remainingCharges = Mathf.Max(0, remainingCharges - 1);
        if (logEvents) Debug.Log($"[WEATHER CLOUD] {newWeather}: {remainingCharges}/{startingCharges} charges left.", this);
        if (IsDepleted)
        {
            RefreshAppearance();
            Depleted?.Invoke(this);
        }
        return true;
    }
}
