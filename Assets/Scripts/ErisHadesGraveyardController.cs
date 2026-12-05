using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arena-safe Hades imitation: builds tightly packed, staggered rows of
/// HadesSoulHand attacks with deliberately open lanes for the player to weave through.
/// Uses the ORIGINAL HadesSoulHand prefab and calls Activate(point) on every clone.
/// No floor modifications, NavMesh rebuilds or level-specific death controllers.
/// </summary>
public class ErisHadesGraveyardController : MonoBehaviour
{
    [Header("References")]
    public HadesSoulHand handPrefab;
    public Transform arenaCenter;
    public Transform player;
    public Transform spawnedParent;
    public LayerMask arenaGroundMask = ~0;

    [Header("Arena footprint (world X/Z)")]
    public Vector2 arenaHalfExtents = new Vector2(32f, 32f);
    [Min(1f)] public float raycastHeight = 65f;
    [Min(0f)] public float groundOffset = 0.08f;
    [Tooltip("If you use a floor layer that also contains scenery, reduce the rectangle so hands stay inside the playable arena.")]
    public float boundaryInset = 2f;

    [Header("Graveyard wave layout")]
    [Min(2)] public int columns = 7;
    [Min(2)] public int rows = 5;
    [Min(0.8f)] public float handSpacing = 3.6f;
    [Range(0f, 1f)] public float occupancy = 0.78f;
    [Tooltip("At least this many clear columns stay open so the player can move between the hands.")]
    [Range(1, 4)] public int guaranteedOpenLanes = 2;
    [Tooltip("0 = waves centered around the arena. 1 = waves favoring the player's current location.")]
    [Range(0f, 1f)] public float playerFocus = 0.65f;
    [Min(0f)] public float spawnJitter = 0.3f;

    [Header("Timing")]
    [Min(0f)] public float initialDelay = 0.35f;
    [Min(0.02f)] public float delayBetweenHands = 0.08f;
    [Min(0.1f)] public float pauseBetweenRows = 0.28f;
    [Min(0.1f)] public float secondsBetweenWaves = 7.5f;
    [Min(1)] public int maxLiveHands = 45;
    [Tooltip("If a hand prefab never destroys itself, remove it after this many seconds.")]
    [Min(0f)] public float fallbackLifetime = 9f;

    [Header("Safety")]
    [Tooltip("Keep OFF for the colosseum. The original fatal grab can call Hades's old level loss controller.")]
    public bool allowFatalGrabs = false;
    [Tooltip("Nonfatal hand contact damage; set on each spawned hand.")]
    [Min(0f)] public float nonFatalDamage = 16f;

    [Header("Debug")]
    public bool testWrathOnStart;
    public bool logSpawns;
    [SerializeField] private bool wrathActive;
    [SerializeField] private int liveHandCount;
    [SerializeField] private int wavesStarted;

    public bool WrathActive => wrathActive;
    public int LiveHandCount => liveHandCount;

    private readonly List<HadesSoulHand> hands = new List<HadesSoulHand>();
    private Coroutine routine;

    private void Start()
    {
        if (testWrathOnStart) BeginWrath();
    }

    [ContextMenu("TEST: Begin Hades Graveyard")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive) return;
        if (handPrefab == null)
        {
            Debug.LogError("[ERIS HADES] Assign the HadesSoulHand prefab (with hand visual and warning circle).", this);
            return;
        }
        if (player == null)
        {
            PlayerDurability found = FindFirstObjectByType<PlayerDurability>();
            if (found != null) player = found.transform;
        }
        wrathActive = true;
        routine = StartCoroutine(WaveLoop());
    }

    [ContextMenu("TEST: Stop Hades Graveyard")]
    public void StopWrath()
    {
        wrathActive = false;
        if (routine != null) StopCoroutine(routine);
        routine = null;
        // Existing hands finish their own grabs and destroy themselves.
        // Stopping a hand mid-grab can strand a player's motor/rigidbody.
        PruneHands();
    }

    [ContextMenu("TEST: Spawn Graveyard Wave")]
    public void SpawnGraveyardWave()
    {
        if (!Application.isPlaying || handPrefab == null || !wrathActive) return;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(ManualWaveThenLoop());
    }

    private IEnumerator ManualWaveThenLoop()
    {
        yield return SpawnWave();
        while (wrathActive)
        {
            yield return new WaitForSeconds(Mathf.Max(0.1f, secondsBetweenWaves));
            yield return SpawnWave();
        }
    }

    private IEnumerator WaveLoop()
    {
        if (initialDelay > 0f) yield return new WaitForSeconds(initialDelay);
        while (wrathActive)
        {
            yield return SpawnWave();
            if (!wrathActive) break;
            yield return new WaitForSeconds(Mathf.Max(0.1f, secondsBetweenWaves));
        }
        routine = null;
    }

    private IEnumerator SpawnWave()
    {
        wavesStarted++;
        PruneHands();
        Vector3 center = arenaCenter != null ? arenaCenter.position : transform.position;
        Vector3 focus = center;
        if (player != null) focus = Vector3.Lerp(center, player.position, playerFocus);
        // Keep the whole footprint inside the arena; otherwise hands at the
        // far rows will be rejected, especially when the player is near an edge.
        float halfX = 0.5f * (Mathf.Max(2, columns) - 1) * handSpacing;
        float halfZ = 0.5f * (Mathf.Max(2, rows) - 1) * handSpacing;
        float limitX = Mathf.Max(0f, Mathf.Abs(arenaHalfExtents.x) - halfX - boundaryInset);
        float limitZ = Mathf.Max(0f, Mathf.Abs(arenaHalfExtents.y) - halfZ - boundaryInset);
        focus.x = Mathf.Clamp(focus.x, center.x - limitX, center.x + limitX);
        focus.z = Mathf.Clamp(focus.z, center.z - limitZ, center.z + limitZ);

        // Choose genuinely open, whole-length lanes and alternate orientation
        // between waves for varied dodging routes.
        bool swapAxes = (wavesStarted % 2 == 0);
        int crossCount = swapAxes ? Mathf.Max(2, rows) : Mathf.Max(2, columns);
        int lengthCount = swapAxes ? Mathf.Max(2, columns) : Mathf.Max(2, rows);
        HashSet<int> lanes = ChooseOpenLanes(crossCount);
        bool[,] positions = new bool[crossCount, lengthCount];
        int targets = 0;
        for (int c = 0; c < crossCount; c++)
            for (int r = 0; r < lengthCount; r++)
            {
                if (lanes.Contains(c) || Random.value > occupancy) continue;
                positions[c, r] = true;
                targets++;
            }

        if (logSpawns)
            Debug.Log("[ERIS HADES] Graveyard wave " + wavesStarted + ": " + targets + " hand positions, " + lanes.Count + " empty lanes.", this);

        // Row-by-row rise, not one isolated hand or instant wall.
        for (int r = 0; r < lengthCount && wrathActive; r++)
        {
            for (int c = 0; c < crossCount && wrathActive; c++)
            {
                if (!positions[c, r]) continue;
                PruneHands();
                if (liveHandCount >= maxLiveHands) yield break;
                float x = (c - 0.5f * (crossCount - 1)) * handSpacing;
                float z = (r - 0.5f * (lengthCount - 1)) * handSpacing;
                if (swapAxes) { float t = x; x = z; z = t; }
                Vector3 candidate = new Vector3(focus.x + x + Random.Range(-spawnJitter, spawnJitter), center.y,
                    focus.z + z + Random.Range(-spawnJitter, spawnJitter));
                if (TryGround(candidate, center, out Vector3 point))
                {
                    HadesSoulHand hand = Instantiate(handPrefab, point, Quaternion.identity,
                        spawnedParent != null ? spawnedParent : transform);
                    hand.name = "Eris_Hades_GraveyardHand";
                    hand.fatalGrab = allowFatalGrabs;
                    hand.nonFatalDamage = nonFatalDamage;
                    hands.Add(hand);
                    hand.Activate(point);
                    if (fallbackLifetime > 0f) Destroy(hand.gameObject, fallbackLifetime);
                }
                if (delayBetweenHands > 0f) yield return new WaitForSeconds(delayBetweenHands);
            }
            yield return new WaitForSeconds(Mathf.Max(0.1f, pauseBetweenRows));
        }
    }

    private HashSet<int> ChooseOpenLanes(int count)
    {
        var set = new HashSet<int>();
        int wanted = Mathf.Clamp(guaranteedOpenLanes, 1, Mathf.Max(1, count - 1));
        // Spread paths by choosing nonadjacent columns when possible.
        int first = Random.Range(0, count);
        set.Add(first);
        int attempts = 0;
        while (set.Count < wanted && attempts++ < 100)
        {
            int candidate = Random.Range(0, count);
            if (set.Contains(candidate)) continue;
            bool separated = true;
            foreach (int previous in set) if (Mathf.Abs(previous - candidate) <= 1) separated = false;
            if (separated || attempts > 60) set.Add(candidate);
        }
        return set;
    }

    private bool TryGround(Vector3 guess, Vector3 center, out Vector3 point)
    {
        point = Vector3.zero;
        if (Mathf.Abs(guess.x - center.x) > Mathf.Abs(arenaHalfExtents.x) - boundaryInset ||
            Mathf.Abs(guess.z - center.z) > Mathf.Abs(arenaHalfExtents.y) - boundaryInset) return false;
        Vector3 origin = guess + Vector3.up * raycastHeight;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
            raycastHeight * 2f + 25f, arenaGroundMask, QueryTriggerInteraction.Ignore)) return false;
        if (hit.normal.y < .75f) return false;
        point = hit.point + Vector3.up * groundOffset;
        return true;
    }

    private void PruneHands()
    {
        hands.RemoveAll(h => h == null);
        liveHandCount = hands.Count;
    }

    private void Update()
    {
        if (Time.frameCount % 15 == 0) PruneHands();
    }

    private void OnDisable()
    {
        if (Application.isPlaying) StopWrath();
    }
}
