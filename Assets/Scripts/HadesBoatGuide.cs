using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Rideable ferry following the generated river mesh centerline.
[DisallowMultipleComponent]
[DefaultExecutionOrder(500)]
public class HadesBoatGuide : MonoBehaviour
{
    public enum TravelMode { PingPong, OneWay, Loop }

    [Header("Path")]
    public UniversalWaterBody river;
    [Tooltip("Use your own ordered transforms instead of the river's centerline, e.g. for a ferry crossing between banks.")]
    public bool useCustomPath;
    public Transform[] customPoints;
    public TravelMode travelMode = TravelMode.PingPong;
    [Tooltip("Initial position along the usable route. 0.5 starts halfway down the river.")]
    [Range(0f, 1f)] public float startProgress = .5f;
    [Tooltip("Trim the beginning of the automatic river route, to avoid out-of-map endpoints. Ignored for custom and Loop paths.")]
    [Range(0f, .95f)] public float routeStartFraction = .1f;
    [Tooltip("Trim the end of the automatic river route. 0.9 stops before the last 10 percent.")]
    [Range(.05f, 1f)] public float routeEndFraction = .9f;
    public bool startInReverse;

    [Header("Movement")]
    [Min(0f)] public float speed = 2.5f;
    [Min(0f)] public float endpointWaitSeconds = 1.5f;
    [Min(0.01f)] public float lookAheadDistance = 2f;
    [Min(1f)] public float turnDegreesPerSecond = 110f;
    [Tooltip("Extra world-space height above the river surface (or custom waypoint height). Adjust for the boat model's pivot.")]
    public float heightOffset = 0.2f;
    [Tooltip("Optional heading correction if the boat model does not face local +Z.")]
    public float modelYawOffset = 0f;
    [Header("Gentle bobbing (optional)")]
    [Tooltip("Assign only a child visual, never the boat root. Its original local position is preserved.")]
    public Transform boatVisual;
    [Min(0f)] public float bobHeight = 0.06f;
    [Min(0f)] public float bobFrequency = 0.55f;

    [Header("Surface Alignment")]
    public bool followGeneratedSurface = true;
    [Tooltip("Optional: raises the deck so its top is at least this high above the water. Set to zero to disable.")]
    [Min(0f)] public float minimumDeckClearance = .35f;

    [Header("Boarding / Charon's Fare")]
    public bool allowBoarding = true;
    [Tooltip("A non-trigger BoxCollider on a child of the ferry, covering only its walkable deck.")]
    public BoxCollider deckCollider;
    [Min(0)] public int boardingFare = 2;
    [Min(.01f)] public float boardingTolerance = .35f;
    [Min(0f)] public float boardingEdgePadding = .12f;
    [Min(0f)] public float maximumLandingUpwardSpeed = 1f;
    [Tooltip("If no Deck BoxCollider exists, build one from the boat visual bounds. Adjust its height in Edit Mode if needed.")]
    public bool autoCreateDeck = true;
    [Range(.1f, 1f)] public float autoDeckHeightFraction = .65f;
    [Min(.1f)] public float disembarkJumpSpeed = 10f;
    [Min(0f)] public float disembarkForwardSpeed = 5f;
    public bool logBoarding = true;

    [Header("Runtime diagnostics")]
    [SerializeField] private bool usingGeneratedMesh;
    [SerializeField] private float surfaceY;
    [SerializeField] private float deckHeightCorrection;
    [SerializeField] private bool passengerOnBoard;
    [SerializeField] private int lastFarePaid;
    [SerializeField] private string boardingStatus;
    [SerializeField] private bool deckReady;
    [SerializeField] private bool playerDetected;
    [SerializeField] private bool playerOverDeck;
    [SerializeField] private float playerDeckGap;
    [SerializeField] private float playerVerticalSpeed;
    [SerializeField] private int savedObolBalance;
    [SerializeField] private int balanceBeforeFare;
    [SerializeField] private int balanceAfterFare;

    [SerializeField] private float pathLength;
    [SerializeField] private float distanceAlongPath;
    [SerializeField] private int validPoints;
    [SerializeField] private bool waitingAtEndpoint;
    [SerializeField] private bool waitingForDeckExit;
    [SerializeField] private int travelDirection = 1;
    [SerializeField] private int completedBoardings;
    [Header("Ride / dismount")]
    [Min(.1f)] public float deckExitClearance = .55f;
    [Min(.1f)] public float boundPositionTolerance = .75f;
    [Header("Movement while riding (V6)")]
    [Min(0f)] public float deckMoveSpeed = 4.5f;
    [Tooltip("Keep the ball on the deck until Space is pressed. Turn off to allow rolling over the edge.")]
    public bool keepOnDeckUntilJump = true;
    [Tooltip("Distance the ball center stays inside the deck edge, in world units.")]
    [Min(0f)] public float deckEdgeInset = .08f;
    public bool rollBallWhileRiding = true;
    [SerializeField] private Vector2 riderDeckPosition;
    [SerializeField] private bool riderAtDeckEdge;

    private readonly List<Vector3> path = new List<Vector3>();
    private readonly List<float> cumulative = new List<float>();
    private Rigidbody body;
    private int direction = 1;
    private float waitRemaining;
    private bool turningAtEndpoint;
    private bool stopped;
    private bool ready;
    private bool validVisual;
    private Vector3 visualBasePosition;
    private Quaternion heading;
    private PlayerDurability player, passenger;
    private Rigidbody playerBody;
    private Collider playerCollider;
    private BallMotor passengerMotor;
    private PlayerCombat passengerCombat;
    private bool motorWasEnabled, combatWasEnabled, passengerDefeated;
    private RigidbodyInterpolation oldPlayerInterpolation;
    private Vector3 passengerOffset;
    private float nextBoardingTime, nextPlayerSearch;
    private static HadesBoatGuide occupiedBoat;

    public static bool IsProtectedPassenger(PlayerDurability candidate, UniversalWaterBody water)
    {
        return occupiedBoat != null && occupiedBoat.isActiveAndEnabled &&
               occupiedBoat.passenger != null && occupiedBoat.passenger == candidate &&
               occupiedBoat.river == water;
    }


    private void Start()
    {
        body = GetComponent<Rigidbody>();
        if (allowBoarding) PrepareDeck();
        if (body != null && !body.isKinematic)
        {
            Debug.LogWarning("[HADES BOAT] Set the boat Rigidbody to Is Kinematic (or remove it for decorative boats).", this);
            enabled = false;
            return;
        }
        validVisual = boatVisual != null && boatVisual != transform && boatVisual.IsChildOf(transform);
        if (validVisual) visualBasePosition = boatVisual.localPosition;
        RebuildPath();
    }

    // Can also be run in Edit Mode to inspect the generated deck before playing.
    [ContextMenu("BOAT: Set Up Boarding Deck")]
    public void SetUpBoardingDeck()
    {
        allowBoarding = true;
        PrepareDeck();
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
        if (Application.isPlaying && ready) RebuildPath();
    }

    private void PrepareDeck()
    {
        body = GetComponent<Rigidbody>();
        if (body == null)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) body = UnityEditor.Undo.AddComponent<Rigidbody>(gameObject);
            else
#endif
            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
        if (deckCollider == null)
        {
            foreach (BoxCollider c in GetComponentsInChildren<BoxCollider>(true))
                if (c.gameObject.name == "Deck" && c.attachedRigidbody == body)
                { deckCollider = c; break; }
        }
        if (deckCollider == null && autoCreateDeck)
        {
            Transform hull = boatVisual != null && boatVisual.IsChildOf(transform) ? boatVisual : transform;
            Bounds bounds = new Bounds(); bool found = false;
            foreach (MeshRenderer r in hull.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds local = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = local.center + Vector3.Scale(local.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!found) { bounds = new Bounds(p, Vector3.zero); found = true; }
                    else bounds.Encapsulate(p);
                }
            }
            if (found && bounds.size.x > .01f && bounds.size.z > .01f)
            {
                Transform existing = transform.Find("Deck");
                GameObject go = existing != null ? existing.gameObject : new GameObject("Deck");
#if UNITY_EDITOR
                if (!Application.isPlaying && existing == null) UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Create ferry deck");
#endif
                if (existing == null) go.transform.SetParent(transform, false);
                float top = Mathf.Lerp(bounds.min.y, bounds.max.y, autoDeckHeightFraction);
                go.transform.localPosition = new Vector3(bounds.center.x, top - .1f, bounds.center.z);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                deckCollider = go.GetComponent<BoxCollider>();
                if (deckCollider == null)
                {
#if UNITY_EDITOR
                    if (!Application.isPlaying) deckCollider = UnityEditor.Undo.AddComponent<BoxCollider>(go);
                    else
#endif
                    deckCollider = go.AddComponent<BoxCollider>();
                }
                deckCollider.center = Vector3.zero;
                deckCollider.size = new Vector3(bounds.size.x * .85f, .2f, bounds.size.z * .85f);
                deckCollider.isTrigger = false;
                Debug.Log("[HADES BOAT] Built a solid Deck from the visual bounds. Check its position and size.", this);
            }
        }
        deckReady = ValidDeck();
        boardingStatus = deckReady ? "Ready: waiting for a landing." : "Deck not ready: assign an enabled solid BoxCollider on the boat Rigidbody.";
        if (!deckReady) Debug.LogWarning("[HADES BOAT] " + boardingStatus, this);
    }

    private bool ValidDeck()
    {
        return body != null && body.isKinematic && deckCollider != null &&
            deckCollider.enabled && !deckCollider.isTrigger && deckCollider.gameObject.activeInHierarchy &&
            deckCollider.transform.IsChildOf(transform) && deckCollider.attachedRigidbody == body;
    }

    [ContextMenu("BOAT: Rebuild Path (Play Mode)")]
    public void RebuildPath()
    {
        if (!Application.isPlaying) return;
        if (passenger != null) ReleasePassenger(false, false);
        ready = false;
        deckHeightCorrection = 0f;
        CollectPoints(path);
        validPoints = path.Count;
        cumulative.Clear();
        pathLength = 0f;
        if (path.Count < 2)
        {
            Debug.LogWarning("[HADES BOAT] Assign a river with at least two distinct points, or enable Use Custom Path and assign two or more transforms.", this);
            return;
        }
        cumulative.Add(0f);
        for (int i = 1; i < path.Count; i++)
        {
            pathLength += Vector3.Distance(path[i - 1], path[i]);
            cumulative.Add(pathLength);
        }
        direction = startInReverse ? -1 : 1;
        distanceAlongPath = Mathf.Clamp01(startProgress) * pathLength;
        waitRemaining = 0f;
        turningAtEndpoint = false;
        waitingAtEndpoint = false;
        travelDirection = direction;
        stopped = false;
        Vector3 position = PositionAt(distanceAlongPath);
        heading = HeadingAt(distanceAlongPath, direction, transform.rotation);
        if (body != null) { body.position = position; body.rotation = heading; }
        else transform.SetPositionAndRotation(position, heading);
        Physics.SyncTransforms();
        if (!useCustomPath && deckCollider != null && deckCollider.enabled && minimumDeckClearance > 0f)
        {
            // Top of the deck (not its center) must sit above the river surface.
            surfaceY = position.y - heightOffset;
            deckHeightCorrection = Mathf.Max(0f, surfaceY + minimumDeckClearance - deckCollider.bounds.max.y);
            position.y += deckHeightCorrection;
            if (body != null) body.position = position; else transform.position = position;
            Physics.SyncTransforms();
        }
        ready = true;
    }

    [ContextMenu("BOAT: Preview Start Position (Edit Mode)")]
    private void PreviewStartPosition()
    {
        if (Application.isPlaying) return;
        var preview = new List<Vector3>();
        CollectPoints(preview);
        if (preview.Count < 2) { Debug.LogWarning("[HADES BOAT] Assign a valid river path first.", this); return; }
        path.Clear(); path.AddRange(preview);
        cumulative.Clear(); cumulative.Add(0f); pathLength = 0f;
        for (int i = 1; i < path.Count; i++)
        { pathLength += Vector3.Distance(path[i - 1], path[i]); cumulative.Add(pathLength); }
        deckHeightCorrection = 0f;
        distanceAlongPath = Mathf.Clamp01(startProgress) * pathLength;
        Vector3 p = PositionAt(distanceAlongPath);
        Quaternion q = HeadingAt(distanceAlongPath, startInReverse ? -1 : 1, transform.rotation);
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(transform, "Preview ferry start pose");
#endif
        transform.SetPositionAndRotation(p, q);
        Physics.SyncTransforms();
        if (!useCustomPath && deckCollider != null && deckCollider.enabled && minimumDeckClearance > 0f)
        {
            deckHeightCorrection = Mathf.Max(0f, p.y - heightOffset + minimumDeckClearance - deckCollider.bounds.max.y);
            transform.position += Vector3.up * deckHeightCorrection;
        }
#if UNITY_EDITOR
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(transform);
        UnityEditor.EditorUtility.SetDirty(transform);
        if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private void CollectPoints(List<Vector3> output)
    {
        output.Clear();
        usingGeneratedMesh = false;
        Transform[] source = useCustomPath ? customPoints : (river != null ? river.riverPoints : null);
        if (!useCustomPath && (river == null || river.shape != UniversalWaterBody.WaterShape.River)) return;
        if (source == null && (useCustomPath || !followGeneratedSurface)) return;
        // Actual generated ribbon: each pair of vertices is one cross-section of the river.
        // Read in world space, including any generated-child transform offset.
        bool meshUsed = false;
        if (!useCustomPath && followGeneratedSurface && river != null)
        {
            Transform surface = river.transform.Find("_WaterSurfaceGenerated");
            MeshFilter filter = surface != null ? surface.GetComponent<MeshFilter>() : null;
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh != null && mesh.isReadable && (mesh.name.StartsWith("UniversalWater_RiverMesh") || mesh.name.StartsWith("UniversalWater_RuntimeMesh")) && mesh.vertexCount >= 4 && mesh.vertexCount % 2 == 0)
            {
                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i += 2)
                    AddDistinct(output, surface.TransformPoint((vertices[i] + vertices[i + 1]) * .5f));
                meshUsed = output.Count >= 2;
                if (!meshUsed) output.Clear();
            }
        }
        usingGeneratedMesh = meshUsed;
        if (!meshUsed)
        {
            Vector3 offset = !useCustomPath ? river.transform.TransformVector(Vector3.up * river.surfaceHeightOffset) : Vector3.zero;
            if (source != null) foreach (Transform point in source)
            {
                if (point == null || point == transform || point.IsChildOf(transform)) continue;
                AddDistinct(output, point.position + offset);
            }
        }
        if (!useCustomPath && travelMode != TravelMode.Loop)
            TrimAutomaticRoute(output);
        if (travelMode == TravelMode.Loop && output.Count >= 3 &&
            (output[0] - output[output.Count - 1]).sqrMagnitude > 0.000001f)
            output.Add(output[0]);
    }

    // Trim by distance along the original path, not waypoint index. Keeps every
    // intermediate bend and interpolates only the two new endpoints.
    private void TrimAutomaticRoute(List<Vector3> points)
    {
        if (points.Count < 2) return;
        float from = Mathf.Clamp(routeStartFraction, 0f, .95f);
        float to = Mathf.Clamp(routeEndFraction, from + .01f, 1f);
        if (from <= 0f && to >= 1f) return;
        float length = 0f;
        for (int i = 1; i < points.Count; i++) length += Vector3.Distance(points[i - 1], points[i]);
        if (length < .001f) return;
        float first = from * length, last = to * length, traveled = 0f;
        var trimmed = new List<Vector3>();
        for (int i = 1; i < points.Count; i++)
        {
            Vector3 a = points[i - 1], b = points[i];
            float segment = Vector3.Distance(a, b);
            if (segment < .000001f) continue;
            float end = traveled + segment;
            if (end >= first && traveled <= last)
            {
                AddDistinct(trimmed, Vector3.Lerp(a, b, Mathf.Clamp01((first - traveled) / segment)));
                AddDistinct(trimmed, Vector3.Lerp(a, b, Mathf.Clamp01((last - traveled) / segment)));
            }
            traveled = end;
            if (traveled >= last) break;
        }
        if (trimmed.Count >= 2) { points.Clear(); points.AddRange(trimmed); }
    }

    private static void AddDistinct(List<Vector3> points, Vector3 p)
    {
        if (points.Count == 0 || (p - points[points.Count - 1]).sqrMagnitude > .000001f) points.Add(p);
    }

    private void Update()
    {
        if (occupiedBoat == this && passenger == null)
        {
            occupiedBoat = null;
            passengerOnBoard = false;
        }
        if (body == null) Tick(Time.deltaTime);
        if (ready && Time.timeScale > 0f)
        {
            if (passenger != null)
            {
                if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                    ReleasePassenger(true, false);
            }
            else if (!allowBoarding) boardingStatus = "Allow Boarding is OFF.";
        }
        if (validVisual && boatVisual != null && ready)
            boatVisual.localPosition = visualBasePosition + Vector3.up *
                (Mathf.Sin(Time.time * bobFrequency * Mathf.PI * 2f) * bobHeight);
    }

    private void FixedUpdate()
    {
        if (!ready || Time.timeScale <= 0f) return;
        // A paid rider moves relative to the deck while the ferry carries them.
        // Do not snap an externally displaced player back aboard.
        if (passenger != null && playerBody != null)
        {
            Vector3 expected = body.position + body.rotation * passengerOffset;
            if (!allowBoarding || !ValidDeck() || !playerBody.isKinematic ||
                playerCollider == null || !playerCollider.enabled ||
                !playerCollider.gameObject.activeInHierarchy ||
                Vector3.Distance(playerBody.position, expected) > boundPositionTolerance)
                ReleasePassenger(false, false);
        }
        if (allowBoarding && passenger == null && occupiedBoat == null && Time.time >= nextBoardingTime)
            CheckBoarding();
        // Unpaid boarding may synchronously start the paused death cinematic.
        if (Time.timeScale <= 0f) return;
        Vector3 riderStep = Vector3.zero;
        if (passenger != null && playerBody != null)
            riderStep = MoveRiderOnDeck(Time.fixedDeltaTime);
        if (body != null) Tick(Time.fixedDeltaTime);
        if (passenger != null && playerBody != null)
        {
            Vector3 target = PositionAt(distanceAlongPath) + heading * passengerOffset;
            playerBody.MovePosition(target);
            // Roll the sphere only for player-controlled deck movement, not for
            // the ferry's own translation. Skip off-center colliders.
            if (rollBallWhileRiding && riderStep.sqrMagnitude > .000001f && playerCollider is SphereCollider sphere &&
                (sphere.transform.TransformPoint(sphere.center) - playerBody.transform.position).sqrMagnitude < .0025f)
            {
                float radius = Mathf.Max(.05f, playerCollider.bounds.extents.y);
                Vector3 step = heading * riderStep;
                step.y = 0f;
                if (step.sqrMagnitude > .000001f)
                    playerBody.MoveRotation(Quaternion.AngleAxis(step.magnitude / radius * Mathf.Rad2Deg,
                        Vector3.Cross(Vector3.up, step).normalized) * playerBody.rotation);
            }
        }
    }

    // The rider stays kinematic while attached, but WASD moves the attachment
    // offset. This avoids fighting BallMotor and moving-platform friction.
    private Vector3 MoveRiderOnDeck(float dt)
    {
        if (!ValidDeck() || playerCollider == null) return Vector3.zero;
        Keyboard k = Keyboard.current;
        Vector3 forward = Camera.main != null ? Camera.main.transform.forward : body.rotation * Vector3.forward;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = body.rotation * Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 input = k == null ? Vector3.zero :
            forward * ((k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)) +
            right * ((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0));
        Vector3 worldStep = Vector3.ClampMagnitude(input, 1f) * deckMoveSpeed * dt;
        Vector3 before = passengerOffset;
        Vector3 proposed = before + Quaternion.Inverse(body.rotation) * worldStep;

        // Calculate the ball center relative to the real deck, including a
        // nonzero Deck local position/rotation and nonuniform deck scale.
        Transform d = deckCollider.transform;
        Vector3 centerOffset = playerCollider.bounds.center - playerBody.transform.position;
        Vector3 proposedCenter = transform.position + transform.rotation * proposed + centerOffset;
        Vector3 local = d.InverseTransformPoint(proposedCenter) - deckCollider.center;
        Vector3 half = deckCollider.size * .5f;
        Vector3 scale = d.lossyScale;
        float limitX = Mathf.Max(0f, half.x - deckEdgeInset / Mathf.Max(.001f, Mathf.Abs(scale.x)));
        float limitZ = Mathf.Max(0f, half.z - deckEdgeInset / Mathf.Max(.001f, Mathf.Abs(scale.z)));
        riderAtDeckEdge = Mathf.Abs(local.x) >= limitX || Mathf.Abs(local.z) >= limitZ;
        if (keepOnDeckUntilJump)
        {
            Vector3 clamped = new Vector3(Mathf.Clamp(local.x, -limitX, limitX), local.y,
                Mathf.Clamp(local.z, -limitZ, limitZ));
            Vector3 correction = d.TransformVector(clamped - local);
            correction.y = 0f;
            proposed += Quaternion.Inverse(transform.rotation) * correction;
            local = clamped;
        }
        else if (Mathf.Abs(local.x) > half.x || Mathf.Abs(local.z) > half.z)
        {
            // Release at the current physics pose and continue outward with
            // normal physics. Existing exit latch prevents another fare.
            ReleasePassenger(false, false);
            if (playerBody != null && !playerBody.isKinematic)
                playerBody.linearVelocity = dt > 0f ? worldStep / dt : Vector3.zero;
            return Vector3.zero;
        }
        riderDeckPosition = new Vector2(local.x, local.z);
        passengerOffset = proposed;
        return proposed - before;
    }

    private void Tick(float dt)
    {
        if (!ready || dt <= 0f || stopped) return;
        if (turningAtEndpoint)
        {
            waitRemaining = Mathf.Max(0f, waitRemaining - dt);
            // Turn in place at the endpoint before starting the return leg.
            Quaternion reverseHeading = HeadingAt(distanceAlongPath, direction, heading);
            heading = Quaternion.RotateTowards(heading, reverseHeading, Mathf.Max(1f, turnDegreesPerSecond) * dt);
            if (waitRemaining <= 0f && Quaternion.Angle(heading, reverseHeading) <= .25f)
            {
                heading = reverseHeading;
                turningAtEndpoint = false;
            }
            waitingAtEndpoint = turningAtEndpoint;
        }
        else if (speed > 0f)
        {
            float next = distanceAlongPath + direction * speed * dt;
            if (next >= pathLength || next <= 0f)
            {
                if (travelMode == TravelMode.Loop)
                    distanceAlongPath = Mathf.Repeat(next, pathLength);
                else
                {
                    distanceAlongPath = Mathf.Clamp(next, 0f, pathLength);
                    if (travelMode == TravelMode.OneWay) stopped = true;
                    else
                    {
                        direction = -direction;
                        waitRemaining = Mathf.Max(0f, endpointWaitSeconds);
                        turningAtEndpoint = true;
                        waitingAtEndpoint = true;
                    }
                }
            }
            else distanceAlongPath = next;
        }
        travelDirection = direction;
        Vector3 position = PositionAt(distanceAlongPath);
        surfaceY = position.y - heightOffset - deckHeightCorrection;
        if (!turningAtEndpoint)
        {
            Quaternion target = HeadingAt(distanceAlongPath, direction, heading);
            heading = Quaternion.RotateTowards(heading, target, Mathf.Max(1f, turnDegreesPerSecond) * dt);
        }
        if (body != null) { body.MovePosition(position); body.MoveRotation(heading); }
        else transform.SetPositionAndRotation(position, heading);
    }

    private Vector3 PositionAt(float distance)
    {
        float d = Mathf.Clamp(distance, 0f, pathLength);
        int lo = 0, hi = cumulative.Count - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (cumulative[mid] <= d) lo = mid; else hi = mid;
        }
        return Vector3.Lerp(path[lo], path[hi], Mathf.InverseLerp(cumulative[lo], cumulative[hi], d))
            + Vector3.up * (heightOffset + deckHeightCorrection);
    }

    private Quaternion HeadingAt(float distance, int travelDirection, Quaternion fallback)
    {
        float look = Mathf.Max(.01f, lookAheadDistance);
        float ahead = distance + travelDirection * look;
        if (travelMode == TravelMode.Loop) ahead = Mathf.Repeat(ahead, pathLength);
        else ahead = Mathf.Clamp(ahead, 0f, pathLength);
        Vector3 tangent = PositionAt(ahead) - PositionAt(distance);
        tangent.y = 0f;
        if (tangent.sqrMagnitude < .0001f)
        {
            float behind = distance - travelDirection * look;
            if (travelMode == TravelMode.Loop) behind = Mathf.Repeat(behind, pathLength);
            else behind = Mathf.Clamp(behind, 0f, pathLength);
            tangent = PositionAt(distance) - PositionAt(behind);
            tangent.y = 0f;
        }
        if (tangent.sqrMagnitude < .0001f) return fallback;
        return Quaternion.LookRotation(tangent.normalized, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
    }

    private void CheckBoarding()
    {
        savedObolBalance = MythicHubSave.Data.obols;
        deckReady = ValidDeck();
        if (passengerDefeated) return;
        if (!deckReady) { boardingStatus = "Deck not ready: run BOAT: Set Up Boarding Deck."; return; }
        if ((player == null || playerBody == null || playerCollider == null || !playerCollider.enabled ||
             !playerCollider.gameObject.activeInHierarchy) && Time.unscaledTime >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.unscaledTime + .25f;
            player = FindFirstObjectByType<PlayerDurability>();
            playerBody = player != null ? player.GetComponentInParent<Rigidbody>() : null;
            if (playerBody == null && player != null) playerBody = player.GetComponentInChildren<Rigidbody>();
            playerCollider = null;
            float best = -1f;
            if (playerBody != null)
                foreach (Collider c in playerBody.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger || !c.enabled || c.attachedRigidbody != playerBody) continue;
                    float score = c.bounds.extents.sqrMagnitude + (c is SphereCollider ? 10000f : 0f);
                    if (score > best) { best = score; playerCollider = c; }
                }
        }
        playerDetected = player != null && playerBody != null && playerCollider != null && playerCollider.enabled;
        playerOverDeck = false;
        if (!playerDetected) { boardingStatus = "Waiting for player Rigidbody / solid collider."; return; }
        if (playerBody.isKinematic) { boardingStatus = "Player Rigidbody is kinematic; cannot board."; return; }
        Bounds b = playerCollider.bounds;
        Transform d = deckCollider.transform;
        Vector3 local = d.InverseTransformPoint(b.center) - deckCollider.center;
        Vector3 half = deckCollider.size * .5f;
        Vector3 scale = d.lossyScale;
        float padX = boardingEdgePadding / Mathf.Max(.001f, Mathf.Abs(scale.x));
        float padZ = boardingEdgePadding / Mathf.Max(.001f, Mathf.Abs(scale.z));
        playerOverDeck = Mathf.Abs(local.x) <= half.x + padX && Mathf.Abs(local.z) <= half.z + padZ;
        Vector3 top = d.TransformPoint(deckCollider.center + new Vector3(
            Mathf.Clamp(local.x, -half.x, half.x), half.y, Mathf.Clamp(local.z, -half.z, half.z)));
        playerDeckGap = b.min.y - top.y;
        playerVerticalSpeed = playerBody.linearVelocity.y;
        if (waitingForDeckExit)
        {
            float radius = Mathf.Max(b.extents.x, b.extents.z);
            bool stillNearFootprint = Mathf.Abs(local.x) <= half.x + padX + radius / Mathf.Max(.001f, Mathf.Abs(scale.x)) &&
                                      Mathf.Abs(local.z) <= half.z + padZ + radius / Mathf.Max(.001f, Mathf.Abs(scale.z));
            float clear = Mathf.Max(deckExitClearance, boardingTolerance + .15f);
            if (stillNearFootprint && playerDeckGap <= clear && b.max.y >= top.y - clear)
            {
                boardingStatus = "Dismounted: waiting for ball to clear deck. No charge.";
                return;
            }
            waitingForDeckExit = false;
            boardingStatus = "Deck cleared. Next landing can board.";
            return;
        }
        if (!playerOverDeck) { boardingStatus = "Waiting: player is outside deck footprint."; return; }
        float tolerance = Mathf.Max(.05f, boardingTolerance);
        if (Mathf.Abs(playerDeckGap) > tolerance) { boardingStatus = "Over deck; waiting for feet to reach deck height."; return; }
        if (playerVerticalSpeed > maximumLandingUpwardSpeed) { boardingStatus = "Over deck; player is still rising."; return; }
        // Snapshot balance before changing anything, and debit only on accepted landing.
        balanceBeforeFare = savedObolBalance;
        balanceAfterFare = savedObolBalance;
        int fare = Mathf.Max(0, boardingFare);
        if (MythicHubSave.Data.obols < fare)
        {
            lastFarePaid = 0;
            boardingStatus = "Charon refused the fare. Sinking.";
            nextBoardingTime = Time.time + .8f;
            // Reuse the existing fatal river cinematic, including its collision
            // disable. The deck must not block the unpaid player from sinking.
            var soulRiver = river != null ? river.GetComponent<HadesRiverOfSouls>() : null;
            Vector3 waterPoint = PositionAt(distanceAlongPath) - Vector3.up * (heightOffset + deckHeightCorrection);
            if (soulRiver == null || !soulRiver.TrySinkUnpaidPassenger(player, waterPoint))
            {
                boardingStatus = "Cannot sink: check HadesRiverOfSouls on the assigned River.";
                Debug.LogWarning("[HADES BOAT] " + boardingStatus, this);
            }
            else if (logBoarding) Debug.Log("[HADES BOAT] " + boardingStatus, this);
            return;
        }
        // Debit only once, after a valid landing and before attaching the passenger.
        MythicHubSave.AdjustObols(-fare);
        savedObolBalance = balanceAfterFare = MythicHubSave.Data.obols;
        lastFarePaid = fare;
        passenger = player;
        occupiedBoat = this;
        passengerOnBoard = true;
        completedBoardings++;
        waitingForDeckExit = false;
        boardingStatus = "Paid " + fare + " obols. WASD to move; Space to jump off.";
        passengerMotor = playerBody.GetComponent<BallMotor>();
        passengerCombat = playerBody.GetComponent<PlayerCombat>();
        if (passengerMotor != null) { motorWasEnabled = passengerMotor.enabled; passengerMotor.enabled = false; }
        if (passengerCombat != null) { combatWasEnabled = passengerCombat.enabled; passengerCombat.enabled = false; }
        oldPlayerInterpolation = playerBody.interpolation;
        Vector3 boardingPosition = playerBody.position + Vector3.up * (top.y - b.min.y + .03f);
        // Store the landing offset in the boat's actual physics pose; don't parent the Rigidbody.
        passengerOffset = Quaternion.Inverse(body.rotation) * (boardingPosition - body.position);
        playerBody.linearVelocity = Vector3.zero;
        playerBody.angularVelocity = Vector3.zero;
        playerBody.isKinematic = true;
        playerBody.interpolation = RigidbodyInterpolation.Interpolate;
        playerBody.position = boardingPosition;
        passenger.PlayerDefeated += OnPassengerDefeated;
        if (logBoarding) Debug.Log("[HADES BOAT] " + boardingStatus + " Balance: " + MythicHubSave.Data.obols, this);
    }

    private void OnPassengerDefeated() { passengerDefeated = true; ReleasePassenger(false, true); }

    private void ReleasePassenger(bool jump, bool defeated)
    {
        if (passenger != null) passenger.PlayerDefeated -= OnPassengerDefeated;
        if (occupiedBoat == this) occupiedBoat = null;
        passenger = null;
        passengerOnBoard = false;
        riderAtDeckEdge = false;
        riderDeckPosition = Vector2.zero;
        nextBoardingTime = Time.time;
        waitingForDeckExit = !defeated;
        boardingStatus = defeated ? "Passenger defeated." : "Dismounted. No charge until a fresh landing.";
        if (playerBody != null && !defeated)
        {
            playerBody.isKinematic = false;
            playerBody.interpolation = oldPlayerInterpolation;
            if (jump)
            {
                Vector3 forward = Camera.main != null ? Camera.main.transform.forward : transform.forward;
                forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < .01f) forward = transform.forward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Keyboard k = Keyboard.current;
                Vector3 move = k == null ? Vector3.zero :
                    forward * ((k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)) +
                    right * ((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0));
                playerBody.linearVelocity = (move.sqrMagnitude > .01f ? move.normalized : forward) * disembarkForwardSpeed
                    + Vector3.up * disembarkJumpSpeed;
            }
        }
        if (!defeated)
        {
            if (passengerMotor != null)
            {
                passengerMotor.enabled = motorWasEnabled;
                if (jump && motorWasEnabled) passengerMotor.RegisterFerryTakeoff();
            }
            if (passengerCombat != null) passengerCombat.enabled = combatWasEnabled;
            var soulRiver = river != null ? river.GetComponent<HadesRiverOfSouls>() : null;
            if (soulRiver != null) soulRiver.ResetFerryContactHistory();
        }
    }

    private void OnDisable()
    {
        if (passenger != null || occupiedBoat == this) ReleasePassenger(false, false);
        if (validVisual && boatVisual != null) boatVisual.localPosition = visualBasePosition;
    }

    private void OnDrawGizmosSelected()
    {
        if (deckCollider != null)
        {
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = deckCollider.transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(deckCollider.center, deckCollider.size);
            Gizmos.matrix = old;
        }
        var preview = new List<Vector3>();
        CollectPoints(preview);
        Gizmos.color = new Color(.3f, 1f, .65f, 1f);
        for (int i = 0; i < preview.Count; i++)
        {
            Vector3 offset = Vector3.up * (heightOffset + (Application.isPlaying ? deckHeightCorrection : 0f));
            Gizmos.DrawSphere(preview[i] + offset, .18f);
            if (i > 0) Gizmos.DrawLine(preview[i - 1] + offset, preview[i] + offset);
        }
    }
}
