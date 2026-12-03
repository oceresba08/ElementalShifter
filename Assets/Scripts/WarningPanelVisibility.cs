
using TMPro;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class WarningPanelVisibility : MonoBehaviour
{
    public TMP_Text warningMessageText;

    private CanvasGroup group;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;
    }

    private void LateUpdate()
    {
        bool show =
            warningMessageText != null &&
            warningMessageText.gameObject.activeInHierarchy &&
            !string.IsNullOrWhiteSpace(
                warningMessageText.text);

        group.alpha = show ? 1f : 0f;
    }
}
