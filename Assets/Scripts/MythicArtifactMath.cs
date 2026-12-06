using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One calculator for the loadout preview and the real player bonuses.
/// Individual copies are rolled and the set bonus activates with five copies
/// belonging to the same god (including repeats of an artifact type).
/// </summary>
public static class MythicArtifactMath
{
    public static MythicArtifactStat Normalize(MythicArtifactStat stat)
        => stat == MythicArtifactStat.PhysicalDamage ? MythicArtifactStat.Attack : stat;

    public static string Label(MythicArtifactStat stat)
    {
        switch (Normalize(stat))
        {
            case MythicArtifactStat.Attack: return "ATK";
            case MythicArtifactStat.MaxHP: return "HP";
            case MythicArtifactStat.MovementSpeed: return "MOVE SPD";
            case MythicArtifactStat.JumpStrength: return "JUMP";
            case MythicArtifactStat.SkillDamage: return "SKILL DMG";
            case MythicArtifactStat.UltimateDamage: return "ULT DMG";
            case MythicArtifactStat.HeavyCharge: return "CHARGE DMG";
            default: return Normalize(stat).ToString().ToUpperInvariant();
        }
    }
    public static string RollsText(MythicArtifactInstance copy)
    {
        if (copy == null || copy.rolls == null || copy.rolls.Count == 0) return "No stats";
        var lines = new List<string>();
        for (int i = 0; i < copy.rolls.Count; i++)
        {
            var r = copy.rolls[i]; if (r == null) continue;
            lines.Add((i == 0 ? "MAIN  " : "SUB    ") + Label(r.stat) + " +" + (r.value * 100f).ToString("0.0") + "%");
        }
        return string.Join("\n", lines);
    }
    public static Dictionary<MythicArtifactStat, float> Aggregate(MythicHubCatalog catalog,
        out MythicArtifactSetBonusDefinition setBonus, out string god)
    {
        var sums = new Dictionary<MythicArtifactStat, float>();
        setBonus = null; god = "";
        if (catalog == null) return sums;
        MythicHubSave.MigrateLegacyArtifacts(catalog);
        var slots = MythicHubSave.Data.equippedArtifactSlots;
        var equipped = new HashSet<string>();
        int count = 0; bool sameGod = true;
        foreach (var id in slots)
        {
            if (string.IsNullOrWhiteSpace(id) || !equipped.Add(id)) continue;
            var copy = MythicHubSave.FindOwnedInstance(id);
            if (copy == null) continue;
            var definition = catalog.FindArtifact(copy.definitionId);
            if (definition == null) continue;
            count++;
            if (count == 1) god = definition.godName;
            else if (!string.Equals(god, definition.godName, StringComparison.OrdinalIgnoreCase)) sameGod = false;
            if (copy.rolls == null) continue;
            foreach (var roll in copy.rolls)
            {
                if (roll == null) continue;
                var type = Normalize(roll.stat);
                float existing; sums.TryGetValue(type, out existing);
                sums[type] = existing + Mathf.Max(0f, roll.value);
            }
        }
        // Limit individual gear totals before adding the fixed divine set reward.
        var keys = new List<MythicArtifactStat>(sums.Keys);
        foreach (var key in keys) sums[key] = Mathf.Min(.65f, sums[key]);
        if (count == 5 && sameGod && !string.IsNullOrWhiteSpace(god))
        {
            var fixedStats = SetStats(god);
            foreach (var pair in fixedStats)
            {
                float existing; sums.TryGetValue(pair.Key, out existing);
                sums[pair.Key] = existing + pair.Value;
            }
            var primary = DefaultSetBonus(god);
            setBonus = new MythicArtifactSetBonusDefinition
            {
                godName = god,
                stat = primary.stat,
                bonus = primary.bonus,
                description = SetDescription(god)
            };
        }
        return sums;
    }
    public static float Value(Dictionary<MythicArtifactStat, float> stats, MythicArtifactStat type)
    {
        float amount;
        return stats != null && stats.TryGetValue(Normalize(type), out amount) ? amount : 0f;
    }
    public static string Summary(MythicHubCatalog catalog)
    {
        MythicArtifactSetBonusDefinition set; string god;
        var sums = Aggregate(catalog, out set, out god);
        float hp = catalog != null ? catalog.previewBaseHP : 100;
        float atk = catalog != null ? catalog.previewBaseAttack : 17;
        float speed = catalog != null ? catalog.previewBaseSpeed : 8;
        float jump = catalog != null ? catalog.previewBaseJump : 12;
        return "BALL STATS (estimated)\n" +
               "HP       " + Mathf.RoundToInt(hp * (1f + Value(sums, MythicArtifactStat.MaxHP))) + "\n" +
               "ATK     " + (atk * (1f + Value(sums, MythicArtifactStat.Attack))).ToString("0.0") + "\n" +
               "SPD     " + (speed * (1f + Value(sums, MythicArtifactStat.MovementSpeed))).ToString("0.0") + "\n" +
               "JUMP   " + (jump * (1f + Value(sums, MythicArtifactStat.JumpStrength))).ToString("0.0") + "\n" +
               "SKILL    +" + (100f * Value(sums, MythicArtifactStat.SkillDamage)).ToString("0.0") + "%\n" +
               "ULT      +" + (100f * Value(sums, MythicArtifactStat.UltimateDamage)).ToString("0.0") + "%\n" +
               "CHARGE  +" + (100f * Value(sums, MythicArtifactStat.HeavyCharge)).ToString("0.0") + "%\n" +
               (set != null ? "\n5/5 " + god + " SET\n" + set.description : "\nSET BONUS: equip 5 from one god");
    }
    // Call exactly once in the purchase/award creation path, BEFORE saving.
    // Never call this on load, equip, preview, or existing inventory.
    public static void RandomizeNewArtifact(MythicArtifactInstance copy)
    {
        if (copy == null || copy.rolls == null) return;
        var pool = new List<MythicArtifactStat> {
            MythicArtifactStat.Attack, MythicArtifactStat.MaxHP,
            MythicArtifactStat.MovementSpeed, MythicArtifactStat.JumpStrength,
            MythicArtifactStat.SkillDamage, MythicArtifactStat.UltimateDamage,
            MythicArtifactStat.HeavyCharge
        };
        int index = 0;
        foreach (var roll in copy.rolls)
        {
            if (roll == null) continue;
            if (pool.Count == 0) break;
            int pick = UnityEngine.Random.Range(0, pool.Count);
            roll.stat = pool[pick]; pool.RemoveAt(pick);
            roll.value = index == 0 ? UnityEngine.Random.Range(.08f, .12f) : UnityEngine.Random.Range(.02f, .05f);
            index++;
        }
    }
    public static Dictionary<MythicArtifactStat, float> SetStats(string god)
    {
        var primary = DefaultSetBonus(god ?? "");
        var stats = new Dictionary<MythicArtifactStat, float> { { Normalize(primary.stat), primary.bonus } };
        switch ((god ?? "").ToUpperInvariant())
        {
            case "DEMETER": stats[MythicArtifactStat.SkillDamage] = .12f; stats[MythicArtifactStat.Attack] = .08f; break;
            case "ZEUS": stats[MythicArtifactStat.UltimateDamage] = .15f; stats[MythicArtifactStat.MovementSpeed] = .10f; break;
            case "POSEIDON": stats[MythicArtifactStat.MaxHP] = .15f; stats[MythicArtifactStat.SkillDamage] = .12f; break;
            case "HADES": stats[MythicArtifactStat.HeavyCharge] = .15f; stats[MythicArtifactStat.MaxHP] = .10f; break;
            case "ARTEMIS": stats[MythicArtifactStat.Attack] = .12f; stats[MythicArtifactStat.SkillDamage] = .10f; break;
            case "APOLLO": stats[MythicArtifactStat.SkillDamage] = .12f; stats[MythicArtifactStat.Attack] = .10f; break;
            case "ATHENA": stats[MythicArtifactStat.HeavyCharge] = .15f; stats[MythicArtifactStat.Attack] = .08f; break;
            case "NYX": stats[MythicArtifactStat.MovementSpeed] = .15f; stats[MythicArtifactStat.UltimateDamage] = .10f; break;
            case "DIONYSUS": stats[MythicArtifactStat.MaxHP] = .15f; stats[MythicArtifactStat.UltimateDamage] = .12f; break;
            case "ERIS": stats[MythicArtifactStat.Attack] = .15f; stats[MythicArtifactStat.SkillDamage] = .10f; break;
        }
        return stats;
    }
    public static string SetDescription(string god)
    {
        var lines = new List<string>();
        foreach (var pair in SetStats(god)) lines.Add(Label(pair.Key) + " +" + (pair.Value * 100f).ToString("0") + "%");
        return string.Join("\n", lines);
    }
    static MythicArtifactSetBonusDefinition DefaultSetBonus(string god)
    {
        MythicArtifactStat stat = MythicArtifactStat.Attack;
        float value = .15f; string description = "Divine favor: ATK +15%";
        switch (god.ToUpperInvariant())
        {
            case "DEMETER": stat = MythicArtifactStat.MaxHP; value = .20f; description = "Harvest's Blessing: HP +20%"; break;
            case "ZEUS": stat = MythicArtifactStat.JumpStrength; value = .18f; description = "Sky Sovereign: Jump +18%"; break;
            case "POSEIDON": stat = MythicArtifactStat.MovementSpeed; value = .15f; description = "Tidecaller: Speed +15%"; break;
            case "HADES": stat = MythicArtifactStat.Attack; value = .17f; description = "Underworld's Toll: ATK +17%"; break;
            case "ARTEMIS": stat = MythicArtifactStat.MovementSpeed; value = .17f; description = "Moon Hunt: Speed +17%"; break;
            case "APOLLO": stat = MythicArtifactStat.UltimateDamage; value = .18f; description = "Radiant Hymn: Ultimate +18%"; break;
            case "ATHENA": stat = MythicArtifactStat.MaxHP; value = .23f; description = "Aegis Protection: HP +23%"; break;
            case "NYX": stat = MythicArtifactStat.JumpStrength; value = .20f; description = "Nightfall Step: Jump +20%"; break;
            case "DIONYSUS": stat = MythicArtifactStat.SkillDamage; value = .17f; description = "Revelry's Gift: Skill +17%"; break;
            case "ERIS": stat = MythicArtifactStat.HeavyCharge; value = .23f; description = "Discordant Impact: Charge +23%"; break;
        }
        return new MythicArtifactSetBonusDefinition { godName = god, stat = stat, bonus = value, description = description };
    }
}
