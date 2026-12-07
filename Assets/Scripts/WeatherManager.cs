using System;
using UnityEngine;

public enum WeatherType { Clear, Rain, Snow, Storm }

[DisallowMultipleComponent]
public class WeatherManager : MonoBehaviour
{
    public static WeatherManager Instance { get; private set; }
    public WeatherType startingWeather = WeatherType.Clear;
    public WeatherType Current { get; private set; }
    public event Action<WeatherType> WeatherChanged;

    [Header("Runtime weather layers (read only)")]
    [SerializeField] private WeatherType backgroundWeather;
    [SerializeField] private bool wrathOverrideActive;
    [SerializeField] private WeatherType wrathWeather;
    [SerializeField] private bool cloudOverrideActive;
    [SerializeField] private WeatherType cloudWeather;
    [SerializeField] private float cloudSecondsRemaining;
    private float cloudEndsAt;
    private Component wrathOwner;

    public WeatherType BackgroundWeather => backgroundWeather;
    public bool CloudOverrideActive => cloudOverrideActive;
    public float CloudSecondsRemaining => cloudOverrideActive
        ? Mathf.Max(0f, cloudEndsAt - Time.time) : 0f;
    public bool WrathOverrideActive => wrathOverrideActive;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("Use one WeatherManager per scene.", this);
            enabled = false;
            return;
        }
        Instance = this;
        backgroundWeather = startingWeather;
        Current = startingWeather;
        cloudOverrideActive = false;
        wrathOverrideActive = false;
        cloudSecondsRemaining = 0f;
    }

    // Compatibility: old weather callers continue to work.
    // Positive duration = temporary override. Zero = new background weather.
    public void ChangeWeather(WeatherType weather, float durationSeconds)
    {
        if (durationSeconds > 0f)
            SetCloudOverride(weather, durationSeconds);
        else
            SetBackgroundWeather(weather);
    }

    public void SetBackgroundWeather(WeatherType weather)
    {
        backgroundWeather = weather;
        ApplyEffectiveWeather();
    }

    // Latest cloud wins; replacing a cloud never changes the background.
    public void SetCloudOverride(WeatherType weather, float durationSeconds)
    {
        if (!Application.isPlaying || Instance != this) return;
        cloudWeather = weather;
        cloudOverrideActive = true;
        cloudEndsAt = Time.time + Mathf.Max(0.1f, durationSeconds);
        cloudSecondsRemaining = CloudSecondsRemaining;
        ApplyEffectiveWeather();
    }

    public void SetWrathWeather(Component owner, WeatherType weather)
    {
        if (owner == null) return;
        wrathOwner = owner;
        wrathOverrideActive = true;
        wrathWeather = weather;
        ApplyEffectiveWeather();
    }

    public void ClearWrathWeather(Component owner)
    {
        if (!wrathOverrideActive || wrathOwner != owner) return;
        wrathOverrideActive = false;
        wrathOwner = null;
        ApplyEffectiveWeather();
    }

    private void Update()
    {
        if (Instance != this) return;
        bool changed = false;
        if (cloudOverrideActive)
        {
            cloudSecondsRemaining = CloudSecondsRemaining;
            if (cloudSecondsRemaining <= 0f)
            {
                cloudOverrideActive = false;
                changed = true;
            }
        }
        if (wrathOverrideActive && wrathOwner == null)
        {
            wrathOverrideActive = false;
            changed = true;
        }
        if (changed) ApplyEffectiveWeather();
    }

    private void ApplyEffectiveWeather()
    {
        WeatherType desired = cloudOverrideActive ? cloudWeather :
            wrathOverrideActive ? wrathWeather : backgroundWeather;
        if (Current == desired) return;
        Current = desired;
        WeatherChanged?.Invoke(Current);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
