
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

    [Header("Wreckage Protection")]
    public bool allowWaveShelter = true;

    [Tooltip("Maximum distance to search upstream for cover.")]
    [Min(0.5f)] public float shelterCheckDistance = 12f;

    [Tooltip("Include layers containing solid shelter colliders.")]
    public LayerMask shelterMask = ~0;

    [Header("Loose Object Physics")]
    public bool pushPhysicsObjects = true;

    [Tooltip("Layers containing pushable debris.")]
    public LayerMask pushableLayers = ~0;

    [Min(0f)] public float objectPushImpulse = 12f;
    [Min(0f)] public float objectLiftImpulse = 2f;

    [Header("Optional Visual")]
    public Transform waveVisual;

    [Header("Debug")]
    public bool logHits = false;

    private Rigidbody waveRigidbody;
    private BoxCollider hitbox;
    private Vector3 direction;
    private float distanceRemaining;
    private bool launched;

    private readonly HashSet<PlayerDurability> hitPlayers =
        new HashSet<PlayerDurability>();

    private readonly HashSet<Rigidbody> pushedBodies =
        new HashSet<Rigidbody>();

    private void Awake()
    {
        waveRigidbody = GetComponent<Rigidbody>();
        hitbox = GetComponent<BoxCollider>();

        waveRigidbody.isKinematic = true;
        waveRigidbody.useGravity = false;

        waveRigidbody.interpolation =
            RigidbodyInterpolation.Interpolate;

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

            waveVisual.localScale = new Vector3(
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
        direction = travelDirection;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            direction = Vector3.forward;

        direction.Normalize();

        waveWidth = Mathf.Max(1f, width);
        distanceRemaining =
            Mathf.Max(0f, travelDistance);

        transform.position = startPosition;
        transform.rotation =
            Quaternion.LookRotation(direction);

        if (waveRigidbody != null)
            waveRigidbody.position = startPosition;

        ConfigureShape();

        hitPlayers.Clear();
        pushedBodies.Clear();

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

        waveRigidbody.MovePosition(
            waveRigidbody.position + direction * step
        );

        distanceRemaining -= step;

        if (distanceRemaining <= 0f)
        {
            launched = false;
            Destroy(
                gameObject,
                Time.fixedDeltaTime * 2f
            );
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        ProcessWaveContact(other);
    }

    private void OnTriggerStay(Collider other)
    {
        ProcessWaveContact(other);
    }

    private void ProcessWaveContact(Collider other)
    {
        if (!launched || other == null)
            return;

        PlayerDurability player =
            other.GetComponentInParent<PlayerDurability>();

        if (player != null)
        {
            HitPlayer(player);
            return;
        }

        if (pushPhysicsObjects)
            PushObject(other);
    }

    // ==========================================
    // PLAYER DAMAGE AND SHELTER
    // ==========================================

    private void HitPlayer(PlayerDurability player)
    {
        if (player == null ||
            !hitPlayers.Add(player))
        {
            return;
        }

        if (allowWaveShelter &&
            IsPlayerSheltered(player))
        {
            if (logHits)
            {
                Debug.Log(
                    player.name +
                    " was protected from Poseidon's wave.",
                    this
                );
            }

            return;
        }

        PlayerDeathCauseTracker tracker =
            player.GetComponent<PlayerDeathCauseTracker>();

        if (tracker == null)
        {
            tracker =
                player.GetComponentInParent<
                    PlayerDeathCauseTracker>();
        }

        // Mark Poseidon as the damage source BEFORE
        // calling TakeDamage, so fatal hits are
        // classified as Poseidon's Wrath.
        if (tracker != null && damage > 0f)
        {
            tracker.RecordGodDamage(
                PlayerDeathCauseTracker.God.Poseidon
            );
        }

        if (damage > 0f)
            player.TakeDamage(damage, Vector3.zero);

        Rigidbody playerBody =
            player.GetComponent<Rigidbody>();

        if (playerBody == null)
        {
            playerBody =
                player.GetComponentInParent<Rigidbody>();
        }

        if (playerBody != null &&
            !playerBody.isKinematic)
        {
            playerBody.WakeUp();

            playerBody.AddForce(
                direction * pushImpulse +
                Vector3.up * upwardImpulse,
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

    private bool IsPlayerSheltered(
        PlayerDurability player)
    {
        Collider playerCollider =
            player.GetComponentInChildren<Collider>();

        Vector3 target =
            playerCollider != null
                ? playerCollider.bounds.center
                : player.transform.position +
                  Vector3.up * 0.5f;

        // Search back toward the incoming wave.
        Vector3 upstream =
            target - direction * shelterCheckDistance;

        RaycastHit[] hits = Physics.RaycastAll(
            upstream,
            direction,
            shelterCheckDistance - 0.05f,
            shelterMask,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null)
                continue;

            // Ignore the player's own colliders.
            if (hit.collider.GetComponentInParent<
                PlayerDurability>() == player)
            {
                continue;
            }

            WaveShelter shelter =
                hit.collider.GetComponentInParent<
                    WaveShelter>();

            if (shelter != null &&
                shelter.CanProtect())
            {
                if (shelter.logProtection)
                {
                    Debug.Log(
                        shelter.name +
                        " blocked Poseidon's wave.",
                        shelter
                    );
                }

                return true;
            }
        }

        return false;
    }

    // ==========================================
    // PUSH LOOSE PHYSICS OBJECTS
    // ==========================================

    private void PushObject(Collider other)
    {
        if ((pushableLayers.value &
            (1 << other.gameObject.layer)) == 0)
        {
            return;
        }

        Rigidbody body =
            other.attachedRigidbody;

        if (body == null ||
            body == waveRigidbody ||
            body.isKinematic ||
            !pushedBodies.Add(body))
        {
            return;
        }

        body.WakeUp();

        body.AddForce(
            direction * objectPushImpulse +
            Vector3.up * objectLiftImpulse,
            ForceMode.Impulse
        );

        if (logHits)
        {
            Debug.Log(
                "Poseidon wave pushed " + body.name,
                this
            );
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;

        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.DrawWireCube(
            new Vector3(0f, waveHeight * 0.5f, 0f),
            new Vector3(
                waveWidth,
                waveHeight,
                waveThickness
            )
        );

        Gizmos.matrix = Matrix4x4.identity;
    }
}
