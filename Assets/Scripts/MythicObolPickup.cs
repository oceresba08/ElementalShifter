
using UnityEngine;
using UnityEngine.Serialization;

public class MythicObolPickup : MonoBehaviour
{
    [Header("Currency")]
    [FormerlySerializedAs("obolValue")]
    [Min(1)]
    public int value = 2;

    [Header("Collection")]
    [Min(0.1f)]
    public float pickupRadius = 0.8f;

    public bool disablePhysicalColliders = true;

    [Header("Animation")]
    public float spinSpeed = 90f;
    public float bobHeight = 0.15f;
    public float bobSpeed = 2f;

    [Header("Pickup Effects")]
    public GameObject pickupEffect;
    public AudioClip pickupSound;

    [Range(0f, 1f)]
    public float pickupVolume = 0.7f;

    [Header("Debug")]
    public bool logCollection = true;

    private PlayerElements player;
    private Collider[] playerColliders;
    private MythicHubRunTracker tracker;

    private Vector3 startingLocalPosition;
    private Quaternion startingLocalRotation;

    private float animationTime;
    private bool collected;
    private bool warned;

    private void Awake()
    {
        if (disablePhysicalColliders)
        {
            // Coins should never physically block
            // or push the player.

            foreach (Collider col in
                GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }
        }

        Rigidbody rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    private void Start()
    {
        // Store local coordinates so coins
        // can follow Athena's moving tiles.

        startingLocalPosition = transform.localPosition;
        startingLocalRotation = transform.localRotation;

        FindReferences();
    }

    private void FindReferences()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerElements>();

            if (player != null)
            {
                playerColliders =
                    player.GetComponentsInChildren<Collider>(true);
            }
        }

        if (tracker == null)
        {
            tracker =
                FindFirstObjectByType<MythicHubRunTracker>();
        }
    }

    private void Update()
    {
        if (collected || Time.timeScale <= 0f)
            return;

        AnimateCoin();

        if (player == null || tracker == null)
            FindReferences();

        if (player == null || tracker == null)
            return;

        CheckPlayerDistance();
    }

    private void AnimateCoin()
    {
        animationTime += Time.deltaTime;

        float bob = Mathf.Sin(
            animationTime * bobSpeed
        ) * bobHeight;

        Vector3 bobDirection =
            startingLocalRotation * Vector3.up;

        transform.localPosition =
            startingLocalPosition + bobDirection * bob;

        transform.localRotation =
            startingLocalRotation *
            Quaternion.Euler(
                0f,
                animationTime * spinSpeed,
                0f
            );
    }

    private void CheckPlayerDistance()
    {
        Vector3 coinPosition = transform.position;

        bool foundPhysicalCollider = false;

        if (playerColliders != null)
        {
            foreach (Collider col in playerColliders)
            {
                if (col == null ||
                    !col.enabled ||
                    !col.gameObject.activeInHierarchy ||
                    col.isTrigger)
                {
                    continue;
                }

                foundPhysicalCollider = true;

                Vector3 closest =
                    col.ClosestPoint(coinPosition);

                float distance = Vector3.Distance(
                    closest,
                    coinPosition
                );

                if (distance <= pickupRadius)
                {
                    Collect();
                    return;
                }
            }
        }

        // Fallback if the player has no
        // usable physical collider.

        if (!foundPhysicalCollider)
        {
            float distance = Vector3.Distance(
                player.transform.position,
                coinPosition
            );

            if (distance <= pickupRadius + 0.8f)
                Collect();
        }
    }

    private void Collect()
    {
        if (collected || tracker == null)
            return;

        collected = true;

        int amount = Mathf.Max(1, value);

        int previousAmount = tracker.CollectedThisRun;

        // Updates both the current run tally
        // and the persistent obol wallet.

        tracker.RegisterObols(amount);

        // Make sure the tracker accepted the coin.

        if (tracker.CollectedThisRun <= previousAmount)
        {
            collected = false;

            if (!warned)
            {
                Debug.LogWarning(
                    "[OBOLS] The run tracker rejected collection. " +
                    "Check whether the trial has already ended.",
                    this
                );

                warned = true;
            }

            return;
        }

        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(
                pickupEffect,
                transform.position,
                Quaternion.identity
            );

            Destroy(effect, 5f);
        }

        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(
                pickupSound,
                transform.position,
                pickupVolume
            );
        }

        if (logCollection)
        {
            Debug.Log(
                "[OBOLS] Collected +" + amount +
                " | Run total: " +
                tracker.CollectedThisRun,
                this
            );
        }

        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position,
            pickupRadius
        );
    }
}
