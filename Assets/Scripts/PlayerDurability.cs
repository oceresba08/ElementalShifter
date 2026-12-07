using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerDurability : MonoBehaviour
{
    public PlayerElements elements;
    public float maxHealth = 100f;
    public float invulnerabilitySeconds = .8f;
    [Header("Elemental damage diagnostics")]
    public bool logElementalDamage = false;

    public float CurrentHealth { get; private set; }
    public event Action<float, float> HealthChanged;
    public event Action PlayerDefeated;
    private float nextHurt;

    void Awake()
    {
        if (elements == null) elements = GetComponent<PlayerElements>();
        CurrentHealth = maxHealth;
    }

    // Existing hazards and other callers retain their original damage behavior.
    public void TakeDamage(float damage, Vector3 knockback)
    {
        ApplyDamage(damage, knockback);
    }

    // Element-aware enemy attacks. The attacker's current outer layer is passed at impact.
    // Weight .35 matches physical attacks against EnemyLayers; .85 matches elemental attacks.
    public bool TakeElementalDamage(float damage, Vector3 knockback,
        ElementData attacker, float matchupWeight = .35f, bool useAttackMultiplier = true)
    {
        if (Time.time < nextHurt || CurrentHealth <= 0f) return false;
        ElementData defender = elements != null ? elements.Current : null;
        float matchup = ElementMatchups.Advantage(attacker, defender);
        float weighted = Mathf.Lerp(1f, matchup, Mathf.Clamp01(matchupWeight));
        float power = useAttackMultiplier && attacker != null ? attacker.attackMultiplier : 1f;
        float before = CurrentHealth;
        bool applied = ApplyDamage(damage * weighted * power, knockback);
        if (applied && logElementalDamage)
        {
            string relation = matchup > 1.001f ? "ADVANTAGE" : matchup < .999f ? "RESISTED" : "NEUTRAL";
            Debug.Log($"[RPS] {(attacker != null ? attacker.name : "Neutral")} -> " +
                $"{(defender != null ? defender.name : "Neutral")}: {relation}, " +
                $"raw matchup={matchup:F3}, weighted={weighted:F3}, power={power:F2}, " +
                $"HP lost={before - CurrentHealth:F2}", this);
        }
        return applied;
    }

    private bool ApplyDamage(float damage, Vector3 knockback)
    {
        if (Time.time < nextHurt || CurrentHealth <= 0f) return false;
        nextHurt = Time.time + invulnerabilitySeconds;
        float defense = elements != null && elements.Current != null ? elements.Current.defenseMultiplier : 1f;
        CurrentHealth = Mathf.Max(0, CurrentHealth - damage / Mathf.Max(.1f, defense));
        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic) body.AddForce(knockback, ForceMode.VelocityChange);
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
        if (CurrentHealth <= 0) PlayerDefeated?.Invoke();
        return true;
    }

    public void Heal(float value)
    {
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + value);
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
    }
}
