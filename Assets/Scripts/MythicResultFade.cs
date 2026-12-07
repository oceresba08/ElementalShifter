using UnityEngine;

// Attach to a result panel, not its parent Canvas. Works when timeScale is zero.
[DisallowMultipleComponent]
public class MythicResultFade : MonoBehaviour
{
    [Min(0.01f)] public float duration = 1.15f;
    CanvasGroup group;
    float elapsed;
    float finalAlpha = 1f;
    bool finalInteractable = true, finalBlocks = true;
    bool fading;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        else
        {
            finalAlpha = group.alpha > 0f ? group.alpha : 1f;
            finalInteractable = group.interactable;
            finalBlocks = group.blocksRaycasts;
        }
    }
    void OnEnable()
    {
        elapsed = 0f;
        fading = true;
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = true;
    }
    void Update()
    {
        if (!fading) return;
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration));
        group.alpha = finalAlpha * Mathf.SmoothStep(0f, 1f, t);
        if (t >= 1f) Restore();
    }
    void Restore()
    {
        fading = false;
        if (group == null) return;
        group.alpha = finalAlpha;
        group.interactable = finalInteractable;
        group.blocksRaycasts = finalBlocks;
    }
    void OnDisable() { Restore(); }
    public static void Prepare(GameObject panel)
    {
        if (panel != null && panel.GetComponent<RectTransform>() != null &&
            panel.GetComponent<MythicResultFade>() == null)
            panel.AddComponent<MythicResultFade>();
    }
}
