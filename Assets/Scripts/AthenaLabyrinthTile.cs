using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Attach to a floor tile or to a generated solid wall block.
// Every visual and collider must be below the SAME kinematic Rigidbody root.
[RequireComponent(typeof(Rigidbody))]
public class AthenaLabyrinthTile : MonoBehaviour
{
    public enum SurfaceType { Floor, Wall, Ceiling }
    public enum MotionAxis { WorldUp, CustomWorldDirection, LocalUp }

    [Header("Identity")]
    public SurfaceType surfaceType = SurfaceType.Floor;
    public AthenaTileManager manager;

    [Header("Movement")]
    public bool canMove = true;
    public bool useCustomMovement = false;
    public MotionAxis motionAxis = MotionAxis.WorldUp;
    public Vector3 customWorldDirection = Vector3.up;
    [Min(0f)] public float riseHeight = 2f;
    [Min(0.05f)] public float movementSpeed = 1.5f;
    [Min(0f)] public float pauseAtTop = 1f;
    [Min(0f)] public float pauseAtBottom = 1f;
    [Min(0f)] public float startDelay = 0f;
    [Tooltip("Random delay added after EACH movement, preventing synchronized cycles.")]
    [Min(0f)] public float cyclePauseJitter = 0f;
    public bool startRaised = false;

    [Header("Permanent Spikes (all surface types)")]
    public bool canBecomeSpiked = true;
    public bool permanentlySafe = false;
    public bool stopMovingWhenSpiked = true;
    public Transform spikeVisual;
    [Tooltip("Direction in WORLD SPACE from the hazardous face toward the room.")]
    public Vector3 spikeFaceNormal = Vector3.up;
    [Min(0f)] public float spikeHiddenDepth = 1.5f;
    [Min(0.01f)] public float spikeRiseDuration = 0.6f;
    [Min(0f)] public float spikeDamage = 20f;
    [Min(0.05f)] public float damageInterval = 1f;
    public LayerMask playerLayers = ~0;

    [Header("Visuals")]
    public Renderer tileRenderer;
    public Color warningColor = new Color(1f, 0.7f, 0.15f);
    public Color spikeColor = new Color(0.8f, 0.3f, 0.12f);
    public bool logEvents = false;

    public bool IsSpiked { get; private set; }
    public bool IsWarning { get; private set; }
    public bool IsMoving => canMove && !movementStopped &&
        !(IsSpiked && stopMovingWhenSpiked);

    private Rigidbody body;
    private Collider tileCollider;
    private Vector3 restingPosition;
    private Vector3 extendedPosition;
    private Vector3 spikeRestLocalPosition;
    private Vector3 spikeLocalDirection;
    private bool hasIndividualSpikeHitboxes;
    private Vector3 axis;
    private bool movingTowardExtended;
    private bool movementStopped;
    private bool movementInitialized;
    private float nextMovementTime;
    private Coroutine spikeRoutine;
    private Color originalColor;
    private bool hasOriginalColor;
    private readonly Dictionary<PlayerDurability, float> nextDamageTime =
        new Dictionary<PlayerDurability, float>();

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.constraints |= RigidbodyConstraints.FreezeRotation;

        tileCollider = GetComponent<Collider>();
        if (tileCollider == null) tileCollider = GetComponentInChildren<Collider>();

        if (manager == null) manager = GetComponentInParent<AthenaTileManager>();
        if (tileRenderer == null) tileRenderer = GetComponentInChildren<Renderer>();

        if (tileRenderer != null && tileRenderer.sharedMaterial != null)
        {
            Material mat = tileRenderer.sharedMaterial;
            if (mat.HasProperty("_BaseColor"))
            {
                originalColor = mat.GetColor("_BaseColor");
                hasOriginalColor = true;
            }
            else if (mat.HasProperty("_Color"))
            {
                originalColor = mat.GetColor("_Color");
                hasOriginalColor = true;
            }
        }

        if (spikeVisual != null)
        {
            spikeRestLocalPosition = spikeVisual.localPosition;
            Vector3 normal = spikeFaceNormal.sqrMagnitude > 0.0001f
                ? spikeFaceNormal.normalized : Vector3.up;
            spikeLocalDirection = transform.InverseTransformDirection(normal).normalized;
            spikeVisual.localPosition = spikeRestLocalPosition -
                spikeLocalDirection * spikeHiddenDepth;
            spikeVisual.gameObject.SetActive(false);
            hasIndividualSpikeHitboxes =
                spikeVisual.GetComponentInChildren<AthenaSpikeHitbox>(true) != null;
        }
    }

    private void Start()
    {
        if (manager == null) manager = GetComponentInParent<AthenaTileManager>();
        ConfigureMovement();
    }

    // Kept public to preserve compatibility with existing manager calls.
    public void ConfigureMovement()
    {
        if (movementInitialized) return;
        movementInitialized = true;
        if (body == null) body = GetComponent<Rigidbody>();

        if (manager != null && !useCustomMovement)
        {
            riseHeight = manager.globalRiseHeight;
            movementSpeed = manager.globalMovementSpeed;
            pauseAtTop = manager.globalPauseAtTop;
            pauseAtBottom = manager.globalPauseAtBottom;
        }

        axis = motionAxis == MotionAxis.LocalUp
            ? transform.up
            : (motionAxis == MotionAxis.CustomWorldDirection
                ? customWorldDirection
                : Vector3.up);
        if (axis.sqrMagnitude < 0.0001f) axis = Vector3.up;
        axis.Normalize();

        restingPosition = body.position;
        extendedPosition = restingPosition + axis * Mathf.Max(0f, riseHeight);

        if (canMove && startRaised)
        {
            transform.position = extendedPosition;
            body.position = extendedPosition;
            movingTowardExtended = false;
        }
        else
        {
            movingTowardExtended = true;
        }

        float randomDelay = manager != null && manager.randomizeTileTiming
            ? Random.Range(0f, manager.maximumRandomStartDelay)
            : 0f;
        nextMovementTime = Time.time + startDelay + randomDelay;
    }

    private void FixedUpdate()
    {
        if (!movementInitialized) return;

        if (canMove && !movementStopped && !IsWarning &&
            !(IsSpiked && stopMovingWhenSpiked) &&
            Time.time >= nextMovementTime)
        {
            Vector3 goal = movingTowardExtended ? extendedPosition : restingPosition;
            Vector3 next = Vector3.MoveTowards(body.position, goal,
                Mathf.Max(0.05f, movementSpeed) * Time.fixedDeltaTime);
            body.MovePosition(next);

            if (Vector3.SqrMagnitude(next - goal) < 0.00001f)
            {
                bool reachedExtended = movingTowardExtended;
                movingTowardExtended = !movingTowardExtended;
                float pause = reachedExtended ? pauseAtTop : pauseAtBottom;
                if (cyclePauseJitter > 0f)
                    pause += Random.Range(-cyclePauseJitter, cyclePauseJitter);
                nextMovementTime = Time.time + Mathf.Max(0.1f, pause);
            }
        }

        // Legacy prefab spikes without individual hitbox triggers retain their
        // original floor-area damage. Generated spikes use precise trigger hits.
        if (IsSpiked && surfaceType == SurfaceType.Floor &&
            !hasIndividualSpikeHitboxes && spikeDamage > 0f)
            CheckSpikeDamage();
    }

    public void StopMoving() => movementStopped = true;
    public void ResumeMoving() => movementStopped = false;

    public bool CanActivateSpikes()
    {
        return canBecomeSpiked && !permanentlySafe && spikeVisual != null &&
            !IsSpiked && !IsWarning && isActiveAndEnabled;
    }

    public void BeginSpikeWarning(float warningSeconds)
    {
        if (!CanActivateSpikes()) return;
        if (spikeRoutine != null) StopCoroutine(spikeRoutine);
        spikeRoutine = StartCoroutine(SpikeSequence(Mathf.Max(0f, warningSeconds)));
    }

    private IEnumerator SpikeSequence(float warningSeconds)
    {
        IsWarning = true;
        SetTileColor(warningColor);
        yield return new WaitForSeconds(warningSeconds);
        IsWarning = false;
        MarkSpiked();
        spikeRoutine = null;
    }

    // Kept public for existing test buttons and other scripts.
    public void MarkSpiked()
    {
        if (IsSpiked) return;
        IsWarning = false;
        IsSpiked = true;
        if (stopMovingWhenSpiked) movementStopped = true;
        SetTileColor(spikeColor);
        if (spikeVisual != null)
            StartCoroutine(RaiseSpikes());
        if (logEvents) Debug.Log($"Athena spikes activated on {name}", this);
    }

    private IEnumerator RaiseSpikes()
    {
        spikeVisual.gameObject.SetActive(true);
        Vector3 from = spikeRestLocalPosition -
            spikeLocalDirection * spikeHiddenDepth;
        Vector3 to = spikeRestLocalPosition;
        float duration = Mathf.Max(0.01f, spikeRiseDuration);
        float elapsed = 0f;
        while (elapsed < duration && spikeVisual != null)
        {
            elapsed += Time.deltaTime;
            spikeVisual.localPosition = Vector3.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        if (spikeVisual != null) spikeVisual.localPosition = to;
    }

    // Called by child spike trigger colliders on floor, wall, and ceiling.
    public void TryDealSpikeDamage(Collider other)
    {
        if (!IsSpiked || spikeDamage <= 0f || other == null) return;
        PlayerDurability player = other.GetComponentInParent<PlayerDurability>();
        if (player == null) return;
        // The ball may have a child Collider on Default and a player root
        // on another layer. Accept either rather than silently missing hits.
        int colliderLayer = 1 << other.gameObject.layer;
        int playerLayer = 1 << player.gameObject.layer;
        if ((playerLayers.value & (colliderLayer | playerLayer)) == 0) return;
        if (nextDamageTime.TryGetValue(player, out float nextTime) &&
            Time.time < nextTime) return;
        nextDamageTime[player] = Time.time + Mathf.Max(0.05f, damageInterval);
        player.TakeDamage(spikeDamage, Vector3.zero);
        if (logEvents) Debug.Log($"Athena spike on {name} hit {player.name} for {spikeDamage} damage", this);
    }

    private void CheckSpikeDamage()
    {
        if (tileCollider == null) return;
        Bounds bounds = tileCollider.bounds;
        Vector3 center = new Vector3(bounds.center.x, bounds.max.y + 0.35f, bounds.center.z);
        Vector3 halfExtents = new Vector3(
            Mathf.Max(0.05f, bounds.extents.x - 0.05f),
            0.5f,
            Mathf.Max(0.05f, bounds.extents.z - 0.05f));
        Collider[] overlaps = Physics.OverlapBox(center, halfExtents,
            Quaternion.identity, playerLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider hit in overlaps)
        {
            PlayerDurability player = hit.GetComponentInParent<PlayerDurability>();
            if (player == null) continue;
            if (nextDamageTime.TryGetValue(player, out float nextTime) && Time.time < nextTime)
                continue;
            nextDamageTime[player] = Time.time + Mathf.Max(0.05f, damageInterval);
            player.TakeDamage(spikeDamage, Vector3.zero);
        }
    }

    private void SetTileColor(Color color)
    {
        if (tileRenderer == null) return;
        Material mat = tileRenderer.sharedMaterial;
        if (mat == null) return;
        string prop = mat.HasProperty("_BaseColor") ? "_BaseColor" :
            (mat.HasProperty("_Color") ? "_Color" : null);
        if (prop == null) return;
        var block = new MaterialPropertyBlock();
        tileRenderer.GetPropertyBlock(block);
        block.SetColor(prop, color);
        tileRenderer.SetPropertyBlock(block);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 direction = motionAxis == MotionAxis.LocalUp ? transform.up :
            (motionAxis == MotionAxis.CustomWorldDirection ? customWorldDirection : Vector3.up);
        if (direction.sqrMagnitude < 0.001f) direction = Vector3.up;
        Gizmos.color = surfaceType == SurfaceType.Wall ? Color.cyan : Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + direction.normalized * riseHeight);
    }
}
