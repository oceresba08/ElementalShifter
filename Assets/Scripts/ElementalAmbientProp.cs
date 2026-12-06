using UnityEngine;

/// <summary>
/// Decorative elemental object; NOT an ElementSource. No charges, no depletion,
/// and not counted as a resource by god Wrath or Void absorption systems.
/// Supply optional light/particles on the prefab to bring it to life.
/// </summary>
public class ElementalAmbientProp : MonoBehaviour
{
    public ElementId element = ElementId.Nature;
    public Transform player;
    [Header("Optional prefab effects")]
    public Light accentLight;
    public ParticleSystem particles;
    [Min(.1f)] public float activationDistance = 15f;
    [Min(0f)] public float pulseSpeed = 1.3f;
    [Range(0f, 1f)] public float pulseAmount = .2f;
    public bool particlesOnlyWhenNear = true;

    private float originalIntensity;
    private bool particlesPreviouslyActive;
    private float nextCheck;
    private bool nearby;

    private void Awake()
    {
        if (accentLight != null) originalIntensity = accentLight.intensity;
    }

    private void Start()
    {
        if (player == null)
        {
            PlayerElements found = FindFirstObjectByType<PlayerElements>();
            if (found != null) player = found.transform;
        }
    }

    private void Update()
    {
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + .35f;
            nearby = player == null || (player.position - transform.position).sqrMagnitude <= activationDistance * activationDistance;
            if (particlesOnlyWhenNear && particles != null && nearby != particlesPreviouslyActive)
            {
                if (nearby) particles.Play();
                else particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                particlesPreviouslyActive = nearby;
            }
        }
        if (accentLight != null)
        {
            float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed * 2f * Mathf.PI) * pulseAmount;
            accentLight.intensity = nearby ? originalIntensity * pulse : 0f;
        }
    }
}
