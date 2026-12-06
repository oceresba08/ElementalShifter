using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public enum ThemisRuleKind { AvoidWaterSources, SurviveGodsWrath, NoPlayerDamage, FinishUnderSeconds, CollectMinimumObols, MaximumTransformations, MinimumVoidsDefeated, MaximumSourcesDepleted }
public enum CodexEntryType { Element, Fusion, ObjectSource, Artifact }
public enum MythicCosmeticSlot { Ball, Hand, Trail, Aura }
// Gameplay bonuses, rather than cosmetic effects. Values are additive percentages (0.08 = +8%).
public enum MythicArtifactStat { MovementSpeed, JumpStrength, PhysicalDamage, SkillDamage, UltimateDamage, HeavyCharge, Attack, MaxHP }

[Serializable]
public class MythicArtifactDefinition
{
    public string id;
    public string displayName;
    public string godName;
    public string setName;
    [TextArea(2, 4)] public string description;
    public Sprite icon;
    public MythicArtifactStat stat;
    [Range(0.01f, 0.30f)] public float bonus = 0.07f;
    [Min(1)] public int wheelWeight = 10;
    [Min(0)] public int directPriceObols = 0; // 0 = use shop default
    public string StatLabel => stat.ToString() + " +" + Mathf.RoundToInt(bonus * 100f) + "%";
}


[Serializable]
public class MythicArtifactSetBonusDefinition
{
    public string godName = "DEMETER";
    public MythicArtifactStat stat = MythicArtifactStat.MaxHP;
    [Range(0.01f, 0.50f)] public float bonus = 0.18f;
    [TextArea(2, 3)] public string description = "Divine five-piece boon.";
}

[Serializable]
public class ThemisRuleDefinition
{
    public string id = "new-rule";
    public string title = "A Divine Condition";
    [TextArea(2, 4)] public string description;
    public ThemisRuleKind kind;
    [Min(0)] public int bonusObols = 10;
    [Min(0)] public int failurePenaltyObols = 0;
    [Min(1)] public int timeLimitSeconds = 240;
    [Tooltip("Used for obol / Void / transformation / depletion count challenges.")]
    [Min(0)] public int targetCount = 3;
}

[Serializable]
public class MythicLevelDefinition
{
    [Range(1, 10)] public int number = 1;
    public string sceneName;
    public string chapterTitle;
    public string godName;
    public Sprite godPortrait;
    [TextArea(4, 8)] public string story;
    [TextArea(2, 5)] public string godsWrath;
    [Tooltip("Fill with accurate ElementData assets when your level is finalized.")]
    public ElementData[] availableElements = new ElementData[0];
    [Min(0)] public int firstClearObols = 20;
    [Min(0)] public int replayClearObols = 5;
    public List<ThemisRuleDefinition> rules = new List<ThemisRuleDefinition>();
}

[Serializable]
public class MythicCodexEntry
{
    public string id;
    public CodexEntryType type;
    public string displayName;
    public Sprite icon;
    public ElementData resultElement;
    [Tooltip("Only for fusion: the first ingredient ElementData")]
    public ElementData ingredientA;
    [Tooltip("Only for fusion: the second ingredient ElementData")]
    public ElementData ingredientB;
    [TextArea(2, 5)] public string description;
    [TextArea(2, 4)] public string foundInObjects;
}

[Serializable]
public class TycheShopItem
{
    public string id;
    public string displayName;
    [TextArea(2, 4)] public string description;
    public Sprite icon;
    public MythicCosmeticSlot slot;
    [Min(0)] public int priceObols = 25;
}

[CreateAssetMenu(menuName = "Elemental Shifter/UI/Mythic Hub Catalog", fileName = "Mythic_Hub_Catalog")]
public class MythicHubCatalog : ScriptableObject
{
    public string mainMenuScene = "MainMenu";
    [Header("Shared audio settings (optional, needed for separate music / SFX sliders)")]
    public AudioMixer sharedAudioMixer;
    [Header("Supporting god portraits")]
    public Sprite themisPortrait;
    public Sprite tychePortrait;
    [Header("One-time prologue / finale")]
    [TextArea(8, 18)] public string prologue;
    [TextArea(8, 18)] public string epilogue;
    [Header("Levels must be in chapter order, 1 to 10")]
    public List<MythicLevelDefinition> levels = new List<MythicLevelDefinition>();
    [Header("Codex: manually use the real game fusion recipes")]
    public List<MythicCodexEntry> codex = new List<MythicCodexEntry>();
    [Header("Tyche's cosmetic stock")]
    public List<TycheShopItem> shopItems = new List<TycheShopItem>();
    [Header("Tyche's Artifact Wheel (earned obols only)")]
    [Min(1)] public int artifactSpinCost = 30;
    [Header("V3: Tyche rotating artifact market")]
    [Min(1)] public int artifactDirectPrice = 115;
    [Range(1, 8)] public int marketOfferCount = 4;
    [Min(0)] public int firstRefreshCost = 8;
    [Min(0)] public int refreshCostIncrease = 7;
    [Min(0)] public int maxRefreshCost = 100;
    [Header("V3: Artifact set bonuses (5 items from same god)")]
    public List<MythicArtifactSetBonusDefinition> artifactSetBonuses = new List<MythicArtifactSetBonusDefinition>();
    [Header("V3: Loadout preview (match Player default stats)")]
    public Sprite ballPreviewSprite;
    [Min(1)] public float previewBaseHP = 100;
    [Min(1)] public float previewBaseAttack = 17;
    [Min(1)] public float previewBaseSpeed = 8;
    [Min(1)] public float previewBaseJump = 12;
    public List<MythicArtifactDefinition> artifacts = new List<MythicArtifactDefinition>();

    public MythicArtifactSetBonusDefinition FindSetBonus(string god)
    {
        return artifactSetBonuses == null ? null : artifactSetBonuses.Find(x =>
            x != null && string.Equals(x.godName, god, StringComparison.OrdinalIgnoreCase));
    }

    public MythicArtifactDefinition FindArtifact(string id)
    {
        return artifacts == null ? null : artifacts.Find(x => x != null && x.id == id);
    }

    public MythicLevelDefinition Level(int index)
    {
        if (levels == null) return null;
        return levels.Find(x => x != null && x.number == index);
    }

    public ThemisRuleDefinition FindRule(int level, string id)
    {
        var data = Level(level);
        if (data == null || data.rules == null) return null;
        return data.rules.Find(r => r != null && r.id == id);
    }
}
