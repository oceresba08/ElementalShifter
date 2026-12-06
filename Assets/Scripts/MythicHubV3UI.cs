using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Extra UI behaviors for MythicHubUI. Put this and the V3 replacement UI
// in Assets/Scripts/UI. DO NOT attach this as a separate component.
public partial class MythicHubUI
{
    [Header("V3: Artifacts / Codex")]
    public Button codexArtifactsButton;
    public Button[] artifactCircleSlots = new Button[5];
    public TMP_Text artifactSelectedDetails;
    public TMP_Text artifactBallStats;
    public Image artifactBallPreview;
    public Button artifactFilterButton;
    public TMP_Text artifactFilterLabel;

    [Header("V3: Tyche / Rotating Shop")]
    public Button tycheWheelViewButton, tycheDirectViewButton, tycheRefreshButton;
    public GameObject tycheDirectPage;
    public Transform tycheDirectOffers;
    public TMP_Text tycheRefreshLabel;
    public TMP_Text tycheMarketMessage;

    [Header("V5: Clickable Featured Wheel")]
    public Button wheelRefreshButton;
    public TMP_Text wheelRefreshLabel;
    public TMP_Text wheelSelectionInfo;
    public MythicWheelSliceInspector wheelSliceInspector;
    private int selectedWheelIndex = -1;

    int chosenArtifactSlot;
    int godFilterIndex;
    bool showingDirectMarket;
    string selectedInstanceId = "";
    static readonly string[] GodNames = { "ALL", "DEMETER", "ZEUS", "POSEIDON", "HADES",
        "ARTEMIS", "APOLLO", "ATHENA", "NYX", "DIONYSUS", "ERIS" };

    void BindV3Controls()
    {
        Bind(codexArtifactsButton, () => OpenCodex(CodexEntryType.Artifact));
        Bind(artifactFilterButton, NextArtifactGodFilter);
        for (int i = 0; i < artifactCircleSlots.Length; i++)
        {
            int slot = i;
            Bind(artifactCircleSlots[i], () => { chosenArtifactSlot = slot; selectedInstanceId = ""; DrawV3Loadout(); });
        }
        Bind(tycheWheelViewButton, () => ShowV3TycheMode(false));
        Bind(tycheDirectViewButton, () => ShowV3TycheMode(true));
        Bind(tycheRefreshButton, RefreshV3MarketForObols);
        Bind(wheelRefreshButton, RefreshFeaturedWheel);
        if (wheelSliceInspector != null) wheelSliceInspector.hub = this;
    }

    void NextArtifactGodFilter()
    {
        godFilterIndex = (godFilterIndex + 1) % GodNames.Length;
        DrawV3Loadout();
    }

    void DrawV3Loadout()
    {
        MythicHubSave.MigrateLegacyArtifacts(catalog);
        if (catalog == null) return;
        var save = MythicHubSave.Data;
        chosenArtifactSlot = Mathf.Clamp(chosenArtifactSlot, 0, 4);
        if (artifactFilterLabel != null) artifactFilterLabel.text = "GOD: " + GodNames[godFilterIndex] + "  ▸";
        int equipped = 0;
        for (int i = 0; i < 5; i++)
        {
            string instance = save.equippedArtifactSlots[i];
            var owned = MythicHubSave.FindOwnedInstance(instance);
            var def = owned == null ? null : catalog.FindArtifact(owned.definitionId);
            if (owned != null && def != null) equipped++;
            if (artifactCircleSlots == null || i >= artifactCircleSlots.Length || artifactCircleSlots[i] == null) continue;
            Button button = artifactCircleSlots[i];
            var text = button.GetComponentInChildren<TMP_Text>();
            if (text != null) text.text = def == null ? (i + 1).ToString() + "\nEMPTY" :
                (i + 1).ToString() + "\n" + def.godName.Substring(0, Mathf.Min(3, def.godName.Length)).ToUpperInvariant() + "\n" + owned.rarity + "★";
            var image = button.GetComponent<Image>();
            if (image != null) image.color = i == chosenArtifactSlot ?
                new Color(.95f, .78f, .40f, 1f) : (def != null ? new Color(.26f, .54f, .58f, 1f) : new Color(.22f, .25f, .32f, 1f));
        }
        if (loadoutSummary != null)
            loadoutSummary.text = "EQUIPPED " + equipped + " / 5  •  SLOT " + (chosenArtifactSlot + 1) +
                                  " SELECTED\nChoose an owned relic to equip it to the highlighted circle.";
        if (artifactBallPreview != null)
        {
            artifactBallPreview.preserveAspect = true;
            if (catalog.ballPreviewSprite != null)
            {
                artifactBallPreview.sprite = catalog.ballPreviewSprite;
                artifactBallPreview.color = Color.white;
            }
        }
        if (artifactBallStats != null) artifactBallStats.text = MythicArtifactMath.Summary(catalog);

        var selected = MythicHubSave.FindOwnedInstance(selectedInstanceId);
        var selectedDef = selected == null ? null : catalog.FindArtifact(selected.definitionId);
        if (artifactSelectedDetails != null)
        {
            artifactSelectedDetails.text = selectedDef == null ?
                "Select an owned artifact to inspect its rolled stats.\n\nTip: a full loadout from one god grants a special boon." :
                selectedDef.displayName + "  " + selected.rarity + "★\n" + selectedDef.setName +
                "\n" + selectedDef.description + "\n\n" + MythicArtifactMath.RollsText(selected) +
                "\nObtained from: " + selected.acquiredFrom;
        }
        Clear(artifactLoadoutList);
        if (artifactLoadoutList == null) return;
        var equippedHere = MythicHubSave.FindOwnedInstance(save.equippedArtifactSlots[chosenArtifactSlot]);
        if (equippedHere != null)
            MakeListButton(artifactLoadoutList, "✕  REMOVE ARTIFACT FROM SLOT " + (chosenArtifactSlot + 1), () => {
                MythicHubSave.ClearArtifactSlot(chosenArtifactSlot);
                selectedInstanceId = "";
                DrawV3Loadout();
            }, true);
        int matching = 0;
        foreach (var copy in save.artifactInventory)
        {
            if (copy == null) continue;
            var def = catalog.FindArtifact(copy.definitionId);
            if (def == null) continue;
            if (godFilterIndex != 0 && !string.Equals(def.godName, GodNames[godFilterIndex], StringComparison.OrdinalIgnoreCase)) continue;
            matching++;
            var capture = copy;
            int slot = MythicHubSave.SlotOfInstance(copy.instanceId);
            string state = slot == chosenArtifactSlot ? "[ IN THIS SLOT ]" :
                slot >= 0 ? "[ SLOT " + (slot + 1) + " ]" : "[ EQUIP ]";
            string label = state + "  " + def.displayName + "  " + copy.rarity + "★\n" +
                def.godName + "   •   " + MythicArtifactMath.RollsText(copy).Replace("\n", "   /   ");
            MakeListButton(artifactLoadoutList, label, () => {
                selectedInstanceId = capture.instanceId;
                if (MythicHubSave.SlotOfInstance(capture.instanceId) == chosenArtifactSlot)
                    MythicHubSave.ClearArtifactSlot(chosenArtifactSlot);
                else MythicHubSave.EquipInstanceToSlot(capture.instanceId, chosenArtifactSlot);
                DrawV3Loadout();
            }, true);
        }
        if (matching == 0)
            MakeListButton(artifactLoadoutList, "NO RELICS FOUND\nSwitch god filters or visit Tyche's Shop.", null, false);
    }

    void DrawV3ArtifactCodex()
    {
        Show(codexPanel);
        if (codexTitle != null) codexTitle.text = "ARTIFACT ARCHIVE  •  GOD COLLECTIONS";
        Clear(codexList);
        if (catalog == null || catalog.artifacts == null) return;
        MythicHubSave.MigrateLegacyArtifacts(catalog);
        foreach (string god in GodNames)
        {
            if (god == "ALL") continue;
            int ownedForGod = 0, typesForGod = 0;
            foreach (var def in catalog.artifacts)
            {
                if (def == null || !string.Equals(def.godName, god, StringComparison.OrdinalIgnoreCase)) continue;
                typesForGod++;
                foreach (var copy in MythicHubSave.Data.artifactInventory)
                    if (copy != null && copy.definitionId == def.id) ownedForGod++;
            }
            if (typesForGod == 0) continue;
            var set = catalog.FindSetBonus(god);
            string intro = god + "  •  " + ownedForGod + " COPIES OBTAINED\n" +
                           (set != null ? set.description : "Five equipped relics of this god activate their divine set bonus.");
            MakeListButton(codexList, intro, null, false);
            foreach (var def in catalog.artifacts)
            {
                if (def == null || !string.Equals(def.godName, god, StringComparison.OrdinalIgnoreCase)) continue;
                int owned = 0;
                foreach (var copy in MythicHubSave.Data.artifactInventory)
                {
                    if (copy == null || copy.definitionId != def.id) continue;
                    owned++;
                    MakeListButton(codexList, def.displayName + "  •  COPY " + owned + "  " + copy.rarity + "★\n" +
                        MythicArtifactMath.RollsText(copy).Replace("\n", "  /  ") + "\n" + copy.acquiredFrom, null, false);
                }
                if (owned == 0) MakeListButton(codexList, "???  " + def.displayName + "\nNOT YET DISCOVERED  •  " + def.setName, null, false);
            }
        }
    }

    void RefreshV3Wheel()
    {
        RefreshShopBalance();
        if (catalog == null) return;
        MythicHubSave.MigrateLegacyArtifacts(catalog);
        MythicHubSave.EnsureWheel(catalog);
        RefreshWheelLabels();
        if (wheelRefreshLabel != null) wheelRefreshLabel.text =
            "REFRESH OPTIONS  •  " + MythicHubSave.WheelRefreshPrice() + " OBOLS";
        if (wheelRefreshButton != null) wheelRefreshButton.interactable =
            !spinningWheel && MythicHubSave.Data.obols >= MythicHubSave.WheelRefreshPrice();
        // This V2 list obscured the wheel. Hide it and use the separate market view.
        if (artifactWheelList != null && artifactWheelList.parent != null)
            artifactWheelList.parent.gameObject.SetActive(false);
        if (wheelOddsText != null) wheelOddsText.text =
            "CLICK A WEDGE TO INSPECT A RELIC.\nSpins draw only from the eight displayed options.";
        int cost = MythicHubSave.GetSpinCost(catalog);
        if (wheelSpinCostText != null) wheelSpinCostText.text = "ONE SPIN  •  " + cost + " OBOLS";
        if (spinWheelButton != null) spinWheelButton.interactable = !spinningWheel && MythicHubSave.Data.obols >= cost;
        RefreshV3Market();
    }

    void SpinV3Wheel()
    {
        if (spinningWheel || catalog == null) return;
        MythicArtifactInstance prize; string reason; int chosen;
        if (!MythicHubSave.TrySpinFeaturedWheel(catalog, out prize, out chosen, out reason))
        {
            if (wheelResultText != null) wheelResultText.text = reason;
            RefreshV3Wheel(); return;
        }
        StartCoroutine(AnimateV3Wheel(prize, chosen));
    }
    IEnumerator AnimateV3Wheel(MythicArtifactInstance prize, int chosen)
    {
        spinningWheel = true;
        if (spinWheelButton != null) spinWheelButton.interactable = false;
        if (wheelResultText != null) wheelResultText.text = "TYCHE SPINS THE THREAD OF FATE...";
        const float duration = 2.1f;
        float from = wheelDisc != null ? wheelDisc.localEulerAngles.z : 0;
        // The final wedge is the actual awarded artifact, not an unrelated animation.
        float slice = 360f / Mathf.Max(1, MythicHubSave.Data.wheelOfferIds.Count);
        float desired = (chosen + .5f) * slice;
        float to = from - 1440f - Mathf.Repeat(from - desired, 360f);
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.Clamp01(time / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            if (wheelDisc != null) wheelDisc.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(from, to, eased));
            yield return null;
        }
        var def = catalog.FindArtifact(prize.definitionId);
        if (wheelResultText != null) wheelResultText.text = (def != null ? def.displayName : "RELIC") +
            "  " + prize.rarity + "★\n" + MythicArtifactMath.RollsText(prize).Replace("\n", "   •   ");
        spinningWheel = false;
        RefreshV3Wheel();
    }

    // Click a colored wedge to inspect its artifact. Clicking does not purchase anything.
    public void SelectWheelSlice(int index)
    {
        if (catalog == null || spinningWheel) return;
        MythicHubSave.EnsureWheel(catalog);
        if (index < 0 || index >= MythicHubSave.Data.wheelOfferIds.Count) return;
        selectedWheelIndex = index;
        var a = catalog.FindArtifact(MythicHubSave.Data.wheelOfferIds[index]);
        if (wheelSelectionInfo != null && a != null)
            wheelSelectionInfo.text = a.displayName.ToUpperInvariant() + "  •  " + a.godName +
                "\n" + a.setName + "\n" + a.description +
                "\nPOSSIBLE MAIN STAT: " + a.stat + "\nWeight: " + a.wheelWeight +
                " (higher weight = more likely)";
    }

    void RefreshFeaturedWheel()
    {
        if (spinningWheel || catalog == null) return;
        string message;
        if (MythicHubSave.TryRefreshWheel(catalog, out message)) selectedWheelIndex = -1;
        if (wheelSelectionInfo != null) wheelSelectionInfo.text = message;
        RefreshV3Wheel();
    }

    void RefreshWheelLabels()
    {
        if (wheelDisc == null || catalog == null) return;
        var existing = wheelDisc.Find("V5_WheelLabels");
        if (existing == null)
        {
            GameObject group = new GameObject("V5_WheelLabels", typeof(RectTransform));
            group.transform.SetParent(wheelDisc, false);
            var r = group.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            existing = group.transform;
        }
        var offers = MythicHubSave.Data.wheelOfferIds;
        for (int i = 0; i < offers.Count; i++)
        {
            string childName = "WheelLabel_" + i;
            var child = existing.Find(childName);
            if (child == null)
            {
                var go = new GameObject(childName, typeof(RectTransform), typeof(TextMeshProUGUI));
                go.transform.SetParent(existing, false); child = go.transform;
            }
            var label = child.GetComponent<TextMeshProUGUI>();
            var a = catalog.FindArtifact(offers[i]);
            if (label == null) continue;
            label.text = a != null ? ShortWheelName(a.displayName) : "???";
            label.fontSize = 13; label.fontStyle = FontStyles.Bold;
            label.color = new Color(.98f, .95f, .83f, 1f);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            var rect = (RectTransform)child;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(96f, 45f);
            float angle = (90f - (i + .5f) * (360f / offers.Count)) * Mathf.Deg2Rad;
            rect.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (wheelDisc.rect.width * .34f);
        }
        for (int j = offers.Count; j < existing.childCount; j++)
            existing.GetChild(j).gameObject.SetActive(false);
        if (wheelSliceInspector != null) wheelSliceInspector.hub = this;
    }

    static string ShortWheelName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "RELIC";
        if (name.Length <= 13) return name.ToUpperInvariant();
        int split = name.LastIndexOf(' ', Mathf.Min(name.Length - 1, 13));
        if (split > 2) return name.Substring(0, split).ToUpperInvariant() + "\n" +
            name.Substring(split + 1, Mathf.Min(13, name.Length - split - 1)).ToUpperInvariant();
        return name.Substring(0, 13).ToUpperInvariant();
    }

    void RefreshV3Market()
    {
        if (catalog == null) return;
        MythicHubSave.EnsureMarket(catalog);
        if (tycheRefreshLabel != null) tycheRefreshLabel.text = "REFRESH  •  " + MythicHubSave.RefreshPrice(catalog) + " OBOLS";
        if (tycheRefreshButton != null) tycheRefreshButton.interactable = MythicHubSave.Data.obols >= MythicHubSave.RefreshPrice(catalog);
        Clear(tycheDirectOffers);
        if (tycheDirectOffers == null) return;
        for (int i = 0; i < MythicHubSave.Data.marketOfferIds.Count; i++)
        {
            int index = i;
            var def = catalog.FindArtifact(MythicHubSave.Data.marketOfferIds[i]);
            if (def == null) continue;
            int price = MythicHubSave.DirectPrice(catalog, def);
            bool sold = MythicHubSave.Data.marketSoldSlots.Contains(i);
            string label = (sold ? "SOLD OUT" : "BUY • " + price + " OBOLS") + "    " + def.displayName +
                "\n" + def.setName + "  •  " + def.godName + "\n" + def.description +
                "\nSTATS: randomized after purchase";
            MakeListButton(tycheDirectOffers, label, () => {
                MythicArtifactInstance bought; string result;
                if (MythicHubSave.TryBuyMarketOffer(catalog, index, out bought, out result))
                    result += "\n" + MythicArtifactMath.RollsText(bought).Replace("\n", "   •   ");
                if (tycheMarketMessage != null) tycheMarketMessage.text = result;
                RefreshV3Market(); RefreshShopBalance();
            }, !sold && MythicHubSave.Data.obols >= price);
        }
    }
    void RefreshV3MarketForObols()
    {
        string message;
        MythicHubSave.TryRefreshMarket(catalog, out message);
        if (tycheMarketMessage != null) tycheMarketMessage.text = message;
        RefreshV3Market(); RefreshShopBalance();
    }
    void ShowV3TycheMode(bool direct)
    {
        showingDirectMarket = direct;
        if (tycheDirectPage != null) tycheDirectPage.SetActive(direct);
        bool showWheel = !direct;
        if (wheelDisc != null) wheelDisc.gameObject.SetActive(showWheel);
        if (wheelSpinCostText != null) wheelSpinCostText.gameObject.SetActive(showWheel);
        if (wheelOddsText != null) wheelOddsText.gameObject.SetActive(showWheel);
        if (wheelResultText != null) wheelResultText.gameObject.SetActive(showWheel);
        if (spinWheelButton != null) spinWheelButton.gameObject.SetActive(showWheel);
        Transform pointer = shopArtifactsTab != null ? shopArtifactsTab.transform.Find("V2_WheelPointer") : null;
        if (pointer != null) pointer.gameObject.SetActive(showWheel);
        RefreshV3Market(); RefreshV3Wheel();
    }
}
