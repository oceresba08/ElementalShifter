using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Attach to Tyche's wheel Image. Wedge clicks show an explanation of that
/// exact featured artifact but never buy it. The prizes match the eight labels.
/// </summary>
[RequireComponent(typeof(Image))]
public class MythicWheelSliceInspector : MonoBehaviour, IPointerClickHandler
{
    public MythicHubUI hub;
    private RectTransform disc;

    private void Awake()
    {
        disc = transform as RectTransform;
        GetComponent<Image>().raycastTarget = true;
        if (hub == null) hub = GetComponentInParent<MythicHubUI>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (hub == null || hub.catalog == null || disc == null) return;
        int total = MythicHubSave.Data.wheelOfferIds.Count;
        if (total == 0) return;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            disc, eventData.position, eventData.pressEventCamera, out local)) return;
        float radius = Mathf.Min(disc.rect.width, disc.rect.height) * .5f;
        if (local.magnitude > radius || local.magnitude < radius * .08f) return;
        // Sector zero is the top-right wedge, then clockwise from the top.
        float clockwiseFromTop = Mathf.Repeat(90f - Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg, 360f);
        int chosen = Mathf.Clamp(Mathf.FloorToInt(clockwiseFromTop / (360f / total)), 0, total - 1);
        hub.SelectWheelSlice(chosen);
    }

    // Keep artifact names horizontal as the wheel turns, so the player can read them.
    private void LateUpdate()
    {
        Transform labels = transform.Find("V5_WheelLabels");
        if (labels == null) return;
        Quaternion counterRotate = Quaternion.Euler(0f, 0f, -transform.localEulerAngles.z);
        for (int i = 0; i < labels.childCount; i++)
            labels.GetChild(i).localRotation = counterRotate;
    }
}
