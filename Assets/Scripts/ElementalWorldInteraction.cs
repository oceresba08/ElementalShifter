using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Optional lightweight interactions for NON-source elemental props.
/// Add to an elemental prefab with a trigger collider. Does not have source
/// charges and is deliberately unrelated to ElementSource / God Wrath counting.
/// </summary>
public class ElementalWorldInteraction : MonoBehaviour
{
    public enum Reaction { None, HealPlayer, DamagePlayer, LaunchPlayer, PushPlayer }

    public ElementId element = ElementId.Nature;
    public Reaction reaction = Reaction.None;
    [Min(0f)] public float amount = 10f;
    [Min(0f)] public float cooldownSeconds = 3f;
    [Tooltip("Only used for LaunchPlayer and PushPlayer.")]
    [Min(0f)] public float verticalBoost = 10f;
    [Min(0f)] public float outwardPush = 5f;
    public UnityEvent onPlayerTriggered;

    private float nextAllowed;

    private void OnTriggerEnter(Collider other) { TryReact(other); }
    private void OnTriggerStay(Collider other) { TryReact(other); }

    private void TryReact(Collider other)
    {
        if (Time.time < nextAllowed || other == null) return;
        PlayerDurability health = other.GetComponentInParent<PlayerDurability>();
        if (health == null) return;
        nextAllowed = Time.time + Mathf.Max(.1f, cooldownSeconds);
        Rigidbody body = health.GetComponent<Rigidbody>();
        if (reaction == Reaction.HealPlayer)
        {
            health.Heal(amount);
        }
        else if (reaction == Reaction.DamagePlayer)
        {
            Vector3 away = (health.transform.position - transform.position).normalized;
            if (away.sqrMagnitude < .01f) away = Vector3.up;
            health.TakeDamage(amount, away);
        }
        else if (reaction == Reaction.LaunchPlayer && body != null && !body.isKinematic)
        {
            Vector3 velocity = body.linearVelocity;
            velocity.y = Mathf.Max(velocity.y, verticalBoost);
            body.linearVelocity = velocity;
        }
        else if (reaction == Reaction.PushPlayer && body != null && !body.isKinematic)
        {
            Vector3 direction = health.transform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < .01f) direction = transform.forward;
            direction.Normalize();
            body.AddForce(direction * outwardPush + Vector3.up * (verticalBoost * .2f), ForceMode.VelocityChange);
        }
        onPlayerTriggered?.Invoke();
    }
}
