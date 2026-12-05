using UnityEngine;
using TMPro;

// Put on the PLAYER with PlayerDurability and DionysusDrunkManager.
// Assign the existing GOD WRATH and generic Game Over UI from the SCENE.
public class DionysusDivineDeath : MonoBehaviour
{
    [Header("Player")]
    public PlayerDurability health;
    public DionysusDrunkManager drunkManager;

    [Header("Existing Game Over UI (scene references)")]
    public GameObject godWrathPanel;
    public GameObject genericVoidPanel;
    public TMP_Text godWrathTitle;
    public TMP_Text godWrathDescription;

    [Header("Copy")]
    public string title = "FALLEN TO DIONYSUS'S WRATH";
    [TextArea] public string toxicityDescription = "Your senses dissolved into Dionysus's revelry.";
    [TextArea] public string fakeEffectDescription = "Dionysus's false blessing destroyed your elemental vessel.";

    [Header("Settings")]
    [Min(0.5f)] public float fakeEffectAttributionSeconds = 16f;
    [Min(1f)] public float fatalDamage = 1000000f;

    public bool IsDivineDeath { get; private set; }
    private bool isDefeated;
    private string activeDescription;
    private float fakeEffectExpiresAt;
    private string pendingEffectName;
    private float nextFatalRetry;

    private void Awake()
    {
        if (health == null) health = GetComponent<PlayerDurability>();
        if (drunkManager == null) drunkManager = GetComponent<DionysusDrunkManager>();
    }

    private void OnEnable()
    {
        if (health != null) health.PlayerDefeated += OnPlayerDefeated;
        if (drunkManager != null) drunkManager.DrunkennessChanged += OnDrunkennessChanged;
    }

    private void Start()
    {
        if (drunkManager != null) OnDrunkennessChanged(drunkManager.Drunkenness);
    }

    private void OnDisable()
    {
        if (health != null) health.PlayerDefeated -= OnPlayerDefeated;
        if (drunkManager != null) drunkManager.DrunkennessChanged -= OnDrunkennessChanged;
    }

    // Call when a fake source grants an element, BEFORE its random effect begins.
    public void MarkFakeEffect(string effectName)
    {
        if (IsDivineDeath || isDefeated) return;
        pendingEffectName = string.IsNullOrEmpty(effectName) ? "a false blessing" : effectName;
        fakeEffectExpiresAt = Time.unscaledTime + fakeEffectAttributionSeconds;
    }

    private void OnDrunkennessChanged(float toxicity)
    {
        if (toxicity < 99.999f || IsDivineDeath || isDefeated) return;
        IsDivineDeath = true;
        activeDescription = toxicityDescription;
        if (health != null) health.TakeDamage(fatalDamage, Vector3.zero);
        else Debug.LogError("DionysusDivineDeath needs PlayerDurability.", this);
    }

    private void OnPlayerDefeated()
    {
        isDefeated = true;
        if (!IsDivineDeath && Time.unscaledTime <= fakeEffectExpiresAt &&
            !string.IsNullOrEmpty(pendingEffectName))
        {
            IsDivineDeath = true;
            activeDescription = fakeEffectDescription;
        }
        if (IsDivineDeath) ShowDivineUI();
    }

    private void Update()
    {
        // Retry after brief damage immunity, if needed, until the existing
        // PlayerDurability actually fires its PlayerDefeated event.
        if (IsDivineDeath && !isDefeated && drunkManager != null &&
            drunkManager.Drunkenness >= 99.999f &&
            Time.unscaledTime >= nextFatalRetry)
        {
            nextFatalRetry = Time.unscaledTime + 0.3f;
            if (health != null) health.TakeDamage(fatalDamage, Vector3.zero);
        }
    }

    private void LateUpdate()
    {
        // The level director may display its default death panel later in the frame.
        // Re-apply Nyx-style divine UI after that, without touching timeScale/camera.
        if (isDefeated && IsDivineDeath) ShowDivineUI();
    }

    private void ShowDivineUI()
    {
        if (godWrathTitle != null) godWrathTitle.text = title;
        if (godWrathDescription != null) godWrathDescription.text = activeDescription;
        if (genericVoidPanel != null && genericVoidPanel != godWrathPanel)
            genericVoidPanel.SetActive(false);
        if (godWrathPanel != null) godWrathPanel.SetActive(true);
    }
}
