
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(BoxCollider))]
public class AthenaLabyrinthTile : MonoBehaviour
{
    [Header("Manager")]
    public AthenaTileManager manager;

    [Header("Tile Behavior")]
    public bool canMove = true;
    public bool useCustomMovement = false;

    [Header("Custom Movement")]
    [Min(0f)] public float riseHeight = 2f;
    [Min(0.1f)] public float movementSpeed = 1.5f;
    [Min(0f)] public float pauseAtTop = 1f;
    [Min(0f)] public float pauseAtBottom = 1f;
    [Min(0f)] public float startDelay = 0f;
    public bool startRaised = false;

    [Header("Spike Eligibility")]
    public bool canBecomeSpiked = true;

    [Tooltip("Protect this tile from Athena's Wrath.")]
    public bool permanentlySafe = false;

    [Tooltip("Stop tile movement when spikes activate.")]
    public bool stopMovingWhenSpiked = true;

    [Header("Spike Visual")]
    public Transform spikeVisual;

    [Min(0f)]
    public float spikeHiddenDepth = 1.5f;

    [Min(0.1f)]
    public float spikeRiseDuration = 0.6f;

    [Header("Spike Damage")]
    [Min(0f)] public float spikeDamage = 20f;

    [Min(0.1f)]
    public float damageInterval = 1f;

    [Tooltip("Which layers can be damaged by spikes.")]
    public LayerMask playerLayers = ~0;

    [Header("Warning Visual")]
    public Renderer tileRenderer;

    public Color warningColor =
        new Color(1f, 0.7f, 0.15f);

    public Color spikeColor =
        new Color(0.8f, 0.3f, 0.12f);

    [Header("Debug")]
    public bool logEvents = false;

    public bool IsSpiked { get; private set; }
    public bool IsWarning { get; private set; }

    public bool IsMoving =>
        movementEnabled && !movementStopped;

    private Rigidbody body;
    private BoxCollider tileCollider;

    private Vector3 bottomPosition;
    private Vector3 topPosition;

    private Vector3 spikeRestLocalPosition;

    private bool movementEnabled;
    private bool movementStopped;

    private bool movingUp;
    private float waitTimer;
    private bool isPaused;

    private MaterialPropertyBlock colorBlock;

    private readonly Dictionary<PlayerDurability, float>
        lastDamageTimes =
            new Dictionary<PlayerDurability, float>();

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        tileCollider = GetComponent<BoxCollider>();

        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation =
            RigidbodyInterpolation.Interpolate;

        bottomPosition = transform.position;

        topPosition =
            bottomPosition + Vector3.up * riseHeight;

        movementEnabled = canMove;
        movementStopped = false;

        movingUp = !startRaised;
        waitTimer = startDelay;
        isPaused = true;

        if (tileRenderer == null)
            tileRenderer = GetComponentInChildren<Renderer>();

        colorBlock = new MaterialPropertyBlock();

        if (spikeVisual != null)
        {
            spikeRestLocalPosition =
                spikeVisual.localPosition;

            spikeVisual.localPosition =
                spikeRestLocalPosition +
                Vector3.down * spikeHiddenDepth;

            spikeVisual.gameObject.SetActive(false);
        }
    }

    private void Start()
    {
        // Works even if the manager is not assigned.
        if (manager == null)
            manager =
                GetComponentInParent<AthenaTileManager>();

        ConfigureMovement();
    }

    public void ConfigureMovement()
    {
        if (manager != null &&
            !useCustomMovement)
        {
            riseHeight = manager.globalRiseHeight;
            movementSpeed = manager.globalMovementSpeed;
            pauseAtTop = manager.globalPauseAtTop;
            pauseAtBottom = manager.globalPauseAtBottom;
        }

        topPosition =
            bottomPosition + Vector3.up * riseHeight;

        movementEnabled = canMove;

        if (!IsSpiked)
            movementStopped = false;

        movingUp = !startRaised;

        if (startRaised)
        {
            body.position = topPosition;
            transform.position = topPosition;
        }
        else
        {
            body.position = bottomPosition;
            transform.position = bottomPosition;
        }

        float randomDelay = 0f;

        if (manager != null &&
            manager.randomizeTileTiming &&
            canMove)
        {
            randomDelay = Random.Range(
                0f,
                manager.maximumRandomStartDelay
            );
        }

        waitTimer = startDelay + randomDelay;
        isPaused = true;
    }

    private void FixedUpdate()
    {
        UpdateMovement();

        if (IsSpiked)
            CheckSpikeDamage();
    }

    private void UpdateMovement()
    {
        if (!movementEnabled ||
            movementStopped ||
            IsWarning)
        {
            return;
        }

        if (isPaused)
        {
            waitTimer -= Time.fixedDeltaTime;

            if (waitTimer > 0f)
                return;

            isPaused = false;
        }

        Vector3 destination =
            movingUp ? topPosition : bottomPosition;

        Vector3 next =
            Vector3.MoveTowards(
                body.position,
                destination,
                movementSpeed * Time.fixedDeltaTime
            );

        body.MovePosition(next);

        if ((next - destination).sqrMagnitude <= 0.0001f)
        {
            movingUp = !movingUp;

            waitTimer = movingUp
                ? pauseAtBottom
                : pauseAtTop;

            isPaused = true;
        }
    }

    // ======================================
    // SPIKE ACTIVATION
    // ======================================

    public bool CanActivateSpikes()
    {
        return canBecomeSpiked &&
               !permanentlySafe &&
               !IsSpiked &&
               !IsWarning &&
               spikeVisual != null;
    }

    public void BeginSpikeWarning(float duration)
    {
        if (!CanActivateSpikes())
            return;

        StartCoroutine(
            SpikeSequence(duration)
        );
    }

    private IEnumerator SpikeSequence(float duration)
    {
        IsWarning = true;

        // Freeze movement during warning.
        if (stopMovingWhenSpiked)
            movementStopped = true;

        SetTileColor(warningColor);

        yield return new WaitForSeconds(
            Mathf.Max(0f, duration)
        );

        IsWarning = false;
        IsSpiked = true;

        if (stopMovingWhenSpiked)
            movementStopped = true;

        SetTileColor(spikeColor);

        // Raise spikes from underneath the tile.
        Vector3 hidden =
            spikeRestLocalPosition +
            Vector3.down * spikeHiddenDepth;

        Vector3 emerged =
            spikeRestLocalPosition;

        spikeVisual.localPosition = hidden;
        spikeVisual.gameObject.SetActive(true);

        float elapsed = 0f;

        while (elapsed < spikeRiseDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(
                    elapsed / spikeRiseDuration
                )
            );

            spikeVisual.localPosition =
                Vector3.Lerp(
                    hidden,
                    emerged,
                    t
                );

            yield return null;
        }

        spikeVisual.localPosition = emerged;

        if (logEvents)
        {
            Debug.Log(
                name + ": Permanent spikes activated.",
                this
            );
        }
    }

    // ======================================
    // DAMAGE
    // ======================================

    private void CheckSpikeDamage()
    {
        if (tileCollider == null ||
            spikeVisual == null ||
            !spikeVisual.gameObject.activeInHierarchy)
        {
            return;
        }

        Bounds bounds = tileCollider.bounds;

        Vector3 center = new Vector3(
            bounds.center.x,
            bounds.max.y + 0.4f,
            bounds.center.z
        );

        Vector3 halfExtents = new Vector3(
            bounds.extents.x * 0.85f,
            0.65f,
            bounds.extents.z * 0.85f
        );

        Collider[] hits = Physics.OverlapBox(
            center,
            halfExtents,
            Quaternion.identity,
            playerLayers,
            QueryTriggerInteraction.Collide
        );

        HashSet<PlayerDurability> hitPlayers =
            new HashSet<PlayerDurability>();

        foreach (Collider hit in hits)
        {
            PlayerDurability player =
                hit.GetComponentInParent<
                    PlayerDurability>();

            if (player == null ||
                !hitPlayers.Add(player))
                continue;

            if (lastDamageTimes.TryGetValue(
                player,
                out float previousTime))
            {
                if (Time.time - previousTime <
                    damageInterval)
                {
                    continue;
                }
            }

            lastDamageTimes[player] = Time.time;

            player.TakeDamage(
                spikeDamage,
                Vector3.zero
            );
        }
    }

    // ======================================
    // COLOR
    // ======================================

    private void SetTileColor(Color color)
    {
        if (tileRenderer == null)
            return;

        tileRenderer.GetPropertyBlock(colorBlock);

        colorBlock.SetColor(
            "_BaseColor",
            color
        );

        colorBlock.SetColor(
            "_Color",
            color
        );

        tileRenderer.SetPropertyBlock(colorBlock);
    }

    // ======================================
    // MANUAL CONTROLS
    // ======================================

    public void StopMoving()
    {
        movementStopped = true;
    }

    public void ResumeMoving()
    {
        if (IsSpiked || IsWarning)
            return;

        movementStopped = false;
    }

    // Compatibility with the earlier script.
    public void MarkSpiked()
    {
        BeginSpikeWarning(0f);
    }

    [ContextMenu("TEST: Activate Spikes")]
    public void TestSpikes()
    {
        if (Application.isPlaying)
            BeginSpikeWarning(1f);
    }

    [ContextMenu("TEST: Stop Moving")]
    public void TestStopMoving()
    {
        StopMoving();
    }

    [ContextMenu("TEST: Resume Moving")]
    public void TestResumeMoving()
    {
        ResumeMoving();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color =
            canBecomeSpiked && !permanentlySafe
                ? Color.red
                : Color.green;

        Gizmos.DrawWireCube(
            transform.position +
            Vector3.up * 0.5f,
            new Vector3(3f, 1f, 3f)
        );
    }
}
