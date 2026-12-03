using UnityEngine;

// Place on the individual generated cone. Auto-assigned by AthenaTileManager.
// Trigger callbacks are the main path; a local collision geometry check is a
// backup for fast-moving Rigidbody balls or disabled layer-trigger pairs.
[RequireComponent(typeof(BoxCollider))]
public class AthenaSpikeHitbox : MonoBehaviour
{
    public AthenaLabyrinthTile owner;

    [Tooltip("Perform a narrow phase hit check near the player in addition to trigger events.")]
    public bool useContactFallback = true;

    private BoxCollider spikeCollider;
    private static PlayerDurability activePlayer;
    private static Collider[] activePlayerColliders;
    private float nextContactCheck;

    private void Awake()
    {
        spikeCollider = GetComponent<BoxCollider>();
        if (owner == null) owner = GetComponentInParent<AthenaLabyrinthTile>();
        if (spikeCollider != null) spikeCollider.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other) => DealDamage(other);
    private void OnTriggerStay(Collider other) => DealDamage(other);

    private void DealDamage(Collider other)
    {
        if (owner == null) owner = GetComponentInParent<AthenaLabyrinthTile>();
        if (owner != null && owner.IsSpiked) owner.TryDealSpikeDamage(other);
    }

    private void FixedUpdate()
    {
        if (!useContactFallback || owner == null || !owner.IsSpiked ||
            spikeCollider == null || !spikeCollider.enabled || Time.time < nextContactCheck)
            return;

        nextContactCheck = Time.time + 0.10f;
        if (activePlayer == null)
        {
            activePlayer = FindFirstObjectByType<PlayerDurability>();
            activePlayerColliders = activePlayer != null ?
                activePlayer.GetComponentsInChildren<Collider>(true) : null;
        }
        if (activePlayer == null || activePlayerColliders == null) return;

        // Most spikes in a large labyrinth are nowhere near the ball.
        if ((activePlayer.transform.position - transform.position).sqrMagnitude > 20.25f)
            return;

        foreach (Collider playerCollider in activePlayerColliders)
        {
            if (playerCollider == null || !playerCollider.enabled || playerCollider.isTrigger)
                continue;
            if (Physics.ComputePenetration(
                spikeCollider, spikeCollider.transform.position, spikeCollider.transform.rotation,
                playerCollider, playerCollider.transform.position, playerCollider.transform.rotation,
                out _, out _))
            {
                owner.TryDealSpikeDamage(playerCollider);
                return;
            }
        }
    }
}
