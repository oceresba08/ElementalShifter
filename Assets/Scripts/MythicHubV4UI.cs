using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Add-on for the existing MythicHubUI partial class. No extra MonoBehaviour.
public partial class MythicHubUI
{
    [Header("V4: Searchable Codex")]
    public TMP_InputField codexSearchInput;
    public Button codexFilterButton;
    public TMP_Text codexFilterText;
    int codexFilterIndex;

    static readonly string[] ElementFilters = {
        "ALL", "FIRE", "WATER", "EARTH", "NATURE", "WIND", "PAPER",
        "MUD", "STEAM", "BLOOM", "LIGHTNING", "ICE"
    };
    static readonly string[] ArtifactFilters = {
        "ALL", "DEMETER", "ZEUS", "POSEIDON", "HADES", "ARTEMIS",
        "APOLLO", "ATHENA", "NYX", "DIONYSUS", "ERIS"
    };

    void BindV4Controls()
    {
        if (codexSearchInput != null)
            codexSearchInput.onValueChanged.AddListener(_ => RenderV4Codex());
        Bind(codexFilterButton, () => {
            string[] options = shownCodex == CodexEntryType.Artifact ? ArtifactFilters : ElementFilters;
            codexFilterIndex = (codexFilterIndex + 1) % options.Length;
            RenderV4Codex();
        });
    }

    bool MatchesV4(string text, string search)
    {
        return string.IsNullOrWhiteSpace(search) ||
            (!string.IsNullOrEmpty(text) && text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    void RenderV4Codex()
    {
        Show(codexPanel);
        string search = codexSearchInput != null ? codexSearchInput.text.Trim() : "";
        string[] filters = shownCodex == CodexEntryType.Artifact ? ArtifactFilters : ElementFilters;
        codexFilterIndex = Mathf.Clamp(codexFilterIndex, 0, filters.Length - 1);
        string selectedFilter = filters[codexFilterIndex];
        if (codexFilterText != null) codexFilterText.text = "FILTER: " + selectedFilter + "   ▸";
        if (codexTitle != null)
            codexTitle.text = shownCodex == CodexEntryType.Artifact ? "ARTIFACT ARCHIVE" :
                shownCodex == CodexEntryType.Fusion ? "FUSION RECIPES" :
                shownCodex == CodexEntryType.Element ? "ELEMENTAL FORMS" : "OBJECTS & SOURCES";
        Clear(codexList);
        if (codexList == null || catalog == null) return;
        int matches = 0;
        if (shownCodex == CodexEntryType.Artifact)
        {
            MythicHubSave.MigrateLegacyArtifacts(catalog);
            if (catalog.artifacts != null)
            {
                foreach (var def in catalog.artifacts)
                {
                    if (def == null) continue;
                    if (selectedFilter != "ALL" && !string.Equals(def.godName, selectedFilter, StringComparison.OrdinalIgnoreCase)) continue;
                    string searchable = def.displayName + " " + def.godName + " " + def.setName + " " + def.description;
                    if (!MatchesV4(searchable, search)) continue;
                    int copyNumber = 0;
                    foreach (var copy in MythicHubSave.Data.artifactInventory)
                    {
                        if (copy == null || copy.definitionId != def.id) continue;
                        copyNumber++;
                        MakeListButton(codexList,
                            def.displayName.ToUpperInvariant() + "  •  " + def.godName + "  •  " + copy.rarity + "★" +
                            "\n" + def.setName + "  •  COPY " + copyNumber +
                            "\n" + MythicArtifactMath.RollsText(copy).Replace("\n", "  |  ") +
                            "\nFROM: " + copy.acquiredFrom, null, false);
                        matches++;
                    }
                    if (copyNumber == 0)
                    {
                        MakeListButton(codexList, "UNDISCOVERED   •   " + def.displayName +
                            "\n" + def.setName + "  •  " + def.godName + "\n" + def.description, null, false);
                        matches++;
                    }
                }
            }
        }
        else if (catalog.codex != null)
        {
            foreach (var entry in catalog.codex)
            {
                if (entry == null || entry.type != shownCodex) continue;
                string ingredients = "";
                if (entry.type == CodexEntryType.Fusion)
                    ingredients = "COMBINE: " + (entry.ingredientA != null ? entry.ingredientA.id.ToString() : "?") +
                        " + " + (entry.ingredientB != null ? entry.ingredientB.id.ToString() : "?") +
                        " → " + (entry.resultElement != null ? entry.resultElement.id.ToString() : "?") + "\n";
                string label = entry.displayName + "\n" + ingredients + entry.description +
                    (string.IsNullOrWhiteSpace(entry.foundInObjects) ? "" : "\nFOUND IN: " + entry.foundInObjects);
                if (selectedFilter != "ALL" && label.IndexOf(selectedFilter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!MatchesV4(label, search)) continue;
                MakeListButton(codexList, label, null, false);
                matches++;
            }
        }
        if (matches == 0)
            MakeListButton(codexList, "NO ENTRIES MATCH\nTry another filter or clear the search field.", null, false);
    }
}
