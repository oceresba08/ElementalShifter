using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Arena-safe attack launcher for the existing HadesSoulHand and ArtemisArrowStrike.
/// Place one component on each dedicated controller object and set its God field.
/// No spawn markers, arena floor changes, or NavMesh rebuilds are needed.
/// </summary>
public class ErisTargetedWrathController : MonoBehaviour
{
    public enum AttackGod { Hades, Artemis }

    [Header("Attack Type")]
    public AttackGod god = AttackGod.Hades;
    public HadesSoulHand hadesHandPrefab;
    public ArtemisArrowStrike artemisArrowPrefab;

    [Header("Arena")]
    public Transform arenaCenter;
    public Transform player;
    public Transform spawnedParent;
    [Tooltip("Half the rectangular arena width (X) and length (Z).")]
    public Vector2 arenaHalfExtents = new Vector2(32f, 32f);
    [Tooltip("Only the arena floor should be included.")]
    public LayerMask arenaGroundMask = ~0;
    [Min(1f)] public float raycastHeight = 60f;
    [Min(1)] public int placementAttempts = 30;
    public bool requireNavMesh = true;
    [Min(.1f)] public float navMeshSampleRadius = 2f;
    [Min(0f)] public float spawnHeightOffset = .1f;

    [Header("Timing")]
    [Min(.2f)] public float secondsBetweenAttacks = 5f;
    [Min(0)] public int attacksOnActivation = 1;
    [Min(1)] public int maximumSimultaneousAttacks = 3;
    public bool testWrathOnStart = false;

    [Header("Placement")]
    [Tooltip("Fraction of attacks aimed around the player's current position. The rest are uniformly random across the arena.")]
    [Range(0f, 1f)] public float nearPlayerChance = .7f;
    public Vector2 nearPlayerDistance = new Vector2(2f, 9f);
    [Min(0f)] public float minimumDistanceFromPlayer = 1.5f;

    [Header("Hades")]
    [Tooltip("Off for the colosseum: fatal-grab logic can invoke the original Underworld level director.")]
    public bool allowFatalHadesGrab = false;

    [Header("Artemis")]
    public bool arrowsTrackPlayer = true;
    [Tooltip("Every Nth arrow is fatal; zero disables fatal arrows.")]
    [Min(0)] public int fatalArrowEvery = 0;

    [Header("Debug")]
    public bool logSpawns = false;
    public bool wrathActive;

    private readonly List<GameObject> live = new List<GameObject>();
    private Coroutine attackLoop;
    private int arrowCount;

    private void Start()
    {
        if (testWrathOnStart) BeginWrath();
    }

    [ContextMenu("TEST: Begin Arena Wrath")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive) return;
        if (!HasPrefab())
        {
            Debug.LogWarning("[ERIS] Assign the selected god's complete attack prefab.", this);
            return;
        }
        if (player == null)
        {
            PlayerDurability found = FindFirstObjectByType<PlayerDurability>();
            if (found != null) player = found.transform;
        }
        wrathActive = true;
        for (int i = 0; i < attacksOnActivation; i++) SpawnAttack();
        attackLoop = StartCoroutine(AttackLoop());
    }

    [ContextMenu("TEST: Stop Arena Wrath")]
    public void StopWrath()
    {
        wrathActive = false;
        if (attackLoop != null) StopCoroutine(attackLoop);
        attackLoop = null;
        // Let already-triggered hand / arrow attacks finish naturally so a Hades
        // grab cannot be interrupted while it temporarily disables player movement.
        live.RemoveAll(x => x == null);
    }

    private IEnumerator AttackLoop()
    {
        while (wrathActive)
        {
            yield return new WaitForSeconds(Mathf.Max(.2f, secondsBetweenAttacks));
            if (wrathActive) SpawnAttack();
        }
    }

    [ContextMenu("TEST: Spawn One Attack (Wrath Must Be Active)")]
    public void SpawnAttack()
    {
        if (!wrathActive || !HasPrefab()) return;
        live.RemoveAll(x => x == null);
        if (live.Count >= Mathf.Max(1, maximumSimultaneousAttacks)) return;
        if (!TryChooseGround(out Vector3 point))
        {
            if (logSpawns) Debug.LogWarning("[ERIS] No valid arena floor point found. Check ground mask, arena bounds and NavMesh setting.", this);
            return;
        }

        Transform parent = spawnedParent != null ? spawnedParent : transform;
        if (god == AttackGod.Hades)
        {
            HadesSoulHand hand = Instantiate(hadesHandPrefab, point, Quaternion.identity, parent);
            hand.name = "Eris_Hades_SoulHand";
            hand.fatalGrab = allowFatalHadesGrab;
            live.Add(hand.gameObject);
            hand.Activate(point);
        }
        else
        {
            ArtemisArrowStrike arrow = Instantiate(artemisArrowPrefab, point, Quaternion.identity, parent);
            arrow.name = "Eris_Artemis_ArrowStrike";
            arrow.groundMask = arenaGroundMask;
            arrowCount++;
            bool fatal = fatalArrowEvery > 0 && arrowCount % fatalArrowEvery == 0;
            live.Add(arrow.gameObject);
            arrow.Launch(point, fatal, arrowsTrackPlayer ? player : null);
        }
        if (logSpawns) Debug.Log("[ERIS] Spawned " + god + " attack at " + point, this);
    }

    private bool HasPrefab() => god == AttackGod.Hades ? hadesHandPrefab != null : artemisArrowPrefab != null;

    private bool TryChooseGround(out Vector3 position)
    {
        position = Vector3.zero;
        Vector3 center = arenaCenter != null ? arenaCenter.position : transform.position;
        for (int i = 0; i < Mathf.Max(1, placementAttempts); i++)
        {
            Vector3 guess;
            if (player != null && Random.value < nearPlayerChance)
            {
                Vector2 direction = Random.insideUnitCircle;
                if (direction.sqrMagnitude < .01f) direction = Vector2.right;
                direction.Normalize();
                float nearMin = Mathf.Max(0f, nearPlayerDistance.x);
                float nearMax = Mathf.Max(nearMin, nearPlayerDistance.y);
                float distance = Random.Range(nearMin, nearMax);
                guess = player.position + new Vector3(direction.x * distance, 0f, direction.y * distance);
            }
            else
            {
                guess = center + new Vector3(
                    Random.Range(-Mathf.Abs(arenaHalfExtents.x), Mathf.Abs(arenaHalfExtents.x)), 0f,
                    Random.Range(-Mathf.Abs(arenaHalfExtents.y), Mathf.Abs(arenaHalfExtents.y)));
            }
            if (Mathf.Abs(guess.x - center.x) > Mathf.Abs(arenaHalfExtents.x) ||
                Mathf.Abs(guess.z - center.z) > Mathf.Abs(arenaHalfExtents.y)) continue;
            if (player != null && Vector2.Distance(new Vector2(guess.x, guess.z),
                new Vector2(player.position.x, player.position.z)) < minimumDistanceFromPlayer) continue;

            Vector3 origin = new Vector3(guess.x, center.y + raycastHeight, guess.z);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                raycastHeight * 2f + 30f, arenaGroundMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y < .75f) continue;
            if (requireNavMesh && !NavMesh.SamplePosition(hit.point, out NavMeshHit nav,
                navMeshSampleRadius, NavMesh.AllAreas)) continue;
            position = hit.point + Vector3.up * spawnHeightOffset;
            return true;
        }
        return false;
    }

    private void OnDisable()
    {
        if (Application.isPlaying) StopWrath();
    }
}
