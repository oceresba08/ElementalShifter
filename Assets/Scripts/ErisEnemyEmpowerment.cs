using UnityEngine;
using UnityEngine.AI;

/// <summary>Idempotent buffs for both ErisShadowHunter and normal NavMesh Elemental Voids.
/// Never touches player statistics or the source-seeking logic.</summary>
[DisallowMultipleComponent]
public class ErisEnemyEmpowerment : MonoBehaviour
{
    [Header("Runtime (set by ErisChaosDirector)")]
    [SerializeField] private int level;
    public int Level => level;

    private ErisShadowHunter hunter;
    private NavMeshAgent agent;
    private EnemyLayers layers;
    private float baseMoveSpeed;
    private float baseAcceleration;
    private float baseAttackDamage;
    private float baseAttackCooldown;
    private float baseHealthPerLayer;
    private bool hasBaseline;
    private bool bonusLayerAdded;

    private void Awake() { CaptureBaseline(); }

    public void CaptureBaseline()
    {
        if (hasBaseline) return;
        hunter = GetComponent<ErisShadowHunter>();
        agent = GetComponent<NavMeshAgent>();
        layers = GetComponent<EnemyLayers>();
        if (hunter != null)
        {
            baseMoveSpeed = hunter.moveSpeed;
            baseAcceleration = hunter.acceleration;
            baseAttackDamage = hunter.attackDamage;
            baseAttackCooldown = hunter.attackCooldown;
        }
        else if (agent != null)
        {
            baseMoveSpeed = agent.speed;
            baseAcceleration = agent.acceleration;
        }
        if (layers != null) baseHealthPerLayer = layers.defaultHealthPerLayer;
        hasBaseline = true;
    }

    /// <param name="phase">0 normal, 1 half anger, 2 full anger.</param>
    public void ApplyPhase(int phase, float speed, float damage, float attackRate,
                           bool addProtectionLayer)
    {
        CaptureBaseline();
        phase = Mathf.Clamp(phase, 0, 2);
        if (phase < level) return; // Never downgrade empowered enemies.
        level = phase;
        speed = Mathf.Max(1f, speed);
        damage = Mathf.Max(1f, damage);
        attackRate = Mathf.Max(1f, attackRate);
        if (hunter != null)
        {
            hunter.moveSpeed = baseMoveSpeed * speed;
            hunter.acceleration = baseAcceleration * speed;
            hunter.attackDamage = baseAttackDamage * damage;
            hunter.attackCooldown = baseAttackCooldown / attackRate;
        }
        if (agent != null)
        {
            agent.speed = baseMoveSpeed * speed;
            agent.acceleration = baseAcceleration * speed;
        }
        // The existing EnemyLayers class does not expose a setter for current HP.
        // An optional extra same-element layer is a reliable survivability boost
        // through the existing layer mechanic without editing EnemyLayers.
        if (layers != null)
        {
            layers.defaultHealthPerLayer = baseHealthPerLayer * (phase == 2 ? 1.3f : phase == 1 ? 1.1f : 1f);
            if (phase == 2 && addProtectionLayer && !bonusLayerAdded && layers.CurrentLayer != null)
            {
                bonusLayerAdded = layers.TryAddOuterLayer(layers.CurrentLayer,
                    Mathf.Max(2, layers.RemainingLayers + 1));
            }
        }
    }
}
