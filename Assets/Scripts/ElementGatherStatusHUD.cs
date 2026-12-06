using TMPro;
using UnityEngine;

/// <summary>
/// Optional UI readout for the G gathering toggle and F fusion toggle.
/// PlayerElements already handles the key presses and rejection of absorption.
/// Attach to a HUD GameObject and assign a TextMeshProUGUI label.
/// </summary>
[DisallowMultipleComponent]
public sealed class ElementGatherStatusHUD : MonoBehaviour
{
    [Header("References")]
    public PlayerElements playerElements;
    public TMP_Text statusText;

    [Header("Display")]
    public bool showFusionState = true;
    public Color enabledColor = new Color(0.67f, 0.95f, 0.75f, 1f);
    public Color disabledColor = new Color(1f, 0.72f, 0.55f, 1f);

    private bool lastGather = false;
    private bool lastFusion = false;
    private bool hasDrawn = false;

    private void OnEnable()
    {
        hasDrawn = false;
        TryFindPlayer();
        UpdateLabel();
    }

    private void Update()
    {
        if (playerElements == null) TryFindPlayer();
        UpdateLabel();
    }

    private void TryFindPlayer()
    {
        playerElements = FindFirstObjectByType<PlayerElements>();
    }

    private void UpdateLabel()
    {
        if (statusText == null) return;
        if (playerElements == null)
        {
            if (!hasDrawn)
            {
                statusText.text = "G GATHER: --";
                hasDrawn = true;
            }
            return;
        }

        bool gathering = playerElements.ShiftingEnabled;
        bool fusion = playerElements.MixingEnabled;
        if (hasDrawn && lastGather == gathering && lastFusion == fusion) return;

        lastGather = gathering;
        lastFusion = fusion;
        hasDrawn = true;
        statusText.text = gathering ? "G GATHER: ON" : "G GATHER: OFF";
        if (showFusionState)
            statusText.text += fusion ? "  |  F FUSION: ON" : "  |  F FUSION: OFF";
        statusText.color = gathering ? enabledColor : disabledColor;
    }
}
