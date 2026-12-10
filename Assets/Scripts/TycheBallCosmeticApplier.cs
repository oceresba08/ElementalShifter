using UnityEngine;

// Attach to the player prefab. Assign ONLY a dedicated neutral ball renderer/slot.
// Do not assign a shared renderer whose material is controlled by elemental forms.
[DisallowMultipleComponent]
public sealed class TycheBallCosmeticApplier : MonoBehaviour
{
    [SerializeField] private Renderer ballRenderer;
    [Min(0)][SerializeField] private int materialSlot;
    [Tooltip("Optional override for the original neutral material.")]
    [SerializeField] private Material defaultMaterial;
    [SerializeField] private bool logEvents;

    private Material original;
    private string lastId;
    private bool initialized;
    private float nextCheck;

    private void Start()
    {
        if (ballRenderer == null)
        {
            Debug.LogWarning("[TYCHE] Assign the neutral ball renderer.", this);
            return;
        }
        var materials = ballRenderer.sharedMaterials;
        if (materialSlot < 0 || materialSlot >= materials.Length)
        {
            Debug.LogWarning("[TYCHE] Ball material slot is invalid.", this);
            return;
        }
        original = defaultMaterial != null ? defaultMaterial : materials[materialSlot];
        initialized = true;
        RefreshCosmetic();
    }

    private void OnEnable()
    {
        if (initialized) RefreshCosmetic();
    }

    private void Update()
    {
        if (!initialized || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + .5f;
        string id = MythicHubSave.Equipped(MythicCosmeticSlot.Ball);
        if (id != lastId) RefreshCosmetic();
    }

    [ContextMenu("Refresh Equipped Ball Cosmetic")]
    public void RefreshCosmetic()
    {
        if (!Application.isPlaying || !initialized || ballRenderer == null) return;
        string id = MythicHubSave.Equipped(MythicCosmeticSlot.Ball);
        Material desired = original;
        if (!string.IsNullOrEmpty(id) && MythicHubSave.Owns(id))
        {
            Material loaded = Resources.Load<Material>("TycheBallMaterials/" + id);
            if (loaded != null) desired = loaded;
            else Debug.LogWarning("[TYCHE] No generated material for " + id, this);
        }
        var materials = ballRenderer.sharedMaterials;
        if (materialSlot < 0 || materialSlot >= materials.Length) return;
        // Change only the assigned slot. Never edit the shared material asset itself.
        if (materials[materialSlot] != desired)
        {
            materials[materialSlot] = desired;
            ballRenderer.sharedMaterials = materials;
        }
        lastId = id;
        if (logEvents) Debug.Log("[TYCHE] Equipped ball: " + (string.IsNullOrEmpty(id) ? "default" : id), this);
    }
}
