
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ElementalChargeHUD : MonoBehaviour
{
    [Header("Player")]
    public PlayerElements playerElements;

    [Header("UI")]
    public TMP_Text chargeCountText;
    public Image chargeBarFill;

    [Header("Settings")]
    public bool showLabel = false;
    public bool debugValues = false;

    private void Awake()
    {
        if (playerElements == null)
            playerElements =
                FindFirstObjectByType<PlayerElements>();
    }

    private void OnEnable()
    {
        if (playerElements == null)
            playerElements =
                FindFirstObjectByType<PlayerElements>();

        if (playerElements != null)
            playerElements.ChargeChanged += OnChargeChanged;

        RefreshChargeHUD();
    }

    private void OnDisable()
    {
        if (playerElements != null)
            playerElements.ChargeChanged -= OnChargeChanged;
    }

    private void Update()
    {
        // Keeps the display correct even if a different
        // script changes the charge unexpectedly.
        RefreshChargeHUD();
    }

    private void OnChargeChanged(int current, int maximum)
    {
        RefreshChargeHUD();
    }

    public void RefreshChargeHUD()
    {
        if (playerElements == null)
            return;

        int current = playerElements.CurrentElementalCharge;
        int maximum = playerElements.MaxElementalCharge;

        if (chargeCountText != null)
        {
            string value = current + "/" + maximum;

            chargeCountText.text = showLabel
                ? "ELEMENTAL CHARGE: " + value
                : value;
        }

        if (chargeBarFill != null)
        {
            chargeBarFill.fillAmount =
                Mathf.Clamp01(
                    (float)current /
                    Mathf.Max(1, maximum)
                );
        }
    }

    [ContextMenu("TEST: Add One Charge")]
    public void TestAddCharge()
    {
        if (playerElements == null)
            return;

        playerElements.AddElementalCharge(1);
        RefreshChargeHUD();

        if (debugValues)
        {
            Debug.Log(
                "Charge test: " +
                playerElements.CurrentElementalCharge +
                "/" +
                playerElements.MaxElementalCharge,
                this
            );
        }
    }

    [ContextMenu("TEST: Reset Charge")]
    public void TestResetCharge()
    {
        if (playerElements == null)
            return;

        playerElements.ResetElementalCharge();
        RefreshChargeHUD();
    }
}
