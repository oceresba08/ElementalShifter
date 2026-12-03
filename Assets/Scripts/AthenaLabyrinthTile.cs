
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class AthenaLabyrinthTile : MonoBehaviour
{
    [Header("Tile Movement")]
    public bool moveAutomatically = true;

    [Min(0f)]
    public float riseHeight = 3f;

    [Min(0.1f)]
    public float movementSpeed = 1.5f;

    [Min(0f)]
    public float startDelay = 0f;

    [Min(0f)]
    public float pauseAtTop = 1f;

    [Min(0f)]
    public float pauseAtBottom = 1f;

    [Header("Movement Style")]
    public bool startRaised = false;

    [Header("Spikes")]
    public bool canBecomeSpiked = true;

    public bool stopMovingWhenSpiked = true;

    [Header("Debug")]
    public bool logEvents = false;

    public bool IsSpiked { get; private set; }

    private Rigidbody body;

    private Vector3 bottomPosition;
    private Vector3 topPosition;

    private float waitTimer;
    private bool movingUp;

    private enum TileState
    {
        Waiting,
        Moving,
        Paused,
        Stopped
    }

    private TileState state;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();

        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation =
            RigidbodyInterpolation.Interpolate;

        bottomPosition = transform.position;

        topPosition =
            bottomPosition +
            Vector3.up * riseHeight;

        movingUp = !startRaised;

        if (startRaised)
        {
            body.position = topPosition;
            transform.position = topPosition;
        }

        waitTimer = startDelay;

        state = moveAutomatically
            ? TileState.Waiting
            : TileState.Stopped;
    }

    private void FixedUpdate()
    {
        if (state == TileState.Stopped)
            return;

        if (state == TileState.Waiting ||
            state == TileState.Paused)
        {
            waitTimer -= Time.fixedDeltaTime;

            if (waitTimer <= 0f)
                state = TileState.Moving;

            return;
        }

        if (state != TileState.Moving)
            return;

        Vector3 target =
            movingUp
                ? topPosition
                : bottomPosition;

        Vector3 next =
            Vector3.MoveTowards(
                body.position,
                target,
                movementSpeed *
                    Time.fixedDeltaTime
            );

        body.MovePosition(next);

        if ((next - target).sqrMagnitude < 0.0001f)
        {
            movingUp = !movingUp;

            waitTimer = movingUp
                ? pauseAtBottom
                : pauseAtTop;

            state = TileState.Paused;
        }
    }

    // Called by the future spike manager.
    public void MarkSpiked()
    {
        if (IsSpiked || !canBecomeSpiked)
            return;

        IsSpiked = true;

        if (stopMovingWhenSpiked)
            StopMoving();

        if (logEvents)
        {
            Debug.Log(
                name + " has become a spike tile.",
                this
            );
        }
    }

    public void StopMoving()
    {
        state = TileState.Stopped;
    }

    public void ResumeMoving()
    {
        if (IsSpiked && stopMovingWhenSpiked)
            return;

        state = TileState.Moving;
    }

    [ContextMenu("TEST: Stop Tile")]
    public void TestStopTile()
    {
        StopMoving();
    }

    [ContextMenu("TEST: Resume Tile")]
    public void TestResumeTile()
    {
        ResumeMoving();
    }
}
