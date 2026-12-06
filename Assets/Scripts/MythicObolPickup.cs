
using UnityEngine;

[DisallowMultipleComponent]
public class MythicObolPickup : MonoBehaviour
{
    [Header("Currency")]
    public int value = 1;
    public string playerTag = "Player";

    [Header("Visuals")]
    public Transform visual;
    public float rotationSpeed = 90f;
    public float floatHeight = 0.15f;
    public float floatSpeed = 2f;

    [Header("Collection Effects")]
    public GameObject pickupEffect;
    public AudioClip pickupSound;
    [Range(0f, 1f)]
    public float pickupVolume = 0.7f;

    private bool collected;
    private Vector3 visualStartPosition;
    private float animationOffset;

    private void Awake()
    {
        // Prevent ALL physical collisions.
        Collider[] colliders =
            GetComponentsInChildren<Collider>(true);

        foreach (Collider col in colliders)
        {
            col.isTrigger = true;
        }

        // Ensure there is a pickup trigger.
        if (colliders.Length == 0)
        {
            SphereCollider trigger =
                gameObject.AddComponent<SphereCollider>();

            trigger.radius = 0.5f;
            trigger.isTrigger = true;
        }

        Rigidbody rb = GetComponent<Rigidbody>();

        if (rb == null)
            rb = gameObject.AddComponent<Rigidbody>();

        rb.useGravity = false;
        rb.isKinematic = true;
        rb.detectCollisions = true;

        foreach (Rigidbody body in
                 GetComponentsInChildren<Rigidbody>(true))
        {
            body.useGravity = false;
            body.isKinematic = true;
        }

        if (visual != null && visual != transform)
            visualStartPosition = visual.localPosition;

        animationOffset = Random.Range(0f, 6.28f);
    }

    private void Update()
    {
        if (collected || visual == null ||
            visual == transform)
            return;

        visual.Rotate(
            Vector3.up,
            rotationSpeed * Time.deltaTime,
            Space.Self
        );

        float offset = Mathf.Sin(
            Time.time * floatSpeed + animationOffset
        ) * floatHeight;

        visual.localPosition =
            visualStartPosition + Vector3.up * offset;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected)
            return;

        Transform current = other.transform;

        // Supports colliders on player child objects.
        while (current != null)
        {
            if (current.CompareTag(playerTag))
            {
                Collect();
                return;
            }

            current = current.parent;
        }
    }


    private void Collect()
    {
        if (collected)
            return;

        MythicHubRunTracker tracker =
            FindFirstObjectByType<MythicHubRunTracker>();

        if (tracker == null)
        {
            Debug.LogWarning("[OBOLS] Run tracker not found.");
            return;
        }

        collected = true;

        tracker.RegisterObols(value);

        if (pickupEffect != null)
        {
            GameObject effect = Instantiate(
                pickupEffect,
                transform.position,
                transform.rotation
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

        gameObject.SetActive(false);
        Destroy(gameObject);
    }

}
