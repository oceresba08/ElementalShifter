using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Attach to the permanent River object, not the normal water spawner.
[DisallowMultipleComponent]
[RequireComponent(typeof(UniversalWaterBody))]
[DefaultExecutionOrder(1000)]
public class HadesRiverOfSouls : MonoBehaviour
{
    [Header("References")]
    public UniversalWaterBody river;
    public PlayerDurability player;
    public Collider playerBodyCollider;
    [Tooltip("Optional grab-center reference. The entire Player root is moved during the cinematic even if this is empty.")]
    public Transform ballVisual;
    public HadesSoulHand handPrefab;
    public Material soulRiverMaterial;
    public MythicHubRunTracker runTracker;
    public EnvironmentWrathDirector environmentDirector;
    [Tooltip("For an older UnderworldWrathDirector, wire its dynamic Lose(string) here instead.")]
    public UnityEvent<string> onRiverDeath = new UnityEvent<string>();

    [Header("Contact")]
    [Min(0f)] public float contactTolerance = .06f;
    [Min(.1f)] public float depthBelowSurface = 8f;
    [Min(.1f)] public float fallbackBallRadius = .5f;
    [Min(.05f)] public float sweepStep = .25f;

    [Header("Soul Hand Cinematic")]
    [Min(.01f)] public float riseSeconds = .45f;
    [Min(.01f)] public float dragSeconds = 1.25f;
    [Min(.1f)] public float handHiddenDepth = 2.5f;
    [Min(.1f)] public float sinkDistance = 4f;
    [Min(.01f)] public float handScaleMultiplier = 1f;
    public Vector3 handGrabOffset = new Vector3(0, .15f, 0);
    public string defeatReason = "HADES'S WRATH - DRAGGED INTO THE RIVER OF SOULS";
    public bool logEvents = true;

    private bool trapped, completed, ownsPause, hasPrevious;
    private float oldTimeScale;
    private Vector3 previousCenter;
    private GameObject handInstance;
    private BallMotor motor;
    private PlayerCombat combat;
    private Rigidbody rb;
    private bool motorWasEnabled, combatWasEnabled, oldKinematic;
    private RigidbodyInterpolation oldInterpolation;
    private bool oldDetectCollisions;
    private Vector3 cinematicRootStart;
    private bool hasCinematicRootStart;
    private Vector3 cinematicRootPosition;
    private bool pinCinematicRoot;
    private Behaviour orbit;
    private bool orbitWasEnabled;

    private void Awake()
    {
        var normalWater = GetComponent<UniversalWaterGameplay>();
        if (normalWater != null) normalWater.enabled = false;
    }

    private void Start()
    {
        if (river == null) river = GetComponent<UniversalWaterBody>();
        if (river.shape != UniversalWaterBody.WaterShape.River)
        { Debug.LogError("[SOUL RIVER] Water shape must be River.", this); enabled = false; return; }
        if (player == null) player = FindFirstObjectByType<PlayerDurability>();
        if (runTracker == null) runTracker = FindFirstObjectByType<MythicHubRunTracker>();
        if (environmentDirector == null) environmentDirector = FindFirstObjectByType<EnvironmentWrathDirector>();
        if (player == null || (runTracker == null && environmentDirector == null && onRiverDeath.GetPersistentEventCount() == 0))
        { Debug.LogError("[SOUL RIVER] Assign Player and a level loss handler (or V5.9 run tracker).", this); enabled = false; return; }
        if (playerBodyCollider == null)
        {
            foreach (var c in player.GetComponentsInChildren<Collider>(true))
                if (c.enabled && !c.isTrigger && c is SphereCollider) { playerBodyCollider = c; break; }
        }
        if (ballVisual == null)
        {
            var elements = player.GetComponent<PlayerElements>();
            if (elements != null && elements.visualMount != player.transform)
                ballVisual = elements.visualMount;
        }
        if (ballVisual == player.transform) ballVisual = null;
        if (soulRiverMaterial != null)
        {
            river.waterMaterial = soulRiverMaterial;
            river.BuildWaterSurface();
        }
        // The river is a lethal hazard, never a collectible source or swimming area.
        var normalWater = GetComponent<UniversalWaterGameplay>();
        if (normalWater != null) normalWater.enabled = false;
    }

    private void Update()
    {
        if (trapped || player == null || Time.timeScale <= 0f ||
            (runTracker != null && runTracker.RunFinished) ||
            (environmentDirector != null && environmentDirector.Finished))
        { hasPrevious = false; return; }

        // Paid ferry passengers are safe only while attached to this river's boat.
        // Clear swept-contact history so jumping off starts a fresh water check.
        if (HadesBoatGuide.IsProtectedPassenger(player, river))
        { hasPrevious = false; return; }

        Vector3 center = player.transform.position;
        float horizontalRadius = fallbackBallRadius, verticalRadius = fallbackBallRadius;
        if (playerBodyCollider != null && playerBodyCollider.enabled && playerBodyCollider.gameObject.activeInHierarchy)
        {
            Bounds b = playerBodyCollider.bounds;
            center = b.center;
            horizontalRadius = Mathf.Max(b.extents.x, b.extents.z);
            verticalRadius = b.extents.y;
        }
        Vector3 from = hasPrevious ? previousCenter : center;
        int samples = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, center) / Mathf.Max(.05f, sweepStep)), 1, 64);
        previousCenter = center;
        hasPrevious = true;
        for (int i = 0; i <= samples; i++)
        {
            if (TouchesRiver(Vector3.Lerp(from, center, i / (float)samples), horizontalRadius, verticalRadius, out Vector3 surface))
            { trapped = true; StartCoroutine(DeathSequence(surface)); return; }
        }
    }

    // Called only for a confirmed unpaid landing on this river's ferry.
    // Do not wait for physical water contact: the solid ferry deck would block it.
    public bool TrySinkUnpaidPassenger(PlayerDurability candidate, Vector3 surface)
    {
        if (!isActiveAndEnabled || trapped || candidate == null || candidate != player ||
            river == null || Time.timeScale <= 0f ||
            HadesBoatGuide.IsProtectedPassenger(candidate, river) ||
            (runTracker != null && runTracker.RunFinished) ||
            (environmentDirector != null && environmentDirector.Finished)) return false;
        // Place the destination at the nearest point on the actual river route,
        // even when a custom ferry path goes over a bank.
        var points = river.riverPoints;
        float best = float.PositiveInfinity;
        Transform prior = null;
        Vector3 nearestSurface = surface;
        if (points != null)
        {
            Vector2 p = new Vector2(surface.x, surface.z);
            foreach (Transform next in points)
            {
                if (next == null) continue;
                if (prior == null) { prior = next; continue; }
                Vector3 a = prior.position, b = next.position;
                prior = next;
                Vector2 av = new Vector2(a.x, a.z), bv = new Vector2(b.x, b.z);
                Vector2 ab = bv - av;
                if (ab.sqrMagnitude < .0001f) continue;
                float t = Mathf.Clamp01(Vector2.Dot(p - av, ab) / ab.sqrMagnitude);
                Vector2 center = av + ab * t;
                float d = (p - center).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                Vector2 waterXZ = center + Vector2.ClampMagnitude(p - center, Mathf.Max(0f, river.riverWidth * .5f - .1f));
                nearestSurface = new Vector3(waterXZ.x, Mathf.Lerp(a.y, b.y, t) +
                    river.transform.TransformVector(Vector3.up * river.surfaceHeightOffset).y, waterXZ.y);
            }
        }
        trapped = true;
        hasPrevious = false;
        StartCoroutine(DeathSequence(nearestSurface));
        return true;
    }

    public void ResetFerryContactHistory() { hasPrevious = false; }

    private bool TouchesRiver(Vector3 center, float radiusXZ, float radiusY, out Vector3 surface)
    {
        surface = default;
        var points = river.riverPoints;
        if (points == null || points.Length < 2) return false;
        float offset = river.transform.TransformVector(Vector3.up * river.surfaceHeightOffset).y;
        Vector2 p = new Vector2(center.x, center.z);
        float best = float.PositiveInfinity;
        Transform prior = null;
        foreach (Transform next in points)
        {
            if (next == null) continue;
            if (prior == null) { prior = next; continue; }
            Vector3 a = prior.position, b = next.position;
            prior = next;
            Vector2 start = new Vector2(a.x, a.z), end = new Vector2(b.x, b.z);
            Vector2 ab = end - start;
            if (ab.sqrMagnitude < .0001f) continue;
            float t = Mathf.Clamp01(Vector2.Dot(p - start, ab) / ab.sqrMagnitude);
            Vector2 nearest = start + ab * t;
            float d = Vector2.Distance(p, nearest);
            float y = Mathf.Lerp(a.y, b.y, t) + offset;
            float width = river.riverWidth * .5f;
            if (d > width + radiusXZ + contactTolerance ||
                center.y - radiusY > y + contactTolerance ||
                center.y + radiusY < y - depthBelowSurface || d >= best) continue;
            // Keep the spawn point inside the river even if the ball only clips its edge.
            Vector2 waterXZ = nearest + Vector2.ClampMagnitude(p - nearest, width);
            best = d;
            surface = new Vector3(waterXZ.x, y, waterXZ.y);
        }
        return !float.IsPositiveInfinity(best);
    }

    private IEnumerator DeathSequence(Vector3 surface)
    {
        if (logEvents) Debug.Log("[SOUL RIVER] Fatal contact. Starting soul hand animation.", this);
        // Freeze the trial immediately so the timer and other scaled hazards cannot win the race.
        oldTimeScale = Time.timeScale;
        ownsPause = true;
        Time.timeScale = 0f;
        motor = player.GetComponent<BallMotor>();
        if (motor != null) { motorWasEnabled = motor.enabled; motor.enabled = false; }
        combat = player.GetComponent<PlayerCombat>();
        if (combat != null) { combatWasEnabled = combat.enabled; combat.enabled = false; }
        Vector3 initialBallCenter = playerBodyCollider != null && playerBodyCollider.enabled &&
            playerBodyCollider.gameObject.activeInHierarchy
            ? playerBodyCollider.bounds.center
            : ballVisual != null ? ballVisual.position : player.transform.position;
        rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            oldKinematic = rb.isKinematic;
            oldInterpolation = rb.interpolation;
            oldDetectCollisions = rb.detectCollisions;
            // A paused physics step must not interpolate the ball back to its old pose.
            rb.interpolation = RigidbodyInterpolation.None;
            rb.detectCollisions = false;
            if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            rb.isKinematic = true;
        }
        Camera cam = Camera.main;
        if (cam != null)
        {
            orbit = cam.GetComponent("OrbitCombatCamera") as Behaviour;
            if (orbit != null) { orbitWasEnabled = orbit.enabled; orbit.enabled = false; }
        }
        cinematicRootStart = player.transform.position;
        hasCinematicRootStart = true;
        cinematicRootPosition = cinematicRootStart;
        pinCinematicRoot = true;
        // Prefer the actual sphere center. Visual mounts may be offset or absent.
        Vector3 ballStart = initialBallCenter;
        Vector3 ballToRoot = cinematicRootStart - ballStart;
        Vector3 grab = ballStart + handGrabOffset;
        Vector3 hidden = surface - Vector3.up * handHiddenDepth;
        if (handPrefab != null && handPrefab.handVisual != null)
        {
            // Instantiate only the visual child, never the original attack controller.
            handInstance = Instantiate(handPrefab.handVisual.gameObject, hidden, handPrefab.handVisual.rotation);
            handInstance.name = "RiverSoulHand_Cinematic";
            handInstance.transform.localScale *= handScaleMultiplier;
            foreach (var c in handInstance.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var b in handInstance.GetComponentsInChildren<Rigidbody>(true)) { b.isKinematic = true; b.useGravity = false; }
            handInstance.SetActive(true);
        }
        else Debug.LogWarning("[SOUL RIVER] Assign HadesSoulHand prefab for the hand animation.", this);

        for (float t = 0; t < riseSeconds; t += Time.unscaledDeltaTime)
        {
            if (handInstance != null) handInstance.transform.position = Vector3.Lerp(hidden, grab, Ease(t / riseSeconds));
            yield return null;
        }
        if (handInstance != null) handInstance.transform.position = grab;
        Vector3 ballEnd = new Vector3(surface.x, Mathf.Min(ballStart.y, surface.y) - sinkDistance, surface.z);
        for (float t = 0; t < dragSeconds; t += Time.unscaledDeltaTime)
        {
            float u = Ease(t / dragSeconds);
            Vector3 p = Vector3.Lerp(ballStart, ballEnd, u);
            SetCinematicPlayerPosition(p + ballToRoot);
            if (handInstance != null) handInstance.transform.position = p + handGrabOffset;
            yield return null;
        }
        SetCinematicPlayerPosition(ballEnd + ballToRoot);
        if (handInstance != null) handInstance.transform.position = ballEnd + handGrabOffset;
        // Show the final submerged pose for a rendered frame before reporting defeat.
        yield return null;
        if (handInstance != null) Destroy(handInstance);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        completed = true;
        // V5.9 defers completion by a frame and preserves the explicit reason.
        if (runTracker != null) runTracker.ReportDefeatWithReason(defeatReason);
        if (onRiverDeath.GetPersistentEventCount() > 0) onRiverDeath.Invoke(defeatReason);
        else if (environmentDirector != null) environmentDirector.Lose(defeatReason);
        // Remain frozen until the normal results/retry/scene-loading flow takes over.
        if (logEvents) Debug.Log("[SOUL RIVER] " + defeatReason, this);
    }

    private void SetCinematicPlayerPosition(Vector3 position)
    {
        cinematicRootPosition = position;
        if (player == null) return;
        // Move the root, not just a visual child. MovePosition requires a physics step,
        // which cannot run while timeScale is zero, so set the pose directly.
        if (rb != null) rb.position = position;
        player.transform.position = position;
        Physics.SyncTransforms();
    }

    private void LateUpdate()
    {
        // Reassert the cinematic pose after ordinary movement/camera-related updates.
        // Keep the ball submerged while the ending UI is shown.
        if (pinCinematicRoot && player != null)
            SetCinematicPlayerPosition(cinematicRootPosition);
    }

    private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    private void OnDisable()
    {
        if (!ownsPause || completed) return;
        StopAllCoroutines();
        Time.timeScale = oldTimeScale;
        ownsPause = false;
        if (motor != null) motor.enabled = motorWasEnabled;
        if (combat != null) combat.enabled = combatWasEnabled;
        if (orbit != null) orbit.enabled = orbitWasEnabled;
        pinCinematicRoot = false;
        if (hasCinematicRootStart && player != null)
            SetCinematicPlayerPosition(cinematicRootStart);
        if (rb != null)
        {
            rb.isKinematic = oldKinematic;
            rb.interpolation = oldInterpolation;
            rb.detectCollisions = oldDetectCollisions;
        }
        if (handInstance != null) Destroy(handInstance);
        trapped = false;
    }
    private void OnDestroy() { if (handInstance != null) Destroy(handInstance); }
}
