using UnityEngine;

// Attach only in Dionysus's vineyard scene.
[DisallowMultipleComponent]
public class DionysusToxicityWrathTrigger : MonoBehaviour
{
    [Header("Scene References")]
    public DionysusDrunkManager drunkManager;
    public EnvironmentWrathDirector levelDirector;
    public GodWrathController godWrath;

    [Header("Toxicity Trigger")]
    [Range(0f, 100f)] public float toxicityWrathThreshold = 60f;
    public bool logEvents = true;
    [SerializeField] private bool triggeredByToxicity;
    private float nextReferenceSearch;

    private void Awake()
    {
        triggeredByToxicity = false;
        FindReferences();
    }

    private void FindReferences()
    {
        if (drunkManager == null)
            drunkManager = FindFirstObjectByType<DionysusDrunkManager>();
        if (levelDirector == null)
            levelDirector = FindFirstObjectByType<EnvironmentWrathDirector>();
        if (godWrath == null && levelDirector != null)
            godWrath = levelDirector.godWrath;
        if (godWrath == null)
            godWrath = FindFirstObjectByType<GodWrathController>();
    }

    private void Update()
    {
        if (triggeredByToxicity) return;

        if (drunkManager == null || levelDirector == null || godWrath == null)
        {
            if (Time.unscaledTime < nextReferenceSearch) return;
            nextReferenceSearch = Time.unscaledTime + 1f;
            FindReferences();
            if (drunkManager == null || levelDirector == null || godWrath == null)
                return;
        }

        if (levelDirector.Finished || godWrath.WrathActive || Time.timeScale <= 0f)
            return;
        if (drunkManager.Drunkenness < toxicityWrathThreshold)
            return;

        // Use the same global Wrath entry point as the normal level triggers.
        godWrath.BeginWrath();
        triggeredByToxicity = godWrath.WrathActive;

        if (triggeredByToxicity && logEvents)
            Debug.Log("[DIONYSUS] Wrath triggered by toxicity: " +
                drunkManager.Drunkenness.ToString("F1") + "%", this);
    }
}
