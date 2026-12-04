using UnityEngine;
using TMPro;

// Lives on a scene object, not a prefab. Prefab hazards locate it at runtime.
[DefaultExecutionOrder(32000)]
public class NyxWrathDeathPresentation : MonoBehaviour
{
    [Header("Scene UI (assign from Hierarchy)")]
    public GameObject godWrathPanel;
    public GameObject genericVoidPanel;
    public TMP_Text titleText;
    public TMP_Text descriptionText;

    [Header("Camera (assign Main Camera from Hierarchy)")]
    public Camera gameplayCamera;

    [Header("Nyx Text")]
    public string deathTitle = "FALLEN TO NYX'S WRATH";
    [TextArea(2, 4)]
    public string pendulumMessage =
        "A shadow pendulum shattered your elemental vessel.";
    [TextArea(2, 4)]
    public string holeMessage =
        "The abyss swallowed your elemental vessel.";

    private string pendingMessage;
    private float pendingUntil;
    private bool committed;
    private Vector3 cameraPosition;
    private Quaternion cameraRotation;
    private bool lockCamera;

    private void Awake()
    {
        if (gameplayCamera == null)
            gameplayCamera = Camera.main;
    }

    public void MarkPendulumHit() => Mark(pendulumMessage, false);
    public void MarkHoleDeath() => Mark(holeMessage, true);

    private void Mark(string reason, bool isHole)
    {
        pendingMessage = reason;
        pendingUntil = Time.unscaledTime + (isHole ? 5f : 1.5f);
        // A nonlethal pendulum hit should not immediately show a death panel.
    }

    // Called when sinking STARTS, not when damage is applied.
    public void LockCameraAboveGround()
    {
        if (gameplayCamera == null) gameplayCamera = Camera.main;
        if (gameplayCamera == null) return;

        cameraPosition = gameplayCamera.transform.position;
        cameraRotation = gameplayCamera.transform.rotation;
        lockCamera = true;
        EnsureCameraRenders();
    }

    public void NotifyFatalHole()
    {
        MarkHoleDeath();
        CommitDeathUI();
    }

    private void CommitDeathUI()
    {
        if (string.IsNullOrEmpty(pendingMessage)) return;
        committed = true;
        if (genericVoidPanel != null && genericVoidPanel != godWrathPanel &&
            (godWrathPanel == null || !godWrathPanel.transform.IsChildOf(genericVoidPanel.transform)))
            genericVoidPanel.SetActive(false);

        if (godWrathPanel != null) godWrathPanel.SetActive(true);
        if (titleText != null) titleText.text = deathTitle;
        if (descriptionText != null) descriptionText.text = pendingMessage;
        EnsureCameraRenders();
    }

    private void EnsureCameraRenders()
    {
        if (gameplayCamera == null) return;
        if (!gameplayCamera.gameObject.activeSelf) gameplayCamera.gameObject.SetActive(true);
        if (!gameplayCamera.enabled) gameplayCamera.enabled = true;
        if (lockCamera)
            gameplayCamera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
    }

    private void LateUpdate()
    {
        // Let the existing health/death system run first, then replace its generic UI.
        if (!committed && !string.IsNullOrEmpty(pendingMessage))
        {
            if (Time.unscaledTime > pendingUntil)
                pendingMessage = null;
            else if ((genericVoidPanel != null && genericVoidPanel.activeInHierarchy) ||
                     (godWrathPanel != null && godWrathPanel.activeInHierarchy))
                CommitDeathUI();
        }
        if (committed)
        {
            // Other death scripts may re-enable the generic panel or overwrite text.
            if (genericVoidPanel != null && genericVoidPanel != godWrathPanel &&
                (godWrathPanel == null || !godWrathPanel.transform.IsChildOf(genericVoidPanel.transform)))
                genericVoidPanel.SetActive(false);
            if (godWrathPanel != null && !godWrathPanel.activeSelf)
                godWrathPanel.SetActive(true);
            if (titleText != null && titleText.text != deathTitle)
                titleText.text = deathTitle;
            if (descriptionText != null && descriptionText.text != pendingMessage)
                descriptionText.text = pendingMessage;
        }
        if (lockCamera || committed) EnsureCameraRenders();
    }
}
