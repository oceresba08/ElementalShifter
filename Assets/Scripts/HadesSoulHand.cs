
using System.Collections;
using UnityEngine;

public class HadesSoulHand : MonoBehaviour
{
    [Header("Visual References")]
    public GameObject warningCircle;
    public Transform handVisual;
    public Transform palmAnchor;
    public ParticleSystem soulMist;

    [Header("Attack Timing")]
    [Min(0.1f)] public float warningDuration = 2f;
    [Min(0.1f)] public float emergeDuration = 1.2f;
    [Min(0.1f)] public float activeDuration = 3f;
    [Min(0.1f)] public float retractDuration = 0.8f;

    [Header("Grab Animation")]
    [Min(0.1f)] public float turnDuration = 0.3f;
    [Min(0.1f)] public float reachDuration = 0.35f;
    [Min(0.1f)] public float tiltDuration = 0.4f;
    [Min(0f)] public float grabPause = 0.25f;
    [Min(0.1f)] public float dragDuration = 2f;

    [Tooltip("Rotation around the hand's local X axis.")]
    public float grabTiltDegrees = 65f;

    [Tooltip("Adjust the position where the palm holds the ball.")]
    public Vector3 palmGrabOffset =
        new Vector3(0f, 0.15f, 0f);

    [Header("Hand Movement")]
    [Min(0f)] public float hiddenDepth = 4f;
    public float riseHeight = 0.5f;

    [Header("Capture")]
    [Min(0.2f)] public float grabRadius = 1.8f;
    [Min(0.1f)] public float pullDownDistance = 4f;

    public bool fatalGrab = true;
    [Min(0f)] public float nonFatalDamage = 25f;

    [Header("Detection")]
    public LayerMask playerLayers = ~0;

    [Header("Debug")]
    public bool logEvents = false;

    private bool activated;
    private bool grabbing;

    private Vector3 restLocalPosition;
    private Quaternion restLocalRotation;

    // Only one hand may execute a player at a time.
    private static HadesSoulHand captureOwner;

    private void Awake()
    {
        if (handVisual != null)
        {
            restLocalPosition =
                handVisual.localPosition;

            restLocalRotation =
                handVisual.localRotation;

            handVisual.localPosition =
                restLocalPosition +
                Vector3.down * hiddenDepth;

            handVisual.gameObject.SetActive(false);
        }

        if (warningCircle != null)
            warningCircle.SetActive(false);
    }

    public void Activate(Vector3 groundPosition)
    {
        if (activated)
            return;

        activated = true;
        transform.position = groundPosition;

        StartCoroutine(AttackSequence());
    }

    private IEnumerator AttackSequence()
    {
        // ====================================
        // PHASE 1: WARNING
        // ====================================

        if (warningCircle != null)
            warningCircle.SetActive(true);

        yield return new WaitForSeconds(
            warningDuration
        );

        if (warningCircle != null)
            warningCircle.SetActive(false);

        if (handVisual == null)
        {
            Debug.LogWarning(
                "HadesSoulHand: Hand Visual is missing.",
                this
            );

            Destroy(gameObject);
            yield break;
        }

        // ====================================
        // PHASE 2: RISE FROM THE GROUND
        // ====================================

        Vector3 hidden =
            restLocalPosition +
            Vector3.down * hiddenDepth;

        Vector3 emerged =
            restLocalPosition +
            Vector3.up * riseHeight;

        handVisual.localRotation =
            restLocalRotation;

        handVisual.localPosition = hidden;
        handVisual.gameObject.SetActive(true);

        if (soulMist != null)
            soulMist.Play();

        float elapsed = 0f;

        while (elapsed < emergeDuration)
        {
            // Player can be grabbed even while
            // the hand is still rising.
            PlayerDurability player =
                FindPlayerInRange();

            if (CanCapture(player))
            {
                yield return StartCoroutine(
                    GrabPlayer(player)
                );

                Destroy(gameObject);
                yield break;
            }

            elapsed += Time.deltaTime;

            float t = SmoothProgress(
                elapsed,
                emergeDuration
            );

            handVisual.localPosition =
                Vector3.Lerp(hidden, emerged, t);

            yield return null;
        }

        handVisual.localPosition = emerged;

        // ====================================
        // PHASE 3: HAND WAITS FOR A PLAYER
        // ====================================

        elapsed = 0f;

        while (elapsed < activeDuration)
        {
            PlayerDurability player =
                FindPlayerInRange();

            if (CanCapture(player))
            {
                yield return StartCoroutine(
                    GrabPlayer(player)
                );

                Destroy(gameObject);
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // ====================================
        // PHASE 4: MISSED GRAB
        // RETRACT UNDERGROUND
        // ====================================

        if (!grabbing)
        {
            Vector3 retractStart =
                handVisual.localPosition;

            elapsed = 0f;

            while (elapsed < retractDuration)
            {
                elapsed += Time.deltaTime;

                float t = SmoothProgress(
                    elapsed,
                    retractDuration
                );

                handVisual.localPosition =
                    Vector3.Lerp(
                        retractStart,
                        hidden,
                        t
                    );

                yield return null;
            }

            handVisual.localPosition = hidden;
        }

        if (soulMist != null)
            soulMist.Stop();

        Destroy(gameObject);
    }

    // ====================================
    // PLAYER DETECTION
    // ====================================

    private bool CanCapture(PlayerDurability player)
    {
        return player != null &&
               !grabbing &&
               captureOwner == null;
    }

    private PlayerDurability FindPlayerInRange()
    {
        // Center the detection near the lower
        // part of the raised hand.
        Vector3 center =
            transform.position +
            Vector3.up * 0.8f;

        Collider[] hits = Physics.OverlapSphere(
            center,
            grabRadius,
            playerLayers,
            QueryTriggerInteraction.Collide
        );

        PlayerDurability closest = null;
        float nearest = float.MaxValue;

        foreach (Collider hit in hits)
        {
            PlayerDurability player =
                hit.GetComponentInParent<
                    PlayerDurability>();

            if (player == null)
                continue;

            float distance =
                (player.transform.position -
                 center).sqrMagnitude;

            if (distance < nearest)
            {
                closest = player;
                nearest = distance;
            }
        }

        return closest;
    }

    // ====================================
    // FIND THE VISIBLE BALL
    // ====================================

    private Transform FindBallVisual(
        PlayerDurability player)
    {
        PlayerElements elements =
            player.GetComponent<PlayerElements>();

        if (elements == null)
        {
            elements =
                player.GetComponentInParent<
                    PlayerElements>();
        }

        if (elements == null)
            return null;

        Transform mount = elements.visualMount;

        if (mount != null &&
            mount != player.transform &&
            mount.GetComponentInChildren<MeshRenderer>(true)
                != null)
        {
            return mount;
        }

        if (elements.visualRenderers != null)
        {
            foreach (Renderer renderer
                in elements.visualRenderers)
            {
                if (renderer == null)
                    continue;

                Transform visual = renderer.transform;

                if (visual != player.transform &&
                    visual.IsChildOf(player.transform))
                {
                    return visual;
                }
            }
        }

        return null;
    }

    // ====================================
    // CAPTURE ANIMATION
    // ====================================

    private IEnumerator GrabPlayer(
        PlayerDurability player)
    {
        if (!CanCapture(player))
            yield break;

        grabbing = true;
        captureOwner = this;

        Transform ballVisual =
            FindBallVisual(player);

        if (ballVisual == null)
        {
            Debug.LogError(
                "HadesSoulHand: No child ball visual " +
                "found. Assign VisualMount in " +
                "PlayerElements.",
                this
            );

            ReleaseCapture();
            yield break;
        }

        Rigidbody body =
            player.GetComponent<Rigidbody>();

        BallMotor motor =
            player.GetComponent<BallMotor>();

        UnderworldWrathDirector director =
            FindFirstObjectByType<
                UnderworldWrathDirector>();

        PlayerDeathCauseTracker tracker =
            player.GetComponent<
                PlayerDeathCauseTracker>();

        if (tracker == null)
        {
            tracker =
                player.GetComponentInParent<
                    PlayerDeathCauseTracker>();
        }

        bool originalMotorEnabled =
            motor != null && motor.enabled;

        bool originalKinematic =
            body != null && body.isKinematic;

        // Stop rolling while being captured.
        if (motor != null)
            motor.enabled = false;

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        Vector3 ballStart =
            ballVisual.position;

        if (logEvents)
        {
            Debug.Log(
                "Hades is grabbing " + player.name,
                this
            );
        }

        // ====================================
        // STEP A: TURN TO FACE THE BALL
        // ====================================

        Vector3 faceDirection =
            ballStart - handVisual.position;

        faceDirection.y = 0f;

        Quaternion startRotation =
            handVisual.rotation;

        Quaternion faceRotation =
            startRotation;

        if (faceDirection.sqrMagnitude > 0.001f)
        {
            Vector3 currentForward =
                Vector3.ProjectOnPlane(
                    handVisual.forward,
                    Vector3.up
                );

            if (currentForward.sqrMagnitude > 0.001f)
            {
                float angle = Vector3.SignedAngle(
                    currentForward,
                    faceDirection,
                    Vector3.up
                );

                faceRotation =
                    Quaternion.AngleAxis(
                        angle,
                        Vector3.up
                    ) * startRotation;
            }
        }

        float elapsed = 0f;

        while (elapsed < turnDuration)
        {
            elapsed += Time.deltaTime;

            float t = SmoothProgress(
                elapsed,
                turnDuration
            );

            handVisual.rotation =
                Quaternion.Slerp(
                    startRotation,
                    faceRotation,
                    t
                );

            yield return null;
        }

        handVisual.rotation = faceRotation;

        // ====================================
        // STEP B: REACH WITH THE PALM
        // ====================================

        Vector3 desiredPalm =
            ballStart + palmGrabOffset;

        Vector3 handStart =
            handVisual.position;

        // Moving the root by this amount brings
        // PalmAnchor to the target position.
        Vector3 palmOffset =
            palmAnchor != null
                ? palmAnchor.position -
                  handVisual.position
                : Vector3.zero;

        Vector3 handTarget =
            desiredPalm - palmOffset;

        elapsed = 0f;

        while (elapsed < reachDuration)
        {
            elapsed += Time.deltaTime;

            float t = SmoothProgress(
                elapsed,
                reachDuration
            );

            handVisual.position =
                Vector3.Lerp(
                    handStart,
                    handTarget,
                    t
                );

            yield return null;
        }

        handVisual.position = handTarget;

        // ====================================
        // STEP C: ROTATE DOWN TO GRAB
        // ====================================

        Quaternion uprightRotation =
            handVisual.rotation;

        Quaternion downRotation =
            uprightRotation *
            Quaternion.Euler(
                grabTiltDegrees,
                0f,
                0f
            );

        elapsed = 0f;

        while (elapsed < tiltDuration)
        {
            elapsed += Time.deltaTime;

            float t = SmoothProgress(
                elapsed,
                tiltDuration
            );

            handVisual.rotation =
                Quaternion.Slerp(
                    uprightRotation,
                    downRotation,
                    t
                );

            // Keep the palm anchored to the ball
            // while the arm rotates downward.
            if (palmAnchor != null)
            {
                Vector3 correction =
                    desiredPalm -
                    palmAnchor.position;

                handVisual.position += correction;
            }

            yield return null;
        }

        handVisual.rotation = downRotation;

        if (palmAnchor != null)
        {
            handVisual.position +=
                desiredPalm - palmAnchor.position;
        }

        if (grabPause > 0f)
            yield return new WaitForSeconds(grabPause);

        // ====================================
        // STEP D: DRAG THE BALL UNDERGROUND
        // ====================================

        Vector3 ballEnd =
            ballStart +
            Vector3.down * pullDownDistance;

        Vector3 handGrabPosition =
            handVisual.position;

        Vector3 handEnd =
            handGrabPosition +
            Vector3.down * pullDownDistance;

        elapsed = 0f;

        while (elapsed < dragDuration)
        {
            elapsed += Time.deltaTime;

            float t = SmoothProgress(
                elapsed,
                dragDuration
            );

            // Move ONLY the ball's visual.
            // Camera and Player root stay in place.
            ballVisual.position =
                Vector3.Lerp(
                    ballStart,
                    ballEnd,
                    t
                );

            handVisual.position =
                Vector3.Lerp(
                    handGrabPosition,
                    handEnd,
                    t
                );

            yield return null;
        }

        ballVisual.position = ballEnd;
        handVisual.position = handEnd;

        // ====================================
        // STEP E: EXECUTION
        // ====================================

        if (fatalGrab)
        {
            if (director != null)
            {
                director.Lose("HADES'S WRATH");
            }
            else
            {
                if (tracker != null)
                {
                    tracker.RecordGodDamage(
                        PlayerDeathCauseTracker.God.Hades
                    );
                }

                player.TakeDamage(
                    100000f,
                    Vector3.zero
                );
            }
        }
        else
        {
            if (tracker != null)
            {
                tracker.RecordGodDamage(
                    PlayerDeathCauseTracker.God.Hades
                );
            }

            player.TakeDamage(
                nonFatalDamage,
                Vector3.zero
            );

            // Restore surviving player.
            ballVisual.position = ballStart;

            if (body != null)
                body.isKinematic = originalKinematic;

            if (motor != null)
                motor.enabled = originalMotorEnabled;
        }

        ReleaseCapture();
    }

    private float SmoothProgress(
        float elapsed,
        float duration)
    {
        float t = Mathf.Clamp01(
            elapsed / Mathf.Max(0.01f, duration)
        );

        return Mathf.SmoothStep(0f, 1f, t);
    }

    private void ReleaseCapture()
    {
        if (captureOwner == this)
            captureOwner = null;

        grabbing = false;
    }

    private void OnDestroy()
    {
        ReleaseCapture();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(
            0.7f, 0.2f, 1f
        );

        Gizmos.DrawWireSphere(
            transform.position + Vector3.up * 0.8f,
            grabRadius
        );
    }
}
