
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ArtemisArrowStrike : MonoBehaviour
{
    [Header("Visual References")]
    public Transform arrowVisual;
    public GameObject warningCircle;
    public GameObject impactFX;

    [Header("Damage")]
    public float normalDamage = 12f;
    [Min(0.2f)] public float impactRadius = 1.7f;
    public LayerMask playerLayers = ~0;

    [Header("Fatal Arrow")]
    [Min(1f)] public float fatalRadiusMultiplier = 1.35f;
    [Min(1f)] public float fatalTrackingSpeedMultiplier = 1.25f;
    [Min(0f)] public float fatalLockBeforeImpact = 0.65f;
    [Min(1f)] public float fatalArrowScaleMultiplier = 1.5f;

    [Tooltip("Distance to position the arrow shaft behind the impact point.")]
    public float fatalEmbedOffset = 0.65f;

    [Header("Warning")]
    public float normalWarning = 3f;
    public float fatalWarning = 3.8f;
    public float lockBeforeImpact = 0.55f;

    [Header("Homing")]
    public float trackingSpeed = 4.5f;
    public float trackingSlowRadius = 0.1f;

    [Header("Warning Ring")]
    [Range(24, 128)] public int ringSegments = 72;
    [Min(0.02f)] public float ringWidth = 0.13f;
    public float ringHeight = 0.18f;

    public Color normalColor =
        new Color(0.45f, 0.8f, 1f);

    public Color fatalColor =
        new Color(1f, 0.1f, 0.3f);

    [Header("Ground Detection")]
    public LayerMask groundMask = ~0;
    public float raycastHeight = 40f;
    public float raycastDistance = 100f;
    public float groundOffset = 0.08f;

    [Header("Diagonal Flight")]
    public float arrowHeight = 13f;
    public float horizontalApproachDistance = 9f;
    public float fallingDuration = 0.4f;
    public float impactVisualHeight = 1.05f;
    public bool randomizeApproachDirection = true;

    [Header("Arrow Persistence")]
    [Tooltip("How long normal and missed arrows remain in the ground.")]
    [Min(0f)] public float groundArrowLifetime = 2f;

    [Tooltip("Keep fatal arrows embedded in the player on defeat.")]
    public bool attachFatalArrowToPlayer = true;

    [Header("Debug")]
    public bool logEvents = false;

    private Transform targetPlayer;
    private Vector3 targetOffset;
    private Vector3 lockedTarget;
    private Vector3 approachDirection;
    private Vector3 flightDirection;

    private bool fatalShot;
    private bool activated;

    private Quaternion originalArrowRotation;
    private Vector3 originalArrowScale;

    private LineRenderer warningRing;
    private Material generatedRingMaterial;

    private float CurrentImpactRadius =>
        impactRadius *
        (fatalShot ? fatalRadiusMultiplier : 1f);

    private float CurrentTrackingSpeed =>
        trackingSpeed *
        (fatalShot ? fatalTrackingSpeedMultiplier : 1f);

    private float CurrentLockTime =>
        fatalShot
            ? fatalLockBeforeImpact
            : lockBeforeImpact;

    private void Awake()
    {
        if (arrowVisual != null)
        {
            originalArrowRotation =
                arrowVisual.localRotation;

            originalArrowScale =
                arrowVisual.localScale;

            arrowVisual.gameObject.SetActive(false);
        }

        // Replace the solid cylinder warning
        // with a generated hollow ring.
        if (warningCircle != null)
            warningCircle.SetActive(false);

        CreateWarningRing();
    }

    public void Launch(
        Vector3 groundPosition,
        bool isFatal,
        Transform playerTarget = null,
        Vector3 trackingOffset = default(Vector3))
    {
        if (activated)
            return;

        activated = true;
        fatalShot = isFatal;
        targetPlayer = playerTarget;

        targetOffset = trackingOffset;
        targetOffset.y = 0f;

        lockedTarget = groundPosition;
        transform.position = groundPosition;

        if (arrowVisual != null)
        {
            arrowVisual.localScale =
                originalArrowScale *
                (fatalShot
                    ? fatalArrowScaleMultiplier
                    : 1f);
        }

        float angle = randomizeApproachDirection
            ? Random.Range(0f, 360f)
            : 0f;

        float radians = angle * Mathf.Deg2Rad;

        approachDirection = new Vector3(
            Mathf.Cos(radians),
            0f,
            Mathf.Sin(radians)
        );

        UpdateRingSizeAndColor();

        StartCoroutine(StrikeSequence());
    }

    // =====================================
    // WARNING RING
    // =====================================

    private void CreateWarningRing()
    {
        GameObject ringObject =
            new GameObject("ArtemisWarningRing");

        ringObject.transform.SetParent(
            transform, false
        );

        warningRing =
            ringObject.AddComponent<LineRenderer>();

        warningRing.useWorldSpace = false;
        warningRing.loop = true;
        warningRing.positionCount =
            Mathf.Max(24, ringSegments);

        warningRing.widthMultiplier = ringWidth;
        warningRing.numCornerVertices = 4;
        warningRing.numCapVertices = 4;
        warningRing.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        warningRing.receiveShadows = false;

        Shader shader =
            Shader.Find("Sprites/Default");

        if (shader == null)
            shader = Shader.Find(
                "Universal Render Pipeline/Unlit"
            );

        if (shader != null)
        {
            generatedRingMaterial =
                new Material(shader);

            warningRing.material =
                generatedRingMaterial;
        }

        warningRing.enabled = false;
    }

    private void UpdateRingSizeAndColor()
    {
        if (warningRing == null)
            return;

        float radius = CurrentImpactRadius;
        int segments = warningRing.positionCount;

        warningRing.widthMultiplier = ringWidth;

        for (int i = 0; i < segments; i++)
        {
            float angle =
                i * Mathf.PI * 2f / segments;

            warningRing.SetPosition(
                i,
                new Vector3(
                    Mathf.Cos(angle) * radius,
                    ringHeight,
                    Mathf.Sin(angle) * radius
                )
            );
        }

        Color color =
            fatalShot ? fatalColor : normalColor;

        warningRing.startColor = color;
        warningRing.endColor = color;
    }

    // =====================================
    // MAIN ATTACK
    // =====================================

    private IEnumerator StrikeSequence()
    {
        if (warningRing != null)
            warningRing.enabled = true;

        float warningTime =
            fatalShot ? fatalWarning : normalWarning;

        float lockTime = Mathf.Clamp(
            CurrentLockTime,
            0f,
            Mathf.Max(0f, warningTime - 0.05f)
        );

        float trackingTime =
            warningTime - lockTime;

        float elapsed = 0f;

        // PHASE 1: TRACK PLAYER
        while (elapsed < trackingTime)
        {
            elapsed += Time.deltaTime;

            TrackPlayer();

            transform.position = lockedTarget;

            yield return null;
        }

        // PHASE 2: LOCK POSITION
        if (logEvents)
        {
            Debug.Log(
                fatalShot
                    ? "ARTEMIS FATAL TARGET LOCKED"
                    : "Artemis target locked",
                this
            );
        }

        yield return new WaitForSeconds(lockTime);

        if (warningRing != null)
            warningRing.enabled = false;

        // PHASE 3: DIAGONAL FLIGHT
        Vector3 startPosition =
            lockedTarget +
            Vector3.up * arrowHeight +
            approachDirection *
            horizontalApproachDistance;

        Vector3 endPosition =
            lockedTarget +
            Vector3.up * impactVisualHeight;

        flightDirection =
            (endPosition - startPosition).normalized;

        if (arrowVisual != null)
        {
            arrowVisual.position = startPosition;

            OrientArrowToward(flightDirection);

            arrowVisual.gameObject.SetActive(true);
        }

        elapsed = 0f;

        while (elapsed < fallingDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed /
                Mathf.Max(0.05f, fallingDuration)
            );

            float eased = t * t;

            if (arrowVisual != null)
            {
                arrowVisual.position =
                    Vector3.Lerp(
                        startPosition,
                        endPosition,
                        eased
                    );
            }

            yield return null;
        }

        if (arrowVisual != null)
            arrowVisual.position = endPosition;

        // PHASE 4: IMPACT
        SpawnImpactEffect();

        // The fatal arrow is attached before damage,
        // because damage can immediately pause Unity.
        ApplyImpactDamage();

        // Normal arrows and missed fatal arrows
        // remain embedded in the ground.
        yield return new WaitForSecondsRealtime(
            groundArrowLifetime
        );

        Destroy(gameObject);
    }

    // =====================================
    // PLAYER TRACKING
    // =====================================

    private void TrackPlayer()
    {
        if (targetPlayer == null)
            return;

        Vector3 desiredPosition =
            targetPlayer.position + targetOffset;

        if (!TryGetGround(
            desiredPosition,
            out Vector3 targetGround))
        {
            return;
        }

        Vector3 currentXZ = new Vector3(
            lockedTarget.x, 0f, lockedTarget.z
        );

        Vector3 desiredXZ = new Vector3(
            targetGround.x, 0f, targetGround.z
        );

        float distance =
            Vector3.Distance(currentXZ, desiredXZ);

        float speed = CurrentTrackingSpeed;

        if (distance < trackingSlowRadius)
        {
            speed *= Mathf.Clamp01(
                distance / trackingSlowRadius
            );
        }

        Vector3 nextXZ =
            Vector3.MoveTowards(
                currentXZ,
                desiredXZ,
                speed * Time.deltaTime
            );

        Vector3 nextPosition = new Vector3(
            nextXZ.x,
            targetGround.y,
            nextXZ.z
        );

        if (TryGetGround(
            nextPosition,
            out Vector3 nextGround))
        {
            lockedTarget = nextGround;
        }
    }

    private bool TryGetGround(
        Vector3 position,
        out Vector3 result)
    {
        Vector3 origin =
            position + Vector3.up * raycastHeight;

        if (Physics.Raycast(
            origin,
            Vector3.down,
            out RaycastHit hit,
            raycastDistance,
            groundMask,
            QueryTriggerInteraction.Ignore))
        {
            result =
                hit.point + Vector3.up * groundOffset;

            return true;
        }

        result = position;
        return false;
    }

    private void OrientArrowToward(
        Vector3 direction)
    {
        if (arrowVisual == null ||
            direction.sqrMagnitude < 0.001f)
            return;

        // Arrow tip points along local -Y.
        Quaternion rotation =
            Quaternion.FromToRotation(
                Vector3.down,
                direction
            );

        arrowVisual.rotation =
            rotation * originalArrowRotation;
    }

    // =====================================
    // IMPACT
    // =====================================

    private void ApplyImpactDamage()
    {
        Vector3 center =
            lockedTarget + Vector3.up * 0.5f;

        Collider[] hits = Physics.OverlapSphere(
            center,
            CurrentImpactRadius,
            playerLayers,
            QueryTriggerInteraction.Collide
        );

        HashSet<PlayerDurability> damaged =
            new HashSet<PlayerDurability>();

        foreach (Collider hit in hits)
        {
            PlayerDurability player =
                hit.GetComponentInParent<
                    PlayerDurability>();

            if (player == null ||
                !damaged.Add(player))
                continue;

            if (fatalShot &&
                attachFatalArrowToPlayer)
            {
                EmbedArrowInPlayer(player);
            }

            PlayerDeathCauseTracker tracker =
                player.GetComponent<
                    PlayerDeathCauseTracker>();

            if (tracker == null)
            {
                tracker =
                    player.GetComponentInParent<
                        PlayerDeathCauseTracker>();
            }

            if (tracker != null)
            {
                tracker.RecordGodDamage(
                    PlayerDeathCauseTracker.God.Artemis
                );
            }

            float damage =
                fatalShot ? 100000f : normalDamage;

            player.TakeDamage(
                damage,
                Vector3.zero
            );

            if (logEvents)
            {
                Debug.Log(
                    (fatalShot
                        ? "FATAL ARROW HIT: "
                        : "Artemis arrow hit: ") +
                    player.name,
                    this
                );
            }

            // Only one player is expected in this game.
            // Avoid moving the same visual repeatedly.
            if (fatalShot)
                break;
        }
    }

    private void EmbedArrowInPlayer(
        PlayerDurability player)
    {
        if (arrowVisual == null || player == null)
            return;

        // Position the shaft slightly behind the
        // impact point, leaving most of the
        // arrow sticking out of the ball.
        Vector3 playerCenter =
            player.transform.position;

        arrowVisual.position =
            playerCenter -
            flightDirection * fatalEmbedOffset;

        // Detach from the strike object so
        // destroying the strike or stopping
        // the spawner cannot erase this arrow.
        arrowVisual.SetParent(
            player.transform,
            true
        );

        arrowVisual.gameObject.SetActive(true);

        if (logEvents)
            Debug.Log(
                "Artemis arrow embedded in player.",
                this
            );
    }

    private void SpawnImpactEffect()
    {
        if (impactFX == null)
            return;

        GameObject effect = Instantiate(
            impactFX,
            lockedTarget,
            Quaternion.identity
        );

        Destroy(effect, 3f);
    }

    private void OnDestroy()
    {
        if (generatedRingMaterial != null)
            Destroy(generatedRingMaterial);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;

        Gizmos.DrawWireSphere(
            transform.position +
            Vector3.up * 0.5f,
            CurrentImpactRadius
        );
    }
}
