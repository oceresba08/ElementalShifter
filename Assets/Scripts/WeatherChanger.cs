using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class WeatherChanger : MonoBehaviour
{
    public WeatherType newWeather = WeatherType.Storm;
    [Min(0f)] public float lastsSeconds = 45f;
    [Min(0f)] public float pickupCooldown = 2f;

    [Header("Environmental resource")]
    [Min(1)] public int startingCharges = 3;
    public bool countAsResource = true;
    [Tooltip("Optional: Rain counts as Water, Snow as Ice, Storm as Lightning for preferred-element Wrath. All counted clouds contribute to overall depletion regardless.")]
    public bool countForPreferredWrath = false;
    public Renderer[] persistentRenderers;
    public GameObject[] effectObjects;
    public Color depletedColor = Color.black;
    public bool logCharges = true;

    [Header("Runtime (read only)")]
    [SerializeField] private int remainingCharges;
    private bool initialized;
    private float nextAllowedTime;
    private Collider pickupCollider;
    public int RemainingCharges => initialized ? remainingCharges : Mathf.Max(1, startingCharges);
    public bool IsDepleted => initialized && remainingCharges <= 0;

    private void Awake()
    {
        pickupCollider = GetComponent<Collider>();
        pickupCollider.isTrigger = true;
        remainingCharges = Mathf.Max(1, startingCharges);
        initialized = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerElements>() != null) TryActivate();
    }

    public bool TryActivate()
    {
        WeatherManager manager = WeatherManager.Instance;
        if (!Application.isPlaying || !isActiveAndEnabled || !initialized || IsDepleted ||
            Time.time < nextAllowedTime || manager == null || !manager.isActiveAndEnabled ||
            manager.gameObject.scene != gameObject.scene) return false;
        nextAllowedTime = Time.time + Mathf.Max(.05f, pickupCooldown);
        manager.SetCloudOverride(newWeather, lastsSeconds > 0f ? lastsSeconds : 15f);
        remainingCharges--;
        if (IsDepleted) ApplyDepletedAppearance();
        if (logCharges) Debug.Log($"[WEATHER CLOUD] {name}: {remainingCharges}/{Mathf.Max(1, startingCharges)} charges remain. Override: {newWeather}.", this);
        return true;
    }

    private void ApplyDepletedAppearance()
    {
        // Keep the object and component active so the ledger retains its depleted entry.
        if (pickupCollider != null) pickupCollider.enabled = false;
        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null) r.enabled = false;
        }
        foreach (var light in GetComponentsInChildren<Light>(true)) light.enabled = false;
        if (effectObjects != null)
            foreach (var effect in effectObjects)
                if (effect != null && effect.transform.IsChildOf(transform) && effect.transform != transform)
                    effect.SetActive(false);
        Renderer[] models = persistentRenderers != null && persistentRenderers.Length > 0 ? persistentRenderers : GetComponentsInChildren<Renderer>(true);
        var block = new MaterialPropertyBlock();
        foreach (var r in models)
        {
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            for (int i = 0; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(block, i);
                block.SetColor("_BaseColor", depletedColor);
                block.SetColor("_Color", depletedColor);
                block.SetColor("_EmissionColor", Color.black);
                r.SetPropertyBlock(block, i);
                block.Clear();
            }
        }
        foreach (var trail in GetComponentsInChildren<TrailRenderer>(true)) { trail.emitting = false; trail.Clear(); trail.enabled = false; }
        foreach (var line in GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
    }

    [ContextMenu("TEST: Activate Weather Cloud (Play Mode)")]
    private void TestActivate() { TryActivate(); }
}
