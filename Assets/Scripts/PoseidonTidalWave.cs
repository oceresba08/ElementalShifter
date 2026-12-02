
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(Rigidbody))]
public class PoseidonTidalWave : MonoBehaviour
{
    [Header("Wave Movement")]
    [Min(0.1f)] public float speed = 9f;
    [Min(1f)] public float waveWidth = 30f;
    [Min(0.5f)] public float waveHeight = 5f;
    [Min(0.2f)] public float waveThickness = 2f;

    [Header("Player Impact")]
    [Min(0f)] public float damage = 15f;
    [Min(0f)] public float pushImpulse = 18f;
    [Min(0f)] public float upwardImpulse = 4f;

    [Header("Optional Visual")]
    public Transform waveVisual;

    [Header("Debug")]
    public bool logHits = false;

    private Rigidbody rb;
    private BoxCollider hitbox;
    private Vector3 direction;
    private float distanceRemaining;
    private bool launched;

    private readonly HashSet<PlayerDurability> hitPlayers =
        new HashSet<PlayerDurability>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        hitbox = GetComponent<BoxCollider>();

        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        hitbox.isTrigger = true;

        ConfigureShape();
    }

    private void ConfigureShape()
    {
        hitbox.size = new Vector3(
            waveWidth,
            waveHeight,
            waveThickness
        );

        hitbox.center = new Vector3(
            0f,
            waveHeight * 0.5f,
            0f
        );

        if (waveVisual != null)
        {
            waveVisual.localPosition =
                new Vector3(0f, waveHeight * 0.5f, 0f);

            waveVisual.localScale =
                new Vector3(
                    waveWidth,
                    waveHeight,
                    waveThickness
                );
        }
    }

    public void Launch(
        Vector3 startPosition,
        Vector3 travelDirection,
        float travelDistance,
        float width)
    {
        direction = travelDirection.normalized;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.01f)
            direction = Vector3.forward;

        direction.Normalize();

        waveWidth = Mathf.Max(1f, width);
        distanceRemaining = Mathf.Max(0f, travelDistance);

        transform.position = startPosition;
        transform.rotation = Quaternion.LookRotation(
            direction,
            Vector3.up
        );

        ConfigureShape();

        hitPlayers.Clear();
        launched = true;
    }

    private void FixedUpdate()
    {
        if (!launched)
            return;

        float step = Mathf.Min(
            speed * Time.fixedDeltaTime,
            distanceRemaining
        );

        rb.MovePosition(
            rb.position + direction * step
        );

        distanceRemaining -= step;

        if (distanceRemaining <= 0f)
        {
            launched = false;

            // Give physics one more step to register
            // hits at the far edge before destruction.
            Destroy(gameObject, Time.fixedDeltaTime * 2f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHitPlayer(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryHitPlayer(other);
    }

    private void TryHitPlayer(Collider other)
    {
        if (!launched)
            return;

        PlayerDurability player =
            other.GetComponentInParent<PlayerDurability>();

        if (player == null || !hitPlayers.Add(player))
            return;

        // Record Poseidon before applying damage,
        // because a fatal hit can end the level
        // immediately.
        PlayerDeathCauseTracker tracker =
            player.GetComponent<PlayerDeathCauseTracker>();

        if (tracker == null)
        {
            tracker =
                player.GetComponentInParent<
                    PlayerDeathCauseTracker>();
        }

        if (tracker != null && damage > 0f)
        {
            tracker.RecordGodDamage(
                PlayerDeathCauseTracker.God.Poseidon
            );
        }

        if (damage > 0f)
            player.TakeDamage(damage, Vector3.zero);

        Rigidbody playerRb =
            player.GetComponent<Rigidbody>();

        if (playerRb == null)
            playerRb =
                player.GetComponentInParent<Rigidbody>();

        if (playerRb != null && !playerRb.isKinematic)
        {
            Vector3 force =
                direction * pushImpulse +
                Vector3.up * upwardImpulse;

            playerRb.WakeUp();
            playerRb.AddForce(
                force,
                ForceMode.Impulse
            );
        }

        if (logHits)
        {
            Debug.Log(
                "Poseidon wave hit " + player.name,
                this
            );
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;

        Gizmos.DrawWireCube(
            transform.position +
                Vector3.up * (waveHeight * 0.5f),
            new Vector3(
                waveWidth,
                waveHeight,
                waveThickness
            )
        );
    }
}
