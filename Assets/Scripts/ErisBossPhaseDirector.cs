using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Eris Level 10 boss orchestration only:
/// 50% of ORIGINAL enemies defeated = 1 random non-Eris imitation;
/// 100% = Eris + 2 MORE distinct non-Eris imitations.
/// ErisChaosDirector remains the sole owner of buffs/reinforcements/victory gating.
/// Does not spawn hazards or edit the arena/NavMesh.
/// </summary>
public class ErisBossPhaseDirector : MonoBehaviour
{
    public enum BossPhase { Waiting, Amused, FirstImitation, FinalChaos }

    [Header("Scene References")]
    public ErisAngerDirector angerDirector;
    public ErisWrathRegistry wrathRegistry;
    public ErisChaosDirector chaosDirector;

    [Header("Selection Rules")]
    [Tooltip("Skip copied god adapters with neither a prefab nor an On Wrath Begin event. Recommended ON until all gods are configured.")]
    public bool onlySelectConfiguredWraths = true;
    [Tooltip("Require three different enabled imitation gods to be configured. If fewer exist, activate what is available and log a warning.")]
    public bool warnIfFewerThanThreeImitations = true;
    [Tooltip("Optional: exclude a particular god during testing. Eris is always excluded from copied Wraths.")]
    public ErisArenaWrath.God[] excludedImitations = new ErisArenaWrath.God[0];

    [Header("Boss Phase Presentation (optional)")]
    public TMP_Text phaseAnnouncement;
    [Min(0.1f)] public float announcementSeconds = 3.5f;
    public UnityEvent onFirstImitation;
    public UnityEvent onFinalChaos;

    [Header("Diagnostics (read only while playing)")]
    [SerializeField] private BossPhase currentPhase = BossPhase.Waiting;
    [SerializeField] private List<ErisArenaWrath.God> chosenImitations = new List<ErisArenaWrath.God>();
    [SerializeField] private bool erisWrathRegistered;
    public bool logEvents = true;

    public BossPhase CurrentPhase => currentPhase;
    public int ImitationsStarted => chosenImitations.Count;
    public bool ErisWrathRegistered => erisWrathRegistered;

    private bool subscribed;
    private Coroutine announcementRoutine;

    private void Start()
    {
        if (angerDirector == null) angerDirector = FindFirstObjectByType<ErisAngerDirector>();
        if (wrathRegistry == null) wrathRegistry = FindFirstObjectByType<ErisWrathRegistry>();
        if (chaosDirector == null) chaosDirector = FindFirstObjectByType<ErisChaosDirector>();

        if (angerDirector == null || wrathRegistry == null)
        {
            Debug.LogError("[ERIS PHASE 5] Assign Anger Director and Wrath Registry.", this);
            enabled = false;
            return;
        }
        if (chaosDirector == null)
            Debug.LogWarning("[ERIS PHASE 5] ErisChaosDirector not found: buffs, reinforcements and victory gating must still be configured separately.", this);

        currentPhase = BossPhase.Amused;
        angerDirector.HalfwayAngerReached += StartFirstImitation;
        angerDirector.MaximumAngerReached += StartFinalChaos;
        subscribed = true;

        // Safe for a director added/enabled after the thresholds have already been reached.
        if (angerDirector.MaximumReached) StartFinalChaos();
        else if (angerDirector.HalfwayReached) StartFirstImitation();
    }

    private void StartFirstImitation()
    {
        if (currentPhase >= BossPhase.FirstImitation) return;
        currentPhase = BossPhase.FirstImitation;
        if (!TryStartNewImitation())
            Debug.LogWarning("[ERIS PHASE 5] No valid imitation Wraths available at 50%. Set up at least one god adapter.", this);
        onFirstImitation?.Invoke();
        Announce("ERIS IS DELIGHTED! A GOD'S WRATH AWAKENS!");
        if (logEvents) Debug.Log("[ERIS PHASE 5] 50%: first imitation activated.", this);
    }

    private void StartFinalChaos()
    {
        if (currentPhase == BossPhase.FinalChaos) return;
        // Preserve original flow even if we are started after anger already reached 100%.
        if (currentPhase < BossPhase.FirstImitation) StartFirstImitation();
        currentPhase = BossPhase.FinalChaos;

        // This only registers Eris with the Wrath registry. ErisArenaWrath's
        // On Wrath Begin must remain EMPTY: ErisChaosDirector already subscribes
        // directly to MaximumAngerReached and MUST NOT be triggered again here.
        erisWrathRegistered = wrathRegistry.StartGod(ErisArenaWrath.God.Eris);
        if (!erisWrathRegistered)
            Debug.LogWarning("[ERIS PHASE 5] Eris adapter missing or already started. Add exactly one ErisArenaWrath with God = Eris. Do not hook up ChaosDirector to it.", this);

        // One original imitation + TWO NEW UNIQUE copied gods = 3 copied gods total.
        int needed = Mathf.Max(0, 3 - chosenImitations.Count);
        for (int i = 0; i < needed; i++)
        {
            if (!TryStartNewImitation())
            {
                Debug.LogWarning("[ERIS PHASE 5] Could not start another unique imitation; check the registered and configured god adapters.", this);
                break;
            }
        }
        if (warnIfFewerThanThreeImitations && chosenImitations.Count < 3)
            Debug.LogWarning("[ERIS PHASE 5] Final battle has " + chosenImitations.Count + "/3 copied Wraths. Configure at least three non-Eris adapters for the full fight.", this);

        onFinalChaos?.Invoke();
        Announce("ERIS IS ECSTATIC! THREE DIVINE WRATHS UNLEASHED!");
        if (logEvents)
            Debug.Log("[ERIS PHASE 5] 100%: Eris + " + chosenImitations.Count + " unique imitations. Reinforcements are managed by ErisChaosDirector.", this);
    }

    private bool TryStartNewImitation()
    {
        List<ErisArenaWrath.God> options = new List<ErisArenaWrath.God>();
        if (wrathRegistry.wrathAdapters == null) return false;
        foreach (ErisArenaWrath adapter in wrathRegistry.wrathAdapters)
        {
            if (adapter == null || !adapter.gameObject.activeInHierarchy || !adapter.enabled) continue;
            ErisArenaWrath.God god = adapter.god;
            if (god == ErisArenaWrath.God.Eris || chosenImitations.Contains(god) || options.Contains(god)) continue;
            if (IsExcluded(god)) continue;
            if (adapter.active) continue;
            if (onlySelectConfiguredWraths && !HasAttackConfigured(adapter)) continue;
            options.Add(god);
        }
        // If an adapter was started externally (e.g. via test menu), StartGod will return false.
        // Try other available gods instead of repeatedly picking an unavailable one.
        while (options.Count > 0)
        {
            int index = Random.Range(0, options.Count);
            ErisArenaWrath.God chosen = options[index];
            options.RemoveAt(index);
            if (!wrathRegistry.StartGod(chosen)) continue;
            chosenImitations.Add(chosen);
            if (logEvents) Debug.Log("[ERIS PHASE 5] Copied Wrath chosen: " + chosen, this);
            return true;
        }
        return false;
    }

    private bool IsExcluded(ErisArenaWrath.God god)
    {
        if (excludedImitations == null) return false;
        foreach (ErisArenaWrath.God excluded in excludedImitations)
            if (excluded == god) return true;
        return false;
    }

    private static bool HasAttackConfigured(ErisArenaWrath adapter)
    {
        if (adapter.hazardPrefabs != null)
            foreach (GameObject prefab in adapter.hazardPrefabs)
                if (prefab != null) return true;
        // UnityEvents set in Inspector are persistent listeners.
        return adapter.onWrathBegin != null && adapter.onWrathBegin.GetPersistentEventCount() > 0;
    }

    private void Announce(string message)
    {
        if (phaseAnnouncement == null) return;
        if (announcementRoutine != null) StopCoroutine(announcementRoutine);
        phaseAnnouncement.text = message;
        announcementRoutine = StartCoroutine(ClearAnnouncement());
    }

    private IEnumerator ClearAnnouncement()
    {
        yield return new WaitForSeconds(announcementSeconds);
        if (phaseAnnouncement != null) phaseAnnouncement.text = "";
        announcementRoutine = null;
    }

    [ContextMenu("TEST: Trigger 50% Phase (does NOT change anger)")]
    public void TestFirst() { if (Application.isPlaying) StartFirstImitation(); }

    [ContextMenu("TEST: Trigger 100% Phase (does NOT spawn reinforcements)")]
    public void TestFinal() { if (Application.isPlaying) StartFinalChaos(); }

    private void OnDestroy()
    {
        if (!subscribed || angerDirector == null) return;
        angerDirector.HalfwayAngerReached -= StartFirstImitation;
        angerDirector.MaximumAngerReached -= StartFinalChaos;
    }
}
