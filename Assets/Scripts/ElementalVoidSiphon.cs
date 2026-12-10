using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(EnemyLayers))]
public class ElementalVoidSiphon : MonoBehaviour
{
    [Header("Absorption")]
    [Min(0.5f)] public float drainRange = 3.5f;
    [Min(0.5f)] public float secondsPerCharge = 8f;
    [Min(0.1f)] public float rescanInterval = 1f;
    [Min(1)] public int chargesToEvolve = 3;
    [Min(1)] public int maximumLayers = 3;
    [Min(0f)] public float evolutionCooldown = 12f;

    [Header("Player Interruption")]
    public bool onlyStealWhenPlayerFar = true;
    [Min(0f)] public float playerSafeDistance = 5f;
    public Transform player;

    [Header("Absorption Interruption")]
    [Min(0f)] public float interruptionSeconds = 3f;

    [Header("Dionysus: Counterfeit Sources")]
    [Tooltip("Fake sources remain selectable until this enemy inspects them up close.")]
    public bool inspectFakeSources = true;
    [Min(0f)] public float fakeInspectionSeconds = 1.5f;
    [Tooltip("Prevent this enemy from revisiting counterfeit sources it already discovered.")]
    public bool rememberDiscoveredFakes = true;
    public bool logFakeDiscoveries = true;

    [Header("Water Navigation")]
    public bool requireReachableWaterAccess = true;
    [Min(.1f)] public float waterAccessSnapDistance = 1.5f;
    private NavMeshAgent navAgent;
    private NavMeshPath waterPath;

    [Header("Optional Status")]
    public TMPro.TMP_Text statusText;

    private float interruptedUntil;
    public bool IsInterrupted => Time.time < interruptedUntil;
    public float InterruptionRemaining => Mathf.Max(0f, interruptedUntil - Time.time);

    public event Action AbsorptionInterrupted;
    public event Action<ElementData> ChargeStolen;
    public event Action<ElementData, float> AbsorptionPulse;
    public event Action<ElementSource> FakeSourceDiscovered;

    private EnemyLayers layers;
    private ElementSource target;
    private ElementData pendingElement;
    private int storedCharges;
    private bool isSeeking;
    private float nextScan;
    private float nextDrain;
    private float nextEvolution;

    private ElementSource inspectingFake;
    private float inspectionEndTime;
    private readonly HashSet<ElementSource> discoveredFakes = new HashSet<ElementSource>();

    public ElementSource TargetSource => target;
    public ElementData PendingElement => pendingElement;
    public ElementData TargetElement => pendingElement;
    public int StoredCharges => storedCharges;
    public bool IsSeeking => isSeeking;
    public bool CanSeekResource => layers != null &&
        layers.CurrentLayer != null &&
        layers.RemainingLayers < maximumLayers && !IsInterrupted;

    private void Awake()
    {
        layers = GetComponent<EnemyLayers>();
        navAgent = GetComponent<NavMeshAgent>();
        waterPath = new NavMeshPath();
    }

    private void Start()
    {
        nextDrain = Time.time + secondsPerCharge;
    }

    public void SetSeeking(bool allowed)
    {
        if (isSeeking == allowed) return;
        isSeeking = allowed;
        if (!allowed)
        {
            target = null;
            ClearInspection();
            AbsorptionPulse?.Invoke(null, 0f);
        }
        else
        {
            nextScan = 0f;
            nextDrain = Time.time + secondsPerCharge;
        }
    }

    public void InterruptAbsorption() => InterruptAbsorption(interruptionSeconds);

    public void InterruptAbsorption(float duration)
    {
        if (layers == null || layers.CurrentLayer == null) return;
        interruptedUntil = Mathf.Max(interruptedUntil,
            Time.time + Mathf.Max(0f, duration));
        nextDrain = interruptedUntil + secondsPerCharge;
        target = null;
        isSeeking = false;
        nextScan = 0f;
        ClearInspection();
        AbsorptionPulse?.Invoke(null, 0f);
        AbsorptionInterrupted?.Invoke();
        SetStatus("DISRUPTED!");
        Debug.Log(name + " was interrupted until " + interruptedUntil, this);
    }

    private void Update()
    {
        if (layers == null || layers.CurrentLayer == null ||
            layers.RemainingLayers >= maximumLayers)
        {
            StopAbsorbing();
            SetStatus("MAX LAYERS");
            return;
        }

        if (IsInterrupted)
        {
            AbsorptionPulse?.Invoke(null, 0f);
            SetStatus("DISRUPTED!");
            return;
        }

        if (!isSeeking)
        {
            AbsorptionPulse?.Invoke(null, 0f);
            return;
        }

        FindPlayerIfNeeded();
        if (onlyStealWhenPlayerFar && player != null &&
            Vector3.Distance(transform.position, player.position) < playerSafeDistance)
        {
            StopAbsorbing();
            SetStatus("VOID ALERT");
            return;
        }

        if (target != null && (!IsSourceUsable(target) || (pendingElement != null && target.grantsElement != pendingElement)))
        {
            target = null;
            ClearInspection();
            nextScan = 0f;
            nextDrain = Time.time + secondsPerCharge;
        }

        if (target == null && Time.time >= nextScan)
        {
            nextScan = Time.time + rescanInterval;
            ChooseTargetSource();
        }

        if (target == null)
        {
            AbsorptionPulse?.Invoke(null, 0f);
            SetStatus("SEARCHING");
            return;
        }

        if (storedCharges >= chargesToEvolve)
        {
            if (Time.time >= nextEvolution) TryCompleteLayer();
            else SetStatus("EVOLUTION COOLDOWN");
            return;
        }

        float distance = Vector3.Distance(transform.position, target.transform.position);
        if (distance > drainRange)
        {
            nextDrain = Time.time + secondsPerCharge;
            ClearInspection();
            AbsorptionPulse?.Invoke(null, 0f);
            SetStatus("SEEKING " + (pendingElement != null ? pendingElement.name : "SOURCE"));
            return;
        }

        // The fake looks valid from a distance. Only detect it once close enough.
        if (inspectFakeSources && target.GetComponent<DionysusFakeSource>() != null)
        {
            InspectCounterfeit();
            return;
        }

        ClearInspection();
        float remainingTime = Mathf.Max(0f, nextDrain - Time.time);
        float progress = Mathf.Clamp01(1f - remainingTime /
            Mathf.Max(0.1f, secondsPerCharge));
        AbsorptionPulse?.Invoke(pendingElement, progress);
        SetStatus("ABSORBING " + pendingElement.name + " " +
            storedCharges + "/" + chargesToEvolve);

        if (Time.time < nextDrain) return;
        nextDrain = Time.time + secondsPerCharge;

        if (!IsSourceUsable(target))
        {
            target = null;
            nextScan = 0f;
            return;
        }

        // Extra defense: never drain a source that became counterfeit mid-absorption.
        if (inspectFakeSources && target.GetComponent<DionysusFakeSource>() != null)
        {
            InspectCounterfeit();
            return;
        }

        ElementData stolenElement = target.grantsElement;
        if (stolenElement != pendingElement)
        {
            target = null;
            nextScan = 0f;
            return;
        }

        if (!target.TryDrainCharge())
        {
            target = null;
            nextScan = 0f;
            return;
        }

        storedCharges++;
        bool depleted = target.IsDepleted;
        if (depleted)
        {
            target = null;
            nextScan = 0f;
        }

        if (storedCharges >= chargesToEvolve && Time.time >= nextEvolution)
            TryCompleteLayer();

        ChargeStolen?.Invoke(stolenElement);
    }

    private void InspectCounterfeit()
    {
        if (inspectingFake != target)
        {
            inspectingFake = target;
            inspectionEndTime = Time.time + Mathf.Max(0f, fakeInspectionSeconds);
        }

        AbsorptionPulse?.Invoke(null, 0f);
        SetStatus("INSPECTING SOURCE?");
        if (Time.time < inspectionEndTime) return;

        ElementSource fake = target;
        if (rememberDiscoveredFakes) discoveredFakes.Add(fake);
        if (logFakeDiscoveries)
            Debug.Log("[DIONYSUS] " + name + " discovered FAKE source " + fake.name +
                " and gained no charge.", this);

        FakeSourceDiscovered?.Invoke(fake);
        target = null;
        ClearInspection();
        nextScan = 0f;
        nextDrain = Time.time + secondsPerCharge;
        SetStatus("FAKE! SEARCHING AGAIN");
        // Keep pendingElement and previously stored real charges: this was a failed
        // collection, not a change of elemental target.
    }

    private void ClearInspection()
    {
        inspectingFake = null;
        inspectionEndTime = 0f;
    }

    private bool IsSourceUsable(ElementSource source)
    {
        return source != null && source.IsAvailable &&
            source.grantsElement != null &&
            (!rememberDiscoveredFakes || !discoveredFakes.Contains(source));
    }

    private void ChooseTargetSource()
    {
        ElementSource chosen = FindClosestSource(pendingElement);
        if (chosen == null)
        {
            chosen = FindClosestSource(null);
            if (chosen != null && pendingElement != chosen.grantsElement)
            {
                pendingElement = chosen.grantsElement;
                storedCharges = 0;
                Debug.Log(name + " changed target element to " +
                    pendingElement.name, this);
            }
        }

        target = chosen;
        if (target != null)
        {
            if (pendingElement == null) pendingElement = target.grantsElement;
            nextDrain = Time.time + secondsPerCharge;
            ClearInspection();
            SetStatus("TARGET: " + pendingElement.name);
        }
    }

    private ElementSource FindClosestSource(ElementData desired)
    {
        ElementSource bestSource = null;
        float bestDistance = float.PositiveInfinity;
        ElementSource[] sources = FindObjectsByType<ElementSource>(FindObjectsSortMode.None);
        foreach (ElementSource source in sources)
        {
            if (!IsSourceUsable(source)) continue;
            if (desired != null && source.grantsElement != desired) continue;
            if (source.IsWaterProxy && requireReachableWaterAccess && !ReachableWater(source)) continue;
            float distance = (source.transform.position - transform.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestSource = source;
            }
        }
        return bestSource;
    }

    private bool ReachableWater(ElementSource source)
    {
        // Athena uses physics navigation; do not impose a NavMesh on it.
        if (navAgent == null || !navAgent.enabled) return true;
        if (!navAgent.isOnNavMesh) return false;
        var filter = new NavMeshQueryFilter { agentTypeID = navAgent.agentTypeID, areaMask = navAgent.areaMask };
        if (!NavMesh.SamplePosition(source.transform.position, out NavMeshHit hit, waterAccessSnapDistance, filter)) return false;
        return navAgent.CalculatePath(hit.position, waterPath) && waterPath.status == NavMeshPathStatus.PathComplete;
    }

    private void TryCompleteLayer()
    {
        if (pendingElement == null) return;
        if (layers.TryAddOuterLayer(pendingElement, maximumLayers))
        {
            Debug.Log(name + " evolved into " + pendingElement.name, this);
            SetStatus("VOID EVOLVED!");
            storedCharges = 0;
            pendingElement = null;
            target = null;
            ClearInspection();
            nextEvolution = Time.time + evolutionCooldown;
            nextScan = 0f;
            AbsorptionPulse?.Invoke(null, 0f);
        }
    }

    private void StopAbsorbing()
    {
        target = null;
        ClearInspection();
        AbsorptionPulse?.Invoke(null, 0f);
    }

    private void FindPlayerIfNeeded()
    {
        if (player != null) return;
        PlayerElements found = FindFirstObjectByType<PlayerElements>();
        if (found != null) player = found.transform;
    }

    private void SetStatus(string message)
    {
        if (statusText != null && statusText.text != message)
            statusText.text = message;
    }
}
