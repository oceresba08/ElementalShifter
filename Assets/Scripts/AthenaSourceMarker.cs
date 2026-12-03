
using UnityEngine;

public class AthenaSourceMarker : MonoBehaviour
{
    [Header("Source Availability")]
    public bool available = true;

    [Header("Debug")]
    public bool showGizmo = true;

    public bool IsAvailable =>
        available && gameObject.activeInHierarchy;

    public void SetAvailable(bool value)
    {
        available = value;
    }

    public void MarkDepleted()
    {
        available = false;
    }

    public void MarkRestored()
    {
        available = true;
    }

    void OnDrawGizmosSelected()
    {
        if (!showGizmo)
            return;

        Gizmos.color = available
            ? Color.green
            : Color.gray;

        Gizmos.DrawWireSphere(transform.position, 0.5f);
    }
}
