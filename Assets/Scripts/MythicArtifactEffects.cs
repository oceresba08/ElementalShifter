using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>Applies rolled artifact stats and god set bonuses once per level.
/// Does not replace BallMotor, PlayerCombat or any combat abilities.</summary>
[DefaultExecutionOrder(-80)]
public sealed class MythicArtifactEffects : MonoBehaviour
{
    public MythicHubCatalog catalog;
    public bool printAppliedStats;
    private bool applied;
    private void Start() => ApplyOnce();
    public void ApplyOnce()
    {
        if (applied || catalog == null) return;
        applied = true;
        MythicArtifactSetBonusDefinition set; string god;
        Dictionary<MythicArtifactStat, float> stats = MythicArtifactMath.Aggregate(catalog, out set, out god);
        float move = MythicArtifactMath.Value(stats, MythicArtifactStat.MovementSpeed);
        float jump = MythicArtifactMath.Value(stats, MythicArtifactStat.JumpStrength);
        float attack = MythicArtifactMath.Value(stats, MythicArtifactStat.Attack);
        float skill = MythicArtifactMath.Value(stats, MythicArtifactStat.SkillDamage);
        float ultimate = MythicArtifactMath.Value(stats, MythicArtifactStat.UltimateDamage);
        float charge = MythicArtifactMath.Value(stats, MythicArtifactStat.HeavyCharge);
        float hp = MythicArtifactMath.Value(stats, MythicArtifactStat.MaxHP);
        BallMotor motor = GetComponent<BallMotor>();
        if (motor != null)
        {
            motor.topSpeed *= 1f + move;
            motor.acceleration *= 1f + move;
            motor.jumpStrength *= 1f + jump;
        }
        PlayerCombat combat = GetComponent<PlayerCombat>();
        if (combat != null)
        {
            combat.hitDamage *= 1f + attack;
            combat.spinDamage *= 1f + attack;
            combat.slamDamage *= 1f + attack;
            combat.chargeDamageMultiplier *= 1f + charge;
            combat.skillDamage *= 1f + skill;
            combat.ultimateDamage *= 1f + ultimate;
        }
        ElementalAbilityController abilities = GetComponent<ElementalAbilityController>();
        if (abilities != null)
        {
            abilities.skillBaseDamage *= 1f + skill;
            abilities.ultimateBaseDamage *= 1f + ultimate;
        }
        // Use reflection for health so old/new PlayerDurability versions remain compatible.
        var durability = GetComponent<PlayerDurability>();
        if (durability != null && hp > 0f)
            AdjustMaximumHealth(durability, hp);
        if (printAppliedStats)
            Debug.Log("[ARTIFACTS V3] " + MythicArtifactMath.Summary(catalog) + "; 5-set: " + (set != null ? god : "inactive"), this);
    }
    static void AdjustMaximumHealth(PlayerDurability target, float increase)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type type = target.GetType();
        foreach (string name in new[] { "maxHealth", "MaxHealth", "maximumHealth" })
        {
            FieldInfo f = type.GetField(name, flags);
            if (f != null && (f.FieldType == typeof(float) || f.FieldType == typeof(int)))
            {
                float original = Convert.ToSingle(f.GetValue(target));
                float targetValue = original * (1f + increase);
                f.SetValue(target, f.FieldType == typeof(int) ? (object)Mathf.RoundToInt(targetValue) : targetValue);
                // Most versions start at full health. Refill the bonus via normal healing.
                target.Heal(Mathf.Max(0f, targetValue - original));
                return;
            }
            PropertyInfo prop = type.GetProperty(name, flags);
            if (prop != null && prop.CanRead && prop.CanWrite &&
                (prop.PropertyType == typeof(float) || prop.PropertyType == typeof(int)))
            {
                float original = Convert.ToSingle(prop.GetValue(target, null));
                float targetValue = original * (1f + increase);
                prop.SetValue(target, prop.PropertyType == typeof(int) ? (object)Mathf.RoundToInt(targetValue) : targetValue, null);
                target.Heal(Mathf.Max(0f, targetValue - original));
                return;
            }
        }
        Debug.LogWarning("[ARTIFACTS V3] HP artifact needs a writable PlayerDurability.maxHealth field/property.", target);
    }
}
