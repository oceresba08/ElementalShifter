using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Decorative elemental prop. Glowing version grants an element on touch.
/// After its configured number of SUCCESSFUL Absorb calls, this individual
/// decoration depletes: it turns dark, stops its particles and cannot grant again.
/// Not an ElementSource: enemy siphoning and god depletion counters are unchanged.
/// Can be added automatically by UniversalDecorGenerator.
/// </summary>
public class ElementalDecorTouch : MonoBehaviour
{
    [Header("Element Granted On Touch")]
    public ElementData elementToGrant;
    [Tooltip("Requires a ParticleSystem somewhere in this decoration, so plain bushes cannot grant elements.")]
    public bool requireParticleSystem = true;
    public bool onlyOncePerVisit = true;
    [Min(0f)] public float cooldownSeconds = 8f;

    [Header("Depletion")]
    [Tooltip("The whole bush / crystal / flower root that will turn dark. Generator fills this automatically.")]
    public Transform visualRoot;
    [Tooltip("Number of successful transformations before this decoration becomes empty. 1 = one use.")]
    [Min(1)] public int maximumSuccessfulGrants = 1;
    public bool turnBlackWhenDepleted = true;
    public Color depletedColor = Color.black;
    public bool stopParticlesWhenDepleted = true;
    public bool disableLightsWhenDepleted = true;

    [Header("Optional Events")]
    public UnityEvent onElementGranted;
    public UnityEvent onDepleted;
    public bool logGrants = false;

    [Header("Runtime (read only)")]
    [SerializeField] private int remainingGrants;
    [SerializeField] private bool isDepleted;
    public int RemainingGrants => remainingGrants;
    public bool IsDepleted => isDepleted;

    private PlayerElements visitingPlayer;
    private bool grantedOnThisVisit;
    private float nextAvailableTime;
    private ParticleSystem particles;
    private Collider touchTrigger;
    private bool warnedNoParticles;

    private void Awake()
    {
        // Runtime state resets whenever the scene starts / a new generated copy is created.
        InitializeRuntimeState();
        touchTrigger = GetComponent<Collider>();
        if (touchTrigger == null || !touchTrigger.isTrigger)
            Debug.LogWarning("[DECOR] ElementalDecorTouch needs a trigger Collider on the SAME GameObject.", this);
    }

    // Generator calls this AFTER applying group settings, because AddComponent
    // invokes Awake immediately on runtime-created decorations.
    public void InitializeRuntimeState()
    {
        remainingGrants = Mathf.Max(1, maximumSuccessfulGrants);
        isDepleted = false;
        visitingPlayer = null;
        grantedOnThisVisit = false;
        nextAvailableTime = 0f;
    }

    private void Start()
    {
        if (visualRoot == null)
            visualRoot = transform.parent != null ? transform.parent : transform;
        FindParticles();
        if (requireParticleSystem && particles == null && !warnedNoParticles)
        {
            warnedNoParticles = true;
            Debug.LogWarning("[DECOR] No ParticleSystem found for " + name +
                ". Add particles or disable Require Particle System.", this);
        }
    }

    private void OnValidate()
    {
        maximumSuccessfulGrants = Mathf.Max(1, maximumSuccessfulGrants);
        cooldownSeconds = Mathf.Max(0f, cooldownSeconds);
    }

    private void OnTriggerEnter(Collider other) { TryGrant(other); }
    private void OnTriggerStay(Collider other) { TryGrant(other); }

    private void OnTriggerExit(Collider other)
    {
        if (other == null) return;
        PlayerElements player = other.GetComponentInParent<PlayerElements>();
        if (player == null || player != visitingPlayer) return;
        visitingPlayer = null;
        grantedOnThisVisit = false;
    }

    private void TryGrant(Collider other)
    {
        if (isDepleted || remainingGrants <= 0 || other == null ||
            elementToGrant == null || Time.time < nextAvailableTime)
            return;

        if (requireParticleSystem && particles == null)
        {
            FindParticles();
            if (particles == null) return;
        }

        PlayerElements player = other.GetComponentInParent<PlayerElements>();
        if (player == null) return;
        if (player != visitingPlayer)
        {
            visitingPlayer = player;
            grantedOnThisVisit = false;
        }
        if (onlyOncePerVisit && grantedOnThisVisit) return;

        // PlayerElements.Absorb respects shifting enabled, same-element checks,
        // fusion rules, Charge and transformation visuals. A rejected attempt
        // does NOT consume this object's remaining energy.
        if (!player.Absorb(elementToGrant)) return;

        grantedOnThisVisit = true;
        nextAvailableTime = Time.time + cooldownSeconds;
        remainingGrants = Mathf.Max(0, remainingGrants - 1);
        if (logGrants)
            Debug.Log("[DECOR] " + name + " granted " + elementToGrant.name +
                "; remaining=" + remainingGrants, this);
        onElementGranted?.Invoke();

        if (remainingGrants == 0) Deplete();
    }

    private void FindParticles()
    {
        // Prefer our own trigger children, then the full decorative root.
        particles = GetComponentInChildren<ParticleSystem>(true);
        if (particles == null)
        {
            Transform root = visualRoot != null ? visualRoot : transform.parent;
            if (root != null)
                particles = root.GetComponentInChildren<ParticleSystem>(true);
        }
    }

    [ContextMenu("DEBUG: Deplete This Decoration (Play Mode)")]
    public void Deplete()
    {
        if (!Application.isPlaying || isDepleted) return;
        isDepleted = true;
        remainingGrants = 0;
        Transform root = visualRoot != null ? visualRoot :
            (transform.parent != null ? transform.parent : transform);

        if (turnBlackWhenDepleted && root != null)
        {
            // MaterialPropertyBlock darkens only THIS instance; it doesn't alter
            // the shared tree/bush/crystal material used by other prefabs.
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || renderer is ParticleSystemRenderer) continue;
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", depletedColor);
                block.SetColor("_Color", depletedColor);
                block.SetColor("_TintColor", depletedColor);
                block.SetColor("_EmissionColor", Color.black);
                renderer.SetPropertyBlock(block);
            }
        }

        if (stopParticlesWhenDepleted && root != null)
        {
            foreach (ParticleSystem effect in root.GetComponentsInChildren<ParticleSystem>(true))
                if (effect != null)
                    effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (disableLightsWhenDepleted && root != null)
        {
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
                if (light != null) light.enabled = false;
        }

        // Leave the tree/bush colliders alone; only turn off the magical trigger.
        // Players can still bump into the depleted scenery.
        if (touchTrigger != null) touchTrigger.enabled = false;
        if (logGrants) Debug.Log("[DECOR] " + name + " depleted.", this);
        onDepleted?.Invoke();
    }
}
