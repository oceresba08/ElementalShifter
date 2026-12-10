using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class MythicArtifactRoll
{
    public MythicArtifactStat stat;
    // 0.12 = +12%. ATK and HP are calculated from the player's base stats.
    public float value;
}

[Serializable]
public class MythicArtifactInstance
{
    public string instanceId;
    public string definitionId;
    public List<MythicArtifactRoll> rolls = new List<MythicArtifactRoll>();
    public int rarity = 1; // display tier based on generated strength
    public string acquiredFrom = "Wheel";
}

[Serializable]
public class MythicSaveData
{
    public int version = 3;
    public int unlockedChapter = 1;
    public bool[] cleared = new bool[11];
    public bool prologueSeen;
    public bool epilogueSeen;
    public int obols;
    public List<string> ownedItems = new List<string>();
    public List<string> equippedItems = new List<string>();
    // Legacy V2 arrays: kept only to migrate old saves, not the V3 source of truth.
    public List<string> ownedArtifacts = new List<string>();
    public List<string> equippedArtifacts = new List<string>();
    public bool legacyArtifactsMigrated;
    // Each copy has rolled stats, so the same artifact definition can be obtained repeatedly.
    public List<MythicArtifactInstance> artifactInventory = new List<MythicArtifactInstance>();
    // Five physical slots. Empty string = available slot.
    public List<string> equippedArtifactSlots = new List<string>();
    // Persistent rotating shop offers. Index in this list is the shop position.
    public List<string> marketOfferIds = new List<string>();
    public List<int> marketSoldSlots = new List<int>();
    public int paidMarketRefreshes;
    // V5: wheel shows eight real offers, refreshed separately from the direct shop.
    public List<string> wheelOfferIds = new List<string>();
    public int paidWheelRefreshes;
    public int artifactSpins;
    public float masterVolume = 1f;
    public float musicVolume = 0.8f;
    public float sfxVolume = 1f;
    public bool fullscreen = true;
    public int qualityLevel = -1;
}

public static class MythicHubSave
{
    static MythicSaveData current;
    static string Pathname => Path.Combine(Application.persistentDataPath, "elemental_shifter_hub_save.json");

    public static MythicSaveData Data
    {
        get
        {
            if (current == null)
            {
                try
                {
                    if (File.Exists(Pathname))
                        current = JsonUtility.FromJson<MythicSaveData>(File.ReadAllText(Pathname));
                }
                catch (Exception e) { Debug.LogWarning("[HUB SAVE] Read failed: " + e.Message); }
                if (current == null) current = new MythicSaveData();
            }
            Normalize(current);
            // Repair older saves without deleting any owned copies or rolled stats.
            if (RepairArtifactSlots(current)) WriteSnapshot(current);
            return current;
        }
    }

    static void Normalize(MythicSaveData save)
    {
        if (save.cleared == null || save.cleared.Length < 11)
        {
            bool[] old = save.cleared;
            save.cleared = new bool[11];
            if (old != null) Array.Copy(old, save.cleared, Mathf.Min(old.Length, 11));
        }
        if (save.ownedArtifacts == null) save.ownedArtifacts = new List<string>();
        if (save.equippedArtifacts == null) save.equippedArtifacts = new List<string>();
        if (save.ownedItems == null) save.ownedItems = new List<string>();
        if (save.equippedItems == null) save.equippedItems = new List<string>();
        if (save.artifactInventory == null) save.artifactInventory = new List<MythicArtifactInstance>();
        if (save.equippedArtifactSlots == null) save.equippedArtifactSlots = new List<string>();
        if (save.marketOfferIds == null) save.marketOfferIds = new List<string>();
        if (save.wheelOfferIds == null) save.wheelOfferIds = new List<string>();
        if (save.marketSoldSlots == null) save.marketSoldSlots = new List<int>();
        while (save.equippedArtifactSlots.Count < 5) save.equippedArtifactSlots.Add("");
        if (save.equippedArtifactSlots.Count > 5) save.equippedArtifactSlots.RemoveRange(5, save.equippedArtifactSlots.Count - 5);
        save.unlockedChapter = Mathf.Clamp(save.unlockedChapter, 1, 10);
    }

    // Keep the first (lowest-numbered) valid equipped copy of each definition.
    // Use the supplied save directly: calling Data here would recurse.
    static bool RepairArtifactSlots(MythicSaveData save)
    {
        var definitions = new HashSet<string>(StringComparer.Ordinal);
        bool changed = false;
        for (int i = 0; i < save.equippedArtifactSlots.Count; i++)
        {
            string id = save.equippedArtifactSlots[i];
            if (string.IsNullOrEmpty(id)) continue;
            var copy = save.artifactInventory.Find(x => x != null && x.instanceId == id);
            if (copy == null || string.IsNullOrWhiteSpace(copy.definitionId) ||
                !definitions.Add(copy.definitionId))
            {
                save.equippedArtifactSlots[i] = "";
                changed = true;
            }
        }
        return changed;
    }

    static void WriteSnapshot(MythicSaveData save)
    {
        try { File.WriteAllText(Pathname, JsonUtility.ToJson(save, true)); }
        catch (Exception e) { Debug.LogWarning("[HUB SAVE] Write failed: " + e.Message); }
    }

    public static void Save() => WriteSnapshot(Data);

    // One-time conversion: the original fixed-bonus artifacts become individual owned copies.
    public static void MigrateLegacyArtifacts(MythicHubCatalog catalog)
    {
        var data = Data;
        if (data.legacyArtifactsMigrated || catalog == null) return;
        var converted = new Dictionary<string, string>();
        foreach (string id in data.ownedArtifacts)
        {
            if (string.IsNullOrWhiteSpace(id) || converted.ContainsKey(id)) continue;
            var definition = catalog.FindArtifact(id);
            if (definition == null) continue;
            var copy = new MythicArtifactInstance
            {
                instanceId = Guid.NewGuid().ToString("N"),
                definitionId = id,
                acquiredFrom = "V2 Collection",
                rarity = 2
            };
            copy.rolls.Add(new MythicArtifactRoll { stat = definition.stat, value = definition.bonus });
            data.artifactInventory.Add(copy);
            converted[id] = copy.instanceId;
        }
        for (int i = 0; i < data.equippedArtifacts.Count && i < 5; i++)
        {
            string instance;
            if (!string.IsNullOrWhiteSpace(data.equippedArtifacts[i]) &&
                converted.TryGetValue(data.equippedArtifacts[i], out instance))
                data.equippedArtifactSlots[i] = instance;
        }
        data.legacyArtifactsMigrated = true;
        data.version = Mathf.Max(data.version, 3);
        Save();
    }

    public static bool ChapterUnlocked(int number) => number >= 1 && number <= 10 && number <= Data.unlockedChapter;
    public static bool HasCleared(int number) => number >= 1 && number <= 10 && Data.cleared[number];
    public static void Complete(int number)
    {
        if (number < 1 || number > 10) return;
        Data.cleared[number] = true;
        Data.unlockedChapter = Mathf.Clamp(Mathf.Max(Data.unlockedChapter, number + 1), 1, 10);
        // A completed level replenishes Tyche's rotating stock and resets refresh fees.
        Data.marketOfferIds.Clear();
        Data.marketSoldSlots.Clear();
        Data.paidMarketRefreshes = 0;
        Data.wheelOfferIds.Clear();
        Data.paidWheelRefreshes = 0;
        Save();
    }
    public static void AdjustObols(int amount) { Data.obols = Mathf.Max(0, Data.obols + amount); Save(); }
    public static bool Owns(string id) => !string.IsNullOrEmpty(id) && Data.ownedItems.Contains(id);
    public static bool Purchase(TycheShopItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.id) || Owns(item.id) || Data.obols < item.priceObols) return false;
        Data.obols -= item.priceObols; Data.ownedItems.Add(item.id); Save(); return true;
    }
    public static void Equip(TycheShopItem item)
    {
        if (item == null || !Owns(item.id)) return;
        string slot = item.slot + ":";
        Data.equippedItems.RemoveAll(x => x.StartsWith(slot, StringComparison.Ordinal));
        Data.equippedItems.Add(slot + item.id); Save();
    }
    // Shop clicks toggle an owned cosmetic without changing its ownership.
    // Keep Equip() idempotent for other callers in the project.
    public static void ToggleCosmetic(TycheShopItem item)
    {
        if (item == null || !Owns(item.id)) return;
        if (Equipped(item.slot) == item.id)
            UnequipCosmetic(item.slot);
        else
            Equip(item);
    }

    public static void UnequipCosmetic(MythicCosmeticSlot slot)
    {
        string prefix = slot + ":";
        if (Data.equippedItems.RemoveAll(x => x != null &&
            x.StartsWith(prefix, StringComparison.Ordinal)) > 0)
            Save();
    }

    public static string Equipped(MythicCosmeticSlot slot)
    {
        string prefix = slot + ":";
        string found = Data.equippedItems.Find(x => x.StartsWith(prefix, StringComparison.Ordinal));
        return found == null ? "" : found.Substring(prefix.Length);
    }

    public static MythicArtifactInstance FindOwnedInstance(string id)
        => string.IsNullOrEmpty(id) ? null : Data.artifactInventory.Find(x => x != null && x.instanceId == id);
    public static int SlotOfInstance(string id) => string.IsNullOrEmpty(id) ? -1 : Data.equippedArtifactSlots.IndexOf(id);
    public static int SlotOfDefinition(string definitionId)
    {
        if (string.IsNullOrWhiteSpace(definitionId)) return -1;
        var data = Data;
        for (int i = 0; i < data.equippedArtifactSlots.Count; i++)
        {
            string id = data.equippedArtifactSlots[i];
            if (string.IsNullOrEmpty(id)) continue;
            var copy = data.artifactInventory.Find(x => x != null && x.instanceId == id);
            if (copy != null && copy.definitionId == definitionId) return i;
        }
        return -1;
    }
    public static bool IsInstanceEquipped(string id) => SlotOfInstance(id) >= 0;
    public static bool OwnsArtifact(string id) => !string.IsNullOrEmpty(id) &&
        (Data.artifactInventory.Exists(x => x != null && x.definitionId == id) || Data.ownedArtifacts.Contains(id));
    public static bool IsArtifactEquipped(string id) => SlotOfDefinition(id) >= 0;
    public static bool EquipInstanceToSlot(string instanceId, int slot)
    {
        if (slot < 0 || slot >= 5 || string.IsNullOrEmpty(instanceId)) return false;
        var data = Data;
        var selected = data.artifactInventory.Find(x => x != null && x.instanceId == instanceId);
        if (selected == null || string.IsNullOrWhiteSpace(selected.definitionId)) return false;

        // Move the chosen copy to the requested slot. Any earlier equipped
        // copy of the same artifact type returns to inventory, as does the
        // previous occupant of the target slot. No inventory entries are removed.
        for (int i = 0; i < data.equippedArtifactSlots.Count; i++)
        {
            string id = data.equippedArtifactSlots[i];
            if (string.IsNullOrEmpty(id)) continue;
            var equipped = data.artifactInventory.Find(x => x != null && x.instanceId == id);
            if (equipped != null && equipped.definitionId == selected.definitionId)
                data.equippedArtifactSlots[i] = "";
        }
        data.equippedArtifactSlots[slot] = instanceId;
        Save(); return true;
    }
    public static void ClearArtifactSlot(int slot)
    {
        if (slot < 0 || slot >= 5) return;
        Data.equippedArtifactSlots[slot] = ""; Save();
    }
    // Kept for V2 integrations. V3 UI uses explicit circular slots.
    public static bool ToggleArtifact(string definitionId)
    {
        var copy = Data.artifactInventory.Find(x => x != null && x.definitionId == definitionId);
        if (copy == null) return false;
        int slot = SlotOfDefinition(definitionId);
        if (slot >= 0) { ClearArtifactSlot(slot); return true; }
        int empty = Data.equippedArtifactSlots.FindIndex(string.IsNullOrEmpty);
        return empty >= 0 && EquipInstanceToSlot(copy.instanceId, empty);
    }

    static MythicArtifactInstance RollCopy(MythicArtifactDefinition definition, string source)
    {
        var copy = new MythicArtifactInstance
        {
            instanceId = Guid.NewGuid().ToString("N"),
            definitionId = definition.id,
            acquiredFrom = source
        };
        float value = Mathf.Clamp(definition.bonus * UnityEngine.Random.Range(.72f, 1.65f), .012f, .30f);
        value = Mathf.Round(value * 1000f) / 1000f;
        copy.rolls.Add(new MythicArtifactRoll { stat = definition.stat, value = value });
        var pool = new List<MythicArtifactStat> {
            MythicArtifactStat.Attack, MythicArtifactStat.MaxHP,
            MythicArtifactStat.MovementSpeed, MythicArtifactStat.JumpStrength,
            MythicArtifactStat.SkillDamage, MythicArtifactStat.UltimateDamage,
            MythicArtifactStat.HeavyCharge
        };
        pool.Remove(definition.stat);
        if (definition.stat == MythicArtifactStat.PhysicalDamage) pool.Remove(MythicArtifactStat.Attack);
        int substatCount = UnityEngine.Random.value < .22f ? 3 : 2;
        for (int i = 0; i < substatCount && pool.Count > 0; i++)
        {
            int choice = UnityEngine.Random.Range(0, pool.Count);
            MythicArtifactStat stat = pool[choice]; pool.RemoveAt(choice);
            float subValue = Mathf.Round(UnityEngine.Random.Range(.014f, .058f) * 1000f) / 1000f;
            copy.rolls.Add(new MythicArtifactRoll { stat = stat, value = subValue });
        }
        copy.rarity = value >= definition.bonus * 1.4f ? 5 : value >= definition.bonus * 1.15f ? 4 : 3;
        return copy;
    }

    public static int GetSpinCost(MythicHubCatalog catalog) => catalog == null ? 0 : Mathf.Max(1, catalog.artifactSpinCost);
    public static bool TrySpinArtifactInstance(MythicHubCatalog catalog, out MythicArtifactInstance won, out string message)
    {
        won = null; message = "";
        if (catalog == null || catalog.artifacts == null) { message = "No artifact catalog assigned."; return false; }
        int cost = GetSpinCost(catalog), weight = 0;
        foreach (var a in catalog.artifacts) if (a != null && !string.IsNullOrWhiteSpace(a.id) && a.wheelWeight > 0) weight += a.wheelWeight;
        if (weight == 0) { message = "Tyche has no artifacts to offer."; return false; }
        if (Data.obols < cost) { message = "Need " + cost + " obols to spin."; return false; }
        int rolled = UnityEngine.Random.Range(0, weight);
        MythicArtifactDefinition selected = null;
        foreach (var a in catalog.artifacts)
        {
            if (a == null || string.IsNullOrWhiteSpace(a.id) || a.wheelWeight <= 0) continue;
            rolled -= a.wheelWeight;
            if (rolled < 0) { selected = a; break; }
        }
        if (selected == null) { message = "Could not choose artifact."; return false; }
        won = RollCopy(selected, "Tyche's Wheel");
        Data.obols -= cost; Data.artifactInventory.Add(won); Data.artifactSpins++;
        Save(); message = "Won " + selected.displayName + " (" + won.rarity + "★)";
        return true;
    }
    // V5 wheel options are the actual prize pool, not decorative names.
    public static void EnsureWheel(MythicHubCatalog catalog)
    {
        if (catalog == null || catalog.artifacts == null) return;
        int available = 0;
        foreach (var a in catalog.artifacts)
            if (a != null && !string.IsNullOrWhiteSpace(a.id) && a.wheelWeight > 0) available++;
        int target = Mathf.Min(8, available);
        if (target < 1) { Data.wheelOfferIds.Clear(); return; }
        bool valid = Data.wheelOfferIds.Count == target;
        foreach (string id in Data.wheelOfferIds)
        {
            var def = catalog.FindArtifact(id);
            if (def == null || def.wheelWeight <= 0) valid = false;
        }
        if (!valid) RerollWheel(catalog);
    }

    static void RerollWheel(MythicHubCatalog catalog)
    {
        var pool = new List<MythicArtifactDefinition>();
        if (catalog != null && catalog.artifacts != null)
            foreach (var a in catalog.artifacts)
                if (a != null && !string.IsNullOrWhiteSpace(a.id) && a.wheelWeight > 0) pool.Add(a);
        Data.wheelOfferIds.Clear();
        for (int i = 0; i < 8 && pool.Count > 0; i++)
        {
            int total = 0;
            foreach (var a in pool) total += Mathf.Max(1, a.wheelWeight);
            int ticket = UnityEngine.Random.Range(0, total);
            int chosen = 0;
            for (int j = 0; j < pool.Count; j++)
            {
                ticket -= Mathf.Max(1, pool[j].wheelWeight);
                if (ticket < 0) { chosen = j; break; }
            }
            Data.wheelOfferIds.Add(pool[chosen].id);
            pool.RemoveAt(chosen);
        }
        Save();
    }

    public static int WheelRefreshPrice()
        => Mathf.Min(60, 5 + 5 * Mathf.Max(0, Data.paidWheelRefreshes));

    public static bool TryRefreshWheel(MythicHubCatalog catalog, out string message)
    {
        message = "";
        if (catalog == null || catalog.artifacts == null || catalog.artifacts.Count < 1)
        { message = "No wheel artifacts configured."; return false; }
        int price = WheelRefreshPrice();
        if (Data.obols < price)
        { message = "Need " + price + " obols to refresh the wheel."; return false; }
        Data.obols -= price;
        Data.paidWheelRefreshes++;
        RerollWheel(catalog);
        message = "Tyche has changed the wheel's offerings.";
        return true;
    }

    public static bool TrySpinFeaturedWheel(MythicHubCatalog catalog,
        out MythicArtifactInstance prize, out int wheelIndex, out string message)
    {
        prize = null; wheelIndex = -1; message = "";
        if (catalog == null) { message = "Missing catalog."; return false; }
        EnsureWheel(catalog);
        int cost = GetSpinCost(catalog), total = 0;
        foreach (string id in Data.wheelOfferIds)
        {
            var a = catalog.FindArtifact(id);
            if (a != null) total += Mathf.Max(0, a.wheelWeight);
        }
        if (total <= 0) { message = "Wheel has no rewards."; return false; }
        if (Data.obols < cost)
        { message = "Need " + cost + " obols to spin."; return false; }
        int ticket = UnityEngine.Random.Range(0, total);
        MythicArtifactDefinition selected = null;
        for (int i = 0; i < Data.wheelOfferIds.Count; i++)
        {
            var a = catalog.FindArtifact(Data.wheelOfferIds[i]);
            if (a == null) continue;
            ticket -= Mathf.Max(0, a.wheelWeight);
            if (ticket < 0) { selected = a; wheelIndex = i; break; }
        }
        if (selected == null) { message = "Wheel selection failed."; return false; }
        prize = RollCopy(selected, "Tyche's Featured Wheel");
        Data.obols -= cost;
        Data.artifactInventory.Add(prize);
        Data.artifactSpins++;
        Save();
        message = "Won " + selected.displayName + " (" + prize.rarity + "★)";
        return true;
    }

    // Legacy signature, supported for older UI integrations.
    public static bool TrySpinArtifact(MythicHubCatalog catalog, out MythicArtifactDefinition won, out string message)
    {
        won = null;
        MythicArtifactInstance instance;
        if (!TrySpinArtifactInstance(catalog, out instance, out message)) return false;
        won = catalog.FindArtifact(instance.definitionId); return true;
    }

    public static int DirectPrice(MythicHubCatalog catalog, MythicArtifactDefinition def)
        => def != null && def.directPriceObols > 0 ? def.directPriceObols : (catalog != null ? Mathf.Max(1, catalog.artifactDirectPrice) : 115);
    public static int RefreshPrice(MythicHubCatalog catalog)
    {
        if (catalog == null) return 0;
        return Mathf.Min(Mathf.Max(0, catalog.maxRefreshCost),
            Mathf.Max(0, catalog.firstRefreshCost) + Mathf.Max(0, catalog.refreshCostIncrease) * Data.paidMarketRefreshes);
    }
    public static void EnsureMarket(MythicHubCatalog catalog)
    {
        if (catalog == null || catalog.artifacts == null) return;
        int needed = Mathf.Clamp(catalog.marketOfferCount, 1, 8);
        if (Data.marketOfferIds.Count > 0 && Data.marketOfferIds.Count <= needed) return;
        RerollMarket(catalog);
    }
    static void RerollMarket(MythicHubCatalog catalog)
    {
        var pool = new List<MythicArtifactDefinition>();
        foreach (var artifact in catalog.artifacts)
            if (artifact != null && !string.IsNullOrWhiteSpace(artifact.id)) pool.Add(artifact);
        Data.marketOfferIds.Clear(); Data.marketSoldSlots.Clear();
        int needed = Mathf.Clamp(catalog.marketOfferCount, 1, 8);
        for (int i = 0; i < needed && pool.Count > 0; i++)
        {
            int picked = UnityEngine.Random.Range(0, pool.Count);
            Data.marketOfferIds.Add(pool[picked].id);
            pool.RemoveAt(picked);
        }
        Save();
    }
    public static bool TryRefreshMarket(MythicHubCatalog catalog, out string message)
    {
        message = "";
        if (catalog == null || catalog.artifacts == null || catalog.artifacts.Count == 0)
        { message = "No artifacts available."; return false; }
        int cost = RefreshPrice(catalog);
        if (Data.obols < cost) { message = "Need " + cost + " obols to refresh."; return false; }
        Data.obols -= cost; Data.paidMarketRefreshes++;
        RerollMarket(catalog); message = "Tyche refreshed her collection."; return true;
    }
    public static bool TryBuyMarketOffer(MythicHubCatalog catalog, int offerIndex, out MythicArtifactInstance bought, out string message)
    {
        bought = null; message = "";
        if (catalog == null) { message = "Missing catalog."; return false; }
        EnsureMarket(catalog);
        if (offerIndex < 0 || offerIndex >= Data.marketOfferIds.Count) { message = "Invalid shop slot."; return false; }
        if (Data.marketSoldSlots.Contains(offerIndex)) { message = "That offer has sold out."; return false; }
        var def = catalog.FindArtifact(Data.marketOfferIds[offerIndex]);
        if (def == null) { message = "Artifact entry missing."; return false; }
        int cost = DirectPrice(catalog, def);
        if (Data.obols < cost) { message = "Need " + cost + " obols to buy this relic."; return false; }
        bought = RollCopy(def, "Tyche's Shop");
        Data.obols -= cost; Data.artifactInventory.Add(bought);
        Data.marketSoldSlots.Add(offerIndex);
        Save(); message = "Purchased " + def.displayName + " (" + bought.rarity + "★)";
        return true;
    }
}

[Serializable]
public class MythicRunResult
{
    public int chapter;
    public bool victory;
    public string defeatReason;
    public int collectedObols;
    public int defeatedVoids;
    public int transformations;
    public int depletedSources;
    public bool survivedWrath;
    public int clearReward;
    public int challengeBonus;
    public int challengePenalty;
    public float durationSeconds;
    public string challengeSummary;
}

public static class MythicHubSession
{
    public static int selectedChapter = 1;
    public static List<string> acceptedRuleIds = new List<string>();
    public static List<string> lastAcceptedRuleIds = new List<string>();
    public static MythicRunResult lastResult;
    public static bool showResults;
    public static bool showEpilogue;
}
