using UnityEngine;
using UnityEngine.SceneManagement;

// Plain helper, not a component. Call Limit from the real level clock Update.
public static class WrathFinalMinute
{
    private static Scene cachedScene;
    private static ErisWrathRegistry eris;
    private static DionysusWrathController dionysus;
    private static float nextSearch;

    public static float Limit(float remaining, bool wrathActive, MonoBehaviour owner,
        float finalSeconds = 60f, bool erisFirstImitation = true)
    {
        float cap = Mathf.Max(0f, finalSeconds);
        if (remaining <= cap) return remaining; // Never add time or reset the countdown.
        if (owner == null) return wrathActive ? Mathf.Min(remaining, cap) : remaining;
        Scene scene = owner.gameObject.scene;
        int chapter = Chapter(scene.name);
        if (chapter == 10 || chapter == 9)
        {
            if (cachedScene != scene)
            {
                cachedScene = scene;
                eris = null; dionysus = null; nextSearch = 0f;
            }
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 0.5f;
                if (chapter == 10 && eris == null)
                    eris = FindInScene<ErisWrathRegistry>(scene);
                if (chapter == 9 && dionysus == null)
                    dionysus = FindInScene<DionysusWrathController>(scene);
            }
            if (chapter == 10 && eris != null && eris.wrathAdapters != null)
            {
                // In the arena, the registered boss Wraths are authoritative.
                wrathActive = false;
                foreach (var adapter in eris.wrathAdapters)
                    if (adapter != null && adapter.isActiveAndEnabled && adapter.active &&
                        (erisFirstImitation || adapter.god == ErisArenaWrath.God.Eris))
                    { wrathActive = true; break; }
            }
            if (chapter == 9 && dionysus != null && dionysus.isActiveAndEnabled)
                wrathActive |= dionysus.wrathActive;
        }
        return wrathActive ? Mathf.Min(remaining, cap) : remaining;
    }

    public static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (T value in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            if (value.gameObject.scene == scene) return value;
        return null;
    }

    public static int Chapter(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName) || !sceneName.StartsWith("Level", System.StringComparison.OrdinalIgnoreCase)) return 0;
        int i = 5, n = 0;
        while (i < sceneName.Length && char.IsDigit(sceneName[i])) { n = n * 10 + sceneName[i] - '0'; i++; }
        return n >= 1 && n <= 10 ? n : 0;
    }
}
